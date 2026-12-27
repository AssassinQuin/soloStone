#!/usr/bin/env python
"""代码注释/文件头格式闸：把 AGENTS.md 的注释纪律从模型自觉挪到脚本强制（背景与立案见 tracker 与 PITFALLS）。

规则（只查代码文件 .cs/.py/.sh，在 engine/sim/tools/tests 下；文档/数据/私有目录不管）：
  R1 代码注释不写日期戳（git 与 tracker 拥有历史）：新增行含 `20\\d\\d-\\d\\d-\\d\\d` / `20\\d\\d年` / `12-\\d\\d 实测` 类即红。
  R2 规则文件与单卡文件带 1-3 行文件头：engine 的 Sets/League/*.cs 与 tests/league/Cards/*.cs 首个非空行必须是注释。

模式：
  --staged   只查 git 暂存区改动的文件（pre-commit 钩子走这条）
  --files    显式点名文件
  --all      全树扫（重，供体检）
新增行判定：--staged/--diff 模式下按 git diff 的新增行（+ 开头）查 R1，整文件查 R2。
输出：每个红点一行 `文件:行号 规则 内容`；有红 exit 1。
"""
import argparse
import glob
import re
import subprocess
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
CODE_EXT = {".cs", ".py", ".sh"}
SCAN_ROOTS = ("engine", "sim", "tools", "tests")
DATE_PATTERNS = [
    re.compile(r"\b20\d{2}-\d{2}-\d{2}"),
    re.compile(r"\b20\d{2}[年/]\d{1,2}[月/]\d{1,2}"),
    re.compile(r"\b\d{1,2}-\d{1,2} 实测"),
]
HEADER_GLOBS = ("engine/**/Sets/League/*.cs", "tests/league/Cards/*.cs")


def is_code(path: Path) -> bool:
    try:
        rel = path.resolve().relative_to(ROOT).as_posix()
    except ValueError:
        return False
    return (path.suffix.lower() in CODE_EXT and rel.startswith(SCAN_ROOTS)
            and not rel.endswith(".g.cs") and ".Designer" not in rel)


def check_header(path: Path) -> list[str]:
    head = path.read_text(encoding="utf-8", errors="replace").splitlines()[:4]
    if not any(line.lstrip().startswith("//") or line.lstrip().startswith("#") for line in head):
        return [f"{path}:1 R2 缺文件头（首个非空行不是注释）"]
    return []


def added_lines(path: Path) -> list[tuple[int, str]]:
    diff = subprocess.run(["git", "diff", "HEAD", "--", path.as_posix()],
                          capture_output=True, text=True, encoding="utf-8", cwd=ROOT).stdout
    out = []
    lineno = 0
    for line in diff.splitlines():
        if line.startswith("@@"):
            lineno = int(line.split("+")[1].split(",")[0].rstrip(" @@"))
        elif line.startswith("+") and not line.startswith("+++"):
            lineno += 1
            out.append((lineno, line[1:]))
        elif not line.startswith("-"):
            lineno += 1
    return out


def lint(paths: list[Path], diff_mode: bool, explicit: bool = False) -> list[str]:
    findings = []
    paths = [p.resolve() if not p.is_absolute() else p for p in paths]
    header_targets = {Path(p).resolve() for pattern in HEADER_GLOBS
                      for p in glob.glob(str(ROOT / pattern), recursive=True)}
    for path in paths:
        if not path.exists():
            continue
        try:
            rel = path.relative_to(ROOT).as_posix()
        except ValueError:
            rel = str(path)          # 仓库外的点名文件（fixture/临时件）：不做树内判定，只跑通用规则
        if path.resolve() in header_targets or rel.startswith("tests/league/Cards/"):
            findings += check_header(path)
        if not is_code(path) and not (explicit and path.suffix.lower() in CODE_EXT):
            continue
        lines = added_lines(path) if diff_mode else list(
            enumerate(path.read_text(encoding="utf-8", errors="replace").splitlines(), 1))
        for lineno, text in lines:
            if "format-lint:ok" in text:      # 行级豁免：测试夹具等必须含日期串的行
                continue
            if any(p.search(text) for p in DATE_PATTERNS):
                findings.append(f"{rel}:{lineno} R1 代码行带日期戳: {text.strip()[:90]}")
    return findings


def main() -> int:
    ap = argparse.ArgumentParser(description=__doc__.splitlines()[0])
    group = ap.add_mutually_exclusive_group(required=True)
    group.add_argument("--staged", action="store_true", help="只查暂存区（pre-commit 走这条）")
    group.add_argument("--diff", action="store_true", help="查工作树相对 HEAD 的改动")
    group.add_argument("--files", nargs="+", help="显式点名文件")
    group.add_argument("--all", action="store_true", help="全树体检")
    args = ap.parse_args()
    if args.staged:
        names = subprocess.run(["git", "diff", "--cached", "--name-only", "--diff-filter=ACM"],
                               capture_output=True, text=True, encoding="utf-8", cwd=ROOT).stdout.split()
        paths = [ROOT / n for n in names]
        findings = lint(paths, diff_mode=True)
    elif args.diff:
        names = subprocess.run(["git", "status", "--short"], capture_output=True, text=True,
                               encoding="utf-8", cwd=ROOT).stdout.split()
        paths = [ROOT / n for n in names if n and not n.startswith(("?",)) and (ROOT / n).exists()]
        findings = lint(paths, diff_mode=True)
    elif args.files:
        findings = lint([Path(p) for p in args.files], diff_mode=False, explicit=True)
    else:
        findings = lint([p for root in SCAN_ROOTS for p in (ROOT / root).rglob("*") if p.is_file()], diff_mode=False)
    for f in findings:
        print(f)
    if findings:
        print(f"format_lint: {len(findings)} 个红点（口径见文件头）", file=sys.stderr)
        return 1
    return 0


if __name__ == "__main__":
    sys.exit(main())
