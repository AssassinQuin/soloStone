#!/usr/bin/env python3
"""自主模式滚动任务面板：状态在 private/train-run/loop/panel.json，
本脚本是唯一读写口。子命令：show 渲染当前窗口（活动格 + 待办凑满 5 格，done 滚出）；
push 加任务；set 改状态；del 删任务；init 落空面板。每轮报告开头跑 show，
状态变化必须走 set——不手写面板（机器可读状态源，不靠模型自觉）。
UserPromptSubmit hook 每轮自动注入 show 输出，见 .claude/settings.json。"""
import argparse
import datetime
import json
import os
import sys

PANEL = os.path.join("private", "train-run", "loop", "panel.json")
ICON = {"running": "⏳ 跑", "pending": "⇢ 待", "done": "✅ 绿", "red": "⛔ 红", "wait": "⏸ 等通知"}
STATUSES = ("pending", "running", "done", "red", "wait")
# check 的拦停线：80% 是发车线（gate.sh admit 管），
# 这里是更硬的兜底线——超线即拦停模型收口，把异常顶到眼前。
MEM_STOP = 92          # 内存 used %
OURS_MEM_STOP_GB = 3.0  # 全局内存超线时我方 vmmem 的拦停额度（低于它=外部进程所致，只提示）
DISK_STOP = 90         # 磁盘 used %
DISK_FREE_MIN = 20 * 2**30   # 磁盘绝对余量 20GB
STRAY_CONTAINERS = 3   # 非 resident/logs 的容器堆积上限
MIN_WINDOW = 5         # 面板欠账线：活动+待办不足即拦停补格
STALE_MIN = 60         # 状态陈旧线：running/wait/red 超时未喂状态即拦停重核


def machine_state(brief):
    """巡检机器，返回 (告警列表, 数字字典)。brief 跳过慢查询（CPU），供 Stop hook 快速兜底。"""
    import shutil
    import subprocess
    warns, nums = [], {}
    for drive in ("D:\\",):
        try:
            u = shutil.disk_usage(drive)
            pct = u.used / u.total * 100
            nums["disk"] = f"{pct:.0f}% used, {u.free / 2**30:.0f}GB free"
            if pct > DISK_STOP or u.free < DISK_FREE_MIN:
                warns.append(f"磁盘 {drive} {pct:.0f}%，仅余 {u.free / 2**30:.0f}GB")
        except OSError:
            pass
    try:
        def _vmmem_gb():
            q = subprocess.run(
                ["powershell", "-NoProfile", "-Command",
                 '(Get-Process vmmemWSL -ErrorAction SilentlyContinue | Measure-Object WorkingSet64 -Sum).Sum/1MB'],
                capture_output=True, text=True, encoding="utf-8", errors="replace", timeout=15)
            return float(q.stdout.strip()) if q.returncode == 0 and q.stdout.strip() else None
        out = subprocess.run(
            ["powershell", "-NoProfile", "-Command",
             'Get-CimInstance Win32_OperatingSystem | ForEach-Object { "{0:N2} {1:N2}" -f (($_.TotalVisibleMemorySize - $_.FreePhysicalMemory)/1MB), ($_.TotalVisibleMemorySize/1MB) }'],
            capture_output=True, text=True, encoding="utf-8", errors="replace", timeout=15)
        if out.returncode == 0 and out.stdout.strip():
            used, total = (float(x) for x in out.stdout.strip().split())
            pct = used / total * 100
            nums["mem"] = f"{pct:.0f}% ({used:.1f}/{total:.1f}GB)"
            if pct > MEM_STOP:
                # 全局内存超线先归因：源不是 vmmem（我方容器，游戏等外部进程吃满全局）只提示不拦停，
                # 我方 vmmem 超额度才拦——「任务异常不连坐机器」的双向语义。
                ours = _vmmem_gb()
                if ours is None or ours > OURS_MEM_STOP_GB:
                    tag = f"（我方 vmmem {ours:.1f}GB）" if ours is not None else "（vmmem 读数失败按我方处理）"
                    warns.append(f"内存 {pct:.0f}%（{used:.1f}/{total:.1f}GB）超拦停线{tag}")
                else:
                    print(f"# 巡检：全局内存 {pct:.0f}% 超线，源非我方（vmmem {ours:.1f}GB<{OURS_MEM_STOP_GB:.0f}），不拦停")
    except (OSError, subprocess.TimeoutExpired, ValueError):
        pass
    try:
        out = subprocess.run(["docker", "ps", "--format", "{{.Names}}"],
                             capture_output=True, text=True, encoding="utf-8", errors="replace", timeout=15)
        names = [n for n in out.stdout.split() if n]
        nums["containers"] = ", ".join(names) or "无"
        stray = [n for n in names if "resident" not in n and n != "solostone-logs"]
        if len(stray) > STRAY_CONTAINERS:
            warns.append(f"容器堆积 {len(stray)} 个（非 resident/logs）：{', '.join(stray)}")
    except (OSError, subprocess.TimeoutExpired):
        pass
    if not brief:
        try:
            out = subprocess.run(
                ["powershell", "-NoProfile", "-Command",
                 "[math]::Round((Get-CimInstance Win32_Processor | Measure-Object -Property LoadPercentage -Average).Average)"],
                capture_output=True, text=True, encoding="utf-8", errors="replace", timeout=15)
            if out.returncode == 0 and out.stdout.strip():
                nums["cpu"] = f"{int(out.stdout.strip())}%"
        except (OSError, subprocess.TimeoutExpired, ValueError):
            pass
    reds = [t["id"] for t in load()["tasks"] if t["status"] == "red"]
    if reds:
        warns.append("面板有红格任务：" + ", ".join(reds))
    return warns, nums


