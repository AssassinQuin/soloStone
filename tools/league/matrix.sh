#!/usr/bin/env bash

# 在容器里分几份并行跑模拟器的 --matrix（说明在 sim/league/Program.cs），把结果收回宿主机的目录，并出胜率表。
#   bash tools/league/matrix.sh <输出目录> <名字> <份数> -- <给模拟器的参数…>
#   bash tools/league/matrix.sh private/exact-run r1 6 -- --matrix <键,…> --vs <键> --games 300 --check
# 产物（都在输出目录里）：
#   <名字>.tsv        每局一行，带一行表头（没打完的一局也是一行，原因在 error 一栏）
#   <名字>.summary    每份的小结、容器里的墙钟时间、核数和内存
#   <名字>-trace/     对局日志，一局一个 .log：每对牌表的前几局和每一局没打完的（--trace-games 改前几局，0 是只留没打完的）
#   <名字>.winrates.md / .tsv   每副牌表对每副牌表（分块）和整张矩阵
# 跑完还在标准输出上打一张卡组对卡组的胜率表（tools/league/winrates.py）。
# 每份一个进程，同在一条容器命令里，占 container.sh 的同一把锁；模拟器先在这里编一次，在卷上的目录里跑（所以用 --fast）。
# 有对局没打完不算这个脚本的失败：那些行在 tsv 里写着原因，这里只报这一趟有没有跑完。
set -euo pipefail

usage() {
  sed -n '/^# 在容器里分几份/,/^set -euo/p' "$0" | sed 's/^# \{0,1\}//' | sed '$d'
}

[[ $# -ge 4 && $4 == -- ]] || { usage >&2; exit 2; }
OUT=$1; NAME=$2; SHARDS=$3
shift 4
ARGS=""
for arg in "$@"; do ARGS="$ARGS $(printf '%q' "$arg")"; done
ROOT=$(git rev-parse --show-toplevel)

# 卷上的一次：编、并行跑、把日志打成一个包，然后把每局的行送到标准输出，小结送到标准错误。
REMOTE=$(cat <<'EOF'
mkdir -p /cache/out/matrix
echo "container: $(nproc) cpus, $(free -m | awk '/^Mem:/ {print $2}') MB memory; $(date '+%F %T') UTC" >&2
dotnet build sim/league/LeagueSim.csproj -c Release 2>&1 | tail -n 4 >&2
rm -rf "/cache/out/matrix/$NAME-trace"
start=$(date +%s)
pids=()
for ((i = 0; i < SHARDS; i++)); do
  dotnet sim/league/bin/Release/net10.0/LeagueSim.dll --shard "$i/$SHARDS" --out "/cache/out/matrix/$NAME-$i.tsv" \
    --trace-dir "/cache/out/matrix/$NAME-trace" "$@" > "/cache/out/matrix/$NAME-$i.summary" 2>&1 &
  pids+=($!)
done
for pid in "${pids[@]}"; do wait "$pid" || true; done
tar -czf "/cache/out/matrix/$NAME-trace.tgz" -C /cache/out/matrix "$NAME-trace"
head -n 1 "/cache/out/matrix/$NAME-0.tsv"
for ((i = 0; i < SHARDS; i++)); do tail -n +2 "/cache/out/matrix/$NAME-$i.tsv"; done
for ((i = 0; i < SHARDS; i++)); do cat "/cache/out/matrix/$NAME-$i.summary"; done >&2
echo "wall $(( $(date +%s) - start )) s with $SHARDS processes at once (build included); $(cat /cache/out/matrix/$NAME-*.tsv | wc -l) lines; $(find "/cache/out/matrix/$NAME-trace" -name '*.log' | wc -l) game logs" >&2
EOF
)

mkdir -p "$OUT"
bash "$ROOT/tools/league/container.sh" --fast "SHARDS=$SHARDS; NAME=$NAME
set -- $ARGS
$REMOTE" > "$OUT/$NAME.tsv" 2> "$OUT/$NAME.summary"

# 日志的包留在卷上，再取一次（--fast 的容器里不挂宿主机的目录）。
bash "$ROOT/tools/league/container.sh" --fast "cat /cache/out/matrix/$NAME-trace.tgz" > "$OUT/$NAME-trace.tgz"
tar -xzf "$OUT/$NAME-trace.tgz" -C "$OUT"
rm -f "$OUT/$NAME-trace.tgz"

"${PYTHON:-python}" -I -B "$ROOT/tools/league/winrates.py" "$OUT/$NAME.tsv" --lists "$OUT/$NAME.winrates.md" --matrix "$OUT/$NAME.winrates.tsv"
