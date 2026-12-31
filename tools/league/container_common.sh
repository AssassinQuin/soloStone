#!/usr/bin/env bash
# container.sh 与 resident.sh 的共享样板：镜像/锁/仓库变量、Windows 路径改写、GPU 注入、等锁放锁。
# 只被这两个入口 source，不直接执行；锁协议（pid 持有人、container:<名字>、空目录 30 秒作废、25 分钟放弃）一字不差。

# 各入口先验证构建，再执行任务。检查脚本缺失、编译失败或管道前段失败都须返回非零。
GATED_COMMAND='set -eo pipefail
bash tools/league/build_gate.sh'
IMAGE=${IMAGE:-solostone-dev}
CACHE=${CACHE:-solostone-work}
ROOT=$(git rev-parse --show-toplevel)
# 锁用主仓库的 git 目录：在工作树（worktree）里跑时 --absolute-git-dir 是 .git/worktrees/<名字>，锁会落到各自的目录下，
# 「同一时间只跑一个」就不成立了（2026-12-13）；主检出里两个路径是同一个。
GIT_DIR=$(git rev-parse --path-format=absolute --git-common-dir)
# 卷上的目录按仓库的路径算名字：每个工作树（worktree）一个，互不覆盖。
ID=$(printf '%s' "$ROOT" | sha1sum | cut -c1-8)
# 两边同一把锁：resident.sh 起容器后持有人写成 container:<名字>，container.sh 的等锁认这种持有人。
LOCK="$GIT_DIR/solostone-container.lock"

# 资源车道（tools/league/rc.sh，负责人 2026-12-21）：常驻占着主锁时长跑，短命令的一次性调用在主机
# 余量充裕时从这把锁并行进去（container.sh --lane），不等主锁；车道一次只放一条。构建缓存与树同步
# 目录都用车道自己的（/cache/build-*-lane-<id>），不与常驻的 /cache/build-src
# 和主路 --fast 的 build-tree-<id> 互踩。
LANE_LOCK="$GIT_DIR/solostone-container-lane.lock"

# 常驻容器名与在不在：resident.sh 与 rc.sh 只写一遍（名字按仓库路径算，工作树互不干扰）。
RESIDENT_NAME=solostone-resident-$ID
resident_running() { [[ -n $(docker ps -q -f "name=^${RESIDENT_NAME}$") ]]; }

if [[ $(uname -s) == MINGW* || $(uname -s) == MSYS* ]]; then
  # docker 要 D:/... 形式的路径，并且不能让它把 /src 改写成别的。
  ROOT_WIN=$(cygpath -m "$ROOT")
  export MSYS_NO_PATHCONV=1
else
  ROOT_WIN=$ROOT
fi

# 三处 docker run（container.sh 的 tree 与 fast/head、resident.sh 的 start）共用的 GPU/ORT 注入，
# numbers.py 用 0 强制 CPU。Shell 把字符串 0 也认作非空，需单独排除。
# GPU 优先自动化（负责人 2026-12-23）：SOLOSTONE_GPU 没显式设置时自动判定——宿主有 nvidia-smi
# 且 docker 注册了 nvidia 运行时才置 GPU（proof 路径要精确数字，proof-run/fixture-cycle 不经这里，恒 CPU）。
if [ -z "${SOLOSTONE_GPU:-}" ] && command -v nvidia-smi >/dev/null 2>&1 \
   && docker info 2>/dev/null | grep -qi nvidia; then
  SOLOSTONE_GPU=1
  SOLOSTONE_ORT_DEVICE=${SOLOSTONE_ORT_DEVICE:-cuda}
fi
GPU_FLAGS=${SOLOSTONE_GPU:+"--gpus all"}
if [[ ${SOLOSTONE_GPU:-} == 0 ]]; then
  GPU_FLAGS=
fi
ORT_FLAGS=${SOLOSTONE_ORT_DEVICE:+"-e SOLOSTONE_ORT_DEVICE=$SOLOSTONE_ORT_DEVICE"}

