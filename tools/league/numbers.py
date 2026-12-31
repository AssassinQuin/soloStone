"""写进 tracker 的那几行数字, 一条命令出 (2026-12-13 起; 之前每次从几段输出里手抄)。

    python -I -B tools/league/numbers.py                  定义数、工具单测数、卡表指纹检查、联赛 proof 数
    python -I -B tools/league/numbers.py --gauge          再跑一遍量具, 加上对手池的三样 (多一两分钟)
    python -I -B tools/league/numbers.py --no-container   不进容器: 只算定义数

proof 和量具在容器里跑 (tools/league/container.sh --fast, Linux 卷)。每样一行, 五样都取到了再给一行照 tracker 的写法。
哪一样取不到数字就不编: 报出那段输出的最后几行, 退出码 1。
进容器的那两步把整份输出落到 private/logs/gauge/numbers-<时刻>/ (负责人 2026-12-18: docker 里跑的所有内容都要有日志; 2026-12-20 起统一在 private/logs/ 下)。
"""
import argparse
import json
import os
import re
import subprocess
import sys
from datetime import datetime, timezone
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
FACTS = ROOT / "facts" / "league" / "wild.json"
META = "data/league/wild-meta-2026-12.json"
# 进容器的步 (proof、量具) 的整份输出落在这里, 一次运行一个目录; private/ 不提交。
# 2026-12-20 起统一日志根是 private/logs/（负责人：日志统一放、统一格式），量具的输出在 gauge/ 域下。
RUN_LOGS = ROOT / "private" / "logs" / "gauge" / ("numbers-" + datetime.now(timezone.utc).strftime("%Y%m%dT%H%M%SZ"))
PROOF_COMMAND = "dotnet run -c Release --no-build --project tests/league/LeagueProof.csproj 2>&1"
GAUGE_COMMAND = ("dotnet run -c Release --no-build --project tools/league/coverage/cardcov.csproj -- "
                 + META + " /tmp/numbers-cards.tsv /tmp/numbers-decks.tsv 2>&1")

# 各处的源码行数(瘦身量具, 2026-12-19 起): .cs 和 .py, 不算 obj/ 和 bin/ 里的。
LINE_AREAS = {"sim/league": "sim/league", "tools/league": "tools/league", "tests/league": "tests/league",
              "tests/league-tools": "tests/league-tools", "engine": "engine/SabberStoneCore/src"}


def git_bash():
    """Git Bash 的 bash.exe。Windows 上 PATH 里的 bash 可能是 WSL 的 (那边没有 docker), 所以按 git 装在哪找。"""
    if os.name != "nt":
        return "bash"
    exec_path = _run(["git", "--exec-path"]).stdout.strip()  # <Git>\\mingw64\\libexec\\git-core
    git_root = Path(exec_path).resolve().parents[2]
    for candidate in (git_root / "bin" / "bash.exe", git_root / "usr" / "bin" / "bash.exe"):
        if candidate.is_file():
            return str(candidate)
    return "bash"


def container():
    return [git_bash(), "tools/league/container.sh", "--fast"]


def _tail(text, n=6):
    lines = [line for line in text.splitlines() if line.strip()]
    return "\n".join(lines[-n:])


def count_definitions(text):
    """和 grep -c '"id": ' facts/league/wild.json 一个数: 数的是含这个写法的行, 不是出现的次数。"""
    return sum(1 for line in text.splitlines() if '"id": ' in line)


def count_lines(folder: Path, suffixes=(".cs", ".py")) -> int:
    """一个目录下的源码总行数; 末尾没有换行的最后一行也算。"""
    total = 0
    for path in folder.rglob("*"):
        if not path.is_file() or path.suffix not in suffixes or {"obj", "bin"} & set(path.parts):
            continue
        with path.open(encoding="utf-8", errors="replace") as fh:
            total += sum(1 for _ in fh)
    return total


def parse_proofs(text):
    """整套 proof 的最后一行 (PASS 96 league proofs / FAIL 1 of 224 league proofs: 名单)。
    没有这一行, 就把输出的最后几行原样抛出去。红了返回可读的「总数（红：名单）」。"""
    hits = re.findall(r"(PASS|FAIL) (\d+)(?: of (\d+))? league proofs", text)
    if not hits:
        raise ValueError(_tail(text) or "no PASS/FAIL line")
    kind, failed, total = hits[-1]
    if kind == "PASS":
        return int(failed)
    names = re.findall(r"league proofs: (.+)", text)
    reds = ", ".join(sorted({name.strip().split(":")[0].strip() for line in names
                             for name in line.split(";") if name.strip()}))
    return f"{total or failed} 条里有红{('：' + reds) if reds else ''}"


def parse_unittest(text):
    """unittest 的结尾 (Ran 67 tests in ... / OK)。没跑完或者没过就不算。"""
    ran = re.search(r"^Ran (\d+) tests? in ", text, re.M)
    if not ran or not re.search(r"^OK\b", text, re.M):
        raise ValueError(_tail(text))
    return int(ran.group(1))


