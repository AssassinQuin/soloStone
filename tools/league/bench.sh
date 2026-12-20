#!/usr/bin/env bash
# 基准量具(设计 docs/superpowers/specs/2026-12-19-optimization-slimming-invariants-design.md 的 S0 / M0):
# 固定的 20 局(单独占 GPU)+ 1、3、5、6 个进程并发各打一轮 + 一局跑到一半时的内存映射分区。
# 在常驻容器里跑(要看得见 private/ 里的模型; 容器得是 SOLOSTONE_GPU=1 bash tools/league/resident.sh start 起的):
#   bash tools/league/resident.sh exec 'bash tools/league/bench.sh [模型文件]'
# 默认模型是第 1 轮的对齐导出。每个阶段的输出都落在 private/bench/<时刻>/ 下(这里只打摘要行)。
# 局集固定: 暗影牧对野猪术各自主版本牌表, mcts 64 模拟、波 32, 种子 60001 起, 先手逐局交替。局集和参数不改, 改了就不是同一把尺子。
set -euo pipefail
cd "$(dirname "$0")/../.."
MODEL=${1:-/src/private/train-run/selfplay/round1/aligned.onnx}
export SOLOSTONE_GPU=1 SOLOSTONE_ORT_DEVICE=cuda
STAMP=$(date -u +%Y%m%dT%H%M%SZ)
OUT=private/bench/$STAMP
mkdir -p "$OUT"
SIM=(dotnet run -c Release --project sim/league/LeagueSim.csproj --no-build --)
COMMON=(--deck 953d43b55ac7 --opponent 067cbecd0b99 --policy mcts --opponent-policy mcts
        --model "$MODEL" --model2 "$MODEL" --mcts-simulations 64 --mcts-wave 32)
echo "bench $STAMP: model $MODEL" | tee "$OUT/summary.txt"

# 阶段 1: 固定 20 局, 单独占 GPU。开跑 45 秒后看一眼 /proc/<pid>/smaps(按映射类型汇总常驻内存)。
echo "stage 1: 20 games alone" | tee -a "$OUT/summary.txt"
"${SIM[@]}" "${COMMON[@]}" --games 20 --seed 60001 > "$OUT/solo-20.log" 2>&1 &
pid=$!
sleep 45
{
  echo "pid $pid"
  grep -E '^(Rss|Pss|Private_Dirty|Swap):' "/proc/$pid/smaps_rollup" 2>/dev/null || echo "(no smaps_rollup)"
  echo "-- resident memory by mapping (MB) --"
  awk '/^[0-9a-f]+-[0-9a-f]+ /{p=$6; if(p=="")k="[anon]"; else if(p ~ /nvidia|cuda/)k="[nvidia/cuda]"; else if(p ~ /^\[heap\]/)k="[heap]"; else if(p ~ /^\[/)k="[other named]"; else k="[files]"} /^Rss:/{rss[k]+=$2} END{for(k in rss) printf "%8.1f  %s\n", rss[k]/1024, k}' "/proc/$pid/smaps" 2>/dev/null | sort -rn | head -12
} > "$OUT/smaps.txt" 2>&1
wait "$pid" || echo "(the solo run exited non-zero: some game did not finish)" | tee -a "$OUT/summary.txt"
grep -E '^(finished|time |mcts:|memory|at this rate)' "$OUT/solo-20.log" | tee -a "$OUT/summary.txt"
echo "memory by mapping: $OUT/smaps.txt" | tee -a "$OUT/summary.txt"

# 阶段 2: 并发扫描。K 个进程各打 12 局(同一个对阵、种子错开), 量墙钟 -> 每分钟多少局。
for K in 1 3 5 6; do
  start=$(date +%s)
  for i in $(seq 1 "$K"); do
    "${SIM[@]}" "${COMMON[@]}" --games 12 --seed $((61000 + i * 100)) > "$OUT/conc-$K-$i.log" 2>&1 &
  done
  wait
  took=$(( $(date +%s) - start ))
  echo "stage 2: concurrency $K: $((K * 12)) games in $took s = $(awk -v g=$((K * 12)) -v s="$took" 'BEGIN{printf "%.1f", g * 60 / s}') games per minute" | tee -a "$OUT/summary.txt"
done
echo "logs: $OUT" | tee -a "$OUT/summary.txt"
