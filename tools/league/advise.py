"""军师（tracker M5 的批量版，2026-12-19）：读一局 Power.log，转成匿名的重放记录（tools/league/replay_from_log.py
的转换器，按 import 复用；玩家的名字和账号不落盘、不打印），请模拟器重演这一局，在每个属于负责人座位的决定上问
一次模型，把建议翻成中文写成建议文件：换牌的留/换（每张开局牌的留牌分）、普通决定的前三个候选
（官方中文名（ID）→ 目标 → 置信度）、模型给这一手的胜率估计、模型拒答的各有一行。建议只按记录走过的那局给
（模型给的和不照它打的对不上的地方，正是复盘要看的东西）。

用法: python -I -B tools/league/advise.py <Power.log路径> [--seat 战网名|1|2] [--model <onnx>] [--out <文件>] [--game N]
                [--sim <模板>] [--src-prefix /src]
    --seat 给战网名（# 后的数字也算名字的一部分）或座位号；不给就是日志里的本地玩家。
    --model 默认 private/train-run/models/v3.onnx（没有就指一份导出的 ONNX）。
    --out 不给写到 private/train-run/advise/ 下，路径打在汇总里。
    --sim 覆盖调模拟器的整行命令，槽位 {record} {seat} {model} {out}；命令在仓库根下跑，有 bash 走 bash -c（容器
          调用的单引号嵌套要 POSIX 引号）。容器挂载盘的写法（--fast 那种 Linux 卷看不见 private/，不能用）：
          --sim "bash tools/league/container.sh 'dotnet run -c Release --project sim/league/LeagueSim.csproj -- --advise-record {record} --seat {seat} --model {model} --out {out}'" --src-prefix /src

今晚是批量式：整局打完再复盘。之后的流式跟随包住这几个函数就行，别把这个文件改成脚本一条龙：
    records_from_file(路径) -> [(记录, 名字→座位号), ...]     # 一局一条
    records_from_bytes(字节) -> 同上                           # 喂新到的日志字节（live tail 从这里进）
    advise_game(记录, 座位, ...) -> 汇总字典                   # 一条记录 → 建议文件 + 读数
日志和记录都是负责人本机的东西：临时文件只落 private/ 下（不进仓库树），任何输出先过 mask（名字兜底掉）。
"""
from __future__ import annotations

import argparse
import hashlib
import json
import logging
import re
import shutil
import subprocess
import sys
from pathlib import Path

def _import_replayer():
    """重放记录的转换器从 league 包里拿（tools/ 已在 sys.path 时直接成）。
    绝不把 tools/league 本身放进 sys.path：那个目录里有 numbers.py（量具），顶上一次就遮住标准库的
    numbers，之后 test_train 导入 numpy 时 numpy 再要 numbers 就拿到量具（2026-12-19 整套工具测试
    就这么红过一次）。直接以脚本运行时把 tools/（父目录）放进去，还是走包名。"""
    try:
        from league import replay_from_log as replay
    except ImportError:
        sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
        from league import replay_from_log as replay
    return replay


replay = _import_replayer()

ROOT = Path(__file__).resolve().parents[2]
ZH_TABLE = ROOT / "facts" / "league" / "source" / "cards.zh.json"
# 默认模型：当前最优的自训练模型（第 1 轮多卡组，private/train-run/selfplay/round1/aligned.onnx），
# tools/train_league.py export 的产物；换新模型时传 --model。第 0 轮的那份在 round0-fit/aligned.onnx。
DEFAULT_MODEL = ROOT / "private" / "train-run" / "selfplay" / "round1" / "aligned.onnx"
ADVISE_DIR = ROOT / "private" / "train-run" / "advise"
DEFAULT_SIM = ('dotnet run -c Release --project sim/league/LeagueSim.csproj --'
               ' --advise-record "{record}" --seat {seat} --model "{model}" --out "{out}"')

