"""从指定卡或补丁快照定位受影响的单卡、证明和开发题。"""
from __future__ import annotations

import argparse
from collections import defaultdict
from dataclasses import asdict
import json
from pathlib import Path
import re
import sys

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / "tools"))

from league import carddb, pool_audit
from league.cardgen import effects, generate
from league.cardgen.bank_links import dev_questions


def change_kind(delta: dict) -> list[str]:
    before, after = delta.get("before"), delta.get("after")
    if not before or not after:
        return ["added" if after else "removed"]
    if before["zh"].get("dbfId") != after["zh"].get("dbfId"):
        return ["identity"]
    old, new = (carddb.fingerprints(row["zh"], row.get("en")) for row in (before, after))
    return [name for name, key in (("stats", "statsFp"), ("behavior", "behaviorFp"))
            if old[key] != new[key]] or ["metadata"]


def references(root: Path, ids: set[str]) -> tuple[dict, dict]:
    """沿别名、重印和字面量依赖反向找所有者。共享机制中的动态选择仍需人工核查。"""
    users, proofs = defaultdict(set), defaultdict(set)
    sets = carddb.paths(root)["sets"]
    literal = re.compile(r'"([A-Za-z0-9_]+)"')
    for folder in (sets / "Legacy", sets / "Client/Sets/League", root / "tests/league"):
        is_proof = folder == root / "tests/league"
        for path in folder.rglob("*.cs"):
            code = carddb.COMMENT.sub("", path.read_text(encoding="utf-8-sig"))
            if is_proof:
                groups = re.findall(r'\[GroupProof\(\s*"([^"]+)"', code)
                for cid in ids.intersection(literal.findall(code)):
                    proofs[cid].update(groups)
            elif path.stem in ids:
                for cid in ids.intersection(literal.findall(code)) - {path.stem}:
                    users[cid].add(path.stem)
    return users, proofs


def closure(ids: set[str], users: dict) -> set[str]:
    seen, todo = set(ids), list(ids)
    while todo:
        for user in users.get(todo.pop(), ()):
            if user not in seen:
                seen.add(user)
                todo.append(user)
    return seen


def report(root: Path, requested: set[str], changes: dict, dump: Path | None, auxiliary: dict):
    facts = generate.load_facts(root)
    public = facts["base"] | facts["wild"]
    source = facts["en"]
    users, proofs = references(root, set(public))
    for cid, row in public.items():
        if row.get("originalId"):
            users[row["originalId"]].add(cid)
    affected = closure(requested, users)
    sites = carddb.registration_sites(carddb.paths(root)["sets"])
    table = pool_audit.read_dump(dump) if dump else {}
    questions = dev_questions(root, affected)
    families, shapes = defaultdict(list), {}
    for cid in sorted(public.keys() & source.keys()):
        effect = effects.analyze(source[cid])
        if effect:
            shapes[cid] = effect
            families[effect.family()].append(cid)
    for cid in sorted(affected):
        effect = shapes.get(cid)
        similar = [key for key in families[effect.family()] if key != cid] if effect else []
        # 优先展示已有独立证明且运行时确认过的样例。
        similar.sort(key=lambda key: (table.get(key, {}).get("implemented") != "1",
                                      "card-" + key not in proofs[key], key))
        reason, spec = None, None
        if cid not in public or cid not in source:
            reason = "missing public definition or source"
        elif sites.get(cid):
            reason = "existing registration"
        elif effect is None:
            reason = "custom behavior"
        else:
            try:
                prepared = effect.compile(cid, facts, auxiliary=auxiliary.get(cid))
                spec = effects.spec_line(prepared)
            except ValueError as error:
                reason = str(error)
        value = table.get(cid, {}).get("implemented")
        yield {"id": cid, "change": change_kind(changes[cid]) if cid in changes else
               (["direct"] if cid in requested else ["dependency"]),
               "implemented": value == "1" if value in ("0", "1") else None,
               "sites": sites.get(cid, []), "proofs": sorted(proofs[cid]), "dev_questions": questions[cid],
               "effect": asdict(effect) if effect else None, "similar": similar[:8],
               "spec": spec, "skip": reason}


def main(argv=None):
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("ids", nargs="*")
    parser.add_argument("--since", help="从该卡表快照到最新快照的净变更")
    parser.add_argument("--dump", type=Path, help="运行时 ImplementedDumpProof 导出")
    parser.add_argument("--aux", action="append", default=[], metavar="ID=TOKEN_OR_ENCHANT")
    parser.add_argument("--spec-out", type=Path, help="只创建新的 TSV，供 generate.py 复核生成")
    parser.add_argument("--check", action="store_true", help="对受影响 ID 执行 carddb audit")
    args = parser.parse_args(argv)
    if not args.ids and not args.since:
        parser.error("provide card IDs or --since")
    paths = carddb.paths(ROOT)
    changes = carddb.net_changes(paths["db"], carddb.read_index(paths["db"]), args.since, None) if args.since else {}
    ids = set(args.ids) | set(changes)
    auxiliary = {}
    for pair in args.aux:
        key, _, value = pair.partition("=")
        if key not in ids or key in auxiliary or not generate.CARD_ID.fullmatch(value):
            parser.error(f"invalid --aux {pair}")
        auxiliary[key] = value
    rows = list(report(ROOT, ids, changes, args.dump, auxiliary))
    for row in rows:
        print(json.dumps(row, ensure_ascii=False, sort_keys=True))
    if args.spec_out:
        with args.spec_out.open("x", encoding="utf-8", newline="\n") as handle:
            for row in rows:
                if row["spec"] and row["id"] in ids:
                    print(row["spec"], file=handle)
    if args.check and rows:
        import contextlib
        with contextlib.redirect_stdout(sys.stderr):
            return carddb.audit(paths, [row["id"] for row in rows])
    return 0


if __name__ == "__main__":
    sys.exit(main())
