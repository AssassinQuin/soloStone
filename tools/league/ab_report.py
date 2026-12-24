# -*- coding: utf-8 -*-
"""A/B 报告：读某轮（或几轮）ab.sh 的产物，出总胜率与逐配对胜率表。

产物布局（ab.sh 的约定，private/train-run/selfplay/round<N>/ 下）：
  ab-matrix-p<I>-new1.tsv / -old1.tsv   逐配对逐座位（跑一半就有，0 行=未跑）
  ab-matrix-pairs-r<N>.tsv              配对清单（I|原型1对原型2|牌表1|牌表2|局数）
  ab-matrix-r<N>-summary.txt            矩阵收口摘要（权威口径：胜局/总局数）
  ab-r<N>.tsv                           镜像合成（新模型坐 1 号位对旧模型）
  ab-teacher-<s>.tsv                    金丝雀分片（新模型对老师线，新坐 1 号位）
座位语义（矩阵分片的胜负不能按 winner 直接读，座位绑模型）：new1 里 winner=1 是新模型赢；
old1 里 winner=2 才是新模型赢。平局单独计；收口 summary 的口径是 胜局/总局数（含平局），
分片聚合的口径是 定胜负局——两种口径都标出来。

用法：python -I -B tools/league/ab_report.py --round 6
      python -I -B tools/league/ab_report.py --round 6 --compare 5   # 多轮并排
宿主可跑：纯标准库。
"""
from __future__ import annotations

import argparse
import csv
import glob
import os
import re
import sys


def _rows(path):
    with open(path, encoding="utf-8", newline="") as fh:
        return list(csv.DictReader(fh, delimiter="\t"))


def _tally(rows, seat1_is_new):
    """胜负计数：返回 (新胜, 旧胜, 平, 无效)。seat1_is_new 决定 winner 1/2 哪边算新模型。"""
    new = old = tied = bad = 0
    for r in rows:
        if r["tied"] == "1":
            tied += 1
        elif r["finished"] != "1" or r["winner"] not in ("1", "2"):
            bad += 1
        elif (r["winner"] == "1") == seat1_is_new:
            new += 1
        else:
            old += 1
    return new, old, tied, bad


def _rate(new, old):
    n = new + old
    return (new / n) if n else None


def _fmt(new, old, tied=0, bad=0):
    r = _rate(new, old)
    suffix = (f"，{tied} 平" if tied else "") + (f"，{bad} 局无效" if bad else "")
    return (f"{r * 100:5.1f}%（{new} 胜 / {old} 负{suffix}）" if r is not None else "无定胜负局")


def summary_report(base, rnd):
    """收口摘要：按 ab.sh 自己的口径（胜局/总局数）解析，收口轮的权威读数。"""
    path = os.path.join(base, f"ab-matrix-r{rnd}-summary.txt")
    if not os.path.exists(path):
        return None
    with open(path, encoding="utf-8") as fh:
        text = fh.read()
    head = re.search(r"共 (\d+) 局，胜 (\d+)（([\d.]+)%）", text)
    # 原型名带空格（XL HL Igneous Warrior），名字段用非贪婪到全角冒号
    per = re.findall(r"^  (.+?)：(\d+)/(\d+) = ([\d.]+)%", text, re.M)
    return (head.groups() if head else None), per


def pair_names(root, rnd):
    """配对清单：{序号: '原型1 对 原型2'}；清单不在就空表。"""
    path = os.path.join(root, f"round{rnd}", f"ab-matrix-pairs-r{rnd}.tsv")
    if not os.path.exists(path):
        return {}
    out = {}
    with open(path, encoding="utf-8") as fh:
        for line in fh:
            parts = line.rstrip("\n").split("|")
            if len(parts) >= 2:
                out[parts[0]] = parts[1].replace("对", " 对 ")
    return out


def matrix_partial(root, rnd):
    """跑一半的矩阵：聚合逐对分片（定胜负局口径）。"""
    base = os.path.join(root, f"round{rnd}")
    expected = pair_names(root, rnd)
    per = []
    for path in sorted(glob.glob(os.path.join(base, "ab-matrix-p*-new1.tsv"))):
        stem = os.path.splitext(os.path.basename(path))[0]
        pid = stem[len("ab-matrix-p"):-len("-new1")]
        rows_n = _rows(path)
        old_path = path.replace("-new1", "-old1")
        rows_o = _rows(old_path) if os.path.exists(old_path) else []
        new, old, tied, bad = _tally(rows_n, True)
        on, oo, ot, ob = _tally(rows_o, False)
        per.append((expected.get(pid, f"配对 {pid}"), new + on, old + oo, tied + ot, bad + ob))
    total = tuple(sum(x[i] for x in per) for i in range(1, 5))
    return total, per


def mirror_report(root, rnd):
    """镜像（ab-r<N>.tsv）：新模型坐 1 号位。"""
    path = os.path.join(root, f"round{rnd}", f"ab-r{rnd}.tsv")
    if not os.path.exists(path):
        return None
    rows = _rows(path)
    return _tally(rows, True)


def canary_report(root, rnd):
    """金丝雀分片（ab-teacher-*.tsv）：新模型对老师线，新坐 1 号位。"""
    base = os.path.join(root, f"round{rnd}")
    rows = [r for p in sorted(glob.glob(os.path.join(base, "ab-teacher-*.tsv"))) for r in _rows(p)]
    return _tally(rows, True) if rows else None


def round_lines(root, rnd):
    lines = []
    base = os.path.join(root, f"round{rnd}")
    s = summary_report(base, rnd)
    if s and s[0]:
        games, wins, pct = s[0]
        lines.append(f"round-{rnd} 矩阵【收口口径 胜/总局】：{wins}/{games} = {pct}%")
        for name, w, g, p in s[1]:
            lines.append(f"    {p:>5}%  {name}（{w}/{g}）")
    else:
        total, per = matrix_partial(root, rnd)
        new, old, tied, bad = total
        lines.append(f"round-{rnd} 矩阵【分片口径 定胜负局，跑一半】：" + _fmt(new, old, tied, bad))
        for name, pn, po, pt, pb in per:
            if pn + po == 0 and pt == 0:
                lines.append(f"    --    {name}（未出分）")
            else:
                lines.append(f"    {_fmt(pn, po, pt, pb)}  {name}")
    m = mirror_report(root, rnd)
    if m and _rate(m[0], m[1]) is not None:
        lines.append(f"round-{rnd} 镜像（对上一轮）：" + _fmt(*m[:2], m[2]))
    c = canary_report(root, rnd)
    if c and _rate(c[0], c[1]) is not None:
        lines.append(f"round-{rnd} 金丝雀（对老师线）：" + _fmt(*c[:2], c[2]))
    return lines


def main(argv=None):
    ap = argparse.ArgumentParser(description="A/B 胜率报告（矩阵逐配对 + 镜像 + 金丝雀）")
    ap.add_argument("--round", type=int, required=True, help="轮次 N（读 round<N>/ 的 ab 产物）")
    ap.add_argument("--compare", type=int, action="append", default=[],
                    help="对比轮次（可多次），并排打印")
    ap.add_argument("--root", default=os.path.join("private", "train-run", "selfplay"),
                    help="selfplay 根（缺省 private/train-run/selfplay）")
    args = ap.parse_args(argv)
    for rnd in sorted({args.round, *args.compare}):
        lines = round_lines(args.root, rnd)
        if lines:
            print("\n".join(lines))
            print()
    return 0


if __name__ == "__main__":
    sys.exit(main())
