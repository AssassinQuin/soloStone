"""卡牌数据库: 卡表的版本、每次更新的差量、每张卡的版本指纹。

facts/league/source/ 里的两份卡表永远是最新的一版; 每次更新在 facts/league/db/ 再留一份差量(改了什么的旧记录和新记录),
所以任意两版之间变了哪些卡、一张卡改过几次, 都查得出来。全部是 JSON 文本, 一行一张卡, 进 git 能逐行看差异。

    python tools/league/carddb.py update                联网: 下载最新卡表, 存差量, 重新生成卡牌定义, 列出要复核的卡
    python tools/league/carddb.py diff [--from 快照] [--to 快照] [--ids ID ...] [--all]
                                                        两次更新之间变了什么; 默认是上一版到最新一版
    python tools/league/carddb.py show ID [ID ...]      一张卡的历次变化
    python tools/league/carddb.py audit [ID ...]        对比引擎公开定义和本地卡表，定位显式注册
    python tools/league/carddb.py stale                 写了行为的卡里, 版本指纹和卡表对不上的(退出码 1)
    python tools/league/carddb.py bump ID [ID ...]      复核过了, 把卡文件里的版本指纹更新成现在的

版本指纹(card_version)由费用、攻防、类型、职业、可否收藏、关键字、种族、法术学派、多职业、符文、英雄技能和中英文两版文本
算出, 12 位十六进制。卡表里一张卡的这些变了, 指纹就变; 名字、扩展包、稀有度、列表的次序不参与。
差量只记狂野用得到的卡: 战棋、佣兵的变化只记张数; referencedTags 是客户端的提示列表, 变了不算卡变了。
卡牌定义(facts/league/wild.json, 由 tools/gen_league_facts.py 生成)每行带着当时的指纹 fp; 卡文件里的
[LeagueCard("ID", Version = "...")] 记的是行为写成时对照的那一版。两者对不上, 就是卡被补丁改过、行为还没人复核。
"""
from __future__ import annotations

import argparse
import hashlib
import json
import logging
import re
import subprocess
import sys
from datetime import datetime, timezone
from email.utils import parsedate_to_datetime
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / "tools"))

from league.card_index import ATTRIBUTE_PREFIX, behavior_pin, definitions, engine_numbers, registration_sites, source_numbers
from league.cards import (DOWNLOAD_TIMEOUT, KEEP, RETRIES, URL, URL_EN, _atomic_write_bytes,  # noqa: E402
                          download_bytes, dump_cards, slim_cards)

log = logging.getLogger(__name__)

SOURCE = "hearthstonejson/latest"
# referencedTags 是给客户端的提示列表, 不是卡牌自己的属性(英文表给它补齐了 4229 张卡, 卡其实没变), 不算改动
TRACKED = tuple(k for k in KEEP if k != "referencedTags")
# 战棋、佣兵有自己的平衡补丁, 狂野联赛用不到: 它们的变化只记张数, 不记记录
OUT_OF_SCOPE = ("BATTLEGROUNDS", "LETTUCE")
VERSION_FIELDS = ("type", "cardClass", "collectible", "cost", "attack", "health", "armor", "overload",
                  "spellDamage", "heroPowerDbfId", "mechanics", "race", "races", "spellSchool", "classes", "runeCost")
SORTED_FIELDS = ("mechanics", "races", "classes")      # 次序没有意义的列表: 先排序, 换个次序不算改版
# 数字和身份从中文表取(和 gen_league_facts.py 一样), 名字和文本两版都看
PIN = re.compile(ATTRIBUTE_PREFIX + r'LeagueCard\s*\(\s*"([^"]+)"(?P<rest>[^)]*)\)\]')
VERSION = re.compile(r'\bVersion\s*=\s*"([0-9a-f]*)"')
COMMENT = re.compile(r"/\*[\s\S]*?\*/|//[^\n]*")       # 注释里举的例子不算登记


def paths(root: Path) -> dict:
    """各个文件的位置。按 root 算, 测试里指到临时目录。"""
    league = root / "facts" / "league"
    return {
        "zh": league / "source" / "cards.zh.json", "en": league / "source" / "cards.en.json",
        "db": league / "db",
        # 卡牌定义: wild.json 是联赛新卡; 基文件里刷新过的行(带 fp)也算卡表行(单一数据源)。
        "facts": [league / "wild.json", root / "facts" / "violet-hold-2026-09.json"],
        "sets": root / "engine" / "SabberStoneCore" / "src" / "CardSets",
        "pool": sorted((root / "data" / "league").glob("wild-meta-*.json")),
        "generator": root / "tools" / "gen_league_facts.py",
    }


