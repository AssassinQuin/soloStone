"""旧式登记的指纹基线（负责人 2026-12-20：「存量卡牌清洗为最新版本——便宜的先做」）。

LeagueCards.cs 里 register()/registerId() 登记的卡（2026-12-12 之前的旧式，无 [LeagueCard] 指纹钉），
把每张 id 在 facts/league/wild.json（校正卡取 wild-patch.json）里的 fp 存进
facts/league/legacy-fingerprints.json；配套的 proof（tests/league/LegacyFingerprintsProof.cs）比对当前行——
卡表一动、行没跟着登记走就红（TID_714 那次 7/10 的教训）。全量转标准单卡文件是 C2 生成器的活，另批做。

登记的 id 有字符串字面量、类常量、字符串数组三种写法（如 RitualOfDoom.DemonId、
DroneDeconstructor.Sparkbots[i]），都要解析出来；没有卡表行（无 fp）的 id 不进基线。

用法:
  python -I -B tools/league/cardgen/legacy_fp.py            # 重算基线（差异打印出来）
  python -I -B tools/league/cardgen/legacy_fp.py --check    # 只比对不写（CI/proof 用）
"""
from __future__ import annotations

import json
import re
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[3]
LEAGUE_DIR = ROOT / "engine" / "SabberStoneCore" / "src" / "CardSets" / "Client" / "Sets" / "League"
LEAGUE_CARDS = LEAGUE_DIR / "LeagueCards.cs"
WILD = ROOT / "facts" / "league" / "wild.json"
WILD_PATCH = ROOT / "facts" / "league" / "wild-patch.json"
BASELINE = ROOT / "facts" / "league" / "legacy-fingerprints.json"

CALL = re.compile(r"\b(register(?:Id)?)\s*\(")
STRING_LITERAL = re.compile(r'^"([A-Za-z0-9_]+)"$')
CONST_REF = re.compile(r"^([A-Za-z_]\w*)\.([A-Za-z_]\w*)$")
ARRAY_REF = re.compile(r"^([A-Za-z_]\w*)\.([A-Za-z_]\w*)\[i\]$")


def strip_comments(text: str) -> str:
    # 去掉 // 与 /* */ 注释；字符串字面量原样保留（后面的配平/解析还要用）。
    out = []
    i, n, state = 0, len(text), "code"
    while i < n:
        c = text[i]
        nc = text[i + 1] if i + 1 < n else ""
        if state == "code":
            if c == "/" and nc == "/":
                state = "line"
                i += 2
            elif c == "/" and nc == "*":
                state = "block"
                i += 2
            elif c == '"':
                state = "string"
                out.append(c)
                i += 1
            elif c == "'":
                state = "char"
                out.append(c)
                i += 1
            else:
                out.append(c)
                i += 1
        elif state == "line":
            if c == "\n":
                state = "code"
                out.append(c)
            i += 1
        elif state == "block":
            if c == "*" and nc == "/":
                state = "code"
                i += 2
            else:
                i += 1
        else:
            out.append(c)
            i += 1
            if c == "\\":
                if i < n:
                    out.append(text[i])
                    i += 1
            elif (state == "string" and c == '"') or (state == "char" and c == "'"):
                state = "code"
    return "".join(out)


def matching_brace(text: str, open_index: int) -> int:
    depth, i, n, in_string = 0, open_index, len(text), False
    while i < n:
        c = text[i]
        if in_string:
            if c == "\\":
                i += 1
            elif c == '"':
                in_string = False
        elif c == '"':
            in_string = True
        elif c == "{":
            depth += 1
        elif c == "}":
            depth -= 1
            if depth == 0:
                return i
        i += 1
    return -1


class LeagueSources:
    def __init__(self, directory: Path):
        self.directory = directory
        self._classes = None

    def class_body(self, name: str) -> str | None:
        if self._classes is None:
            self._classes = {}
            for path in self.directory.glob("*.cs"):
                text = strip_comments(path.read_text(encoding="utf-8"))
                for match in re.finditer(r"\bclass\s+([A-Za-z_]\w*)\b", text):
                    open_index = text.find("{", match.end())
                    if open_index < 0:
                        continue
                    close_index = matching_brace(text, open_index)
                    if close_index > open_index:
                        self._classes.setdefault(match.group(1), text[open_index + 1:close_index])
        return self._classes.get(name)


def invocation_arguments(text: str, open_paren: int) -> str:
    depth, i, n, in_string = 0, open_paren, len(text), False
    while i < n:
        c = text[i]
        if in_string:
            if c == "\\":
                i += 1
            elif c == '"':
                in_string = False
        elif c == '"':
            in_string = True
        elif c == "(":
            depth += 1
        elif c == ")":
            depth -= 1
            if depth == 0:
                return text[open_paren + 1:i]
        i += 1
    raise ValueError("unbalanced register call in LeagueCards.cs")


