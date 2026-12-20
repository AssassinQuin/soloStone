#!/usr/bin/env bash
# wait_job.sh —— 长跑守候的固化形态（PITFALLS 2026-12-20：watcher 在容器死后空转的泄漏，标准化解法）。
# 常驻容器里的 job（exec/detach）完成时，宿主看得见的进程并不退出，ZCode 的「退出即唤醒」够不着，
# 只能轮询一个条件。这个脚本把轮询的纪律定死：
#   --probe '<命令>'   完成探测，退出 0 = 完成；1 = 还没完，继续等；≥2 = 探针本身坏了
#                      （容器没了、二进制不存在——docker exec 的 125/126/127、grep 的 2）——
#                      立刻中止，绝不空转。写探针时把一切「还没完」都归到 1（例：
#                      '[ -f /tmp/log ] && grep -q FINISHED /tmp/log'，别让文件不存在变成 2）。
#   --alive '<命令>'   探活（'docker ps | grep -q solostone-dev'、宿主 'pgrep -f dotnet'）：
#                      探测未完成而探活失败 = job 死了，同样中止（任何非零都算死）。
#   --interval N       轮询间隔秒数（默认 30，第一次探测立刻做）。
#   --max-wait N       兜底秒数（默认 7200），到了即退出。
#   --log <文件>       收尾时 tail 它的尾部（--tail N 行，默认 20），让完成的证据直接进会话。
#   --quiet            只留退出码，不打印过程行和 tail。
# 用法：
#   bash tools/league/wait_job.sh --probe 'docker exec solostone-dev test -f /tmp/done' \
#        --alive 'docker ps | grep -q solostone-dev' \
#        --log private/logs/train/$(ls -t private/logs/train/ | head -1)
# 退出码：0 完成 | 3 探针坏 | 4 job 死 | 5 超时 | 2 用法错
# 只在 Git Bash（Windows）和 Linux 上试过。不用 set -e：全脚本靠探测退出码分支，-e 会把「还没完」当致命错。

set -u

usage() {
  sed -n '2,/^set -u/p' "$0" | sed 's/^# \{0,1\}//' | sed '$d'
}

probe=""; alive=""; interval=30; max_wait=7200; log=""; tail_n=20; quiet=0
while [ $# -gt 0 ]; do
  case "$1" in
    --probe)    probe="$2"; shift 2 ;;
    --alive)    alive="$2"; shift 2 ;;
    --interval) interval="$2"; shift 2 ;;
    --max-wait) max_wait="$2"; shift 2 ;;
    --log)      log="$2"; shift 2 ;;
    --tail)     tail_n="$2"; shift 2 ;;
    --quiet)    quiet=1; shift ;;
    -h|--help)  usage; exit 0 ;;
    *)          echo "wait_job.sh: 不认识的参数 $1（--help 看用法）" >&2; exit 2 ;;
  esac
done
[ -n "$probe" ] || { echo "wait_job.sh: 需要 --probe '<完成探测命令>'（--help 看用法）" >&2; exit 2; }

deadline=$(( SECONDS + max_wait ))
status=0
while :; do
  bash -c "$probe"
  rc=$?
  if [ "$rc" -eq 0 ]; then
    [ "$quiet" -eq 1 ] || echo "wait_job: done (waited ${SECONDS}s)"
    break
  fi
  if [ "$rc" -ge 2 ]; then
    echo "wait_job: probe broke (exit $rc) after ${SECONDS}s — 不在坏探针上空转" >&2
    status=3
    break
  fi
  if [ -n "$alive" ] && ! bash -c "$alive"; then
    echo "wait_job: job died (alive check failed) after ${SECONDS}s" >&2
    status=4
    break
  fi
  if [ "$SECONDS" -ge "$deadline" ]; then
    echo "wait_job: timed out after ${max_wait}s" >&2
    status=5
    break
  fi
  sleep "$interval"
done

if [ "$quiet" -ne 1 ] && [ -n "$log" ] && [ -f "$log" ]; then
  echo "--- tail $log ---"
  tail -n "$tail_n" "$log"
fi
exit $status