# ---------- 版本指纹 ----------

def norm_text(s: str | None) -> str:
    """去掉排版标记再比: [x]、换行记号 &、下划线、标签、空白。"""
    return re.sub(r"\[x\]|@spelldmg|<[^>]+>|[&_]|\s+", "", s or "").lower()


STATS_FIELDS = ("cost", "attack", "health", "armor")


def card_version(zh: dict, en: dict | None = None, *, fields=VERSION_FIELDS) -> str:
    """一张卡在这一版卡表里的指纹(12 位十六进制)。zh 是中文表的记录, en 是英文表的记录。"""
    values = {k: zh.get(k) for k in fields}
    for k in SORTED_FIELDS:
        if isinstance(values[k], list):
            values[k] = sorted(values[k])
    blob = json.dumps({"values": values,
                       "textZh": norm_text((zh or {}).get("text")),
                       "textEn": norm_text((en or {}).get("text"))},
                      sort_keys=True, ensure_ascii=False, separators=(",", ":"))
    return hashlib.sha256(blob.encode("utf-8")).hexdigest()[:12]


def fingerprints(zh: dict, en: dict | None = None) -> dict:
    """保留旧总指纹用于追溯。效果文本内的数字、过载和法强仍需复核行为。"""
    stats = json.dumps([zh.get(k) for k in STATS_FIELDS], separators=(",", ":"))
    return {"fp": card_version(zh, en),
            "behaviorFp": card_version(zh, en, fields=[k for k in VERSION_FIELDS if k not in STATS_FIELDS]),
            "statsFp": hashlib.sha256(stats.encode()).hexdigest()[:12]}


# ---------- 下载 ----------

def fetch_table(url: str = URL, *, retries: int = RETRIES, timeout: int = DOWNLOAD_TIMEOUT) -> tuple[list, bytes, str]:
    """下载、精简、序列化 → (精简表, 落盘字节, 上游更新时间)。失败重试 retries+1 次, 全败抛 RuntimeError。"""
    last: Exception | None = None
    for attempt in range(retries + 1):
        try:
            data, updated = download_bytes(url, timeout=timeout)
            raw = json.loads(data.decode("utf-8"))
            if not isinstance(raw, list):
                raise ValueError(f"卡表下载内容不是 JSON 数组: {type(raw).__name__}")
            slim = slim_cards(raw)
            return slim, dump_cards(slim), updated
        except Exception as exc:  # noqa: BLE001  网络/解析全归一类: 重试后统一上报
            last = exc
            log.warning("卡表下载失败(第 %d/%d 次尝试): %s", attempt + 1, retries + 1, exc)
    raise RuntimeError(f"卡表下载失败(共 {retries + 1} 次尝试): {last}") from last


# ---------- 差量 ----------

def by_id(cards: list) -> dict:
    return {c["id"]: c for c in cards}


def same(a, b) -> bool:
    return json.dumps(a, sort_keys=True, ensure_ascii=False) == json.dumps(b, sort_keys=True, ensure_ascii=False)


def canon(field: str, value):
    """次序没有意义的列表先排序再比。"""
    return sorted(value) if field in SORTED_FIELDS and isinstance(value, list) else value


def field_diff(old: dict, new: dict) -> dict:
    """{字段: [旧值, 新值]}, 只列变了的; 原来没有的字段旧值记 None。"""
    keys = sorted((set(old) | set(new)) & set(TRACKED))
    return {k: [canon(k, old.get(k)), canon(k, new.get(k))] for k in keys if not same(canon(k, old.get(k)), canon(k, new.get(k)))}