# 日志转发 sidecar（负责人 2026-12-21：「所有容器运行都应该要 docker log 输出，不管什么模式」）：
# 一次性 --rm 容器退出即删，docker logs 留不住它们，所以各模式照旧把标准日志写进 private/logs/（历史在文件），
# 由这个与锁无关的常驻容器（tools/league/logstream.py，2 秒轮询）把文件流转进 docker logs solostone-logs。
# 已在跑就什么都不做；起失败不拦主任务（日志仍落文件），只在 stderr 说一声。
ensure_logstream() {
  if [[ -z $(docker ps -aq -f "name=^solostone-logs$") ]]; then
    docker rm -f solostone-logs >/dev/null 2>&1 || true
    docker run -d --name solostone-logs -v "$ROOT_WIN:/src:ro" -w /src "$IMAGE" \
      python3 -I -B tools/league/logstream.py >/dev/null \
      || echo "logstream: the sidecar did not start; task logs land in the files only" >&2
  fi
}

# 等锁：锁目录里记着持锁进程的号，那个进程没了锁就作废。progress=yes 时每 30 秒报一次还在等、等了多久、谁持锁
# （负责人 2026-12-20：「容器进程都没跑东西了呀」——静默等锁看着像卡死）；resident.sh 保持原样不带这一行。
lock_acquire() {
  # 第 4/5 个参数（放弃时的退出码、等锁上限秒数）给资源车道用：等不到就退 3 让 rc.sh 改走常驻，
  # 不像主锁那样等满 25 分钟。缺省 124/1500，主路的两处调用一字不变。
  local prefix=$1 lock=$2 progress=$3 waited=0 holder giveup=${4:-124} cap=${5:-1500}
  until mkdir "$lock" 2>/dev/null; do
    holder=$(cat "$lock/pid" 2>/dev/null || true)
    if [[ $holder == container:* ]]; then
      # 常驻容器（tools/league/resident.sh）占着锁：持有人记成 container:<名字>，它在不在看容器，不看进程（2026-12-18）。
      if [[ -z $(docker ps -q -f "name=^${holder#container:}$") ]]; then
        rm -f "$lock/pid"; rmdir "$lock" 2>/dev/null || true
        continue
      fi
    elif [[ -n "$holder" ]] && ! kill -0 "$holder" 2>/dev/null; then
      rm -f "$lock/pid"; rmdir "$lock" 2>/dev/null || true
      continue
    fi
    # 没有 pid 文件的锁目录：上一次运行写 pid 之前被打断，或者被打断时容器还没退、rmdir 没成功（2026-12-12 夜，
    # 之后每次调用都白等 25 分钟）。给「刚建目录、还没写 pid」的那一次 30 秒，过了就当它作废。
    if [[ -z "$holder" && $(( $(date +%s) - $(stat -c %Y "$lock" 2>/dev/null || echo 0) )) -ge 30 ]] && rmdir "$lock" 2>/dev/null; then
      continue
    fi
    if [[ $waited == 0 ]]; then echo "$prefix: waiting for another container call to finish" >&2; fi
    waited=$((waited + 10))
    if [[ $progress == yes ]] && (( waited % 30 == 0 )); then
      echo "$prefix: still waiting for the lock after ${waited}s (holder: ${holder:-unknown})" >&2
    fi
    if [[ $waited -ge $cap ]]; then
      # 上限不足一分钟时报秒（车道的短上限），否则报分钟——主路缺省 1500 秒时这句与从前一字不差。
      if (( cap >= 60 )); then
        echo "$prefix: gave up waiting for the lock after $(( cap / 60 )) minutes" >&2
      else
        echo "$prefix: gave up waiting for the lock after ${cap}s" >&2
      fi
      exit "$giveup"
    fi
    sleep 10
  done
  echo $$ > "$lock/pid"
}

# 放锁：先摘 pid 文件；容器刚退时共享层可能还握着这个目录，rmdir 多试几秒，还不行就留给下一次运行按「没有 pid 的旧目录」认领。
lock_release() {
  local lock=$1 i
  rm -f "$lock/pid"
  for i in 1 2 3 4 5 6; do rmdir "$lock" 2>/dev/null && return 0; sleep 1; done
}

# logging.conf 的单个键（环境变量已设的优先于 conf，conf 只给默认值；两边都没有用 fallback）。
conf_val() {
  local key=$1 def=${2:-} v
  v=$(grep -E "^${key}=" "$(dirname "${BASH_SOURCE[0]}")/logging.conf" 2>/dev/null | tail -1 | cut -d= -f2)
  printf '%s\n' "${!key:-${v:-$def}}"
}

