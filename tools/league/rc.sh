#!/usr/bin/env bash

# 容器调用的统一入口（负责人 2026-12-21：「给常驻设计容器命，如果有常驻则使用常驻，如果没有启动，
# 如果常驻在运行且主机资源充裕，则使用一次性」）：常驻在跑就 exec 进去；没跑就起一个——起的常驻留着，
# 显式 resident.sh stop 才停。常驻在跑且主机余量充裕（host_room：CPU 与内存两条都过，阈值在
# logging.conf）时改走资源车道：container.sh --lane 起一次性容器在常驻旁边并行跑，不等主锁。
# 车道自己的锁（container_common.sh 的 LANE_LOCK）保证一次只放一条；构建缓存与树同步目录用车道自己的
# （/cache/build-*-lane-<id>），不与常驻的 /cache/build-src 和主路 --fast 的
# build-tree-<id> 互踩；车道忙（等 SOLOSTONE_LANE_WAIT 秒拿不到车道锁）或余量不够时，仅挂载模式可退回常驻 exec。
# 用法与 container.sh 同一个写法；--fast/--head/--with 必须使用指定快照，资源不足时返回失败：
#   bash tools/league/rc.sh 'true'
#   bash tools/league/rc.sh --fast 'dotnet run -c Release --no-build --project tests/league/LeagueProof.csproj -- --card-AV_205-only'
# 长跑（采样、训练轮次）别指望这里的一次性车道——它带着 container.sh 的时长上限（CONTAINER_TIMEOUT，
# 默认 25 分钟）；长跑直接 resident.sh exec/detach。SOLOSTONE_NO_LANE=1 关掉车道判定，照旧常驻优先。
# container.sh 与 resident.sh 的直接用法不变；组合层（replay-round.sh、numbers.py、bench.sh）不改也照常。
set -euo pipefail

usage() {
  sed -n '2,/^set -euo/p' "$0" | sed 's/^# \{0,1\}//' | sed '$d'
}

source "$(dirname "$0")/container_common.sh"

PASSTHRU=()
CMD=()
while [[ $# -gt 0 ]]; do
  case $1 in
    --fast|--head) PASSTHRU+=("$1"); shift ;;
    --with)
      if [[ $# -lt 2 || -z $2 ]]; then usage >&2; echo "rc: --with needs a file" >&2; exit 2; fi
      PASSTHRU+=("$1" "$2"); shift 2 ;;
    -*) usage >&2; echo "rc: unknown flag $1" >&2; exit 2 ;;
    *) CMD+=("$1"); shift ;;
  esac
done
if [[ ${#CMD[@]} -eq 0 ]]; then usage >&2; exit 2; fi
CMDS=${CMD[*]}
LANE_WAIT=$(conf_val SOLOSTONE_LANE_WAIT 60)

# 车道锁：SOLOSTONE_LANE_WAIT 秒内拿不到就退 1（rc.sh 改走常驻，不在车道上排队）。持有人 pid 死了照
# lock_acquire 的规矩清掉；刚建目录还没写 pid 的给 30 秒。车道锁上没有 container:* 这种持有人。
lane_take() {
  local waited=0 holder
  until mkdir "$LANE_LOCK" 2>/dev/null; do
    holder=$(cat "$LANE_LOCK/pid" 2>/dev/null || true)
    if [[ -n $holder && $holder != $$ ]] && ! kill -0 "$holder" 2>/dev/null; then
      rm -f "$LANE_LOCK/pid"; rmdir "$LANE_LOCK" 2>/dev/null || true; continue
    fi
    if [[ -z $holder && $(( $(date +%s) - $(stat -c %Y "$LANE_LOCK" 2>/dev/null || echo 0) )) -ge 30 ]] && rmdir "$LANE_LOCK" 2>/dev/null; then
      continue
    fi
    if (( waited >= LANE_WAIT )); then return 1; fi
    sleep 5
    waited=$((waited + 5))
  done
  echo $$ > "$LANE_LOCK/pid"
  return 0
}

if resident_running; then
  if [[ -z ${SOLOSTONE_NO_LANE:-} ]] && host_room && lane_take; then
    trap 'lock_release "$LANE_LOCK"' EXIT
    # 车道锁由这里持着，container.sh --lane 经这个环境变量认领（它自己不再拿、也不放）。
    export SOLOSTONE_LANE_PID=$$
    echo "rc: resident $RESIDENT_NAME is running with host headroom; taking the resource lane (one-shot beside it)" >&2
    set +e
    bash "$(dirname "$0")/container.sh" --lane ${PASSTHRU[@]+"${PASSTHRU[@]}"} "$CMDS"
    rc=$?
    set -e
    exit "$rc"
  fi
  if [[ ${#PASSTHRU[@]} -gt 0 ]]; then
    echo "rc: snapshot lane unavailable, refusing to substitute the mounted tree" >&2
    exit 1
  fi
  echo "rc: resident $RESIDENT_NAME is running; exec into it" >&2
  exec bash "$(dirname "$0")/resident.sh" exec "$CMDS"
fi

if [[ ${#PASSTHRU[@]} -gt 0 ]]; then
  exec bash "$(dirname "$0")/container.sh" "${PASSTHRU[@]}" "$CMDS"
fi

echo "rc: no resident is running; starting one (it stays; stop it with: bash tools/league/resident.sh stop)" >&2
# 并发的另一个 rc.sh 可能刚把常驻起出来（start 退 1 already running）：吞掉接着 exec，失败路径自己会喊。
bash "$(dirname "$0")/resident.sh" start || echo "rc: the start did not complete; trying exec anyway" >&2
exec bash "$(dirname "$0")/resident.sh" exec "$CMDS"