def make_delta(old: dict, new: dict, snapshot: str, date: str, upstream: str, tables: dict, base: str | None) -> dict:
    """两次卡表之间的差量。old、new 是 {语言: {卡牌 ID: 记录}}。每张卡带改之前的完整记录(before)和之后的(after)。"""
    cards, skipped = [], 0
    for cid in sorted(set(old["zh"]) | set(new["zh"])):
        was, now = {lang: old[lang].get(cid) for lang in old}, {lang: new[lang].get(cid) for lang in new}
        if was["zh"] is None and now["zh"] is None:
            continue
        if (now["zh"] or was["zh"]).get("set") in OUT_OF_SCOPE:
            skipped += not same(was, now)
            continue
        if was["zh"] is None:
            cards.append({"change": "added", "id": cid, "after": now})
        elif now["zh"] is None:
            cards.append({"change": "removed", "id": cid, "before": was})
        elif any(field_diff(was[lang], now[lang]) for lang in new if was[lang] is not None and now[lang] is not None):
            cards.append({"change": "changed", "id": cid,
                          "fields": {lang: field_diff(was[lang], now[lang]) for lang in new
                                     if was[lang] is not None and now[lang] is not None},
                          "before": was, "after": now})
    return {"schemaVersion": 1, "id": snapshot, "date": date, "upstream": upstream, "base": base,
            "tables": tables, "skipped": skipped, "cards": cards}


def counts(cards: list) -> dict:
    out = {"added": 0, "changed": 0, "removed": 0}
    for c in cards:
        out[c["change"]] += 1
    return out


def snapshot_id(date: str, data: bytes) -> str:
    return f"{date}-{hashlib.sha256(data).hexdigest()[:8]}"


def http_date(value: str) -> str:
    """Last-Modified(RFC 1123) → UTC 的日子; 认不出就是空串。"""
    try:
        return parsedate_to_datetime(value).astimezone(timezone.utc).strftime("%Y-%m-%d")
    except Exception:  # noqa: BLE001
        return ""


def read_index(db: Path) -> dict:
    path = db / "index.json"
    if not path.exists():
        return {"schemaVersion": 1, "source": SOURCE, "snapshots": []}
    return json.loads(path.read_text(encoding="utf-8"))


def document(head: dict, key: str, rows: list) -> bytes:
    """头一行, 之后一行一条记录: 文件能逐行看差异。"""
    return (json.dumps(head, ensure_ascii=False)[:-1] + f', "{key}": [\n'
            + ",\n".join(json.dumps(r, ensure_ascii=False) for r in rows) + "\n]}\n").encode("utf-8")


def write_index(db: Path, index: dict) -> None:
    db.mkdir(parents=True, exist_ok=True)
    (db / "index.json").write_bytes(document({"schemaVersion": index["schemaVersion"], "source": index["source"]},
                                              "snapshots", index["snapshots"]))


def write_delta(db: Path, delta: dict) -> Path:
    """差量文件: 头一行, 之后一行一张卡, 按卡牌 ID 排。"""
    out = db / "changes"
    out.mkdir(parents=True, exist_ok=True)
    path = out / f"{delta['id']}.json"
    head = {k: delta[k] for k in ("schemaVersion", "id", "date", "upstream", "base", "tables", "skipped")}
    _atomic_write_bytes(path, document(head, "cards", delta["cards"]))
    return path


def read_delta(db: Path, snapshot: dict) -> dict | None:
    if not snapshot.get("file"):
        return None
    return json.loads((db / snapshot["file"]).read_text(encoding="utf-8"))


def net_changes(db: Path, index: dict, a: str | None, b: str | None) -> dict:
    """快照 a 之后到快照 b(含)的净变化: {卡牌 ID: {"before": 记录或 None, "after": 记录或 None}}。a 是 None 表示从头。"""
    ids = [s["id"] for s in index["snapshots"]]
    if (a is not None and a not in ids) or (b is not None and b not in ids):
        raise SystemExit(f"没有这样的快照(有的快照: {' '.join(ids) or '无'})")
    start = 0 if a is None else ids.index(a) + 1
    stop = len(ids) if b is None else ids.index(b) + 1
    net: dict = {}
    for snapshot in index["snapshots"][start:stop]:
        for c in (read_delta(db, snapshot) or {}).get("cards", []):
            if c["id"] not in net:
                net[c["id"]] = {"before": c.get("before"), "after": c.get("after")}
            net[c["id"]]["after"] = c.get("after")
    return {cid: v for cid, v in net.items() if v["before"] != v["after"]}


# ---------- 和本工程的关系 ----------

