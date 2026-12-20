#!/usr/bin/env bash

# 全库重演一轮 + 与上一轮逐局对账，一条龙（负责人 2026-12-20：机械交互脚本化）。
# 会话里只要后台起它、结束时读摘要——轮询在脚本里做（完成标记 + 容器没了就退，不泄漏）。
# 用法: bash tools/league/replay-round.sh [轮名]          # 默认 round-<UTC 日时>
# 产物: private/replay-store/checks/replay-<轮名>.json / run-<轮名>.log / run-<轮名>.exit，
#       完成后若有上一轮文件则打印逐局对比（.superpowers/replay/roundcmp.py）。
set -uo pipefail
ROOT=$(git rev-parse --show-toplevel)
NAME=${1:-round-$(date -u +%Y%m%dT%H%M)}
cd "$ROOT"

# 1) 常驻容器在不在（不在就按 GPU 规矩起一个）。
if ! docker ps -q -f name=solostone-resident 2>/dev/null | grep -q .; then
  echo "replay-round: starting the resident"
  SOLOSTONE_GPU=1 bash tools/league/resident.sh start >/dev/null
fi

# 2) 后台重演（resident detach 自动先过 build gate；日志按统一根落盘）。
bash tools/league/resident.sh detach 'cd /src && dotnet run -c Release --project sim/league/LeagueSim.csproj -- --replay-dir private/replay-store/records --replay-continue --replay-report private/replay-store/checks/replay-'"$NAME"'.json; echo "exit=$?" >> private/replay-store/checks/run-'"$NAME"'.exit' >/dev/null
echo "replay-round: $NAME running (log: private/replay-store/checks/run-$NAME.log)"

# 3) 轮询完成标记；容器没了也退（2026-12-20 的 watcher 泄漏教训）。容器名从 ps 现查，不拼哈希。
RID=""
while true; do
  RID=${RID:-$(docker ps --format '{{.Names}}' 2>/dev/null | grep '^solostone-resident' | head -1)}
  if [[ -n $RID ]] && docker exec "$RID" test -f "/src/private/replay-store/checks/run-$NAME.exit" 2>/dev/null; then
    break
  fi
  if ! docker ps -q -f name=solostone-resident 2>/dev/null | grep -q .; then
    echo "replay-round: the resident is gone before the marker appeared"; exit 1
  fi
  sleep 30
done
echo "replay-round: finished ($(cat private/replay-store/checks/run-$NAME.exit))"

# 4) 与上一轮对比（roundcmp 自动挑 checks/ 里最近其它一轮）。
python -I -B tools/league/roundcmp.py "private/replay-store/checks/replay-$NAME.json"
