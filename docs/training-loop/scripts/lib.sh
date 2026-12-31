#!/usr/bin/env bash
# 自训练循环的共享库：被 loop/、linepool/、basesample/、deconfound/ 下的发车脚本 source，不独立执行。
# 挂钩点：吃轮次号 N 派生一切路径与种子（loop_init）；锁与状态文件落在 private/train-run/round<N>/。
# source 次序：先 tools/league/container_common.sh 再本库——同名函数 lock_acquire/lock_release 有意
# 覆盖它的容器调用锁（那是 mkdir 锁、给 container.sh/resident.sh 用；这里是循环脚本的文件锁，协议不同）。
# container_common 定义 LOCK/GIT_DIR/ROOT/ID 等全局名（旧脚本的 LOCK 曾被它覆盖导致锁失效），本库
# 及用它的脚本一律绕开这些名字。

LOOP_SCRIPT=${LOOP_SCRIPT:-loop}

# 宿主是 Windows：python 的 stdout 重定向进文件时默认走 GBK，中文统计全成乱码（round-4 脚本头注释
# 全灭就是这么来的）。这里统一压成 UTF-8；容器里本来就 UTF-8，设了也无妨。
export PYTHONIOENCODING=${PYTHONIOENCODING:-utf-8}

# 干跑开关：DRY_RUN=1 时各脚本只打印派生的路径/种子/任务表/配对统计，不碰容器、不写任何文件。
dry_run() { [ "${DRY_RUN:-0}" = "1" ]; }

die() { echo "$LOOP_SCRIPT: $*" >&2; exit 1; }

loop_init() {
  # loop_init <轮次号N>：校验 N 并导出本轮全部派生量。脚本先 cd 到仓库根（容器里是 /src）再调它。
  #   SEED_BASE = 42000 + (N-2)*42000：round-2=42000、round-3=84000、round-4=126000，与
  #   private/train-run/selfplay/round*/ 下样本文件名（games-<种子>-seat1.ls4）的实际种子区间逐轮一致。
  [ -n "${1:-}" ] || die "loop_init 需要轮次号：loop_init <N>"
  case "$1" in '' | *[!0-9]*) die "轮次号必须是整数（收到：$1）" ;; esac
  [ "$1" -ge 2 ] || die "轮次号从 2 起（round-1 是这条链的基底，收到的：$1）"
  [ -d tools/league ] || die "先 cd 到仓库根再 loop_init（容器里是 /src）"
  LOOP_N=$1
  PREV=$((LOOP_N - 1))
  BASELINE=baseline-round$PREV
  SEED_BASE=$((42000 + (LOOP_N - 2) * 42000))
  HOSTD=private/train-run/selfplay/round$LOOP_N        # 宿主视角（相对仓库根；容器 cwd=/src 时同一相对路径也成立）
  D=/src/$HOSTD                                        # 容器视角（发给容器命令串的绝对路径）
  PREV_HOSTD=private/train-run/selfplay/round$PREV
  PREV_D=/src/$PREV_HOSTD
  LOOPDIR=private/train-run/round$LOOP_N               # 锁与状态文件
  STATUS_FILE=$LOOPDIR/status.json
  VOCAB_C=private/train-run/vocab-20261230-cards.txt   # 冻结词表：词表预检与对齐导出共用（批次③后重冻结；引擎现表 dump 实测一致）
  VOCAB_A=private/train-run/vocab-20261230-archs.txt
  PREV_MODEL=$PREV_HOSTD/aligned-20261222.onnx         # 上一代对齐导出：本轮采样当搜索策略
  PREV_PT=$PREV_HOSTD/round$PREV.pt                    # 上一代检查点：本轮 fit 的 --init
  export LOOP_N PREV BASELINE SEED_BASE HOSTD D PREV_HOSTD PREV_D LOOPDIR STATUS_FILE VOCAB_C VOCAB_A PREV_MODEL PREV_PT
}

lock_path() { printf 'private/train-run/round%s/%s-r%s.lock' "$LOOP_N" "$1" "$LOOP_N"; }

