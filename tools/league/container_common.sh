#!/usr/bin/env bash
# container.sh 与 resident.sh 的共享样板：镜像/锁/仓库变量、Windows 路径改写、GPU 注入、等锁放锁。
# 只被这两个入口 source，不直接执行；锁协议（pid 持有人、container:<名字>、空目录 30 秒作废、25 分钟放弃）一字不差。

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

if [[ $(uname -s) == MINGW* || $(uname -s) == MSYS* ]]; then
  # docker 要 D:/... 形式的路径，并且不能让它把 /src 改写成别的。
  ROOT_WIN=$(cygpath -m "$ROOT")
  export MSYS_NO_PATHCONV=1
else
  ROOT_WIN=$ROOT
fi

# 三处 docker run（container.sh 的 tree 与 fast/head、resident.sh 的 start）共用的 GPU/ORT 注入，
# 与行内写法 ${SOLOSTONE_GPU:+--gpus all} 同一套展开语义（变量空时不产生词）；放进 docker run 行时不加引号，照旧靠分词拆开。
GPU_FLAGS=${SOLOSTONE_GPU:+"--gpus all"}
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
  local prefix=$1 lock=$2 progress=$3 waited=0 holder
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
    if [[ $waited -ge 1500 ]]; then echo "$prefix: gave up waiting for the lock after 25 minutes" >&2; exit 124; fi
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

# logsetup.py 的解释器：PYTHON 环境变量优先，其次 python3，都没有退到 python。
pick_python() {
  local py=${PYTHON:-python3}
  command -v "$py" >/dev/null 2>&1 || py=python
  printf '%s\n' "$py"
}
