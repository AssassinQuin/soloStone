#!/usr/bin/env bash

# 把整个仓库目录挂进 solostone-dev 容器，在里面执行一条命令（仓库根目录下，读写）。编译、跑 proof、跑卡牌编译器都直接
# 落在仓库这棵树上：不用把文件同步进卷，生成的文件也拿得回来；编译产物（bin/、obj/）被 .gitignore 挡在外面。
#
#   bash tools/league/container.sh '<命令>'        在仓库内任意位置执行；命令里的换行和引号照常写
#     bash tools/league/container.sh 'dotnet build engine/SabberStoneCore/SabberStoneCore.csproj -c Release'
#     bash tools/league/container.sh 'dotnet run -c Release --project tests/league/LeagueProof.csproj'
#     bash tools/league/container.sh 'dotnet run -c Release --project tools/league/cardgen/CardGen.csproj -- --status'
#
# 镜像建一次：docker build -t solostone-dev .（仓库根目录；环境变量 IMAGE 换镜像）。
# NuGet 包缓存在命名卷里（环境变量 CACHE，默认 solostone-work，和常用命令里跑 proof 用的是同一个），容器换了不用重新下载。
# 同一时间只跑一个：锁在 git 目录里（.git/solostone-container.lock），这台机器内存紧，几个编译一起跑会把 Docker 拖死；
# 本地那个 dev.sh 的锁在的话也等它。只在 Git Bash（Windows）和 Linux 上试过。
set -euo pipefail

if [[ $# -eq 0 ]]; then
  sed -n '/^# 把整个仓库目录/,/^set -euo/p' "$0" | sed 's/^# \{0,1\}//' | sed '$d'
  exit 2
fi

IMAGE=${IMAGE:-solostone-dev}
CACHE=${CACHE:-solostone-work}
ROOT=$(git rev-parse --show-toplevel)
GIT_DIR=$(git rev-parse --absolute-git-dir)

if [[ $(uname -s) == MINGW* || $(uname -s) == MSYS* ]]; then
  # docker 要 D:/... 形式的路径，并且不能让它把 /src 改写成别的。
  ROOT_WIN=$(cygpath -m "$ROOT")
  export MSYS_NO_PATHCONV=1
else
  ROOT_WIN=$ROOT
fi

# 等锁：锁目录里记着持锁进程的号，那个进程没了锁就作废。
LOCK="$GIT_DIR/solostone-container.lock"
acquire() {
  local lock=$1 waited=0 holder
  until mkdir "$lock" 2>/dev/null; do
    holder=$(cat "$lock/pid" 2>/dev/null || true)
    if [[ -n "$holder" ]] && ! kill -0 "$holder" 2>/dev/null; then
      rm -f "$lock/pid"; rmdir "$lock" 2>/dev/null || true
      continue
    fi
    # 没有 pid 文件的锁目录：上一次运行写 pid 之前被打断，或者被打断时容器还没退、rmdir 没成功（2026-12-12 夜，
    # 之后每次调用都白等 25 分钟）。给「刚建目录、还没写 pid」的那一次 30 秒，过了就当它作废。
    if [[ -z "$holder" && $(( $(date +%s) - $(stat -c %Y "$lock" 2>/dev/null || echo 0) )) -ge 30 ]] && rmdir "$lock" 2>/dev/null; then
      continue
    fi
    if [[ $waited == 0 ]]; then echo "container: waiting for another container call to finish" >&2; fi
    waited=$((waited + 10))
    if [[ $waited -ge 1500 ]]; then echo "container: gave up waiting for the lock after 25 minutes" >&2; exit 124; fi
    sleep 10
  done
  echo $$ > "$lock/pid"
}
acquire "$LOCK"
release() {
  rm -f "$LOCK/pid"
  # 容器刚退时共享层可能还握着这个目录：多试几秒；还不行就留给下一次运行按「没有 pid 的旧目录」认领。
  local i; for i in 1 2 3 4 5 6; do rmdir "$LOCK" 2>/dev/null && return 0; sleep 1; done
}
trap release EXIT
# 本地的 dev.sh（不入库）用另一个锁；它在的话也按先来后到。
OTHER="$ROOT/.superpowers/sdd/2026-12-09-t2-boarlock-playable/.devsh.lock"
if [[ -d "$OTHER" ]]; then
  holder=$(cat "$OTHER/pid" 2>/dev/null || true)
  if [[ -n "$holder" ]] && kill -0 "$holder" 2>/dev/null; then
    echo "container: waiting for dev.sh (pid $holder)" >&2
    while [[ -d "$OTHER" ]] && kill -0 "$(cat "$OTHER/pid" 2>/dev/null || echo 0)" 2>/dev/null; do sleep 10; done
  fi
fi

timeout 1500 docker run --rm -v "$ROOT_WIN:/src" -v "$CACHE:/cache" -w /src \
  -e NUGET_PACKAGES=/cache/.nuget/packages "$IMAGE" bash -c "$*"
