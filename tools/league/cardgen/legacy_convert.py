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
    targets, kept, kept_lines_text = [], [], []
    for i, line in enumerate(lines):
        m = REGISTER.search(line)
        if not m:
            if "register(" in line:
                kept.append((line.strip()[:56], "lambda / const-id / multi-line; keeps its register line"))
                kept_lines_text.append(line)
            continue
        targets.append((i, m.group("id"), m.group("dbf").strip(), *m.group("target").split(".")))

    edits: dict[Path, list[tuple[int, int]]] = {}
    remove_card_lines: set[int] = set()
    new_files: dict[Path, str] = {}
    used_names: set[str] = set(existing_names)
    converted, fixed_dbf, skipped = [], [], []

    # 一条 register 一个转换单位；服务多条 register 的类（卡+衍生物的纠缠家族）整族跳过——
    # 按方法硬拆会在共享成员上出错（NX2_013/Hunter 一类），留给人拆。
    targets_per_class: dict[str, int] = {}
    for t in targets:
        targets_per_class[t[4]] = targets_per_class.get(t[4], 0) + 1

    for lineno, cid, dbf_expr, cls, method in targets:
        try:
            row = wild.get(cid)
            if row is None or not row.get("fp"):
                kept.append((cid, "no facts row / no fp; keeps its register line"))
                continue
            if cls not in class_span:
                skipped.append((cid, f"class {cls} not found under CardSets"))
                continue
            if targets_per_class.get(cls, 0) > 1:
                skipped.append((cid, f"class {cls} serves {targets_per_class[cls]} register lines; needs a human split"))
                continue
            if any(cls + "." in line for line in kept_lines_text):
                # 留册的 lambda 行还引用这个类的成员（常量或兄弟方法）：整类一起留给人工拆，
                # 只转一半会让留册行引用被搬走的方法（CS0117）。
                skipped.append((cid, f"{cls} still has kept register lines referencing its members; needs a human split"))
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
            after = class_text[m.end():]
            if after.lstrip().startswith("=>"):
                # 表达式体的主方法（ConfigureImproved(...) => ConfigureSecret(...)）：
                # 跨度到深度 0 的分号——往后找 { 会把下一个成员整个吞进来。
                i, depth = m.end(), 0
                while i < len(class_text):
                    ch = class_text[i]
                    if ch in "([{":
                        depth += 1
                    elif ch in ")]}":
                        depth -= 1
                    elif ch == ";" and depth == 0:
                        break
                    i += 1
                main_close = i + 1
            else:
                open_idx = class_text.index("{", m.end())
                main_close = close_brace(class_text, open_idx)
            method_block = class_text[m.start("head"):main_close]
            # 成员闭包：方法体引用的同类成员（私有方法、const、static readonly 字段）随卡搬走，传递闭包；
            # 引用了类外符号的由编译闸兜底。
            all_methods, all_fields = _members(class_text)
            picked_m, picked_f, acc = {method: all_methods[method]}, {}, method_block
            changed = True
            while changed:
                changed = False
                for mname, (ms, me) in all_methods.items():
                    if mname not in picked_m and re.search(rf"\b{mname}\b", acc):
                        picked_m[mname] = (ms, me)
                        acc += class_text[ms:me] + "\n"
                        changed = True
                for fname, fline in all_fields.items():
                    if fname not in picked_f and re.search(rf"\b{fname}\b", acc):
                        picked_f[fname] = fline
                        acc += fline + "\n"
                        changed = True
            old_dbf = resolve_dbf(dbf_expr, class_text)
            if old_dbf is not None and old_dbf != row["dbf"]:
                fixed_dbf.append((cid, old_dbf, row["dbf"]))
            prow = patch.get(cid)
            version = prow["fp"] if prow else row["fp"]
            base = pascal(en_names.get(cid, "")) or "Card" + re.sub(r"[^A-Za-z0-9]", "", cid)
            digits = re.sub(r"[^0-9]", "", cid) or "X"
            # 旧类壳会存活的（留册 lambda 行还引用它的常量，如 BoombossThogrun.TntId）：
            # 新类不能与它同名（CS0101），追加卡号后缀区分。
            shell_survives = any(cls + "." in text for text, _ in kept)
            name = base
            if (name == cls and shell_survives) or (name in used_names and name != cls):
                name = base + digits
            while name in used_names:
                name += "X"
            used_names.add(name)
            consts = {c.group(2): (c.group(1), c.group(3)) for c in CONST.finditer(class_text)}
            fields_text = "".join("        " + fline + "\n" for fline in picked_f.values())
            helpers = "".join(_reindent(class_text[s:e].strip("\n")) + "\n"
                              for hname, (s, e) in picked_m.items() if hname != method)
            attr = f'[LeagueCard("{cid}", {row["dbf"]}, Version = "{version}"' + (", Corrected = true" if prow else "") + ")]"
            body = ("    internal static class " + name + "\n    {\n"
                    + "        // 2026-12-20 tools/league/cardgen/legacy_convert.py 从旧式登记转标准单卡文件"
                      f"（行为原样，指纹钉 {version}）。\n"
                    + fields_text
                    + "        " + attr + "\n"
                    + _reindent(method_block.strip("\n")) + "\n"
                    + helpers
                    + "    }\n")
            # 自平衡闸：产物花括号不平衡就整张不转（宁可进人工名单，不写坏文件）。
            if body.count("{") != body.count("}"):
                skipped.append((cid, f"carve came out brace-unbalanced "
                                     f"({body.count('{')} open / {body.count('}')} close); needs a human look"))
                continue
            # usings 取源文件完整的头部 using 块（不止前 10 行）；命名空间一律 Sets.League——
            # LeagueCardAttribute 只在这个命名空间里，照抄源命名空间（CORE 等）会让它解析不到。
            usings = []
            for l in bodies[path].splitlines():
                if l.startswith("using "):
                    usings.append(l)
                elif usings:
                    break
            new_files[league / f"{cid}.cs"] = ("\n".join(usings) + "\n\n"
                                               + "namespace SabberStoneCore.CardSets.Client.Sets.League"
                                               + "\n{\n" + body + "}\n")
            edits.setdefault(path, []).append((cs + m.start("head"), cs + main_close))
            for name, (s, e) in picked_m.items():
                if name != method:
                    edits.setdefault(path, []).append((cs + s, cs + e))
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
        try:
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
        except ValueError:
            # 空类清理是美化：这份文本分析不动（跨度删完后的残壳）就留壳——编译不受影响，
            # 下一次幂等重跑时跨度集合为空，残壳由 league-versions/proofs 决定去留。
            pass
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
        cards_path.write_text(_collapse(cl), encoding="utf-8", newline="\n")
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