def load():
    if not os.path.exists(PANEL):
        return {"tasks": []}
    with open(PANEL, encoding="utf-8") as f:
        return json.load(f)


def save(data):
    os.makedirs(os.path.dirname(PANEL), exist_ok=True)
    with open(PANEL, "w", encoding="utf-8", newline="\n") as f:
        json.dump(data, f, ensure_ascii=False, indent=1)
        f.write("\n")


def find(data, task_id):
    for t in data["tasks"]:
        if t["id"] == task_id:
            return t
    raise SystemExit(f"{task_id}: 面板里没有这个任务")


def render(data, window):
    tasks = data["tasks"]
    done_count = sum(1 for t in tasks if t["status"] == "done")
    live = [t for t in tasks if t["status"] != "done"]
    # 活动格（跑/红/等）全部显示，pending 按序凑满窗口
    active = [t for t in live if t["status"] in ("running", "red", "wait")]
    pending = [t for t in live if t["status"] == "pending"]
    rows = active + pending[: max(0, window - len(active))]
    stamp = datetime.datetime.now(datetime.timezone.utc).strftime("%m-%d %H:%M UTC")
    print(f"## 任务面板（{stamp}，{len(rows)} 格活动，{done_count} 已完成滚出）")
    print("| # | 步骤 | 状态 | 作用预期 |")
    print("|---|---|---|---|")
    for t in rows:
        note = f" — {t['note']}" if t.get("note") else ""
        print(f"| {t['id']} | {t['step']} | {ICON.get(t['status'], t['status'])} | {t['expect']}{note} |")
    if not rows:
        print("| — | 面板清空 | — | 全部目标任务完成，报总账 |")
    return 0


def queue_state(data):
    """面板库存巡检：活格（非 done）不足 5 是排产欠账——从路线图补格，不让窗口缩水。
    返回告警列表；空面板（全完成）只提醒不拦停。"""
    live = [t for t in data["tasks"] if t["status"] != "done"]
    if 0 < len(live) < MIN_WINDOW:
        return [f"面板欠账：活动+待办 {len(live)} < {MIN_WINDOW} 格，从排产路线补格"]
    if not live:
        return ["面板空：全部完成则报总账收口，否则从路线图补格"]
    return []


