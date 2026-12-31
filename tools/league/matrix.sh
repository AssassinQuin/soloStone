#!/usr/bin/env bash
# ./solo matrix 在挂载容器内调用。每个任务独占新目录，任一分片失败都不生成汇总。
set -euo pipefail
[[ $# -ge 2 ]] || { echo 'usage: ./solo matrix DIR KEY,KEY [--shards N] [sim options]' >&2; exit 2; }
out=$1
keys=$2
shift 2
shards=1
args=()
while (( $# )); do
  case $1 in
    --shards)
      [[ ${2:-} =~ ^[1-9][0-9]*$ ]] || { echo 'expected a positive shard count' >&2; exit 2; }
      shards=$2; shift 2 ;;
    --out|--matrix|--shard|--trace-dir) echo "matrix controls $1" >&2; exit 2 ;;
    *) args+=("$1"); shift ;;
  esac
done

mkdir -p -- "$(dirname -- "$out")"
mkdir -- "$out"
pids=()
for ((i=0; i<shards; i++)); do
  dotnet "$SOLOSTONE_BUILD_CACHE/artifacts/bin/LeagueSim/release/LeagueSim.dll" \
    --matrix "$keys" --shard "$i/$shards" --out "$out/$i.tsv" --trace-dir "$out/trace/$i" \
    "${args[@]}" >"$out/$i.summary" 2>&1 &
  pids+=($!)
done
failed=0
for i in "${!pids[@]}"; do
  if ! wait "${pids[i]}"; then
    tail -10 "$out/$i.summary" >&2
    failed=1
  fi
done
(( failed == 0 )) || exit 1
for ((i=0; i<shards; i++)); do
  [[ -s "$out/$i.tsv" ]] || { echo "missing shard $i" >&2; exit 1; }
done
awk 'FNR == 1 && NR != 1 {next} {print}' "$out"/[0-9]*.tsv >"$out/games.tsv"
python3 -I -B tools/league/winrates.py "$out/games.tsv" --lists "$out/lists.md" --matrix "$out/winrates.tsv"