# 名字的两种样子（docs/PITFALLS.md「Match logs」）：战网名（一段非空白带 #数字），和 Entity=、Player=、
# entityName=、GameAccountId= 后面的原样记号（裸记号漏过一次的教训）。卡牌 ID 不带 #，不误伤。
TAG_RE = re.compile(r"[^\s=:#]{1,64}#\d{1,10}")
PREFIX_RE = re.compile(r"(Entity=|Player=|entityName=|GameAccountId=)\S+")
DECISION_RE = re.compile(r"^decision (\d+) turn (-?\d+) phase (\S+) value (\S+) legal (\d+)$")


def load_names(path: Path = ZH_TABLE) -> dict:
    """卡牌 ID → 官方中文名（cards.zh.json 的 id/name 两列）；缺名字的卡渲染时落回 ID。"""
    table = {}
    for row in json.loads(Path(path).read_text(encoding="utf-8")):
        if isinstance(row, dict) and row.get("id") and row.get("name"):
            table[row["id"]] = row["name"]
    return table


def records_from_file(path: Path) -> list:
    """一个 Power.log → [(记录, 名字→座位号), ...]。转换器是 replay_from_log 的（每局新解析器、成不了的局跳过）。
    名字表给 --seat 按名字找座位用；名字不打印。名字登记挂在新解析器上（read_log 的 on_parser 钩子在解析器读行
    之前调），yield 出来的正是刚读完那局的名字表。"""
    logging.disable(logging.CRITICAL)   # hslog 对付不了的行会打日志原文（带名字）：一条都不放行
    games = []
    current = {}

    def hook(parser):
        current["names"] = _attach(parser)

    for index, (parser, skipped) in enumerate(replay.read_log(path, on_parser=hook), 1):
        record = replay.build(parser, skipped, replay.session_name(path), index)
        if record is not None:
            games.append((record, current["names"].seats()))
    return games


def records_from_bytes(data: bytes):
    """日志字节 → 同 records_from_file。流式跟随之后走这里：喂新到的字节就行。
    字节先落一份到 private/train-run/advise/ 下（日志是本机的东西，不进仓库树）。"""
    ADVISE_DIR.mkdir(parents=True, exist_ok=True)
    path = ADVISE_DIR / f"log-{hashlib.sha256(data).hexdigest()[:12]}.log"
    path.write_bytes(data)
    return records_from_file(path)


def _attach(parser):
    """每局新建解析器之后挂一个 PlayerNames（--seat 按名字找座位用；名字不进任何输出）。"""
    names = replay.PlayerNames()
    names.attach(parser)
    return names


def resolve_seat(record: dict, seat_arg, name_maps: list) -> int:
    """--seat 的三种写法 → 座位号。名字在日志的名字表里找（找不着也不把名字回显出来）；不给就是本地玩家。"""
    if seat_arg is None:
        return record["local_player"]
    text = str(seat_arg)
    if text in ("1", "2"):
        return int(text)
    for names in name_maps:
        number = names.get(text)
        if number:
            return number
    raise SystemExit("--seat 没有对上这局日志里的任何玩家（名字不回显）；座位号的写法是 1 或 2")


def _tag(record: dict) -> str:
    source = record.get("source") or {}
    return f"{source.get('session', 'record')}-{source.get('game', 0)}"


def default_out_path(record: dict) -> Path:
    """建议文件的默认位置：private/train-run/advise/ 下（private/ 不进仓库树）。"""
    return ADVISE_DIR / f"advice-{_tag(record)}.txt"


def _slot(path: Path, src_prefix: str) -> str:
    """模板槽位里的路径：不给前缀就是本机路径；给了（容器挂载是 /src）就换成 前缀 + 相对仓库根的路径。"""
    if not src_prefix:
        return str(path)
    try:
        rel = Path(path).resolve().relative_to(ROOT)
    except ValueError:
        return str(path)
    return src_prefix + "/" + rel.as_posix()


def command_line(sim: str, record: Path, seat: int, model: Path, out: Path, src_prefix: str = "") -> str:
    """模拟器的整行命令：模板里的四个槽位填上（容器里跑时 --sim 换挂载盘的命令、--src-prefix /src 换路径）。"""
    return sim.format(record=_slot(record, src_prefix), seat=seat, model=_slot(model, src_prefix), out=_slot(out, src_prefix))


