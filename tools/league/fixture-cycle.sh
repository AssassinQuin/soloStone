#!/usr/bin/env bash

# 词表 → 夹具 → 五条词表敏感 proof 一条龙（负责人 2026-12-20：机械交互脚本化）。
# 注册表一动（新卡/别名/池行），这条跑一遍就回绿，不再手搓 dump→fixture×2→逐条跑。
# 用法: bash tools/league/fixture-cycle.sh [词表前缀]     # 默认 private/train-run/vocab-<今日>
set -euo pipefail
ROOT=$(git rev-parse --show-toplevel)
PREFIX=${1:-private/train-run/vocab-$(date -u +%Y%m%d)}
PY=private/venv-train/Scripts/python.exe     # 训练 venv（有 onnx；Windows 布局）
[[ -x "$ROOT/$PY" ]] || PY=private/train-venv/bin/python   # 容器侧布局兜底

cd "$ROOT"
echo "== dump-vocab ($PREFIX)"
COPYFILE_DISABLE=1 bash tools/league/container.sh 'cd /src && dotnet run -c Release --no-build --project sim/league/LeagueSim.csproj -- --dump-vocab '"$PREFIX"' 2>&1 | tail -1' || exit 1

echo "== fixtures (tiny-evaluator, tiny-policy)"
"$PY" tools/league/train/fixture.py tests/league-tools/data/tiny-evaluator.onnx \
  --card-vocab "$PREFIX-cards.txt" --arch-vocab "$PREFIX-archs.txt" | tail -1
"$PY" tools/league/train/fixture.py tests/league-tools/data/tiny-policy.onnx \
  --card-vocab "$PREFIX-cards.txt" --arch-vocab "$PREFIX-archs.txt" | tail -1

echo "== the five vocab-sensitive proofs"
bash tools/league/proof-run.sh --fast game-log league-advise league-evaluator league-neural-policy league-search
