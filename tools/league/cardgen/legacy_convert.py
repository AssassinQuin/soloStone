#!/usr/bin/env python
"""存量卡清洗：把 LeagueCards.cs 里 register() 旧式登记的卡转成标准单卡文件（负责人 2026-12-20：
「这次更新，同时写个脚本，把所有之前存量卡牌按照现在最新的格式一起清洗修改」「卡牌命名，格式这些全部一起修复完善」）。

每条 register(<dbf>, "<ID>", <Class>.<Method>)：
  1. 全 CardSets 找 <Class>，按方法拆分（一个机制类带本卡+衍生物的，每卡一档）；
  2. 写 Sets/League/<ID>.cs（命名归位：文件一律用卡 ID，类名用卡表英文名的 Pascal，撞名加卡 ID 数字尾），
     注入 [LeagueCard("<ID>", <行dbf>, Version = "<行fp>"[, Corrected = true])]——fp 取 wild.json 行，
     Corrected 卡取 wild-patch.json 行；register 的 dbf 与行不一致（历史上复制错的常量）按行 dbf 修正并报告；
  3. 源文本删掉这个方法（连同 register 行）；方法删完的类，若其常量不再被别处引用就整类删，
     文件里没有 class 了就删文件。属性发现是程序集级反射（LeagueCardAttribute.Apply），搬文件即生效；
     register 行与属性并存会双重登记崩溃，所以两步原子完成。

不动的（如实报告）：lambda / const-id / 多行 register；facts 里没有行的卡（无 fp，按 AGENTS.md 留 register）；
方法引用同类其它方法（拆分会断，留给代理）；类里已有 [LeagueCard]。幂等。所有删除在字符坐标上做。

用法: python -I -B tools/league/cardgen/legacy_convert.py [仓库根] [--dry-run]
"""
from __future__ import annotations

import json
import re
import subprocess
import sys
from pathlib import Path

REGISTER = re.compile(
    r'(?P<dbf>[^,"]+?)\s*,\s*"(?P<id>[A-Za-z0-9_]+)"\s*,\s*(?P<target>\w+\.\w+)\s*\)')
METHOD = re.compile(
    r'(?P<head>(?:[ \t]*(?:\[[^\]\n]+\][ \t]*\n|\n))*[ \t]*)(?:internal|public) static void (?P<name>\w+)\(Card card\)')
CONST = re.compile(r'(?:internal|public)\s+const\s+(int|string)\s+(\w+)\s*=\s*([^;]+);')
CLASS_DECL = re.compile(
    r'(?P<block>(?:(?:^///[^\n]*\n)|(?:^\[[^\]\n]*\]\n)|(?:^\s*\n))*)(?P<decl>[ \t]*(?:internal|public) static class (?P<name>\w+))',
    re.MULTILINE)


def pascal(name: str) -> str:
    words = re.sub(r"[^A-Za-z0-9 ]", "", name).split()
    out = "".join(w[:1].upper() + w[1:] for w in words)
    return out if out and out[0].isalpha() else ""


def close_brace(text: str, open_idx: int) -> int:
    depth = 0
    for i in range(open_idx, len(text)):
        if text[i] == "{":
            depth += 1
        elif text[i] == "}":
            depth -= 1
            if depth == 0:
                return i + 1
    raise ValueError("unbalanced braces")


def resolve_dbf(expr: str, class_text: str) -> int | None:
    if expr.isdigit():
        return int(expr)
    m = re.search(rf"const int {re.escape(expr.split('.')[-1])} = (\d+)", class_text)
    return int(m.group(1)) if m else None


