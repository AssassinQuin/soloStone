#!/usr/bin/env bash

# 全库重演一轮 + 与上一轮逐局对账，一条龙（负责人 2026-12-20：机械交互脚本化）。
# 会话里只要后台起它、结束时读摘要——轮询在脚本里做（wait_job.sh：完成标记 + 容器没了就退，不泄漏）；
# 脚本自己起的常驻容器在任务结束后停掉（2026-12-21：docker 里执行的任务做完就结束、不遗留）。
# 用法: bash tools/league/replay-round.sh [轮名]          # 默认 round-<UTC 日时>
# 产物: private/replay-store/checks/replay-<轮名>.json / run-<轮名>.exit，
#       完成后若有上一轮文件则打印逐局对比（tools/league/roundcmp.py）。
set -uo pipefail
ROOT=$(git rev-parse --show-toplevel)
NAME=${1:-round-$(date -u +%Y%m%dT%H%M)}
cd "$ROOT"
PY=${PYTHON:-python3}; command -v "$PY" >/dev/null 2>&1 || PY=python
say() { "$PY" -I -B tools/league/logsetup.py --say "$*"; }

# 1) 常驻容器在不在（不在就按 GPU 规矩起一个；结束时只停自己起的这个）。
started_resident=0
if ! docker ps -q -f name=solostone-resident 2>/dev/null | grep -q .; then
  say "replay-round: starting the resident"
  SOLOSTONE_GPU=1 bash tools/league/resident.sh start >/dev/null
  started_resident=1
fi
cleanup() {
  if [[ $started_resident == 1 ]]; then
    bash tools/league/resident.sh stop >/dev/null 2>&1 || true
    say "replay-round: resident stopped"
  fi
}
trap cleanup EXIT

# 2) 后台重演（resident detach 自动先过 build gate；日志按统一根落盘，每行带 UTC 日期）。
bash tools/league/resident.sh detach 'rc=0; dotnet run -c Release --no-build --project sim/league/LeagueSim.csproj -- --replay-dir private/replay-store/records --replay-continue --replay-report private/replay-store/checks/replay-'"$NAME"'.json || rc=$?; echo "exit=$rc" > private/replay-store/checks/run-'"$NAME"'.exit; exit "$rc"' >/dev/null || exit 1
say "replay-round: $NAME running (log: private/logs/container/detach-*.log)"

# 3) 轮询完成标记；容器没了也退（wait_job.sh 的探针契约：0 完成 / 1 未完 / ≥2 探针坏）。
# MSYS_NO_PATHCONV=1: Git Bash otherwise rewrites the container-side /src/... path to D:/Program Files/Git/src/... and the
# probe never becomes true (the waiting loop then lingers until --max-wait and leaves the resident up).
probe="RID=\$(docker ps --format '{{.Names}}' 2>/dev/null | grep '^solostone-resident' | head -1); [ -n \"\$RID\" ] && MSYS_NO_PATHCONV=1 docker exec \"\$RID\" test -f \"/src/private/replay-store/checks/run-$NAME.exit\""
bash tools/league/wait_job.sh --probe "$probe" \
  --alive 'docker ps -q -f name=solostone-resident 2>/dev/null | grep -q .' \
  --interval 30 --max-wait 7200
wrc=$?
if [[ $wrc -ne 0 ]]; then
  say "replay-round: waiting stopped early (wait_job exit $wrc)"
  exit 1
fi
say "replay-round: finished ($(cat "private/replay-store/checks/run-$NAME.exit" 2>/dev/null || echo missing))"

[[ $(cat "private/replay-store/checks/run-$NAME.exit") == exit=0 ]] || exit 1

# 4) 与上一轮对比（roundcmp 自动挑 checks/ 里最近其它一轮）。
python -I -B tools/league/roundcmp.py "private/replay-store/checks/replay-$NAME.json"