def read_pins(sets: Path) -> dict:
    """CardSets 下每个 [LeagueCard("ID", ... Version = "…")] → {卡牌 ID: [(文件, 指纹)]}。"""
    pins: dict = {}
    if not sets.exists():
        return pins
    for path in sorted(sets.rglob("*.cs")):
        for m in PIN.finditer(COMMENT.sub("", path.read_bytes().decode("utf-8"))):
            version = VERSION.search(m.group("rest"))
            pins.setdefault(m.group(1), []).append((path, version.group(1) if version else ""))
    return pins


def definition_index(p: dict) -> dict:
    wild, base = p["facts"]
    return definitions(base=base, wild=wild)


def fact_versions(p: dict) -> dict:
    """只有已经钉住版本的行参与指纹比较。"""
    return {cid: behavior_pin(entry.row) for cid, entry in definition_index(p).items() if entry.row.get("fp")}


def deck_ids(p: dict) -> set:
    ids: set = set()
    for path in p["pool"]:
        for archetype in json.loads(path.read_bytes().decode("utf-8"))["archetypes"]:
            ids.update(archetype["card_ids"])
    return ids


def stale(p: dict) -> list:
    """[{id, file, pinned, now}]: 文件里的指纹和卡牌定义里的对不上的, 或卡牌定义里根本没有这张卡的。"""
    now = fact_versions(p)
    return [{"id": cid, "file": path, "pinned": pinned, "now": now.get(cid, "")}
            for cid, pins in sorted(read_pins(p["sets"]).items()) for path, pinned in pins
            if pinned != now.get(cid, "")]


def bump(p: dict, ids: list) -> list:
    """把这几张卡文件里的指纹换成现在的。返回换过的 (卡牌 ID, 文件, 旧, 新)。"""
    now, pins, done = fact_versions(p), read_pins(p["sets"]), []
    for cid in ids:
        if cid not in pins:
            print(f"{cid}: Sets/League 下没有这张卡的 [LeagueCard] 标记", file=sys.stderr)
            continue
        if cid not in now:
            print(f"{cid}: 卡牌定义里没有这张卡, 没法更新指纹", file=sys.stderr)
            continue
        for path, pinned in pins[cid]:
            if pinned == now[cid]:
                print(f"{cid}: 指纹已经是 {now[cid]}")
                continue

            def swap(m: re.Match, cid=cid) -> str:
                return VERSION.sub(f'Version = "{now[cid]}"', m.group(0)) if m.group(1) == cid else m.group(0)

            text = path.read_bytes().decode("utf-8")
            swapped = PIN.sub(swap, text)
            if swapped == text:
                print(f"{cid}: {path.name} 里没有可替换的指纹行（属性形状变了？），拒写——改用卡文件手改", file=sys.stderr)
                continue
            path.write_bytes(swapped.encode("utf-8"))
            done.append((cid, path, pinned, now[cid]))
            print(f"{cid}: {pinned or '(没有)'} -> {now[cid]}  ({path.name})")
    return done


# ---------- 打印 ----------

def short(value) -> str:
    text = json.dumps(value, ensure_ascii=False)
    return text if len(text) <= 48 else text[:45] + "..."


def show_change(cid: str, entry: dict) -> str:
    """一行: ID 名字 改了什么。entry 的 before、after 是 {语言: 记录}。"""
    after, before = entry.get("after") or {}, entry.get("before") or {}
    name = (after.get("zh") or before.get("zh") or {}).get("name", "")
    if not before:
        return f"{cid} {name}  新增"
    if not after:
        return f"{cid} {name}  移除"
    parts = [f"{field} {short(old)} -> {short(new)}" for field, (old, new) in field_diff(before["zh"], after["zh"]).items()]
    parts += [f"{field}@en {short(old)} -> {short(new)}"
              for field, (old, new) in field_diff(before["en"], after["en"]).items() if field in ("name", "text")]
    return f"{cid} {name}  " + "; ".join(parts)


def collectible(entry: dict) -> bool:
    return bool(((entry.get("after") or entry.get("before") or {}).get("zh") or {}).get("collectible"))


def ours(p: dict) -> tuple:
    """(卡牌定义里的卡, 对手牌表里的卡, 写了行为的卡)。"""
    return set(definition_index(p)), deck_ids(p), set(read_pins(p["sets"]))