# 主机余量判定（rc.sh 放行资源车道用；负责人 2026-12-21「主机资源充裕」）：CPU 与内存两条都过才算
# 充裕，任何一条测不出来按不充裕处理（宁可不并行——16 GB 机器三个并发构建曾把 Docker 挤死）。
# CPU：Windows 用 PowerShell 的 LoadPercentage（计数器名随系统语言变，typeperf/wmic 都不跨语言，新
#   Win11 的 wmic 已移除）；Linux/macOS 把 loadavg 除以核数折算成百分比。内存：/proc/meminfo 的
#   MemAvailable（MSYS 的仿真只给 MemFree，往保守方向错）；macOS 用 vm_stat 的 free+speculative 页。
# 阈值在 logging.conf（唯一配置处）：SOLOSTONE_LANE_CPU_PCT、SOLOSTONE_LANE_MEM_PCT、SOLOSTONE_LANE_MEM_MB。
host_room() {
  local cpu_pct cpu cores load free_kb total_kb page pages
  local mem_pct mem_thr_pct mem_thr_mb
  cpu_pct=$(conf_val SOLOSTONE_LANE_CPU_PCT 70)
  mem_thr_pct=$(conf_val SOLOSTONE_LANE_MEM_PCT 25)
  mem_thr_mb=$(conf_val SOLOSTONE_LANE_MEM_MB 2048)
  [[ $cpu_pct =~ ^[0-9]+$ && $mem_thr_pct =~ ^[0-9]+$ && $mem_thr_mb =~ ^[0-9]+$ ]] || return 1
  if [[ $(uname -s) == MINGW* || $(uname -s) == MSYS* ]]; then
    cpu=$(powershell -NoProfile -NonInteractive -Command \
      '(Get-CimInstance Win32_Processor | Measure-Object -Property LoadPercentage -Average).Average' 2>/dev/null \
      | tr -d '\r' | grep -E '^[0-9]+$' | tail -1 || true)
  else
    if [[ $(uname -s) == Darwin ]]; then
      cores=$(sysctl -n hw.ncpu 2>/dev/null) || true
      load=$(sysctl -n vm.loadavg 2>/dev/null | awk '{print $2}') || true
    else
      cores=$(nproc 2>/dev/null) || true
      load=$(awk '{print $1}' /proc/loadavg 2>/dev/null) || true
    fi
    [[ -n $cores && -n $load ]] || return 1
    cpu=$(awk "BEGIN{printf \"%d\", $load / $cores * 100}" 2>/dev/null || true)
  fi
  [[ -n $cpu ]] || return 1
  if [[ -r /proc/meminfo ]]; then
    total_kb=$(awk '/^MemTotal:/{print $2}' /proc/meminfo)
    free_kb=$(awk '/^MemAvailable:/{print $2}' /proc/meminfo)
    [[ -n $free_kb ]] || free_kb=$(awk '/^MemFree:/{print $2}' /proc/meminfo)
  elif [[ $(uname -s) == Darwin ]]; then
    total_kb=$(( $(sysctl -n hw.memsize 2>/dev/null || echo 0) / 1024 ))
    page=$(vm_stat 2>/dev/null | sed -n 's/.*page size of \([0-9]*\) bytes.*/\1/p' || true)
    pages=$(vm_stat 2>/dev/null | awk '/^Pages free:/{f=$3} /^Pages speculative:/{s=$3} END{gsub("\\.","",f); gsub("\\.","",s); print f+s}' || true)
    [[ -n $page && -n $pages ]] || return 1
    free_kb=$(( page * pages / 1024 ))
  else
    return 1
  fi
  [[ -n $total_kb && -n $free_kb && $total_kb -gt 0 ]] || return 1
  mem_pct=$(( free_kb * 100 / total_kb ))
  if (( cpu < cpu_pct )) && (( mem_pct >= mem_thr_pct )) && (( free_kb / 1024 >= mem_thr_mb )); then
    echo "host-room: cpu ${cpu}% (< ${cpu_pct}%), mem avail $(( free_kb / 1024 ))MB (${mem_pct}%) — plentiful, the lane is open" >&2
    return 0
  fi
  echo "host-room: cpu ${cpu}% (threshold ${cpu_pct}%), mem avail $(( free_kb / 1024 ))MB (${mem_pct}%, thresholds ${mem_thr_pct}% / ${mem_thr_mb}MB) — not plentiful, staying on the resident path" >&2
  return 1
}

# logsetup.py 的解释器：PYTHON 环境变量优先，其次 python3，都没有退到 python。
pick_python() {
  local py=${PYTHON:-python3}
  command -v "$py" >/dev/null 2>&1 || py=python
  printf '%s\n' "$py"
}