def run_sim(command: str) -> subprocess.CompletedProcess:
    """跑模拟器那一行：机器上有 bash 就走 bash -c（容器调用的单引号嵌套要 POSIX 的引号），没有就退回系统 shell。"""
    args = ["bash", "-c", command] if shutil.which("bash") else [command]
    return subprocess.run(args, cwd=str(ROOT), capture_output=True, text=True,
                          encoding="utf-8", errors="replace", shell=not shutil.which("bash"))


def advise_game(record: dict, seat: int, *, model: Path = DEFAULT_MODEL, sim: str = DEFAULT_SIM,
                out: Path | None = None, names: dict | None = None, src_prefix: str = "") -> dict:
    """一份记录 → 建议。先把记录写到 private/ 下的临时文件（记录是匿名的，但也不进仓库树），再调模拟器
    （--sim 模板，四个槽位），读回原始建议、渲染中文名、写建议文件。返回的字典带读数和三个路径。"""
    ADVISE_DIR.mkdir(parents=True, exist_ok=True)
    tag = _tag(record)
    record_path = ADVISE_DIR / f"record-{tag}.json"
    raw_path = ADVISE_DIR / f"advice-raw-{tag}.txt"
    record_path.write_text(json.dumps(record, ensure_ascii=False), encoding="utf-8")
    command = command_line(sim, record_path, seat, model, raw_path, src_prefix)
    done = run_sim(command)
    if done.returncode != 0:
        tail = "\n".join(((done.stdout or "") + (done.stderr or "")).splitlines()[-8:])
        raise SystemExit(f"模拟器退出码 {done.returncode}，建议没写成。命令：{command}\n{tail}")
    raw = raw_path.read_text(encoding="utf-8")
    rendered = mask(render(raw, names or load_names()))
    out = Path(out) if out else default_out_path(record)
    out.parent.mkdir(parents=True, exist_ok=True)
    out.write_text(rendered, encoding="utf-8")
    stats = summarize(raw)
    stats.update({"out": out, "raw": raw_path, "record": record_path, "seat": seat, "tag": tag})
    return stats


# ---------- 原始建议 → 中文建议 ----------


def name_of(names: dict, card_id: str) -> str:
    """官方中文名（ID）；表里没有这张卡就落回 ID 本身。写法照 annotate_log.py 的 name_of。"""
    return f"{names[card_id]}({card_id})" if card_id in names else card_id


TASK_KIND = {"PLAY_CARD": "出牌", "HERO_POWER": "出牌", "ACTIVATE_LOCATION": "出牌", "ACTIVATE_OLD_GOD": "出牌",
             "END_TURN": "结束回合"}


def render(raw: str, names: dict) -> str:
    """模拟器的原始建议（sim/league/Advise.cs 的行式文本）→ 中文建议文件。每个决定一块：
    换牌按留/换两栏，普通决定前三候选加模型选的那一项；拒答和跳过的各有一行。"""
    out = []
    meta = {}
    block = None

    def flush():
        nonlocal block
        if block is not None:
            out.append(_block_head(block, names))
            out.extend(block["body"])
            block = None

    for line in raw.splitlines():
        line = line.rstrip()
        if line.startswith("# model "):
            meta["model"] = line[len("# model "):]
        elif line.startswith("# record "):
            meta["record"] = line[len("# record "):].split()
        elif line.startswith("# seat "):
            meta["seat"] = line[len("# seat "):].strip()
        elif line.startswith("decision "):
            flush()
            parts = line.split()
            # decision <n> turn <t> phase <p> value <v> legal <c>
            block = {"n": parts[1], "turn": parts[3], "phase": parts[5], "value": parts[7],
                     "legal": parts[9], "body": [], "options": [], "keep": []}
        elif line.startswith("skipped "):
            flush()
            out.append("  这手跳过：" + line.split(": ", 1)[-1])
        elif block is None:
            continue
        elif line.startswith("  keep "):
            parts = line.split()
            block["keep"].append((int(parts[1]), parts[2], parts[4], parts[6]))   # 行号、卡、留牌分、call
        elif line.startswith("  keep all"):
            block["body"].append("  模型没有换牌头：这手照「全留」给建议")
        elif line.startswith("  option "):
            parts = line.split()
            block["options"].append({"i": int(parts[1]), "type": parts[2], "src": parts[4], "tgt": parts[6],
                                     "pick": parts[8], "prob": float(parts[12])})
        elif line.startswith("  advised "):
            block["advised"] = int(line.split()[1])
        elif line.startswith("  refused ") or line.startswith("  padding") or line.startswith("  skipped"):
            block["body"].append(_refusal_line(line))
    flush()

    head = ["军师建议（solostone-advise/1）"]
    if "model" in meta:
        head.append(f"模型：{meta['model']}")
    if "record" in meta:
        head.append(_record_line(meta["record"]))
    if "seat" in meta:
        head.append(f"建议的座位：p{meta['seat']}")
    return "\n".join(head + out) + "\n"


