#!/usr/bin/env python3
"""commit 前注释闸：拦截暂存改动里代码文件注释/docstring 的日期戳与署名定语——
git 与 tracker 拥有历史，注释不写（.cs/.py/.sh 全行查「负责人+年份」，注释行另查 ISO 日期）。
豁免：tracker、PITFALLS、private/、data/、facts/、references/、.claude/。
pre-commit 钩子接线见 .git/hooks/pre-commit；插件化后换 CC 原生 PreToolUse。"""
import re
import subprocess
import sys

EXEMPT_PREFIX = ("docs/WILD_LEAGUE_TRACKER.md", "docs/PITFALLS.md", "private/",
                 "data/", "facts/", "references/", ".claude/")
ATTRIBUTION = re.compile(r"负责人\s*(19|20)\d\d")
DATESTAMP = re.compile(r"(19|20)\d\d-[01]\d-[0-3]\d")


def main():
    files = subprocess.run(["git", "diff", "--cached", "--name-only", "--diff-filter=ACM"],
                           capture_output=True, text=True, encoding="utf-8",
                           errors="replace").stdout.split()
    bad = []
    for f in files:
        if not f.endswith((".cs", ".py", ".sh")) or f.startswith(EXEMPT_PREFIX):
            continue
        diff = subprocess.run(["git", "diff", "--cached", "-U0", "--", f],
                              capture_output=True, text=True, encoding="utf-8",
                              errors="replace").stdout
        for line in diff.splitlines():
            if not line.startswith("+") or line.startswith("+++"):
                continue
            body = line[1:].strip()
            commentish = body.startswith("//") or body.startswith("#") or body.startswith("*")
            if ATTRIBUTION.search(body) or (commentish and DATESTAMP.search(body)):
                bad.append(f"{f}: {body[:70]}")
    for b in bad:
        print(f"注释闸拦截（日期戳/署名不进注释，历史归 tracker 与 git）：{b}", file=sys.stderr)
    return 1 if bad else 0


if __name__ == "__main__":
    sys.exit(main())