def stale_state(data):
    """状态陈旧巡检：running/wait/red 超过 STALE_MIN 分钟没 set 过 = 面板与现实脱钩，拦停重核。
    完成与等待都要喂回状态与结果——不靠模型自觉。"""
    now = datetime.datetime.now(datetime.timezone.utc)
    out = []
    for t in data["tasks"]:
        if t["status"] not in ("running", "wait", "red"):
            continue
        stamp = t.get("updated") or t.get("pushed")
        if not stamp:
            continue
        try:
            age = now - datetime.datetime.fromisoformat(stamp)
        except ValueError:
            continue
        if age.total_seconds() > STALE_MIN * 60:
            out.append(f"面板陈旧：{t['id']}（{t['status']}）已 {int(age.total_seconds() // 60)} 分钟没喂状态——收口前先 set 真实状态与最新读数")
    return out


def main():
    # Windows 宿主 stdout 默认 GBK（PS5.1 老坑），状态图标必须 UTF-8
    for stream in (sys.stdout, sys.stderr):
        if hasattr(stream, "reconfigure"):
            stream.reconfigure(encoding="utf-8")
    ap = argparse.ArgumentParser(description=__doc__.splitlines()[0])
    sub = ap.add_subparsers(dest="cmd", required=True)
    p_show = sub.add_parser("show", help="渲染当前窗口")
    p_show.add_argument("--window", type=int, default=5)
    p_push = sub.add_parser("push", help="加任务：push <id> <步骤> <预期>")
    p_push.add_argument("id")
    p_push.add_argument("step")
    p_push.add_argument("expect")
    p_push.add_argument("--status", choices=STATUSES, default="pending")
    p_push.add_argument("--note")
    p_set = sub.add_parser("set", help="改状态：set <id> --status <s> [--note 文本]")
    p_set.add_argument("id")
    p_set.add_argument("--status", choices=STATUSES, required=True)
    p_set.add_argument("--note")
    p_set.add_argument("--step", help="顺带改步骤文字")
    p_set.add_argument("--expect", help="顺带改预期文字")
    p_del = sub.add_parser("del", help="删任务")
    p_del.add_argument("id")
    sub.add_parser("check", help="快速巡检兜底（Stop hook 用）：硬指标超线 exit 2 拦停")
    sub.add_parser("report", help="收口报告：面板 + 完整机器巡检")
    args = ap.parse_args()
    data = load()
    if args.cmd == "show":
        return render(data, args.window)
    if args.cmd == "check":
        warns, _ = machine_state(brief=True)
        qs = queue_state(data)
        ss = stale_state(data)
        # 面板欠账（活格<5）与状态陈旧（超时没喂）同样拦停：强制从路线图补格、强制喂状态，不靠自觉
        hard = warns + [w for w in qs if "欠账" in w] + ss
        for w in hard:
            print(f"巡检拦停：{w}", file=sys.stderr)
        for w in qs:
            if "欠账" not in w:
                print(f"巡检提醒：{w}", file=sys.stderr)
        return 2 if hard else 0
    if args.cmd == "report":
        rc = render(data, args.window if hasattr(args, "window") else 5)
        warns, nums = machine_state(brief=False)
        warns += queue_state(data)
        print()
        print("### 机器巡检")
        for k, v in nums.items():
            print(f"- {k}: {v}")
        for w in warns:
            print(f"- ⚠️ {w}")
        if not warns:
            print("- 硬指标全过")
        return rc
    if args.cmd == "push":
        if any(t["id"] == args.id for t in data["tasks"]):
            raise SystemExit(f"{args.id}: 已在面板里")
        data["tasks"].append({"id": args.id, "step": args.step, "expect": args.expect,
                              "status": args.status, "note": args.note or "",
                              "pushed": datetime.datetime.now(datetime.timezone.utc).isoformat()})
    elif args.cmd == "set":
        t = find(data, args.id)
        if args.status == "done" and not (args.note or t.get("note")):
            raise SystemExit("set done 必须带 --note 结果（数字/判定线）——完成必须喂结果，空格不放行")
        t["status"] = args.status
        if args.note is not None:
            t["note"] = args.note
        if args.step is not None:
            t["step"] = args.step
        if args.expect is not None:
            t["expect"] = args.expect
        t["updated"] = datetime.datetime.now(datetime.timezone.utc).isoformat()
    elif args.cmd == "del":
        t = find(data, args.id)
        data["tasks"].remove(t)
    save(data)
    return 0


if __name__ == "__main__":
    sys.exit(main())
