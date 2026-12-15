"""cost_report: 谁在烧 token, 一条命令。读 zcode 的本地用量库(model_usage/tool_usage/session),
只读, 原库不动: 先把 db.sqlite 和它的 -wal/-shm 复制进临时目录, 开只读连接, 退出前删掉副本。

    python -I -B tools/league/cost_report.py [--days 7] [--top 12] [--db PATH] [--json]
"""

import argparse
import json
import shutil
import sqlite3
import tempfile
import time
from pathlib import Path

DEFAULT_DB = Path.home() / ".zcode" / "cli" / "db" / "db.sqlite"


def open_copy(db_path):
    """把库和它的 -wal/-shm 复制进临时目录, 开只读连接; 返回 (连接, 临时目录), 调用方删目录。"""
    db_path = Path(db_path)
    if not db_path.is_file():
        raise SystemExit(f"cost_report: 没有用量库 {db_path}")
    tmp = tempfile.mkdtemp(prefix="cost-report-")
    dest = Path(tmp) / db_path.name
    shutil.copy2(db_path, dest)
    for side in ("-wal", "-shm"):
        side_path = Path(str(db_path) + side)
        if side_path.is_file():
            shutil.copy2(side_path, Path(str(dest) + side))
    conn = sqlite3.connect(f"file:{dest.as_posix()}?mode=ro", uri=True)
    return conn, tmp


def summarize(conn, days, top):
    """窗口内的总量、按天、按会话、工作流环节合计、工具调用数; 全是内置类型, 可以直接 json。"""
    since = int(time.time() * 1000) - days * 24 * 3600 * 1000
    split = conn.execute(
        "select coalesce(sum(input_tokens),0), coalesce(sum(cache_read_input_tokens),0),"
        " coalesce(sum(output_tokens),0), coalesce(sum(computed_total_tokens),0), count(*)"
        " from model_usage where started_at >= ?", (since,)).fetchone()
    per_day = conn.execute(
        "select date(started_at/1000,'unixepoch','localtime'), sum(computed_total_tokens), count(*)"
        " from model_usage where started_at >= ? group by 1 order by 1", (since,)).fetchall()
    sessions = conn.execute(
        "select u.session_id, coalesce(s.title,''), sum(u.computed_total_tokens), count(*)"
        " from model_usage u left join session s on s.id = u.session_id"
        " where u.started_at >= ? group by 1 order by 3 desc limit ?", (since, top)).fetchall()
    runs = conn.execute(
        "select substr(session_id, 1, instr(session_id,'-hole_')-1),"
        " sum(computed_total_tokens), count(*), count(distinct session_id)"
        " from model_usage where started_at >= ? and session_id like 'sess_dwf-%'"
        " group by 1 order by 2 desc limit 5", (since,)).fetchall()
    tools = conn.execute(
        "select tool_name, count(*) from tool_usage where started_at >= ?"
        " group by 1 order by 2 desc limit 10", (since,)).fetchall()
    return {"days": days, "split": split, "per_day": per_day,
            "sessions": sessions, "runs": runs, "tools": tools}


def _label(session_id, title):
    """一个会话一行: 工作流的 lane 用环节名, 普通会话用短 id 加标题。"""
    if session_id.startswith("sess_dwf-") and "hole_" in session_id:
        return "lane " + session_id[session_id.index("hole_"):]
    short = session_id.removeprefix("sess_")[:16]
    return short + (f" ({title[:40]})" if title else "")


def format_report(out):
    i, cr, o, tot, reqs = out["split"]
    lines = [f"窗口 {out['days']} 天: 共 {tot:,} token, {reqs:,} 次请求",
             f"  输入 {i:,} (其中缓存读 {cr:,} = {cr / max(i, 1) * 100:.1f}%), 输出 {o:,}",
             "按天 (token, 请求):"]
    lines += [f"  {d}  {t:,}  {n:,}" for d, t, n in out["per_day"]]
    lines.append("最贵的会话:")
    lines += [f"  {_label(sid, title)}  {t:,}  {n:,}" for sid, title, t, n in out["sessions"]]
    if out["runs"]:
        lines.append("工作流环节合计 (run, token, 请求, lane 数):")
        lines += [f"  {run.removeprefix('sess_dwf-dwfrun-')}  {t:,}  {n:,}  {lanes}"
                  for run, t, n, lanes in out["runs"]]
    lines.append("工具调用 (前 10): " + ", ".join(f"{name} {n:,}" for name, n in out["tools"]))
    return "\n".join(lines)


def report_from(db_path, days=7, top=12):
    """复制、统计、删副本, 返回 (文本, 字典); 测试也从这里进。"""
    conn, tmp = open_copy(db_path)
    try:
        out = summarize(conn, days, top)
    finally:
        conn.close()
        shutil.rmtree(tmp, ignore_errors=True)
    return format_report(out), out


def main(argv=None):
    ap = argparse.ArgumentParser(description="一条命令看 token 烧在哪里 (只读本地用量库)。")
    ap.add_argument("--days", type=int, default=7, help="统计最近几天 (默认 7)")
    ap.add_argument("--top", type=int, default=12, help="列最贵的几个会话 (默认 12)")
    ap.add_argument("--db", default=str(DEFAULT_DB), help="用量库路径")
    ap.add_argument("--json", action="store_true", help="打印 JSON 而不是文本")
    args = ap.parse_args(argv)
    text, out = report_from(args.db, args.days, args.top)
    print(json.dumps(out, ensure_ascii=False) if args.json else text)


if __name__ == "__main__":
    main()