def main() -> int:
    argv = sys.argv[1:]
    dry = "--dry-run" in argv
    root = Path(next((a for a in argv if not a.startswith("--")), "")) or Path(
        subprocess.run(["git", "rev-parse", "--show-toplevel"], capture_output=True, text=True, check=True).stdout.strip())
    sets_dir = root / "engine/SabberStoneCore/src/CardSets/Client/Sets"
    league = sets_dir / "League"
    cards_path = league / "LeagueCards.cs"

    wild = {r["id"]: r for r in json.loads((root / "facts/league/wild.json").read_text(encoding="utf-8"))["overlay"]["cards"]}
    patch = {r["id"]: r for r in json.loads((root / "facts/league/wild-patch.json").read_text(encoding="utf-8"))["overlay"]["cards"]}
    en_raw = json.loads((root / "facts/league/source/cards.en.json").read_text(encoding="utf-8"))
    en_names = {r["id"]: r.get("name", "") for r in
                (en_raw if isinstance(en_raw, list) else en_raw.get("cards", en_raw.get("overlay", {}).get("cards", [])))}

    bodies: dict[Path, str] = {p: p.read_text(encoding="utf-8") for p in sorted(sets_dir.rglob("*.cs"))}
    # 跨文件引用扫描的底文：引擎 src 里 CardSets 之外的每一份（EffectModules 对 LeagueCards.Register、
    # sim/tools 不看——那些只认卡 id 不认类）。空类清理靠它判断「这个类还有没有人要」。
    rest_text = "\n".join(p.read_text(encoding="utf-8") for p in sorted((root / "engine/SabberStoneCore/src").rglob("*.cs"))
                          if sets_dir not in p.parents)
    class_span: dict[str, tuple[Path, int, int]] = {}
    existing_names: set[str] = set()
    for path, body in bodies.items():
        for m in CLASS_DECL.finditer(body):
            existing_names.add(m.group("name"))
            if m.group("name") not in class_span:
                start = m.start("block") if m.group("block") else m.start("decl")
                class_span[m.group("name")] = (path, start, close_brace(body, body.index("{", m.start("decl"))) + 1)

    lines = bodies[cards_path].splitlines()
    targets, kept = [], []
    for i, line in enumerate(lines):
        m = REGISTER.search(line)
        if not m:
            if "register(" in line:
                kept.append((line.strip()[:56], "lambda / const-id / multi-line; keeps its register line"))
            continue
        targets.append((i, m.group("id"), m.group("dbf").strip(), *m.group("target").split(".")))

    edits: dict[Path, list[tuple[int, int]]] = {}
    remove_card_lines: set[int] = set()
    new_files: dict[Path, str] = {}
    used_names: set[str] = set(existing_names)
    converted, fixed_dbf, skipped = [], [], []

    for lineno, cid, dbf_expr, cls, method in targets:
        try:
            row = wild.get(cid)
            if row is None or not row.get("fp"):
                kept.append((cid, "no facts row / no fp; keeps its register line"))
                continue
            if cls not in class_span:
                skipped.append((cid, f"class {cls} not found under CardSets"))
                continue
            path, cs, ce = class_span[cls]
            class_text = bodies[path][cs:ce]
            if "LeagueCard(" in class_text:
                skipped.append((cid, f"{cls} already carries [LeagueCard]; remove the register line by hand"))
                continue
            m = next((mm for mm in METHOD.finditer(class_text) if mm.group("name") == method), None)
            if m is None:
                skipped.append((cid, f"method {cls}.{method}(Card) not found"))
                continue
            open_idx = class_text.index("{", m.end())
            method_block = class_text[m.start("head"):close_brace(class_text, open_idx)]
            siblings = {mm.group("name") for mm in METHOD.finditer(class_text)} - {method}
            if any(re.search(rf"\b{s}\s*\(", method_block) for s in siblings):
                skipped.append((cid, f"{cls}.{method} calls sibling methods; needs a human split"))
                continue
            old_dbf = resolve_dbf(dbf_expr, class_text)
            if old_dbf is not None and old_dbf != row["dbf"]:
                fixed_dbf.append((cid, old_dbf, row["dbf"]))
            prow = patch.get(cid)
            version = prow["fp"] if prow else row["fp"]
            base = pascal(en_names.get(cid, "")) or "Card" + re.sub(r"[^A-Za-z0-9]", "", cid)
            name = base
            while name in used_names and name != cls:
                name += "X"
            used_names.add(name)
            consts = {c.group(2): (c.group(1), c.group(3)) for c in CONST.finditer(class_text)}
            used = "".join(f"        internal const {kind} {k} = {v};\n"
                           for k, (kind, v) in consts.items() if re.search(rf"\b{k}\b", method_block))
            attr = f'[LeagueCard("{cid}", {row["dbf"]}, Version = "{version}"' + (", Corrected = true" if prow else "") + ")]"
            body = ("    internal static class " + name + "\n    {\n"
                    + "        // 2026-12-20 tools/league/cardgen/legacy_convert.py 从旧式登记转标准单卡文件"
                      f"（行为原样，指纹钉 {version}）。\n"
                    + used
                    + "        " + attr + "\n"
                    + _reindent(method_block.strip("\n")) + "\n    }\n")
            usings = [l for l in bodies[path].splitlines()[:10] if l.startswith("using ")]
            ns = next((l for l in bodies[path].splitlines() if l.startswith("namespace ")),
                      "namespace SabberStoneCore.CardSets.Client.Sets.League")
            new_files[league / f"{cid}.cs"] = "\n".join(usings) + "\n\n" + ns + "\n{\n" + body + "}\n"
            edits.setdefault(path, []).append((cs + m.start("head"), cs + m.end()))
            remove_card_lines.add(lineno)
            converted.append((cid, f"{path.name}:{cls}"))
        except Exception as error:   # 单张失败不拖全局：原因进跳过清单，人工看。
            skipped.append((cid, f"carve failed: {type(error).__name__} {error}"))

    # 应用：方法跨度（字符坐标，从后往前删）→ 删空的类（常量不再被引用才删）→ 删空的文件。
    for path, spans in edits.items():
        text = bodies[path]
        for s, e in sorted(set(spans), reverse=True):
            text = text[:s] + text[e:]
        cards_after = "\n".join(l for i, l in enumerate(lines) if i not in remove_card_lines)
        for cm in reversed(list(CLASS_DECL.finditer(text))):
            cname = cm.group("name")
            s0 = cm.start("block") if cm.group("block") else cm.start("decl")
            e0 = close_brace(text, text.index("{", cm.start("decl")))
            inner = text[text.index("{", cm.start("decl")) + 1:e0 - 1]
            if re.search(r"static void \w+\(Card card\)", inner) or "[LeagueCard" in inner:
                continue
            refs = len(re.findall(rf"\b{cname}\.", cards_after)) + \
                len(re.findall(rf"\b{cname}\.", rest_text)) + \
                len(re.findall(rf"\b{cname}\.", text[:s0] + text[e0:]))
            if refs == 0:
                text = text[:s0] + text[e0:]
        text = _collapse(text)
        if not re.search(r"\bclass \w+", text):
            if not dry:
                path.unlink()
            print(f"{'dry: delete' if dry else 'deleted'} empty source: {path.name}")
        elif not dry:
            path.write_text(text, encoding="utf-8", newline="\n")
        bodies[path] = text
    cl = [l for i, l in enumerate(lines) if i not in remove_card_lines]
    if not dry:
        cards_path.write_text("\n".join(_collapse(cl)) + "\n", encoding="utf-8", newline="\n")
    for path, body in new_files.items():
        if not dry:
            path.write_text(body, encoding="utf-8", newline="\n")

    print(f"converted: {len(converted)}  kept-with-register: {len(kept)}  skipped-need-human: {len(skipped)}  dbf-fixed: {len(fixed_dbf)}"
          + ("  (dry run)" if dry else ""))
    for cid, old, new in fixed_dbf:
        print(f"  ~ {cid}: register dbf {old} -> facts row {new}（复制的错常量，按行修正）")
    for cid, why in kept:
        print(f"  = {cid}: {why}")
    for cid, why in skipped:
        print(f"  ! {cid}: {why}")
    return 0


def _reindent(block: str) -> str:
    lines = block.rstrip().splitlines()
    width = min((len(l) - len(l.lstrip()) for l in lines if l.strip()), default=0)
    return "\n".join("        " + l[width:] if l.strip() else "" for l in lines)


def _collapse(text) -> str:
    lines = text.splitlines() if isinstance(text, str) else list(text)
    out, blank = [], 0
    for l in lines:
        blank = blank + 1 if l.strip() == "" else 0
        if blank <= 1:
            out.append(l.rstrip())
    while out and out[0].strip() == "":
        out.pop(0)
    return "\n".join(out) + "\n"


if __name__ == "__main__":
    sys.stdout.reconfigure(encoding="utf-8")
    sys.exit(main())