def _block_head(block: dict, names: dict) -> str:
    value = (f"局面胜率估计 {float(block['value']) * 100:.1f}%" if _is_number(block["value"])
             else "局面胜率估计 模型没有给")
    if block["phase"] == "mulligan":
        head = f"【第 {block['n']} 手 · 换牌】{value}（{block['legal']} 种留法）"
        for row, card, score, call in block["keep"]:   # 文件里的次序就是模型的排法（C# 已按分排好）
            verb = "建议留" if call == "keep" else "建议换"
            head += f"\n  {verb}：{name_of(names, card)}（第 {row + 1} 张，留牌分 {score}）"
        return head
    first = block["options"][0] if block["options"] else None
    if first is None:
        kind = "出牌"
    elif first["type"] == "CHOOSE":
        kind = "选择"
    elif first["tgt"] != "-":
        kind = "目标"
    else:
        kind = TASK_KIND.get(first["type"], "出牌")
    body = f"【第 {block['n']} 手 · 第 {block['turn']} 回合 · {kind}】{value}（{block['legal']} 个合法动作）"
    for rank, option in enumerate(block["options"], 1):
        line = f"\n  {rank}. "
        line += TASK_KIND.get(option["type"], option["type"]) if option["src"] == "-" else name_of(names, option["src"])
        if option["tgt"] != "-":
            line += f" → 目标：{name_of(names, option['tgt'])}"
        elif option["pick"] != "-":
            line += " → 选：" + "、".join(name_of(names, cid) for cid in option["pick"].split(","))
        line += f"  置信度 {option['prob'] * 100:.1f}%"
        body += line
    if "advised" in block:
        body += f"\n  模型选：第 1 项（合法清单第 {block['advised'] + 1} 项）"
    return body


def _refusal_line(line: str) -> str:
    if line.startswith("  refused unseen"):
        return f"  模型拒答（这手没有建议）：输入里有 {line.split()[2]} 张训练时没见过的卡"
    if line.startswith("  refused no-policy-head"):
        return "  模型拒答（这手没有建议）：模型只有价值头、没有策略头，不挑动作"
    if line.startswith("  refused no-actions"):
        return "  模型拒答（这手没有建议）：没有可打分的动作"
    if line.startswith("  padding"):
        # 四类拒答的第三类（填充）：策略头对所有合法动作的分数都在掩码线上，第 1 项是引擎落的，不是网络的判断。
        return "  模型没有建议（填充）：每个合法动作的分数都在掩码线上，合法清单第 1 项不是网络挑的"
    if "all leaves refused" in line:
        return "  搜索拒答（这手没有建议）：搜索的叶子全部被价值网络拒答"
    if line.startswith("  skipped"):
        return "  这手跳过：" + line.split(": ", 1)[-1]
    return "  " + line.strip()


def _record_line(parts: list) -> str:
    """record <session> game <g> first <fp> local <lp> winner <w> → 一行说明（会话名是摘要，没有名字）。"""
    winner = parts[8] if len(parts) > 8 else "0"
    who = "分不出" if winner == "0" else f"p{winner}"
    return (f"记录：{parts[0]} 第 {parts[2]} 局 · 先手 p{parts[4]} · 负责人 p{parts[6]} · 胜者 {who}")


