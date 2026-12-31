#!/usr/bin/env bash

# 在 solostone-dev 容器里执行一条命令（仓库根目录下）。三种跑法：
#
#   bash tools/league/container.sh '<命令>'        挂载盘：整个仓库读写挂到 /src，命令写的文件落回这棵树
#     bash tools/league/container.sh 'python tools/gen_league_facts.py'
#   bash tools/league/container.sh --fast '<命令>'  一次性容器内解包工作树，构建缓存放卷上。编译、proof、模拟器、量具用这种
#     bash tools/league/container.sh --fast 'true'
#     bash tools/league/container.sh --fast 'dotnet run -c Release --no-build --project tests/league/LeagueProof.csproj -- --card-AV_205-only'
#   bash tools/league/container.sh --head [--with <文件>]... '<命令>'   一次性容器，内容换成已提交的 HEAD，再叠加上面点名的文件
#     bash tools/league/container.sh --head 'dotnet run -c Release --no-build --project tests/league/LeagueProof.csproj'
#   bash tools/league/container.sh --lane [--fast|--head] '<命令>'   资源车道：不占主锁，与常驻并行跑（一般由 tools/league/rc.sh
#     调度；自己手调可以，两条车道调用不能并行——车道锁会拦）。构建缓存与树同步目录用车道自己的 /cache/build-*-lane-<id>。
#
# 长跑（采样、训练轮次）用常驻容器：tools/league/resident.sh 起一个不退出的容器、占着同一把锁（持有人记成 container:<名字>），
# 下面的等锁认这种持有人——看容器在不在，不看进程。
#
# --fast 只读取工作区。构建结果留在独立缓存，快照中的修改随容器退出消失。
# --fast 带过去的是 git 列得出的文件：已跟踪的，加上未跟踪又没被忽略的，带着没提交的改动；被忽略的目录（private/、
# references/、data/carddb）和之前容器生成的文件都不在这棵树上。要读它们，或者要把生成的文件留在树上，用挂载盘那种。
# --head 给「别的会话的半成品让共享树编不过」的时候用：量的是 HEAD，不是工作树。
#
# 镜像建一次：docker build -t solostone-dev .（仓库根目录；环境变量 IMAGE 换镜像）。
# NuGet 包缓存在命名卷里（环境变量 CACHE，默认 solostone-work，和常用命令里跑 proof 用的是同一个），容器换了不用重新下载。
# 同一时间只跑一个：锁在 git 目录里（.git/solostone-container.lock），这台机器内存紧，几个编译一起跑会把 Docker 拖死；
# 本地那个 dev.sh 的锁在的话也等它。只在 Git Bash（Windows）和 Linux 上试过。
set -euo pipefail

# 机器识别：GNU timeout 不是每台机器都带（macOS 默认没有 coreutils）。有 timeout 或 gtimeout 就用现成的，
# 都没有就在本 shell 里定义等价的 timeout。Git Bash 和 Linux 自带 timeout，不受影响。
# 每次容器调用的上限秒数，默认 1500（25 分钟）；CONTAINER_TIMEOUT 环境变量盖它（测试用短值）。
# 兜底不能用 alarm+exec：alarm 跨过 exec 进了 docker CLI，Go runtime 把 SIGALRM 接住不退（2026-12-17 在
# 这台 Mac 上实测：上限 3 秒、内里睡 6 秒，实跑 7 秒 exit 0）。改进程组 kill：perl 自成一组（setpgrp），
# docker 是它的子进程同组；alarm 在 perl 里响，处理函数 SIGKILL 打整组再退 124。
# 代价：SIGKILL 的是 CLI——`docker run --rm` 的容器本体由 dockerd 收尾，内里卡住的命令会继续跑到自然结束。
CAP=${CONTAINER_TIMEOUT:-1500}
# logsetup.py --call spawns the timeout through Python; on Windows Python CreateProcess finds C:\Windows\System32\timeout.exe
# (the cmd builtin) before PATH, so pass the absolute path of the GNU timeout when one exists.
TIMEOUT_CMD=timeout
if command -v timeout >/dev/null 2>&1; then
  TIMEOUT_CMD=$(command -v timeout)
  TIMEOUT_CMD=$(cygpath -w "$TIMEOUT_CMD" 2>/dev/null || echo "$TIMEOUT_CMD")