def summarise(delta: dict, p: dict) -> None:
    """更新之后打印: 数量、可收藏的变化、和本工程有关的变化。"""
    n = counts(delta["cards"])
    sets: dict = {}
    for c in delta["cards"]:
        key = ((c.get("after") or c.get("before") or {}).get("zh") or {}).get("set") or "?"
        sets[key] = sets.get(key, 0) + 1
    print(f"  新增 {n['added']} 张, 移除 {n['removed']} 张, 修改 {n['changed']} 张"
          + (f"（另有 {delta.get('skipped', 0)} 张战棋、佣兵的卡变了, 只记张数）" if delta.get("skipped") else "")
          + (f"（按扩展包: {', '.join(f'{k} {v}' for k, v in sorted(sets.items(), key=lambda kv: -kv[1]))}）" if sets else ""))
    playable = [c for c in delta["cards"] if collectible(c)]
    print(f"  可收藏的变了 {len(playable)} 张:")
    for c in playable:
        print("    " + show_change(c["id"], c))
    facts, decks, pins = ours(p)
    related = [c for c in delta["cards"] if c["id"] in facts or c["id"] in decks or c["id"] in pins]
    print(f"  和本工程有关的（写了行为、在引擎公开定义里、在对手的牌表里）{len(related)} 张:")
    for c in related:
        print(f"    {show_change(c['id'], c)}   [{tags_of(c['id'], facts, decks, pins)}]")


def tags_of(cid: str, facts: set, decks: set, pins: set) -> str:
    return "".join(t for t, on in (("行为 ", cid in pins), ("卡表 ", cid in facts), ("牌表", cid in decks)) if on).strip()


# ---------- 命令 ----------

def cmd_update(root: Path = ROOT, regenerate: bool = True) -> int:
    p = paths(root)
    got = {}
    for name, url in (("zh", URL), ("en", URL_EN)):
        try:
            got[name] = fetch_table(url)
        except Exception as exc:  # noqa: BLE001  两份都拿到手才动盘上的东西
            print(f"{name} 卡表没下载下来, 什么都没改: {exc}", file=sys.stderr)
            return 1
    index = read_index(p["db"])
    if all(p[name].exists() and p[name].read_bytes() == got[name][1] for name in got):
        print(f"卡表已是最新(快照 {index['snapshots'][-1]['id'] if index['snapshots'] else '无'})")
        return 0

    old = {name: by_id(json.loads(p[name].read_bytes().decode("utf-8"))) if p[name].exists() else {} for name in got}
    new = {name: by_id(got[name][0]) for name in got}
    date = http_date(got["zh"][2]) or http_date(got["en"][2]) or "undated"
    upstream = " / ".join(f"{name}: {got[name][2]}" for name in got if got[name][2])
    snapshot = snapshot_id(date, got["zh"][1])
    tables = {name: {"sha256": hashlib.sha256(got[name][1]).hexdigest(), "cards": len(got[name][0]),
                     "upstream": got[name][2]} for name in got}

    # 第一次用: 盘上已有的那份先记成基线, 之后的差量才有起点
    if not index["snapshots"] and p["zh"].exists():
        old_date = file_date(p["zh"], root)
        index["snapshots"].append({
            "id": snapshot_id(old_date, p["zh"].read_bytes()), "date": old_date, "baseline": True,
            "tables": {name: {"sha256": hashlib.sha256(p[name].read_bytes()).hexdigest(), "cards": len(old[name])}
                       for name in got if p[name].exists()}})
    base = index["snapshots"][-1]["id"]

    delta = make_delta(old, new, snapshot, date, upstream, tables, base)
    for name in got:
        _atomic_write_bytes(p[name], got[name][1])
    path = write_delta(p["db"], delta)
    index["snapshots"].append({"id": snapshot, "date": date, "upstream": upstream, "tables": tables,
                               "file": path.relative_to(p["db"]).as_posix(), **counts(delta["cards"])})
    write_index(p["db"], index)
    print(f"卡表更新: {base} -> {snapshot}" + (f"（上游 {upstream}）" if upstream else ""))
    summarise(delta, p)
    print(f"  差量: {path.relative_to(root).as_posix()}")

    if regenerate and p["generator"].exists():
        print("重新生成卡牌定义(tools/gen_league_facts.py):")
        sys.stdout.flush()      # 子进程直接写终端, 不先冲掉这里的话它的输出会排到前面
        code = subprocess.run([sys.executable, "-I", "-B", str(p["generator"])], cwd=str(root)).returncode
        if code != 0:
            print("  生成卡牌定义失败, 见上面的输出", file=sys.stderr)
            return code
    return review(p)