def _is_number(text: str) -> bool:
    try:
        float(text)
    except ValueError:
        return False
    return True


def summarize(raw: str) -> dict:
    """原始建议的读数：决定数（拒答、跳过单列）和有价值头决定的价值清单（给胜/负局的平均）。"""
    decisions = refusals = skipped = 0
    values = []
    for line in raw.splitlines():
        hit = DECISION_RE.match(line)
        if hit:
            decisions += 1
            if _is_number(hit.group(4)):
                values.append(float(hit.group(4)))
        elif line.startswith("  refused "):
            refusals += 1
        elif line.startswith("skipped "):
            skipped += 1
    return {"decisions": decisions, "refusals": refusals, "skipped": skipped, "values": values}


def mask(text: str) -> str:
    """输出前的最后一道：名字换成「[已隐去]」。正常的建议里没有这两样，替换是兜底。"""
    return PREFIX_RE.sub(lambda m: m.group(1) + "[已隐去]", TAG_RE.sub("[已隐去]", text))


def main(argv=None) -> int:
    sys.stdout.reconfigure(encoding="utf-8")
    ap = argparse.ArgumentParser(description="读一局 Power.log，出一份中文建议（军师，批量式）")
    ap.add_argument("log", type=Path, help="Power.log 的路径（只在本机读，名字不进输出）")
    ap.add_argument("--seat", default=None, help="负责人的座位：战网名或 1、2（默认日志里的本地玩家）")
    ap.add_argument("--model", type=Path, default=DEFAULT_MODEL, help="模型文件（默认当前最优：第 1 轮多卡组 private/train-run/selfplay/round1/aligned.onnx）")
    ap.add_argument("--out", type=Path, default=None, help="建议文件（默认写到 private/train-run/advise/ 下）")
    ap.add_argument("--game", type=int, default=1, help="看日志里的第几局（从 1 数，默认第一局）")
    ap.add_argument("--sim", default=DEFAULT_SIM, help="调模拟器的整行命令，槽位 {record} {seat} {model} {out}")
    ap.add_argument("--src-prefix", default="", help="给了（如 /src）槽位里的路径就换成 前缀 + 相对仓库根（容器挂载盘用）")
    args = ap.parse_args(argv)
    if not args.model.exists():
        raise SystemExit(f"模型文件不存在：{args.model}（--model 指一份导出的 ONNX）")
    games = records_from_file(args.log)
    if not games:
        raise SystemExit("这份日志里没有能转成记录的对局（不完整的局、酒馆战棋之类会跳过）")
    if not 1 <= args.game <= len(games):
        raise SystemExit(f"--game 是 1 到 {len(games)}（这份日志转出了 {len(games)} 局）")
    record, name_map = games[args.game - 1]
    seat = resolve_seat(record, args.seat, [name_map])
    stats = advise_game(record, seat, model=args.model, sim=args.sim, out=args.out, src_prefix=args.src_prefix)
    winner = record.get("result", {}).get("winner", 0)
    verdict = {seat: "赢了", 3 - seat: "输了"}.get(winner, "分不出")
    values = stats["values"]
    won = values if winner == seat else []
    lost = values if winner not in (0, seat) else []

    def average(group: list) -> str:
        return f"{sum(group) / len(group) * 100:.1f}%" if group else "-"

    overall = f"{sum(values) / len(values) * 100:.1f}%" if values else "-"
    print(f"建议文件：{stats['out']}")
    print(f"日志里可转换 {len(games)} 局，看了第 {args.game} 局；负责人座位 p{seat}，这局负责人{verdict}")
    print(f"决定 {stats['decisions']} 手；拒答 {stats['refusals']} 手；跳过 {stats['skipped']} 手")
    print(f"价值：手上平均 {overall}；胜局平均 {average(won)}（{len(won)} 手）、负局平均 {average(lost)}（{len(lost)} 手）")
    print(f"模型：{args.model}")
    return 0


if __name__ == "__main__":
    sys.exit(main())
