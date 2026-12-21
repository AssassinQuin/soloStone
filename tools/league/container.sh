#!/usr/bin/env bash

# 在 solostone-dev 容器里执行一条命令（仓库根目录下）。三种跑法：
#
#   bash tools/league/container.sh '<命令>'        挂载盘：整个仓库读写挂到 /src，命令写的文件落回这棵树
#     bash tools/league/container.sh 'python tools/gen_league_facts.py'
#   bash tools/league/container.sh --fast '<命令>'  Linux 卷：先把工作树同步进 /cache/tree-<id>/，在那里跑。编译、proof、模拟器、量具用这种
#     bash tools/league/container.sh --fast 'dotnet build engine/SabberStoneCore/SabberStoneCore.csproj -c Release'
#     bash tools/league/container.sh --fast 'dotnet run -c Release --project tests/league/LeagueProof.csproj -- --card-AV_205-only'
#   bash tools/league/container.sh --head [--with <文件>]... '<命令>'   Linux 卷，内容换成已提交的 HEAD，再叠加上面点名的文件
#     bash tools/league/container.sh --head 'dotnet run -c Release --project tests/league/LeagueProof.csproj'
#
# 长跑（采样、训练轮次）用常驻容器：tools/league/resident.sh 起一个不退出的容器、占着同一把锁（持有人记成 container:<名字>），
# 下面的等锁认这种持有人——看容器在不在，不看进程。
#
# 为什么有 --fast：挂载盘上文件访问慢，空编译 15 秒、改一个卡牌文件重编 24 秒；卷上是 4 秒和 14 秒，同步一次 3 秒，
# 所以「改卡、重编、只跑这张卡的 proof」一轮 20 秒（连同同步和启动），一次调用就够（2026-12-13 量的）。整套 proof 从第 5 步起要几十分钟，
# 当后台命令跑（CONTAINER_TIMEOUT 调大，输出进文件）。
# --fast 带过去的是 git 列得出的文件：已跟踪的，加上未跟踪又没被忽略的，带着没提交的改动；被忽略的目录（private/、
# references/、data/carddb）和命令在卷上写出来的文件都不在这棵树上。要读它们，或者要把生成的文件留在树上，用挂载盘那种。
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
WITH=()
while [[ $# -gt 0 ]]; do
  case $1 in
    --fast|--head) MODE=${1#--} ;;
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

IMAGE=${IMAGE:-solostone-dev}
CACHE=${CACHE:-solostone-work}
ROOT=$(git rev-parse --show-toplevel)
# 锁用主仓库的 git 目录：在工作树（worktree）里跑时 --absolute-git-dir 是 .git/worktrees/<名字>，锁会落到各自的目录下，
# 「同一时间只跑一个」就不成立了（2026-12-13）；主检出里两个路径是同一个。
GIT_DIR=$(git rev-parse --path-format=absolute --git-common-dir)
# 卷上的目录按仓库的路径算名字：每个工作树（worktree）一个，互不覆盖。
ID=$(printf '%s' "$ROOT" | sha1sum | cut -c1-8)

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
    if [[ $waited == 0 ]]; then echo "container: waiting for another container call to finish" >&2; fi
    waited=$((waited + 10))
    # 静默等锁看着像卡死（负责人 2026-12-20：「容器进程都没跑东西了呀」）：每 30 秒报一次还在等、等了多久、谁持锁。
    if (( waited % 30 == 0 )); then
      echo "container: still waiting for the lock after ${waited}s (holder: ${holder:-unknown})" >&2
    fi
    if [[ $waited -ge 1500 ]]; then echo "container: gave up waiting for the lock after 25 minutes" >&2; exit 124; fi
    sleep 10
  done
  echo $$ > "$lock/pid"
}
acquire "$LOCK"
TMP=$(mktemp -d)
release() {
  rm -rf "$TMP"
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

# 容器里同步用的那一段：tar 从标准输入进来（树，加几份清单），解到卷上的目录里，然后接着执行用户的命令。
# 清单都写成 solostone-<名字>，免得和仓库里的文件重名。
SYNC=$(cat <<'EOF'
set -euo pipefail
mkdir -p "$SOLOSTONE_DIR/.sync"
cd "$SOLOSTONE_DIR"
tar -xf -
mv solostone-list .sync/list.new
# 编译只比时间戳，而文件的 mtime 来自宿主机（--head 时是提交时间），和容器的钟不保证一致：这次变过的文件的 mtime
# 一律改成容器的现在，免得刚改的文件看起来不比上一次的产物新，被漏编。
if [[ -f solostone-hostnow ]]; then
  # --fast：上次同步之后在宿主机上改过的，就是比上次的时刻新的那些。只在树的清单里找：整个目录里找会把上一次编译写出的
  # bin/ 和 obj/ 也算进来（它们也比上次的时刻新），一次 touch 给所有文件同一个时间戳，产物就不比刚改的源文件旧，编译于是
  # 被跳过，改过的 proof 没进 dll（2026-12-13，七秒跑完，runner 报 no league proof is named card-BT_025）。
  mv solostone-hostnow .sync/hostnow.new
  if [[ -f .sync/hostnow ]]; then
    # 起点要写在 find 的表达式前面，xargs 只会往后接参数，所以经 sh -c "$@" 传；清单里有、卷上没有的文件（刚删的）跳过，不算错。
    # 改动过的文件 touch 到未来 1 秒：obj/ 里上一次构建（包括失败的那次）留下的同秒时间戳再也压不住源文件，MSBuild 必须重编。
    xargs -0 -r -a .sync/list.new sh -c 'find "$@" -type f -newer .sync/hostnow -print0 2>/dev/null || true' sh | xargs -0 -r touch -d "@$(($(date +%s) + 1))"
  fi
elif [[ -f .sync/head && "$(cat .sync/head)" == "$SOLOSTONE_HEAD" ]]; then
  # --head，HEAD 没变：只有 --with 叠上来的文件是新的。
  xargs -0 -r touch < solostone-touch
else
  xargs -0 -r touch < .sync/list.new
fi
# 上次有、这次没有的文件从卷上去掉，免得还在被编译（工作树里删了，或者 HEAD 里删了）。
# 两份清单先去重：--head --with 一个 HEAD 里也有的文件（改过还没提交的），清单里它出现两次，comm 会把多出来的那一份
# 当成「没了」而从卷上删掉，下一次构建就报这个文件不存在（2026-12-14 两次：LeagueCards.cs、MaskedReveler.cs）。
if [[ -f .sync/list ]]; then
  LC_ALL=C comm -z -23 <(LC_ALL=C sort -z -u .sync/list) <(LC_ALL=C sort -z -u .sync/list.new) | xargs -0 -r rm -f --
fi
mv .sync/list.new .sync/list
[[ ! -e .sync/hostnow.new ]] || mv .sync/hostnow.new .sync/hostnow
rm -f solostone-touch
[[ -z "${SOLOSTONE_HEAD:-}" ]] || printf '%s' "$SOLOSTONE_HEAD" > .sync/head
set +euo pipefail
EOF
)

# 每次调用的输出照负责人 2026-12-18/20 的规矩落进统一日志根（private/logs/container/，<UTC戳>-call.log，
# 首行标准头）；tee 在宿主机这边跑，PIPESTATUS 保留 docker run 的退出码（含 timeout 的 124）。fast/head
# 两种模式容器里看不到仓库，日志只能由宿主机侧写——两种模式都走这一条。
run_logged() {
  local py rc c
  py=${PYTHON:-python3}; command -v "$py" >/dev/null 2>&1 || py=python
  # macOS 没有 GNU timeout 时上面定义的是 shell 函数；--call 起子进程，经导出的函数让子 bash 找得到它。
  local wrap=()
  if declare -F timeout >/dev/null 2>&1; then export -f timeout; wrap=(bash -c '"$@"' _); fi
  set +e
  # 日志的格式/路径/收尾全部由 tools/league/logsetup.py --call 负责（标准头、每行 UTC 日期、exit/duration）；stdout 原样保留。
  "$py" -I -B "$ROOT/tools/league/logsetup.py" --call container call -- "${wrap[@]}" "$@"
  rc=$?
  set -e
  # 任务结束不遗留容器：超时或中断时 docker CLI 被杀而容器还活着（--rm 只管容器自己退出），按标签清掉。
  for c in $(docker ps -q -f label=solostone-call=1 2>/dev/null); do docker rm -f "$c" >/dev/null 2>&1 || true; done
  return "$rc"
}

case $MODE in
  tree)
    # 源内容哈希闸（build_gate.sh，负责人 2026-12-20）：跑之前先把「源与上次构建不一致」的项目强制重编，
    # 杜绝跑旧 dll。SOLOSTONE_NO_GATE=1 跳过；脚本没同步到（--head 且还没提交）时放行不拦。
    COMPOSED="if [ -f tools/league/build_gate.sh ]; then bash tools/league/build_gate.sh; fi && { $*; }"
    run_logged "$TIMEOUT_CMD" "$CAP" docker run --rm --label solostone-call=1 -v "$ROOT_WIN:/src" -v "$CACHE:/cache" -w /src \
      ${SOLOSTONE_GPU:+--gpus all} \
      ${SOLOSTONE_ORT_DEVICE:+-e SOLOSTONE_ORT_DEVICE="$SOLOSTONE_ORT_DEVICE"} \
      ${SOLOSTONE_NO_GATE:+-e SOLOSTONE_NO_GATE="$SOLOSTONE_NO_GATE"} \
      -e NUGET_PACKAGES=/cache/.nuget/packages "$IMAGE" \
      bash -c "$COMPOSED"
    ;;
  fast)
    DIR=/cache/tree-$ID
    git ls-files -co --exclude-standard -z > "$TMP/solostone-list"
    tar --null --no-recursion -T "$TMP/solostone-list" -cf "$TMP/tree.tar"
    # 树都读完之后才建这个空文件：它的 mtime 是这一次同步的宿主机时刻，下一次同步拿它比「哪些文件改过了」。
    : > "$TMP/solostone-hostnow"
    tar -rf "$TMP/tree.tar" -C "$TMP" solostone-list solostone-hostnow
    ;;
  head)
    DIR=/cache/head-$ID
    git ls-tree -r --name-only -z HEAD > "$TMP/solostone-list"
    git archive --format=tar HEAD > "$TMP/tree.tar"
    : > "$TMP/solostone-touch"
    if [[ ${#WITH[@]} -gt 0 ]]; then
      printf '%s\0' "${WITH[@]}" > "$TMP/solostone-touch"
      cat "$TMP/solostone-touch" >> "$TMP/solostone-list"
      tar --null --no-recursion -T "$TMP/solostone-touch" -rf "$TMP/tree.tar"
    fi
    tar -rf "$TMP/tree.tar" -C "$TMP" solostone-list solostone-touch
    ;;
esac
if [[ $MODE != tree ]]; then
  # 组合成一段脚本再交给 bash -c（先落变量：出错时可转储看真实内容）。
  COMPOSED=$SYNC$'\n'"cd $DIR"$'\n'"if [ -f tools/league/build_gate.sh ]; then bash tools/league/build_gate.sh; fi && { $*; }"
  run_logged "$TIMEOUT_CMD" "$CAP" docker run --rm --label solostone-call=1 -i -v "$CACHE:/cache" \
    ${SOLOSTONE_GPU:+--gpus all} \
    ${SOLOSTONE_ORT_DEVICE:+-e SOLOSTONE_ORT_DEVICE="$SOLOSTONE_ORT_DEVICE"} \
    ${SOLOSTONE_NO_GATE:+-e SOLOSTONE_NO_GATE="$SOLOSTONE_NO_GATE"} \
    -e NUGET_PACKAGES=/cache/.nuget/packages -e SOLOSTONE_DIR="$DIR" -e SOLOSTONE_HEAD="$(git rev-parse HEAD)" \
    "$IMAGE" bash -c "$COMPOSED" < "$TMP/tree.tar"
fi
