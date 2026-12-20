#!/usr/bin/env bash

# 在 solostone-dev 常驻容器里跑命令（仓库根目录下）。先 start 一次，之后的命令用 docker exec 进去跑：不用每条命令起一次容器，
# 也没有 container.sh 每次调用的时长上限。给长跑用：采样、训练轮次（价值网络修订稿「已定」第 10 条）。
#   bash tools/league/resident.sh start             起容器，占住单车道锁（持有人记成 container:<名字>）
#   bash tools/league/resident.sh exec '<命令>'      在容器里跑，输出流式打印并自动落一份日志（private/logs/container/exec-<时刻>.log，退出码保留）
#   bash tools/league/resident.sh detach '<命令>'    在容器里放到后台跑，立刻返回；命令的输出自动追加进 private/logs/container/detach-<时刻>.log
#                                                    （命令自己重定向的部分照它自己的去；统一日志根见 2026-12-20 的三条）
#   bash tools/league/resident.sh status             容器在不在、锁在谁手里
#   bash tools/league/resident.sh stop               删掉容器、放开锁
# 挂载和 container.sh 不带标志那种相同：整棵仓库读写挂在 /src（看得到 private/，命令写的文件落回这棵树），卷在 /cache。
# 挂载盘上文件访问慢：常驻容器里编一次就行（十几秒到半分钟），别在里面反复增量编译——那种用 container.sh --fast。
# 纪律照搬：它在的时候别的 container.sh 调用会等锁（container.sh 认 container: 开头的持有人）；它起的时候也等别人的锁。
# docker logs 不再是空的（负责人 2026-12-20）：主进程是 tools/league/resident_console.sh，把 /src/private 下所有
# *.log 的增量实时打进 stdout——docker logs -f 能看到容器里在跑的任务；历史仍在文件里，开场不回放。
# GPU 和 container.sh 相同：SOLOSTONE_GPU=1 时带 --gpus all，SOLOSTONE_ORT_DEVICE=cuda 时传进容器。
# 镜像建一次：docker build -t solostone-dev .（环境变量 IMAGE 换镜像）。只在 Git Bash（Windows）和 Linux 上试过。

set -euo pipefail

usage() {
  sed -n '2,/^set -euo/p' "$0" | sed 's/^# \{0,1\}//' | sed '$d'
}

IMAGE=${IMAGE:-solostone-dev}
CACHE=${CACHE:-solostone-work}
ROOT=$(git rev-parse --show-toplevel)
# 锁、卷、仓库路径的算法和 container.sh 相同（锁用主仓库的 git 目录，名字用仓库路径的指纹）：两边是同一把锁。
GIT_DIR=$(git rev-parse --path-format=absolute --git-common-dir)
ID=$(printf '%s' "$ROOT" | sha1sum | cut -c1-8)
NAME=solostone-resident-$ID
LOCK="$GIT_DIR/solostone-container.lock"

if [[ $(uname -s) == MINGW* || $(uname -s) == MSYS* ]]; then
  ROOT_WIN=$(cygpath -m "$ROOT")
  export MSYS_NO_PATHCONV=1
else
  ROOT_WIN=$ROOT
fi

# 统一日志的默认值（tools/league/logging.conf 是唯一配置处；环境变量已设的优先于 conf）。
if [[ -f "$ROOT/tools/league/logging.conf" ]]; then
  while IFS='=' read -r key value; do
    [[ $key =~ ^[A-Z_]+$ && -z ${!key:-} ]] && export "$key=$value"
  done < <(grep -E '^[A-Za-z_]+=' "$ROOT/tools/league/logging.conf" 2>/dev/null || true)
fi

# 容器在不在跑。
running() { [[ -n $(docker ps -q -f "name=^${NAME}$") ]]; }

# 等锁，规矩同 container.sh 的 acquire：进程持有人用 kill -0 判活，常驻容器的持有人（container:<名字>）看容器在不在。
acquire() {
  local waited=0 holder
  until mkdir "$LOCK" 2>/dev/null; do
    holder=$(cat "$LOCK/pid" 2>/dev/null || true)
    if [[ $holder == container:* ]]; then
      if [[ -z $(docker ps -q -f "name=^${holder#container:}$") ]]; then
        rm -f "$LOCK/pid"; rmdir "$LOCK" 2>/dev/null || true
        continue
      fi
    elif [[ -n "$holder" ]] && ! kill -0 "$holder" 2>/dev/null; then
      rm -f "$LOCK/pid"; rmdir "$LOCK" 2>/dev/null || true
      continue
    fi
    # 没有 pid 文件的锁目录：刚建目录还没写 pid 的那一次，给 30 秒，过了当它作废（同 container.sh）。
    if [[ -z "$holder" && $(( $(date +%s) - $(stat -c %Y "$LOCK" 2>/dev/null || echo 0) )) -ge 30 ]] && rmdir "$LOCK" 2>/dev/null; then
      continue
    fi
    if [[ $waited == 0 ]]; then echo "resident: waiting for another container call to finish" >&2; fi
    waited=$((waited + 10))
    if [[ $waited -ge 1500 ]]; then echo "resident: gave up waiting for the lock after 25 minutes" >&2; exit 124; fi
    sleep 10
  done
  echo $$ > "$LOCK/pid"
}

release() {
  rm -f "$LOCK/pid"
  local i; for i in 1 2 3 4 5 6; do rmdir "$LOCK" 2>/dev/null && return 0; sleep 1; done
}