lock_acquire() {
  # lock_acquire <名字>：文件锁写本侧 PID——宿主脚本写宿主 PID、容器脚本写容器 PID，kill -0 只在同侧
  # 检查（老 watch 脚本拿宿主 shell 去探容器 PID 就是毛病本体）。陈旧锁：PID 已死即清并报锁龄。
  # Windows 宿主加一道防线：锁的持有者恒为 MSYS bash，kill -0 活但 MSYS ps 看不到该 pid
  # （原生进程复用了号）也算陈旧——2026-12-29 sample-r8 实证（容器侧是 procps，活 pid 必可见，不受影响）。
  local f pid age
  f=$(lock_path "$1")
  if [ -f "$f" ]; then
    pid=$(tr -d '\r\n \t' < "$f" 2>/dev/null)
    age=$(( $(date +%s) - $(stat -c %Y "$f" 2>/dev/null || echo 0) ))
    if [ -n "$pid" ] && kill -0 "$pid" 2>/dev/null && ps -p "$pid" --no-headers -o comm 2>/dev/null | grep -q .; then
      echo "$LOOP_SCRIPT: $1 的锁被 pid $pid 持有（锁龄 ${age}s）——另一个实例在跑" >&2
      return 1
    fi
    echo "$LOOP_SCRIPT: 清掉陈旧锁 $f（pid=${pid:-无}，锁龄 ${age}s）" >&2
    rm -f "$f"
  fi
  echo $$ > "$f"
}

lock_release() {
  # 只摘自己写的锁：pid 对不上不动它，防误删别的实例。
  local f
  f=$(lock_path "$1")
  if [ -f "$f" ] && [ "$(tr -d '\r\n \t' < "$f" 2>/dev/null)" = "$$" ]; then rm -f "$f"; fi
  return 0
}

status_write() {
  # status_write <stage>：一轮回一个状态文件（观察点）；status.sh 读它。失败发现 = 退出码 + 这份文件。
  mkdir -p "$LOOPDIR"
  printf '{"script": "%s", "stage": "%s", "round": %d, "pid": %d, "ts": "%s"}\n' \
    "$LOOP_SCRIPT" "$1" "$LOOP_N" "$$" "$(date -u +%Y-%m-%dT%H:%M:%SZ)" > "$STATUS_FILE"
}

lf_write() {
  # lf_write <宿主路径>：把 CRLF 压成 LF。tasks 表的 CRLF 算术错是多代事故的根（对账、grep 的汇总行
  # 核对都被行尾 \r 暗算过）：写端统一 python，这里再兜一道底。
  local f=$1
  [ -f "$f" ] || return 0
  python -I -B -X utf8 -c 'import sys; p=sys.argv[1]; b=open(p,"rb").read(); w=b.replace(b"\r\n", b"\n"); open(p,"wb").write(w) if w!=b else None' "$f"
}

wave_logs_collect() {
  # wave_logs_collect <marker文件> <份数>：一波刚发的日志 = 比 marker 新的 detach 日志（文件名内嵌
  # UTC 戳，升序=发车顺序，与调用方 BARRIER_PIDS 的 pid 文件顺序对齐）。marker 在发波前 touch。
  # 2026-12-27 改正序：原 sort -r（时间倒序）与发车顺序相反，barrier 的日志↔pid 配对会错位。
  find private/logs/container -name "*-detach.log" -newer "$1" 2>/dev/null | sort | head -$2
}

