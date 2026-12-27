#!/usr/bin/env python
"""PostToolUse(Write|Edit) 钩子：写完代码文件立刻 format_lint，红点随工具结果当场回注模型——
格式违例在写下的那一刻被发现，不等到 commit（反漂移调研的可采纳机制 #5）。
stdin 是 Claude Code 的钩子事件 JSON；只对 .cs/.py/.sh 动作，其余静默放行。有红点 stderr+exit 2。"""
import json
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / "tools" / "league"))
import format_lint  # noqa: E402


def main() -> int:
    try:
        event = json.load(sys.stdin)
        path = Path(event.get("tool_input", {}).get("file_path", ""))
    except Exception:
        return 0
    if path.suffix.lower() not in format_lint.CODE_EXT or not path.exists():
        return 0
    findings = format_lint.lint([path], diff_mode=False, explicit=True)
    if findings:
        print("\n".join(findings), file=sys.stderr)
        print("format_lint: 上述行违反注释/文件头口径（AGENTS.md A2/B1），当场改掉再继续。", file=sys.stderr)
        return 2
    return 0


if __name__ == "__main__":
    sys.exit(main())
