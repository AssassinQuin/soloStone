#!/usr/bin/env bash

# 在 solostone-dev 常驻容器里跑命令（仓库根目录下）。先 start 一次，之后的命令用 docker exec 进去跑：不用每条命令起一次容器，
# 也没有 container.sh 每次调用的时长上限。给长跑用：采样、训练轮次（价值网络修订稿「已定」第 10 条）。
# 一般短命令的入口是 tools/league/rc.sh（常驻优先 + 资源车道）；这个脚本管常驻本身。
#   bash tools/league/resident.sh start             起容器，占住单车道锁（持有人记成 container:<名字>）
#   bash tools/league/resident.sh exec '<命令>'      在容器里跑，输出流式打印并自动落一份日志（private/logs/container/<UTC戳>-exec.log，退出码保留）
#   bash tools/league/resident.sh detach '<命令>'    在容器里放到后台跑，立刻返回；命令的输出自动落进 private/logs/container/<UTC戳>-detach.log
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

# 镜像/锁/仓库变量、Windows 路径改写与等锁放锁在 container_common.sh，与 container.sh 共用同一份（同一把锁）；
# 常驻容器名（NAME）与在不在（resident_running）也在那里，rc.sh 用的是同一份。
source "$(dirname "$0")/container_common.sh"
NAME=$RESIDENT_NAME

start() {
  # 自己的 stdout 流（resident_console.sh）之外，同样拉起转发 sidecar：container.sh 的一次性调用不经过这里也要有 docker logs。
  ensure_logstream
  if resident_running; then echo "resident: $NAME is already running (status / stop)" >&2; exit 1; fi
  local leftover
  leftover=$(docker ps -aq -f "name=^${NAME}$")
  [[ -z $leftover ]] || docker rm "$leftover" >/dev/null
  # 等锁规矩同 container.sh：进程持有人用 kill -0 判活，常驻容器的持有人（container:<名字>）看容器在不在；
  # progress=no，不带 container.sh 那行每 30 秒的等锁进度。
  lock_acquire resident "$LOCK" no
  trap 'lock_release "$LOCK"' EXIT
  # 先占锁（持有人暂时是本进程），容器起来了再换成 container:<名字>：起失败就放开锁。
  # 主进程是 resident_console.sh（负责人 2026-12-20：「docker 容器日志里面也要输出相关信息」）：
  # 它把 /src/private 下所有 *.log 的增量实时打进 stdout，docker logs -f 由此能看到容器里在跑的任务；
  # 输出照旧落文件（exec/detach 的 tee 与长任务自己的日志），循环只是文件 → docker logs 的镜像。
  if ! docker run -d --name "$NAME" -v "$ROOT_WIN:/src" -v "$CACHE:/cache" -w /src \
      ${GPU_FLAGS} \
      ${ORT_FLAGS} \
      -e NUGET_PACKAGES=/cache/.nuget/packages \
      -e SOLOSTONE_BUILD_CACHE=/cache/build-src -e SOLOSTONE_REPO=/src \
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
  if ! resident_running; then echo "resident: $NAME is not running; start it first (bash tools/league/resident.sh start)" >&2; exit 1; fi
}

status() {
  local state holder
  state=$(docker ps -a --filter "name=^${NAME}$" --format '{{.Status}}')
  echo "resident: $NAME: ${state:-not created}"
  # 只读不收是坑（2026-12-24：死进程的锁挂在 .git 里，每次 status 都报着它，等锁的自愈却只在抢锁时触发）——
  # 持锁进程已不在（容器持有者不在跑）就把锁报成作废并当场收走。
  holder=$(cat "$LOCK/pid" 2>/dev/null || echo free)
  if [[ $holder == container:* ]]; then
    if [[ -z $(docker ps -q -f "name=^${holder#container:}$") ]]; then rm -f "$LOCK/pid"; rmdir "$LOCK" 2>/dev/null; holder=free; fi
  elif [[ $holder != free ]] && ! kill -0 "$holder" 2>/dev/null; then
    rm -f "$LOCK/pid"; rmdir "$LOCK" 2>/dev/null; holder=free
  fi
  echo "resident: lock holder: $holder"
}

stop() {
  local left
  left=$(docker ps -aq -f "name=^${NAME}$")
  [[ -z $left ]] || docker rm -f "$left" >/dev/null
  if [[ $(cat "$LOCK/pid" 2>/dev/null || true) == "container:$NAME" ]]; then lock_release "$LOCK"; fi
  echo "resident: $NAME stopped, the lock is free"
}

case ${1:-} in
  start) start ;;
  exec|detach)
    [[ $# -ge 2 ]] || { usage >&2; echo "resident: $1 needs a command" >&2; exit 2; }
    need_running
    mode=$1
    shift
    # 日志统一由 tools/league/logsetup.py 定义并写（标准头、每行 UTC 日期、收尾 exit/duration；根 private/logs/container/）。
    # exec：宿主机侧 --call 包 docker exec（stdout 原样、退出码保留）；detach：容器侧 --call 包后台命令
    # （命令经环境变量传进容器，容器侧 logsetup 写挂载盘上的同一日志根）。
    PY=$(pick_python)
    COMPOSED="if [ -f /src/tools/league/build_gate.sh ] && [ \"\${SOLOSTONE_NO_GATE:-0}\" != 1 ]; then cd /src && bash tools/league/build_gate.sh; fi && { $*; }"
    if [[ $mode == exec ]]; then
      exec "$PY" -I -B "$ROOT/tools/league/logsetup.py" --call container exec -- docker exec "$NAME" bash -c "$COMPOSED"
    fi
    exec docker exec -d -e SOLOSTONE_JOB_CMD="$COMPOSED" "$NAME" \
      bash -c 'python3 -u -I -B /src/tools/league/logsetup.py --call container detach -- bash -c "$SOLOSTONE_JOB_CMD"'
    ;;
  status) status ;;
  stop) stop ;;
  *) usage >&2; exit 2 ;;
esac