def file_date(path: Path, root: Path) -> str:
    """一份卡表的日期: 它最后一次进提交的日子(重新检出不会把它变成今天); 不在 git 里就是文件的修改时间。"""
    try:
        committed = subprocess.run(["git", "-C", str(root), "log", "-1", "--format=%cs", "--", str(path)],
                                   capture_output=True, text=True, encoding="utf-8").stdout.strip()
    except OSError:
        committed = ""
    return committed or datetime.fromtimestamp(path.stat().st_mtime, tz=timezone.utc).strftime("%Y-%m-%d")


def review(p: dict) -> int:
    """列出要复核的卡。有就提示怎么处理; 这一步本身不算失败(退出码 0)。"""
    pins = read_pins(p["sets"])
    if not pins:
        print("要复核的卡: 还没有卡文件带版本指纹(CardSets 下没有 [LeagueCard(... Version = ...)]), 这一步先跳过")
        return 0
    bad = stale(p)
    if not bad:
        print(f"League 登记与定义指纹一致（{len(pins)} 张）。上游定义及行为另用 carddb.py audit 复核")
        return 0
    print(f"要复核的卡: {len(bad)} 张(行为是照旧版本的卡写的, 卡表已经变了):")
    for s in bad:
        print(f"    {s['id']}  文件里 {s['pinned'] or '(没有)'}  现在 {s['now'] or '(卡牌定义里没有)'}  ({s['file'].name})")
    print("  逐张对照卡牌文本看行为还要不要改; 不用改的用 python tools/league/carddb.py bump <ID> 更新指纹, 要改的连 proof 一起改")
    return 0


def cmd_diff(args, root: Path = ROOT) -> int:
    p = paths(root)
    index = read_index(p["db"])
    snaps = index["snapshots"]
    if len(snaps) < 2:
        print("卡表还没有更新过, 没有可比的两版")
        return 0
    a = args.from_ if args.from_ else snaps[-2]["id"]
    b = args.to if args.to else snaps[-1]["id"]
    net = net_changes(p["db"], index, a, b)
    facts, decks, pins = ours(p)
    wanted = set(args.ids or ())
    lines, hidden = [], 0
    n = {"added": 0, "changed": 0, "removed": 0}
    for cid, v in sorted(net.items()):
        n["added" if v["before"] is None else "removed" if v["after"] is None else "changed"] += 1
        if wanted and cid not in wanted:
            continue
        if not wanted and not args.all and cid not in facts and cid not in decks and cid not in pins \
                and not collectible({"before": v["before"], "after": v["after"]}):
            hidden += 1
            continue
        tags = tags_of(cid, facts, decks, pins)
        lines.append(f"  {show_change(cid, v)}" + (f"   [{tags}]" if tags else ""))
    print(f"{a} -> {b}: 新增 {n['added']} 张, 移除 {n['removed']} 张, 修改 {n['changed']} 张"
          + (f"; 另有 {hidden} 张不可收藏、和本工程无关的没列出来(--all 全看)" if hidden else ""))
    for line in lines:
        print(line)
    return 0


def cmd_show(args, root: Path = ROOT) -> int:
    p = paths(root)
    current = by_id(json.loads(p["zh"].read_bytes().decode("utf-8"))) if p["zh"].exists() else {}
    for cid in args.ids:
        found = False
        for snapshot in read_index(p["db"])["snapshots"]:
            for c in (read_delta(p["db"], snapshot) or {}).get("cards", []):
                if c["id"] == cid:
                    found = True
                    print(f"{cid}  {snapshot['date']}  {show_change(cid, c)[len(cid) + 1:]}")
        if current.get(cid) is None and not found:
            print(f"{cid}: 卡表里没有这张卡")
        elif current.get(cid) is not None and not found:
            print(f"{cid} {current[cid].get('name', '')}  自基线以来没有变过")
    return 0