def split_arguments(inner: str) -> list[str]:
    args, depth, in_string, cur = [], 0, False, []
    i = 0
    while i < len(inner):
        c = inner[i]
        if in_string:
            cur.append(c)
            if c == "\\" and i + 1 < len(inner):
                i += 1
                cur.append(inner[i])
            elif c == '"':
                in_string = False
        elif c == '"':
            in_string = True
            cur.append(c)
        elif c in "([{":
            depth += 1
            cur.append(c)
        elif c in ")]}":
            depth -= 1
            cur.append(c)
        elif c == "," and depth == 0:
            args.append("".join(cur).strip())
            cur = []
        else:
            cur.append(c)
        i += 1
    args.append("".join(cur).strip())
    return args


def resolve_id(expr: str, sources: LeagueSources) -> list[str]:
    expr = expr.strip()
    match = STRING_LITERAL.match(expr)
    if match:
        return [match.group(1)]
    match = ARRAY_REF.match(expr)
    if match:
        cls, member = match.groups()
        body = sources.class_body(cls)
        if body is None:
            raise ValueError(f"class {cls} not found for {expr}")
        found = re.search(
            r"\bstring\[\]\s+" + re.escape(member) + r"\s*=\s*(?:new\s*(?:string)?\[\]\s*)?\{([^}]*)\}",
            body, re.S)
        if not found:
            raise ValueError(f"string array {expr} not found in class {cls}")
        ids = re.findall(r'"([A-Za-z0-9_]+)"', found.group(1))
        if not ids:
            raise ValueError(f"string array {expr} is empty in class {cls}")
        return ids
    match = CONST_REF.match(expr)
    if match:
        cls, member = match.groups()
        body = sources.class_body(cls)
        if body is None:
            raise ValueError(f"class {cls} not found for {expr}")
        found = re.search(r"\bstring\s+" + re.escape(member) + r'\s*=\s*"([A-Za-z0-9_]+)"', body)
        if not found:
            raise ValueError(f"string constant {expr} not found in class {cls}")
        return [found.group(1)]
    raise ValueError(f"cannot resolve registered card id expression: {expr}")


def registered_ids() -> list[str]:
    # 2026-12-20：旧式登记表已清空删除，全部卡走 [LeagueCard] 反射自动登记；文件不在就没有旧式登记。
    if not LEAGUE_CARDS.exists():
        return []
    text = strip_comments(LEAGUE_CARDS.read_text(encoding="utf-8"))
    sources = LeagueSources(LEAGUE_DIR)
    seen, ids = set(), []
    for match in CALL.finditer(text):
        kind = match.group(1)
        args = split_arguments(invocation_arguments(text, match.end() - 1))
        expr = args[0] if kind == "registerId" else args[1]
        for cid in resolve_id(expr, sources):
            if cid not in seen:
                seen.add(cid)
                ids.append(cid)
    return ids


def overlay_rows(path: Path) -> dict[str, dict]:
    return {row["id"]: row for row in json.loads(path.read_text(encoding="utf-8"))["overlay"]["cards"]}


def current_fingerprints(ids: list[str]) -> dict[str, str]:
    # 校正卡的指纹在 wild-patch.json（覆盖 wild.json 的行），其余取 wild.json。
    wild = overlay_rows(WILD)
    patch = overlay_rows(WILD_PATCH) if WILD_PATCH.exists() else {}
    current = {}
    for cid in ids:
        fp = (patch.get(cid) or {}).get("fp") or (wild.get(cid) or {}).get("fp")
        if fp:
            current[cid] = fp
    return current


def main(argv):
    check_only = "--check" in argv
    ids = registered_ids()
    current = current_fingerprints(ids)
    baseline = json.loads(BASELINE.read_text(encoding="utf-8")) if BASELINE.exists() else {}

    added = sorted(set(current) - set(baseline))
    removed = sorted(set(baseline) - set(current))
    changed = sorted(cid for cid in set(current) & set(baseline) if current[cid] != baseline[cid])

    if check_only:
        if added or removed or changed:
            print(f"legacy fingerprints drifted: +{len(added)} -{len(removed)} ~{len(changed)}")
            if changed:
                for cid in changed:
                    print(f"  ~ {cid}: {baseline[cid]} -> {current[cid]}（卡表变了，登记的卡要复核行为）")
            if added:
                print(f"  + {', '.join(added)}（新行进基线：跑 cardgen/legacy_fp.py 重算）")
            if removed:
                print(f"  - {', '.join(removed)}（行没了）")
            return 1
        print(f"legacy fingerprints hold ({len(baseline)} ids)")
        return 0

    BASELINE.write_text(json.dumps(current, ensure_ascii=False, indent=1, sort_keys=True) + "\n",
                        encoding="utf-8", newline="\n")
    print(f"baseline written: {len(current)} ids (+{len(added)} new, -{len(removed)} gone, ~{len(changed)} changed)")
    for cid in changed:
        print(f"  ~ {cid}: {baseline.get(cid, '?')} -> {current[cid]}")
    return 0


if __name__ == "__main__":
    sys.stdout.reconfigure(encoding="utf-8")
    sys.exit(main(sys.argv[1:]))
