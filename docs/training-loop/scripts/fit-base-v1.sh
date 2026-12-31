#!/usr/bin/env bash
# base-v1 三层混合 fit（RESUME-round8 步骤 5）：B 层 arm1（RecordQ 纯赢家）+ A 层蒸馏（镜像+池）+ C 层历史干净集
# （stage-c-layer.sh 改名硬链的 round3/4/5 并集 1104 份，r6+r7 的 gumbel=1 污染份弃用）。配方 = fit 判定收口的
# 赢家参数：--init round5.pt、LR=1e-4（1e-4 全面优于 3e-4）、arm1 同参（40/512/patience5/M/v2/route=0/unimpl 0.5）、
# λ 混合 0.5（adv-lambda-ab 判定过线，证据 expert-lines/lambda-result.txt；INIT 自此由调用方传 fit-base-v1-lambda05）；
# 空费降权挂 --waste-manifest（mana_waste.py 的 solostone-mana-waste/1，阈值 30 因子 0.25，flagged 415/7120=5.8%）。
# 容器跑（同 fit-arms.sh 的路）；日志 private/logs/train/<UTC戳>-fit-base-v1.log。
#
# 用法：bash tools/league/resident.sh exec 'bash /src/private/train-run/basesample/fit-base-v1.sh'
#       DRY_RUN=1 bash private/train-run/basesample/fit-base-v1.sh
set -u
if [ -d /src/tools ]; then cd /src || exit 1; else cd "$(git rev-parse --show-toplevel)" || exit 1; fi

BASE=private/train-run/basesample
INIT=${INIT:-private/train-run/selfplay/round5/round5.pt}
PY=${PY:-/cache/venv-train-linux/bin/python}
LOGPY=${LOGPY:-python}
EPOCHS=${EPOCHS:-40}
BATCH=${BATCH:-512}
LR=${LR:-1e-4}
PATIENCE=${PATIENCE:-5}
UNIMPL_WEIGHT=${UNIMPL_WEIGHT:-0.5}
UNFINISHED_WEIGHT=${UNFINISHED_WEIGHT:-1.0}   # 准入闸：没打完的局降权（1=关，配方默认不变）
VALUE_LAMBDA=${VALUE_LAMBDA:-0.5}             # 价值目标 λ 混合（--value-lambda；0.5=配方缺省=终局两热与搜索根值各半，1=关，显式设 1 复现 λ 关臂）
WEIGHTS=${WEIGHTS:-route=0}
HEADS=${HEADS:-v2}
SIZE=${SIZE:-M}
SEED=${SEED:-1}
MANIFEST=${MANIFEST:-$BASE/distill/waste-manifest.json}
WASTE_FACTOR=${WASTE_FACTOR:-0.25}
EXTRA_DIRS=${EXTRA_DIRS:-"$BASE/distill/mirror $BASE/distill/pool private/train-run/selfplay/c-layer-fit"}
SELECT=${SELECT:-pooled}          # 选模口径（agreement=行为头一致率，交付 behavior 头仍在爬的权重）
TAG=${TAG:-}                      # 产物名后缀：TAG=agr → fit-base-v1-agr/（不覆盖既有 base-v1）

export SOLOSTONE_GUMBEL=0

die() { echo "fit-base-v1: $*" >&2; exit 2; }

if [ "${DRY_RUN:-0}" != 1 ]; then
  [ -f "$PY" ] || die "训练 python 不在：$PY（真发车走 resident.sh exec，宿主干跑用 DRY_RUN=1）"
fi
"$LOGPY" -I -c "import sys; sys.exit(0 if sys.version_info >= (3, 10) else 1)" 2>/dev/null \
  || LOGPY=$PY