start() {
  if running; then echo "resident: $NAME is already running (status / stop)" >&2; exit 1; fi
  local leftover
  leftover=$(docker ps -aq -f "name=^${NAME}$")
  [[ -z $leftover ]] || docker rm "$leftover" >/dev/null
  acquire
  trap 'release' EXIT
  # 先占锁（持有人暂时是本进程），容器起来了再换成 container:<名字>：起失败就放开锁。
  # 主进程是 resident_console.sh（负责人 2026-12-20：「docker 容器日志里面也要输出相关信息」）：
  # 它把 /src/private 下所有 *.log 的增量实时打进 stdout，docker logs -f 由此能看到容器里在跑的任务；
  # 输出照旧落文件（exec/detach 的 tee 与长任务自己的日志），循环只是文件 → docker logs 的镜像。
  if ! docker run -d --name "$NAME" -v "$ROOT_WIN:/src" -v "$CACHE:/cache" -w /src \
      ${SOLOSTONE_GPU:+--gpus all} \
      ${SOLOSTONE_ORT_DEVICE:+-e SOLOSTONE_ORT_DEVICE="$SOLOSTONE_ORT_DEVICE"} \
      -e NUGET_PACKAGES=/cache/.nuget/packages \
      ${SOLOSTONE_LOG_DAYS:+-e SOLOSTONE_LOG_DAYS="$SOLOSTONE_LOG_DAYS"} \
      "$IMAGE" bash /src/tools/league/resident_console.sh >/dev/null; then
    echo "resident: the container did not start" >&2
    exit 1
  fi
  echo "container:$NAME" > "$LOCK/pid"
  trap - EXIT
  echo "resident: $NAME started; the repository is at /src and the container lock is held"
  echo "resident: stop it with: bash tools/league/resident.sh stop"
}

need_running() {
  if ! running; then echo "resident: $NAME is not running; start it first (bash tools/league/resident.sh start)" >&2; exit 1; fi
}

status() {
  local state
  state=$(docker ps -a --filter "name=^${NAME}$" --format '{{.Status}}')
  echo "resident: $NAME: ${state:-not created}"
  echo "resident: lock holder: $(cat "$LOCK/pid" 2>/dev/null || echo free)"
}

stop() {
  local left
  left=$(docker ps -aq -f "name=^${NAME}$")
  [[ -z $left ]] || docker rm -f "$left" >/dev/null
  if [[ $(cat "$LOCK/pid" 2>/dev/null || true) == "container:$NAME" ]]; then release; fi
  echo "resident: $NAME stopped, the lock is free"
}

case ${1:-} in
  start) start ;;
  exec|detach)
    [[ $# -ge 2 ]] || { usage >&2; echo "resident: $1 needs a command" >&2; exit 2; }
    need_running
    mode=$1
    shift
    # 日志（负责人 2026-12-18：「docker 里面跑的所有内容都要有相关日志输出」；2026-12-20 补三条：容器日志要输出、
    # 训练进度条用官方的、日志统一放统一格式）：统一日志根是 private/logs/<域>/，名字 <UTC戳>-<任务>.log，
    # 首行标准头。exec 的输出一边流式打印一边落一份（tee 在宿主机这边跑，用宿主机路径；PIPESTATUS 保留 docker
    # exec 的退出码）。detach 的命令包一层，重定向发生在容器里，用容器侧的路径（/src 是挂载的仓库根）——写
    # 宿主机的 D:/ 路径容器里不存在，日志会悄悄丢（2026-12-18 试出）。SOLOSTONE_LOGS_DIR 换根。
    LOGDIR="$ROOT/${SOLOSTONE_LOGS_DIR:-private/logs}/container"
    LOGREL="${SOLOSTONE_LOGS_DIR:-private/logs}/container"
    LOGROOT_ABS="/src/${SOLOSTONE_LOGS_DIR:-private/logs}"
    mkdir -p "$LOGDIR"
    stamp=$(date -u +%Y%m%dT%H%M%SZ)
    if [[ $mode == exec ]]; then
      set -o pipefail
      printf '# %s | exec | %s\n' "$(date -u +%FT%TZ)" "$*" > "$LOGDIR/exec-$stamp.log"
      COMPOSED="if [ -f /src/tools/league/build_gate.sh ] && [ \"\${SOLOSTONE_NO_GATE:-0}\" != 1 ]; then cd /src && bash tools/league/build_gate.sh; fi && { $*; }"
      docker exec "$NAME" bash -c "$COMPOSED" 2>&1 | awk '{ print strftime("%H:%M:%S"), $0; fflush() }' | tee -a "$LOGDIR/exec-$stamp.log"
      exit "${PIPESTATUS[0]}"
    fi
    printf '# %s | detach | %s\n' "$(date -u +%FT%TZ)" "$*" >> "$LOGDIR/detach-$stamp.log"
    COMPOSED="if [ -f /src/tools/league/build_gate.sh ] && [ \"\${SOLOSTONE_NO_GATE:-0}\" != 1 ]; then cd /src && bash tools/league/build_gate.sh; fi && { $*; } >> $LOGROOT_ABS/container/detach-$stamp.log 2>&1"
    exec docker exec -d "$NAME" bash -c "$COMPOSED"
    ;;
  status) status ;;
  stop) stop ;;
  *) usage >&2; exit 2 ;;
esac