def audit(p: dict, ids: list[str]) -> int:
    """静态比较引擎定义与本地双语卡表。无指纹的上游卡也参加。"""
    index = definition_index(p)
    zh, en = (by_id(json.loads(p[key].read_bytes())) for key in ("zh", "en"))
    sites = registration_sites(p["sets"])
    pins = read_pins(p["sets"])
    selected = sorted(set(ids) if ids else index)
    changed = 0
    for cid in selected:
        entry = index.get(cid)
        row = entry.row if entry else {}
        fields = []
        if not entry:
            fields.append("missing-definition")
        if cid not in zh or cid not in en:
            fields.append("missing-source")
        elif entry:
            for key, old, new in zip(("cost", "attack", "health"), engine_numbers(row), source_numbers(zh[cid])):
                if old != new:
                    fields.append(f"{key}={old}->{new}")
            if any(row.get("dbf") != source[cid].get("dbfId") for source in (zh, en)):
                fields.append("dbf")
            if norm_text(row.get("text")) != norm_text(en[cid].get("text")):
                fields.append("text")
            if row.get("fp"):
                for field, digest in fingerprints(zh[cid], en[cid]).items():
                    if row.get(field) != digest:
                        fields.append({"fp": "source-fp", "statsFp": "stats-fp", "behaviorFp": "effect-fp"}[field])
        if any(fp != behavior_pin(row) for _, fp in pins.get(cid, [])):
            fields.append("behavior-fp")
        locations = sites.get(cid, [])
        # 同一文件里明确声明的旧定义与后置配置按一个归属点检查。
        layered = (len(locations) == 2 and len({s.partition(":")[0] for s in locations}) == 1
                   and sum("+CardDef]" in s for s in locations) == 1 and len(pins.get(cid, [])) == 1)
        if len(locations) > 1 and not layered:
            fields.append("multiple-sites")
        if fields:
            changed += 1
        if fields or ids:
            print(cid, entry.source if entry else "-", ",".join(fields) or "ok",
                  " | ".join(sites.get(cid, [])) or "(未定位显式注册)")
    print(f"静态核对 {len(selected)} 张，待复核 {changed} 张。注册位置仅作线索，运行时以引擎为准。")
    return int(bool(changed))


def main(argv: list | None = None) -> int:
    ap = argparse.ArgumentParser(description="卡牌数据库: 卡表的版本、每次更新的差量、每张卡的版本指纹")
    sub = ap.add_subparsers(dest="command", required=True)
    sub.add_parser("update", help="联网下载最新卡表, 存差量, 重新生成卡牌定义, 列出要复核的卡")
    audit_parser = sub.add_parser("audit", help="核对全部公开定义或指定 ID，列出差异和显式注册位置")
    audit_parser.add_argument("ids", nargs="*")
    d = sub.add_parser("diff", help="两次更新之间变了什么")
    d.add_argument("--from", dest="from_", help="起点的快照 ID(不含它); 默认上一版")
    d.add_argument("--to", help="终点的快照 ID(含它); 默认最新一版")
    d.add_argument("--ids", nargs="+", help="只看这几张卡")
    d.add_argument("--all", action="store_true", help="不可收藏、和本工程无关的也列出来")
    s = sub.add_parser("show", help="一张卡的历次变化")
    s.add_argument("ids", nargs="+")
    sub.add_parser("stale", help="写了行为的卡里, 版本指纹和卡表对不上的(退出码 1)")
    b = sub.add_parser("bump", help="复核过了, 把卡文件里的版本指纹更新成现在的")
    b.add_argument("ids", nargs="+")
    args = ap.parse_args(argv)
    if args.command == "audit":
        return audit(paths(ROOT), args.ids)
    if args.command == "update":
        return cmd_update()
    if args.command == "diff":
        return cmd_diff(args)
    if args.command == "show":
        return cmd_show(args)
    if args.command == "stale":
        bad = stale(paths(ROOT))
        for s_ in bad:
            print(f"STALE {s_['id']}  文件里 {s_['pinned'] or '(没有)'}  现在 {s_['now'] or '(卡牌定义里没有)'}  ({s_['file'].name})")
        print(f"{len(bad)} 张卡的版本指纹过期")
        return 1 if bad else 0
    bump(paths(ROOT), args.ids)
    return 0


if __name__ == "__main__":
    sys.stdout.reconfigure(encoding="utf-8")
    sys.exit(main())