def _members(class_text: str):
    """类里的全部 static 成员：方法（名字 → 字符跨度，块体到闭括号、表达式体到深度 0 的分号）
    与 const / static readonly 字段（名字 → 多行整段）。"""
    methods = {}
    for mm in re.finditer(r'(?:internal|public|private)\s+static\s+[^;{\n=]*\b(?P<name>\w+)\s*\([^;{]*\)\s*(?:\{|=>)', class_text):
        try:
            if mm.group(0).endswith("=>"):
                i, depth = mm.end(), 0
                while i < len(class_text):
                    ch = class_text[i]
                    if ch in "([{":
                        depth += 1
                    elif ch in ")]}":
                        depth -= 1
                    elif ch == ";" and depth == 0:
                        break
                    i += 1
                methods[mm.group("name")] = (mm.start(), i + 1)
            else:
                methods[mm.group("name")] = (mm.start(), close_brace(class_text, class_text.index("{", mm.end() - 1)))
        except ValueError:
            pass
    fields = {}
    for fm in re.finditer(r'(?:internal|public|private)?\s*(?:const|static readonly)\s+[^\n=;{]+\s(?P<name>\w+)\s*=', class_text):
        # 字段初始化可以跨行（= new Trigger(...) { ... };）：从匹配末尾按括号深度扫到深度 0 的分号。
        i, depth = fm.end(), 0
        while i < len(class_text):
            ch = class_text[i]
            if ch == "{":
                depth += 1
            elif ch == "}":
                depth -= 1
            elif ch == ";" and depth <= 0:
                break
            i += 1
        fields[fm.group("name")] = class_text[fm.start():i + 1].strip()
    return methods, fields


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