barrier_wait() {
  # barrier_wait <封顶分钟> <detach日志...>：每 30 秒扫一轮，全部日志出了 logsetup 收尾行（| exit=rc）
  # 才算完——收尾行是任务边界，不探进程、不数 PID。有人 rc≠0 立刻退 1（报日志头里的命令行），不等封顶。
  # 活体探测（2026-12-27）：没出收尾行的日志先验进程——进程没了（detach 被宿主内存挤压静默杀掉，
  # 日志一行不打）就红退，不把尸体当「在跑」耗满封顶（537000 波两臂被杀后空等 240 分钟的事故）。
  # pid 文件两种键法（2026-12-28 四发事故收口）：BARRIER_PID_DIR=目录时按种子键控——发车方在命令串里
  # `echo $$ > <dir>/<seed>.pid` 自写，barrier 从日志头部提 --seed 探同名文件，与日志/pid 排序无关；
  # 否则退位置模式 BARRIER_PIDS="pid文件..."（与日志参数同序， LeagueSim 之外没有 --seed 的 fit 车道用）。
  # 索引必须逐日志前进（四发事故根因：i 只在宽限分支自增，第二个无收尾行日志永远探 pids[0]，健康波被
  # 误 abort）。死亡要连续两轮扫描（~60s）都确认才算——单轮是完成竞态（进程已退、收尾行还没落盘/宿主
  # 挂载可见性滞后），537000 波同秒完工被误判过一次。
  local cap_min=$1 log rc waited=0 running total=$(($# - 1)) i pid res seed probe_rc pidf
  local -a dead=() pids=()
  shift
  res=${BARRIER_RESIDENT:-${RESIDENT_NAME:-solostone-resident}}
  [ -z "${BARRIER_PID_DIR:-}" ] && [ -n "${BARRIER_PIDS:-}" ] && read -r -a pids <<< "$BARRIER_PIDS"
  while :; do
    sleep 30
    waited=$((waited + 30))
    running=0
    i=0
    for log in "$@"; do
      rc=$(grep -oE "\| exit=[0-9]+" "$log" 2>/dev/null | tail -1 | tr -dc 0-9)
      if [ -z "$rc" ]; then
        if [ -n "${BARRIER_PID_DIR:-}" ]; then
          seed=$(grep -m1 -o -- "--seed [0-9]*" "$log" 2>/dev/null | tr -dc 0-9)
          [ -n "$seed" ] && pidf="$BARRIER_PID_DIR/$seed.pid" || pidf=
        elif [ -n "${pids[i]:-}" ]; then
          pidf="${pids[i]}"
        else
          pidf=
        fi
        if [ -n "$pidf" ] && [ -f "$pidf" ]; then
            pid=$(cat "$pidf" 2>/dev/null | tr -dc 0-9)
            probe_rc=9
            if [ -n "$pid" ]; then
              if docker exec "$res" sh -c "kill -0 $pid 2>/dev/null" >/dev/null 2>&1; then probe_rc=0; else probe_rc=$?; fi
            fi
            if [ "$probe_rc" -eq 1 ]; then
              # kill -0 明确报无此进程才计死亡，连续两轮才算——单轮是完成竞态（收尾行落盘/挂载可见滞后）。
              dead[i]=$(( ${dead[i]:-0} + 1 ))
              if [ "${dead[i]}" -ge 2 ]; then
                echo "$LOOP_SCRIPT: detach 进程已死（pid=$pid 连续两轮 kill -0 报无）且日志没有收尾行 → 不空等：$(basename "$log")；尾部：" >&2
                tail -4 "$log" >&2
                return 1
              fi
              echo "  [barrier] pid=$pid 不在了（第 ${dead[i]} 轮）——宽限一轮等收尾行落盘"
              running=$((running + 1))
              i=$((i + 1))
              continue
            fi
            # 探活成功（rc=0）或探针自身失败（rc>=2，docker/容器瞬时错——不反相成死亡：健康任务被误判过
            # 一整波，2026-12-27 15:05/15:26 两波全是这种误判）：都按存活处理并清死亡计数（连续两轮才成立）。
            dead[i]=0
            [ "$probe_rc" -ge 2 ] && echo "  [barrier] 探针 exec 失败（rc=$probe_rc）按存活重测：pid=$pid $(basename "$log")"
        fi
        running=$((running + 1))
      elif [ "$rc" != 0 ]; then
        echo "$LOOP_SCRIPT: 任务失败（exit=$rc）：$(basename "$log")；命令行与尾部：" >&2
        head -1 "$log" >&2
        tail -4 "$log" >&2
        return 1
      fi
      i=$((i + 1))
    done
    echo "  [$((waited / 60))m] 在跑 $running/$total"
    [ "$running" = 0 ] && return 0
    [ "$waited" -lt $((cap_min * 60)) ] || { echo "$LOOP_SCRIPT: 这波超过 $cap_min 分钟没归零，停（不给下一波压上重叠进程）"; return 1; }
  done
}

# ---- 负载闸（负责人 2026-12-24 定 80%，2026-12-27 调 85%：训练的 CPU、GPU 负载都不得超过 85%；内存维与等待留痕 2026-12-26 加）----
# 宿主口径：CPU 与 sample.sh 的自适应并发同一个读数（Win32_Processor.LoadPercentage，全机逻辑处理器的忙碌
# 占比），GPU 取 nvidia-smi 的 utilization.gpu 连采三次取最大值，内存取 Win32_OperatingSystem 物理内存占比。
# 读数取不到记 -1：内存取不到直接放行；CPU/GPU 连续 3 次取不到也按 -1 放行（查询环境坏了不堵死发车，留痕可查）；
# admit 等待期间约每 2 分钟留一行读数——0 输出的等待会被值守/跨会话误判成挂死。
host_load() {
  # host_load：打印 "cpu gpu mem"（整数百分数；取不到的是 -1）。内存是发车闸的一部分（2026-12-26：
  # 任务异常不连坐机器——gate 2 并发 MCTS 曾把宿主内存顶到 86%，CPU/GPU 闸看不见它）。
  local cpu gpu mem i s
  # 每个外部查询都带 timeout：17:12 的 gate 曾在无超时的 CIM 查询上挂 26 分钟（发车卡死在 admit），
  # 取不到就 -1 放行（闸的语义是尽力看，不是阻塞发车）。
  cpu=$(timeout 15 powershell.exe -NoProfile -Command '(Get-CimInstance Win32_Processor).LoadPercentage' 2>/dev/null | tr -d '\r' | head -1)
  [[ "$cpu" =~ ^[0-9]+$ ]] || cpu=-1
  mem=$(timeout 15 powershell.exe -NoProfile -Command 'Get-CimInstance Win32_OperatingSystem | ForEach-Object { [math]::Round(100*($_.TotalVisibleMemorySize - $_.FreePhysicalMemory)/$_.TotalVisibleMemorySize) }' 2>/dev/null | tr -d '\r' | head -1)
  [[ "$mem" =~ ^[0-9]+$ ]] || mem=-1
  gpu=-1
  if command -v nvidia-smi >/dev/null 2>&1; then
    for i in 1 2 3; do
      s=$(timeout 10 nvidia-smi --query-gpu=utilization.gpu --format=csv,noheader,nounits 2>/dev/null | head -1 | tr -d ' \r')
      if [[ "$s" =~ ^[0-9]+$ ]]; then [ "$gpu" -lt 0 ] && gpu=0; gpu=$((gpu > s ? gpu : s)); fi
      sleep 1
    done
  fi
  echo "$cpu $gpu $mem"
}

admit() {
  # admit <份数> [每份CPU=9] [每份GPU=8] [每份内存=10]：再发 <份数> 份任务后，宿主 CPU/GPU/内存预计都留在
  # LOAD_CAP（缺省 85）以内才回 0；超了每 20 秒重测并留一行读数（约每 2 分钟），等满 ADMIT_CAP_MIN（缺省 30）
  # 分钟回 1。线内留 5 个点的余量。
  # SOLOSTONE_ADMIT_SKIP_MEM=1 豁免内存维（2026-12-27：游戏开着时宿主内存 87-90% 恒超线，单 sim 实测
  # 存活得过——取证批等不起 30 分钟封顶空转；豁免只用于单并发轻任务，留痕在 admit 行里）。
  # SOLOSTONE_ADMIT_SKIP_CPU=1 同型豁免 CPU 维（游戏把 CPU 顶在 79-84%，cpu+9>80 恒不过）。
  local n=$1 per_cpu=${2:-9} per_gpu=${3:-8} per_mem=${4:-10} cap=${LOAD_CAP:-85} cap_min=${ADMIT_CAP_MIN:-30} waited=0 missed=0 ok=1 cpu gpu mem
  while :; do
    read -r cpu gpu mem <<< "$(host_load)"
    if [ "${SOLOSTONE_ADMIT_SKIP_MEM:-0}" = 1 ] && [ "$mem" -ge 0 ]; then
      echo "  [admit] 内存维豁免（SOLOSTONE_ADMIT_SKIP_MEM=1，实测 ${mem}%）——单 sim 存活口径"
      mem=-1
    fi
    if [ "${SOLOSTONE_ADMIT_SKIP_CPU:-0}" = 1 ] && [ "$cpu" -ge 0 ]; then
      echo "  [admit] CPU 维豁免（SOLOSTONE_ADMIT_SKIP_CPU=1，实测 ${cpu}%）"
      cpu=-1
    fi
    if [ "$cpu" -ge 0 ] && [ "$gpu" -ge 0 ]; then missed=0; else missed=$((missed + 1)); fi
    [ "$missed" -lt 3 ] || { echo "  [admit] CPU/GPU 读数连续 $missed 次取不到（查询环境异常），按 -1 放行"; cpu=-1; gpu=-1; }
    ok=1
    if [ "$cpu" -ge 0 ] && [ $((cpu + n * per_cpu)) -gt $((cap - 5)) ]; then ok=0; fi
    if [ "$gpu" -ge 0 ] && [ $((gpu + n * per_gpu)) -gt $((cap - 5)) ]; then ok=0; fi
    if [ "$mem" -ge 0 ] && [ $((mem + n * per_mem)) -gt "$cap" ]; then ok=0; fi
    if [ "$ok" = 1 ]; then
      echo "  [admit] 宿主 CPU ${cpu}%+${n}×${per_cpu}、GPU ${gpu}%+${n}×${per_gpu}、内存 ${mem}%+${n}×${per_mem}% 都在 ${cap}% 内，放行"
      return 0
    fi
    if [ "$waited" -ge $((cap_min * 60)) ]; then
      echo "$LOOP_SCRIPT: 等了 ${cap_min} 分钟负载降不到准入线（CPU ${cpu}%、GPU ${gpu}%），停" >&2
      return 1
    fi
    waited=$((waited + 20))
    # 等待留痕：约每 2 分钟一行——0 输出的等待会被值守/跨会话误判成挂死（gate 17:12 事件的教训）
    if [ $((waited % 120)) -eq 0 ]; then
      echo "  [admit] 等待宿主余量 cpu=${cpu}% gpu=${gpu}% mem=${mem}%（已等 $((waited / 60))/${cap_min} 分钟）"
    fi
    sleep 20
  done
}

load_guard() {
  # load_guard：一波发完 45 秒后复测并留一行读数；超了把全局 WAVE 减 1（下一波少发，最少 1 份）。
  local cpu gpu mem cap=${LOAD_CAP:-85}
  sleep 45
  read -r cpu gpu mem <<< "$(host_load)"
  echo "  [load] 宿主 CPU ${cpu}% GPU ${gpu}% 内存 ${mem}%（上限 ${cap}%，WAVE=$WAVE）"
  if { [ "$cpu" -gt "$cap" ] || [ "$gpu" -gt "$cap" ] || { [ "$mem" -ge 0 ] && [ "$mem" -gt "$cap" ]; }; } && [ "$WAVE" -gt 1 ]; then
    WAVE=$((WAVE - 1)); echo "  [load] 超上限：下一波并发 -> $WAVE"
  fi
}

verify_samples() {
  # verify_samples <目录> <期望任务数>：逐文件调 samples.measure（tools/league/train/samples.py）。
  # 截断的文件（没有文件尾）在 measure 里就报错；局数为 0 也算红。文件数 = 2×任务数、全部 measure
  # 干净才过。逐文件全量走头与决定头，不解块；一份一次读进内存，顺序跑。
  python -I -B -X utf8 - "$1" "$2" <<'PY'
import sys
from pathlib import Path
sys.path.insert(0, "tools")
try:
    from league.train.samples import measure
except ImportError as exc:
    print(f"verify_samples: 装不上 samples 模块（{exc}）——在训练 venv 或带 numpy 的 python 里跑")
    sys.exit(2)
directory, expect_tasks = Path(sys.argv[1]), int(sys.argv[2])
files = sorted(directory.glob("*.ls4"))
bad, total_games = 0, 0
for path in files:
    try:
        size = measure(path)
        total_games += size["games"]
        if size["games"] <= 0:
            print(f"  红 {path.name}: measure 数出 0 局")
            bad += 1
    except Exception as exc:
        print(f"  红 {path.name}: {exc}")
        bad += 1
expect = expect_tasks * 2
print(f"verify_samples: {len(files)} 份文件（期望 {expect} = 2×{expect_tasks} 任务），合计 {total_games} 局，红的 {bad} 份")
if bad or len(files) != expect:
    sys.exit(1)
PY
}

# 发波前串行暖一次构建闸：源内容变化后的第一波并发任务会同时在共享构建缓存上全量重编
# （gate 哈希变了各自 --no-incremental 级联整条依赖链），写竞争撞文件锁 MSB3026/MSB4018 全波红。
# 暖场后各任务的闸哈希戳一致、dotnet run 增量 no-op，不再有写竞争（2026-12-24 deconfound 实测）。
warm_build() {
  echo "[warm] 串行暖一次构建闸（源变了就这一次全量）"
  bash tools/league/resident.sh exec 'cd /src && bash tools/league/build_gate.sh' || exit 1
}

# 发车前清上一条失败链留下的在飞模拟：它还开着输出文件的写句柄，重发任务的打开在 Windows
# 挂载上会撞共享锁（表面是 StreamWriter FileNotFound，2026-12-24 deconfound 实测：僵尸 t0-1
# 活着写已断链的文件，重发的 t0-1 创建同名文件直接 ENOENT）。
kill_leftovers() {
  # 模式用字符类破自匹配：检查 shell 自己的 argv 里含模式字面量，pgrep 会连自己一起抓、kill 自杀（首版实测）。
  say=$(bash tools/league/resident.sh exec 'kill $(pgrep -f "bin/LeagueSim/release/LeagueSi[m]") 2>/dev/null; sleep 1; if pgrep -f "bin/LeagueSim/release/LeagueSi[m]" >/dev/null; then echo LEFTOVER_ALIVE; else echo LEFTOVER_CLEAR; fi' | grep -oE "LEFTOVER_(ALIVE|CLEAR)" | tail -1)
  if [ "$say" != "LEFTOVER_CLEAR" ]; then echo "[leftover] 残留 LeagueSim 进程没清掉（$say），停"; exit 1; fi
  echo "[leftover] 无残留"
}

# 波末行数检查失败的单次重试（2026-12-24 实测：同一条命令隔一小时重发就通过——挂载/构建的瞬时毛刺，
# 逐字复现不出来）。重试前清残留进程与半截 tsv，单独重发这一份，等完再数一次；再红才真失败。
retry_task() {  # retry_task <名字> <命令> <期望行数> <tsv 路径> <波 marker> <日志1> <日志2…>
  local name=$1 cmd=$2 want=$3 out=$4 marker=$5; shift 5
  echo "  retry $name（首跑 $want 行差，日志 $*）"
  kill_leftovers || return 1
  rm -f "$out"
  bash tools/league/resident.sh detach "$cmd"
  sleep 3
  mapfile -t rlogs < <(wave_logs_collect "$marker" 1)
  [ "${#rlogs[@]}" = "1" ] || { echo "  retry $name 的日志没找齐，放弃"; return 1; }
  barrier_wait "$WAVE_CAP_MIN" "${rlogs[@]}" || return 1
  local rows; rows=$(awk -F'\t' '$1 != "key1"' "$out" 2>/dev/null | wc -l)
  [ "$rows" = "$want" ] || { echo "  retry $name 仍 $rows/$want 行，放弃"; return 1; }
  echo "  retry $name 过（$rows/$want）"
}

# ---- LeagueSim 发车命令的单一出口 ----
# 各发车点手拼命令串、口径 env 靠「记得」的事故类从构造上封死（Gumbel 继承引擎缺省=开、漏 GPU 落 CPU
# 都是同一类：env 不随 detach 进容器，只能写在命令串里）。口径 env 只在这里定义一次；发车机制（detach、
# 波控、负载闸）不进来，本函数只构造并打印一条命令串。
LEAGUESIM_BIN=/cache/build-src/artifacts/bin/LeagueSim/release/LeagueSim
fire_sim() {
  # fire_sim 键=值 …（命令串打到 stdout）。必选 games= seed= sims= wave= model=<容器路径>；对阵二选一
  # deck=+opponent=（play 采样）或 matrix=<k1[,k2]>（评估，可带 vs=、shard=a/b）；输出二选一 samples_dir=
  # （采样，自动 --sample-seats，seats= 缺省 both）或 out=<tsv 路径>。可选：policy=/opp_policy=（缺 mcts）、
  # model2=、extra=（旗标，插在输出参数前，gate 的 --trace-dir 走这）、tail=（缀在最尾，basesample 的
  # --rollouts 走这）、fp16=/noise=（逐字透传）、record_q=1（显式才带——评估侧不开，采样侧调用方自己写）。
  # gumbel=0|1 缺省 0 且必写：不许不写而继承引擎缺省（缺省是开）；1 只给解混淆的 Gumbel 臂。
  # launcher=bin|dll|run 缺 bin：bin=直跑二进制（linepool/gate/deconfound 口径）、dll=dotnet+.dll（采样
  # 口径，跳过每任务构建检查）、run=dotnet run 全构建检查（ab 口径）。device=cpu 显式才走 CPU；缺省
  # SOLOSTONE_GPU=1 SOLOSTONE_ORT_DEVICE=cuda（container_common 的 GPU 自动判定是 source 时内联、没有
  # 现成函数可接，这里不重复探测）。模型按宿主视角校验（剥 /src/ 前缀），不在就停。
  # 可选键传空串=未传；调用点一律写整词引号 key="${VAR:-}"，不写 ${VAR:+…} 条件词——本机 Git Bash 5.3
  # 在命令替换里对引号条件词的空值会产出一个裸空词（实测），打到本函数的 键=值 校验上就是硬错。
  local kv k v cmd="" env=""
  local games="" seed="" sims="" wave="" model="" model2=""
  local deck="" opponent="" matrix="" vs="" shard=""
  local samples_dir="" seats="both" out="" policy="mcts" opp_policy="mcts"
  local extra="" tail="" fp16="" noise="" record_q="" gumbel="" launcher="bin" device=""
  for kv in "$@"; do
    case $kv in *=*) ;; *) die "fire_sim：参数必须是 键=值（收到：$kv）" ;; esac
    k=${kv%%=*} v=${kv#*=}
    case $k in
      games|seed|sims|wave|model|model2|deck|opponent|matrix|vs|shard|samples_dir|seats|out|policy|opp_policy|extra|tail|fp16|noise|record_q|gumbel|launcher|device) ;;
      *) die "fire_sim：不认识的键 $k（$kv）" ;;
    esac
    case $k in
      games) games=$v ;; seed) seed=$v ;; sims) sims=$v ;; wave) wave=$v ;;
      model) model=$v ;; model2) model2=$v ;; deck) deck=$v ;; opponent) opponent=$v ;;
      matrix) matrix=$v ;; vs) vs=$v ;; shard) shard=$v ;; samples_dir) samples_dir=$v ;;
      seats) seats=$v ;; out) out=$v ;; policy) policy=$v ;; opp_policy) opp_policy=$v ;;
      extra) extra=$v ;; tail) tail=$v ;; fp16) fp16=$v ;; noise) noise=$v ;; record_q) record_q=$v ;;
      gumbel) gumbel=$v ;; launcher) launcher=$v ;; device) device=$v ;;
    esac
  done
  for k in games seed sims wave model; do
    [ -n "${!k}" ] || die "fire_sim：缺必选参数 $k="
  done
  { [ -n "$deck" ] && [ -z "$matrix" ]; } || { [ -z "$deck" ] && [ -n "$matrix" ]; } || die "fire_sim：对阵二选一 deck+opponent 或 matrix"
  [ -z "$deck" ] || [ -n "$opponent" ] || die "fire_sim：deck= 要配 opponent="
  { [ -n "$samples_dir" ] && [ -z "$out" ]; } || { [ -z "$samples_dir" ] && [ -n "$out" ]; } || die "fire_sim：输出二选一 samples_dir= 或 out="
  [ -z "$vs$shard" ] || [ -n "$matrix" ] || die "fire_sim：vs=/shard= 只在 matrix= 模式有义"
  [ -z "$record_q" ] || [ "$record_q" = 1 ] || die "fire_sim：record_q 只认 1（收到：$record_q）"
  case $gumbel in "") gumbel=0 ;; 0|1) ;; *) die "fire_sim：gumbel 只认 0|1（收到：$gumbel）" ;; esac
  case $launcher in bin|dll|run) ;; *) die "fire_sim：launcher 只认 bin|dll|run（收到：$launcher）" ;; esac
  for v in "$model" "${model2:-}"; do
    [ -n "$v" ] || continue
    if [ ! -f "${v#/src/}" ] && [ ! -f "$v" ]; then die "fire_sim：模型文件不在：$v"; fi
  done
  # env 前缀定序：FP16、NOISE 是既有采样模板的透传段，口径三件（GUMBEL/RECORD_Q/GPU）随后——既有命令串
  # 里已有的 token 顺序不动，新增只表现为插入。
  [ -z "$fp16" ] || env+="SOLOSTONE_ORT_FP16=$fp16 "
  [ -z "$noise" ] || env+="SOLOSTONE_ROOT_NOISE=$noise "
  env+="SOLOSTONE_GUMBEL=$gumbel "
  [ "$record_q" = 1 ] && env+="SOLOSTONE_RECORD_Q=1 "
  [ "$device" = cpu ] || env+="SOLOSTONE_GPU=1 SOLOSTONE_ORT_DEVICE=${device:-cuda} "
  case $launcher in
    bin) cmd+="$LEAGUESIM_BIN" ;;
    dll) cmd+="dotnet $LEAGUESIM_BIN.dll" ;;
    run) cmd+="dotnet run -c Release --project sim/league/LeagueSim.csproj --" ;;
  esac
  # 参数序钉死与各脚本既有命令串一致：matrix 三件在 --games 前，deck/opponent 在 --seed 后。
  if [ -n "$matrix" ]; then
    cmd+=" --matrix $matrix"
    [ -z "$vs" ] || cmd+=" --vs $vs"
    [ -z "$shard" ] || cmd+=" --shard $shard"
  fi
  cmd+=" --games $games --seed $seed"
  if [ -n "$deck" ]; then
    # deck/opponent 是带空格的原型名：值两端写死双引号进命令串（容器侧 bash 分词时当一个词）。
    cmd+=" --deck \"$deck\" --opponent \"$opponent\""
  fi
  cmd+=" --policy $policy --opponent-policy $opp_policy --model $model"
  [ -z "$model2" ] || cmd+=" --model2 $model2"
  cmd+=" --mcts-simulations $sims --mcts-wave $wave"
  [ -z "$extra" ] || cmd+=" $extra"
  if [ -n "$samples_dir" ]; then cmd+=" --samples-dir $samples_dir --sample-seats $seats"; else cmd+=" --out $out"; fi
  [ -z "$tail" ] || cmd+=" $tail"
  printf '%s\n' "$env$cmd"
}