def parse_gauge(text):
    """量具自己打的三行 (SUMMARY / DECKS / GAMES) 里的五个数; 少一个就不算。"""
    decks = re.search(r"^DECKS\s+total=(\d+)\s+playable=(\d+)", text, re.M)
    arch = re.search(r"primary_playable_archetypes=(\d+)/(\d+)", text)
    cards = re.search(r"\bunimpl=(\d+)", text)
    if not (decks and arch and cards):
        raise ValueError("gauge output lacks its SUMMARY / DECKS / GAMES lines\n" + _tail(text))
    return {"cards": int(cards.group(1)), "decks": int(decks.group(2)), "deck_total": int(decks.group(1)),
            "arch": int(arch.group(1)), "arch_total": int(arch.group(2))}


def _run(command, label=None, env_override=None):
    env = os.environ | (env_override or {})
    out = subprocess.run(command, cwd=ROOT, capture_output=True, text=True, encoding="utf-8", errors="replace", env=env)
    if label and any("container.sh" in part for part in command):
        RUN_LOGS.mkdir(parents=True, exist_ok=True)
        (RUN_LOGS / (label.replace(" ", "-") + ".log")).write_text(out.stdout + out.stderr, encoding="utf-8")
    return out


def main(argv=None):
    ap = argparse.ArgumentParser(description="打印写进 tracker 的数字")
    ap.add_argument("--gauge", action="store_true", help="再跑一遍量具, 加上对手池的三样")
    ap.add_argument("--no-container", action="store_true", help="不进容器, 只算定义数")
    args = ap.parse_args(argv)
    sys.stdout.reconfigure(encoding="utf-8")
    got, bad = {}, []
    review_debt = 0

    got["definitions"] = count_definitions(FACTS.read_text(encoding="utf-8"))
    print(f"definitions\t{got['definitions']}")
    got["lines"] = {name: count_lines(ROOT / rel) for name, rel in LINE_AREAS.items()}
    print("lines\t" + "; ".join(f"{name} {n}" for name, n in got["lines"].items()))

    if not args.no_container:
        def step(label, command, parse, env_override=None):
            out = _run(command, label, env_override)
            try:
                got[label] = parse(out.stdout + out.stderr)
                print(f"{label}\t{got[label]}")
                if out.returncode or (parse is parse_proofs and not isinstance(got[label], int)):
                    bad.append(f"{label} exit={out.returncode} result={got[label]}")
            except ValueError as exc:
                bad.append(f"{label}: {exc}")
                print(f"{label}\tMISSING")

        step("tool tests", [sys.executable, "-I", "-B", "-Xutf8", "-m", "unittest", "discover", "-s", "tests/league-tools",
                            "-p", "test_*.py"], parse_unittest)
        stale = _run([sys.executable, "-I", "-B", "-Xutf8", "tools/league/carddb.py", "stale"])
        if stale.returncode == 0:
            print("carddb stale\tok")
        else:
            bad.append("carddb stale: " + (stale.stdout + stale.stderr).strip())
            print("carddb stale\tSTALE")
        # proof 恒 CPU（AGENTS 硬规矩）：显式 SOLOSTONE_GPU=0 压掉 container_common 的 GPU 自动判定，
        # SOLOSTONE_ORT_DEVICE 清空防宿主显式 export 穿透——CUDA 批/单归约序差打爆 route parity 1e-5 闸
        # （league-neural-policy 伪红，2026-12-23 量具踩过、2026-12-26 定案会话级泄漏：advise 先建 CUDA 会话）
        step("league proofs", container() + [PROOF_COMMAND], parse_proofs,
             env_override={"SOLOSTONE_GPU": "0", "SOLOSTONE_ORT_DEVICE": ""})
        # 复核欠账（2026-12-25 防再欠机制）：review-queue.json 的条数进量具——清完一条删一条，
        # 数字归零才是干净态；非零时训练发车闸会拦（SOLOSTONE_REVIEW_DEBT_OK=1 显式豁免）。
        rq = ROOT / "facts" / "league" / "review-queue.json"
        if rq.is_file():
            review_debt = len(json.loads(rq.read_text(encoding="utf-8")).get("cards", []))
        print(f"review debt\t{review_debt}")
        if args.gauge:
            step("gauge", container() + [GAUGE_COMMAND], parse_gauge)

    for line in bad:
        print("---\n" + line)
    if RUN_LOGS.is_dir():
        print(f"container logs\t{RUN_LOGS.relative_to(ROOT).as_posix()}")
    if bad:
        return 1
    g = got.get("gauge")
    if g:
        print(f"gauge\t{g['cards']} cards without a behaviour; {g['decks']} of {g['deck_total']} deck lists playable; "
              f"{g['arch']} of {g['arch_total']} primary archetypes")
        print(f"联赛 proof {got['league proofs']} 个，联赛卡 {got['definitions']} 行，对手池里没有行为的卡 {g['cards']} 张，"
              f"能开的牌表 {g['decks']} 副，主版本能开的原型 {g['arch']} 个。")
    if review_debt:
        print(f"待复核卡 {review_debt} 张（facts/league/review-queue.json；训练发车被闸，SOLOSTONE_REVIEW_DEBT_OK=1 豁免）")
    return 0


if __name__ == "__main__":
    sys.exit(main())
