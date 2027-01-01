#!/usr/bin/env bash
# 各阶段串行运行。训练工具使用现有解释器，搜索使用挂载容器。
set -euo pipefail
usage() { echo './solo gpu-batch private/新目录 [--run 已有训练目录] [--cpu-smoke]'; }
if [[ ${1:-} == --help ]]; then usage; exit 0; fi
if [[ $# == 0 ]]; then usage >&2; exit 2; fi
out=$1; shift
run=
mode=cuda
infer=(--limit 1024)
fit=(--decisions 1536)
games=16
while (( $# )); do
    case "$1" in
        --run) run=${2:?missing run directory}; shift 2 ;;
        --cpu-smoke) mode=cpu; infer=(--batches 1,8,32 --limit 33); fit=(--decisions 64); games=2; shift ;;
        *) usage >&2; exit 2 ;;
    esac
done
[[ $out == private/* && /$out/ != */../* && $out != *\\* ]] || { usage >&2; exit 2; }
if [[ $mode == cpu ]]; then export SOLOSTONE_GPU=0; else export SOLOSTONE_GPU=1; fi
export SOLOSTONE_ORT_DEVICE=$mode
mkdir -p "$(dirname "$out")"
mkdir "$out"
exec > >(tee "$out/console.log") 2>&1
step=preflight
finish() {
    local rc=$?
    if [[ $step != complete && $rc == 0 ]]; then rc=1; fi
    printf '%s exit=%s\n' "$step" "$rc" > "$out/status.txt"
    exit "$rc"
}
trap finish EXIT
benchmark() {
    if [[ $mode == cpu ]]; then set -- "$@" --cpu-smoke; fi
    ./solo "$@"
}
git rev-parse HEAD > "$out/commit.txt"
git status --porcelain > "$out/worktree.txt"
benchmark trainer gpu-preflight
if [[ -z $run ]]; then
    step=prepare
    # fixture 仅用于生成基准局面。新种子 9820500/501、9820643/644 由哈希划到验证侧。
    sample() {
        ./solo sim --policy mcts --strict-pool --mcts-simulations 16 --mcts-wave 4 \
            --model tests/league-tools/data/tiny-evaluator.onnx --deck "$1" --opponent "$2" \
            --games "$3" --seed "$4" --samples-dir "$out/samples"
    }
    sample 3123e8b7505f 114a41aca501 "$games" 9800101
    sample 030dc7aa02ba 88798d3d6382 "$games" 9800201
    sample 3123e8b7505f 114a41aca501 2 9820500
    sample 030dc7aa02ba 88798d3d6382 2 9820643
    run=$out/seed
    ./solo train --samples "$out/samples" --partition data/league/deck-partition-candidate.json \
        --out "$run" --size S --epochs 1 --seed 9800101 --batch 128 --no-tf32 --device "$mode"
fi
step=infer
common=(--model "$run/model" --corpus "$run/corpus.json")
benchmark trainer gpu-infer "${common[@]}" "${infer[@]}" --out "$out/infer"
step=wave
benchmark gpu-wave --model "$run/model.onnx" --deck 3123e8b7505f --opponent 114a41aca501 \
    --seed 9800101 --out "$out/wave"
step=fit
benchmark trainer gpu-fit "${common[@]}" "${fit[@]}" --out "$out/fit"
step=review
./solo trainer gpu-report --run "$out" --out "$out/summary.json"
step=complete