[ -f "$INIT" ] || die "--init 检查点不在：$INIT"
[ -f "$MANIFEST" ] || die "空费 manifest 不在：$MANIFEST（先跑 mana_waste.py 生成）"
n=$(ls "$BASE/arm1"/*.ls4 2>/dev/null | wc -l)
[ "$n" -gt 0 ] || die "$BASE/arm1 没有 .ls4 样本"
echo "样本：arm1 $n 份；extra：$EXTRA_DIRS"
for d in $EXTRA_DIRS; do
  m=$(ls "$d"/*.ls4 2>/dev/null | wc -l)
  [ "$m" -gt 0 ] || die "extra 目录没有样本：$d"
  echo "  $d：$m 份"
done

declare -a COMMON=(--heads "$HEADS" --size "$SIZE" --epochs "$EPOCHS" --batch "$BATCH" --lr "$LR"
                   --patience "$PATIENCE" --seed "$SEED" --unimplemented-weight "$UNIMPL_WEIGHT"
                   --no-prefetch --init "$INIT" --select "$SELECT"
                   --waste-manifest "$MANIFEST" --waste-factor "$WASTE_FACTOR")
declare -a W=()
[ -n "$WEIGHTS" ] && W+=(--weights "$WEIGHTS")   # 先拼 --weights，再追加其他旗标——原顺序会被这里整组覆写、静默吞掉 --unfinished-weight（r8-fit 实录）
if [ "$UNFINISHED_WEIGHT" != "1.0" ]; then W+=(--unfinished-weight "$UNFINISHED_WEIGHT"); fi
if [ "$VALUE_LAMBDA" != "1.0" ]; then W+=(--value-lambda "$VALUE_LAMBDA"); fi
OUT=$BASE/fit-base-v1$([ -n "$TAG" ] && echo "-$TAG")/base-v1$([ -n "$TAG" ] && echo "-$TAG")

# shellcheck disable=SC2086
declare -a CMD=("$PY" -I -B -X utf8 tools/train_league.py fit --samples "$BASE/arm1" --extra $EXTRA_DIRS \
                 --out "$OUT" ${W[@]+"${W[@]}"} "${COMMON[@]}")
declare -a RUN=("$LOGPY" -I -B tools/league/logsetup.py --call train fit-base-v1 -- "${CMD[@]}")

echo "init=$INIT  python=$PY  超参：heads=$HEADS size=$SIZE epochs=$EPOCHS batch=$BATCH lr=$LR patience=$PATIENCE seed=$SEED unimpl=$UNIMPL_WEIGHT unfinished=$UNFINISHED_WEIGHT value_lambda=$VALUE_LAMBDA weights=${WEIGHTS:-无} waste=$MANIFEST@$WASTE_FACTOR no-prefetch GUMBEL=0"

if [ "${DRY_RUN:-0}" = 1 ]; then
  echo "[DRY] $(printf '%q ' "${RUN[@]}")"
  echo "[DRY] 产物：$OUT.{pt,onnx,json}"
  exit 0
fi

"$PY" -I -c "import torch" 2>/dev/null \
  || die "$PY 缺 torch：venv 破了就重建（private/train-venv 播种路见 AGENTS.md）"
"$PY" -I -c "import torch; assert torch.cuda.is_available()" 2>/dev/null \
  || echo "警告：$PY 的 torch 不可用 cuda，fit 将走 CPU（慢数倍）"

mkdir -p "$(dirname "$OUT")"
echo "===== 发车：base-v1 三层混合（select=$SELECT，日志 private/logs/train/）====="
"${RUN[@]}"; RC=$?
[ "$RC" -eq 0 ] || die "base-v1 fit FAILED rc=$RC → 看 private/logs/train/ 最新 fit-base-v1.log"

echo "===== base-v1 RESULT 摘要 ====="
"$LOGPY" -I -B -X utf8 - "$OUT.json" <<'PY'
import json, sys
r = json.load(open(sys.argv[1], encoding="utf-8"))
keep = ["records", "decisions", "epochs_trained", "best_epoch", "holdout_brier", "holdout_logloss", "elapsed_sec"]
print(json.dumps({k: r.get(k) for k in keep if k in r}, ensure_ascii=False))
PY
echo "fit-base-v1 完成 rc=$RC（判读：select=$SELECT——agreement 口径看 best epoch 是否后移、agr 是否 >0.726；首测=同基 gate+三数+OTK 探针）"