else
  if command -v gtimeout >/dev/null 2>&1; then
    TIMEOUT_CMD=$(command -v gtimeout)
    TIMEOUT_CMD=$(cygpath -w "$TIMEOUT_CMD" 2>/dev/null || echo "$TIMEOUT_CMD")
    timeout() { gtimeout "$@"; }
  else
    timeout() { local n="$1"; shift; perl -e '
      my $limit = shift @ARGV;
      my $pid = fork();
      die "fork: $!" unless defined $pid;
      if ($pid == 0) { setpgrp(0, 0) or die "setpgrp: $!"; exec(@ARGV) or die "exec: $!"; }
      # 子进程自成一组再 exec（exec 保留组），docker 连同它的子进程都在那一组里；alarm 在 perl 里响，
      # KILL 打子进程的组，perl 自己不在其中，活着退 124。
      $SIG{ALRM} = sub { kill "KILL", -$pid; exit 124 };
      alarm $limit;
      waitpid($pid, 0);
      my $st = $?;
      exit(($st & 127) ? 128 + ($st & 127) : $st >> 8);
    ' "$n" "$@"; }
  fi
fi

usage() {
  sed -n '/^# 在 solostone-dev 容器里执行/,/^set -euo/p' "$0" | sed 's/^# \{0,1\}//' | sed '$d'
}

MODE=tree
LANE=0
WITH=()
while [[ $# -gt 0 ]]; do
  case $1 in
    --lane) LANE=1 ;;
    --fast|--head)
      [[ $MODE == tree ]] || { echo "container: choose one snapshot mode" >&2; exit 2; }
      MODE=${1#--} ;;
    --with)
      if [[ $# -lt 2 || -z $2 ]]; then usage >&2; echo "container: --with needs a file" >&2; exit 2; fi
      WITH+=("$2"); shift ;;
    *) break ;;
  esac
  shift
done
if [[ $# -eq 0 || ( $MODE != head && ${#WITH[@]} -gt 0 ) ]]; then
  usage >&2
  [[ $# -gt 0 ]] && echo "container: --with goes with --head" >&2
  exit 2
fi
# 车道调用的日志名与容器标签：private/logs/container/<UTC戳>-lane.log、solostone-lane=1。标签分开，
# 并行（车道 + 主路）时一方的收尾清扫（run_logged 按标签清遗留容器）才不会误杀另一方的容器。
CALLNAME=call
CALL_LABEL=solostone-call=1
if [[ $LANE == 1 ]]; then CALLNAME=lane; CALL_LABEL=solostone-lane=1; fi

# 镜像/锁/仓库变量、Windows 路径改写、GPU 注入与等锁放锁在 container_common.sh，与 resident.sh 共用同一份。
source "$(dirname "$0")/container_common.sh"

# 一次性容器 --rm 退即删，docker logs 留不住它们：先把转发 sidecar 拉起来（与锁无关），任务日志由此进 docker logs solostone-logs。
ensure_logstream

if [[ $LANE == 1 ]]; then
  # 资源车道锁：不占主锁（常驻持锁时长跑照样并行）。rc.sh 已经拿着时（SOLOSTONE_LANE_PID 指着它）替它
  # 跑、不碰锁；否则自己拿，拿不到（mkdir 失败且 pid 不是 rc.sh 的）就是另一条车道在跑，退 3。
  if mkdir "$LANE_LOCK" 2>/dev/null; then
    echo $$ > "$LANE_LOCK/pid"
    LANE_MINE=1
  elif [[ -n ${SOLOSTONE_LANE_PID:-} && $(cat "$LANE_LOCK/pid" 2>/dev/null || true) == "$SOLOSTONE_LANE_PID" ]]; then
    LANE_MINE=0
  else
    echo "lane: another lane call is running (holder: $(cat "$LANE_LOCK/pid" 2>/dev/null || echo unknown)); go through tools/league/rc.sh" >&2
    exit 3
  fi
  TMP=$(mktemp -d)
  # 锁的收尾（摘 pid、rmdir 重试）在 lock_release；本进程的临时目录自己清。替 rc.sh 拿的锁不归这里放。
  release() { rm -rf "$TMP"; if [[ ${LANE_MINE:-0} == 1 ]]; then lock_release "$LANE_LOCK"; fi; }
else
  lock_acquire container "$LOCK" yes
  TMP=$(mktemp -d)
  # 锁的收尾（摘 pid、rmdir 重试）在 lock_release；本进程的临时目录自己清。
  release() { rm -rf "$TMP"; lock_release "$LOCK"; }
fi
trap release EXIT
# 本地的 dev.sh（不入库）用另一个锁；它在的话也按先来后到（车道不等它——车道就是为了不等）。
OTHER="$ROOT/.superpowers/sdd/2026-12-09-t2-boarlock-playable/.devsh.lock"
if [[ $LANE != 1 && -d "$OTHER" ]]; then
  holder=$(cat "$OTHER/pid" 2>/dev/null || true)
  if [[ -n "$holder" ]] && kill -0 "$holder" 2>/dev/null; then
    echo "container: waiting for dev.sh (pid $holder)" >&2
    while [[ -d "$OTHER" ]] && kill -0 "$(cat "$OTHER/pid" 2>/dev/null || echo 0)" 2>/dev/null; do sleep 10; done
  fi
fi

# 只复用编译缓存。每次解包到一次性容器的空目录，旧卷中的源码和伴生文件不会混入。
export COPYFILE_DISABLE=1
SYNC='set -eo pipefail
mkdir "$SOLOSTONE_DIR"
cd "$SOLOSTONE_DIR"
tar -xf -'

# 每次调用的输出照负责人 2026-12-18/20 的规矩落进统一日志根（private/logs/container/，<UTC戳>-call.log，
# 首行标准头）；tee 在宿主机这边跑，PIPESTATUS 保留 docker run 的退出码（含 timeout 的 124）。fast/head
# 两种模式容器里看不到仓库，日志只能由宿主机侧写——两种模式都走这一条。
run_logged() {
  local name=$1; shift
  local py rc c
  py=$(pick_python)
  # macOS 没有 GNU timeout 时上面定义的是 shell 函数；--call 起子进程，经导出的函数让子 bash 找得到它。
  local wrap=()
  if declare -F timeout >/dev/null 2>&1; then export -f timeout; wrap=(bash -c '"$@"' _); fi
  set +e
  # 日志的格式/路径/收尾全部由 tools/league/logsetup.py --call 负责（标准头、每行 UTC 日期、exit/duration）；stdout 原样保留。
  "$py" -I -B "$ROOT/tools/league/logsetup.py" --call container "$name" -- "${wrap[@]}" "$@"
  rc=$?
  set -e
  # 任务结束不遗留容器：超时或中断时 docker CLI 被杀而容器还活着（--rm 只管容器自己退出），按标签清掉
  # （主路与车道各扫各的标签，并行时互不误杀）。
  for c in $(docker ps -q -f "label=$CALL_LABEL" 2>/dev/null); do docker rm -f "$c" >/dev/null 2>&1 || true; done
  return "$rc"
}

echo "container: mode=$MODE lane=$LANE" >&2
case $MODE in
  tree)
    COMPOSED=$GATED_COMMAND$'\n'"$*"
    # 主路树模式与常驻 exec 共用 /cache/build-src；车道另起 /cache/build-lane-<id>，并行构建不互踩。
    BUILD_CACHE=/cache/build-src
    if [[ $LANE == 1 ]]; then BUILD_CACHE=/cache/build-lane-$ID; fi
    run_logged "$CALLNAME" "$TIMEOUT_CMD" "$CAP" docker run --rm --label "$CALL_LABEL" -v "$ROOT_WIN:/src" -v "$CACHE:/cache" -w /src \
      ${GPU_FLAGS} \
      ${ORT_FLAGS} \
      -e NUGET_PACKAGES=/cache/.nuget/packages -e SOLOSTONE_BUILD_CACHE=$BUILD_CACHE -e SOLOSTONE_REPO=/src "$IMAGE" \
      bash -c "$COMPOSED"
    ;;
  fast)
    git ls-files -co --exclude-standard -z > "$TMP/paths"
    while IFS= read -r -d '' f; do
      if [[ -f $f ]]; then printf '%s\0' "$f"; fi
    done < "$TMP/paths" > "$TMP/solostone-list"
    tar --null --no-recursion --no-xattrs -T "$TMP/solostone-list" -cf "$TMP/tree.tar"
    ;;
  head)
    HEAD_ID=$(git rev-parse HEAD)
    git archive --format=tar "$HEAD_ID" > "$TMP/tree.tar"
    if [[ ${#WITH[@]} -gt 0 ]]; then
      printf '%s\0' "${WITH[@]}" > "$TMP/solostone-touch"
      tar --null --no-recursion --no-xattrs -T "$TMP/solostone-touch" -rf "$TMP/tree.tar"
    fi
    ;;
esac
if [[ $MODE != tree ]]; then
  # 组合成一段脚本再交给 bash -c（先落变量：出错时可转储看真实内容）。
  COMPOSED=$SYNC$'\n'$GATED_COMMAND$'\n'"$*"
  # 车道的构建缓存也另起目录，与主路 --fast 的 build-tree-<id> 并行不互踩。
  BUILD_CACHE=/cache/build-tree-$ID
  if [[ $LANE == 1 ]]; then BUILD_CACHE=/cache/build-tree-lane-$ID; fi
  if [[ $MODE == head ]]; then BUILD_CACHE=$BUILD_CACHE-head; fi
  run_logged "$CALLNAME" "$TIMEOUT_CMD" "$CAP" docker run --rm --label "$CALL_LABEL" -i -v "$CACHE:/cache" \
    ${GPU_FLAGS} \
    ${ORT_FLAGS} \
    -e NUGET_PACKAGES=/cache/.nuget/packages -e SOLOSTONE_DIR=/tmp/solostone-source -e SOLOSTONE_HEAD="${HEAD_ID:-$(git rev-parse HEAD)}" \
    -e SOLOSTONE_BUILD_CACHE=$BUILD_CACHE \
    "$IMAGE" bash -c "$COMPOSED" < "$TMP/tree.tar"
fi
