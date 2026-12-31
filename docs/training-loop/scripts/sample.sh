#!/usr/bin/env bash
# 自博弈采样（参数化，吃轮次号派生一切）：bash private/train-run/loop/sample.sh --round N    （DRY_RUN=1 只打印）
# 发车协议：主会话用 run_in_background 发本脚本——内部命令前台（脚本退出即任务完成，原生通知）；
#   失败发现 = 退出码 + private/train-run/round<N>/status.json；不设任何轮询 watcher（watch-*.sh 的教训）。
# 任务表 selfplay/round<N>/tasks-r<N>.tsv（TAG|DECK|OPP|局数），已有就沿用（续采一致），没有才生成。
#   配对 = 同目录 pairs.py 的全池轮换（两套采样脚本合并后的唯一生成器）：候选对 = 可玩且 share_all>0 的
#   原型的全部无序对（含镜像），权重 ∝ share(A)×share(B)，镜像自然 share²；按权重的系统抽样（随机排序 +
#   随机起点，总局数/GPP 个等距点各落一对，同对落几点就几倍）；尾部保底每原型 FLOOR 局（保底伙伴按占比
#   加权、不放回地抽，share-0 的原型由此进数据），补的局从头部对里扣。随机数全部来自轮次种子 SEED_BASE：
#   同一轮重跑同一张表，换一轮另一个子集，多轮轮转覆盖原型池的大部配对（星形防护：
#   tests/league-tools/test_scripts.py 在干跑产物上闸任一座位份额 ≤25%）。GPP/FLOOR env 可调（默认
#   30/30，都是 3 的倍数；改了就是另一张配对表，同一轮内别改）。
# 种子：SEED_BASE + (行号-1)×1000；SEED_BASE = 42000 + (N-2)*42000（round-2=42000、round-3=84000、
#   round-4=126000，与既有轮次样本文件名的实际种子区间一致）。搜索档位 env 可调（MCTS_SIMS/MCTS_WAVE，
#   默认 64/32 沿用既有口径）。样本不带 rollout 标签（每批 0.7 个 win_now/lose_soon 被审计判为噪声，
#   采样命令不再带 --rollouts）。本地卡组对位在 pairs.py 的配对面上：data/league/local-deck-manifest.json
#   （Decks.log 提取的真清单，local-deck-approx 近似清单已标 superseded）里 valid 且已并池的副，各加
#   野猪术对本地、本地镜像两对，LOCAL_GAMES 局（env 可调，默认 30，3 的倍数），局数从 TOTAL 预算里扣；
#   本地行排在任务表尾部，行号（种子）映射不受原型块影响；副没并进 meta（fold 没跑或被整池重建冲掉）
#   时 pairs.py 告警并跳过，不硬凑。
# 调度：3 并发一波（21 路并发碾碎 6 核的教训）；波内屏障以 detach 日志的 logsetup 收尾行为任务边界
#   （不探进程、不数 PID），有人 rc≠0 立刻停；波封顶 240 分钟。逐任务核对汇总行 finished <G> of <G>;。
# 完成判据（流式样本，开局即建文件，数文件不算完成）：全部汇总行齐 + .ls4 数 = 2×任务数 +
#   verify_samples（逐文件 measure，截断即红）。模型 = selfplay/round<N-1>/aligned-20261222.onnx；
#   开跑前词表预检（dump-vocab 对冻结词表 diff，漂了就停）。
# 锁与状态：private/train-run/round<N>/sample-r<N>.lock（lib.sh 的 lock_acquire 文件锁，锁名带轮次；
#   不定义 LOCK 变量——container_common.sh 会把 LOCK 覆盖成容器锁，EXIT 时会把容器锁删掉）；
#   status.json 每阶段一写（status.sh 读）。
# 进度随时看：bash private/train-run/loop/status.sh --round N
set -u
cd "$(git rev-parse --show-toplevel)" || exit 1
PY=$(command -v python || command -v python3)   # 容器里只有 python3；宿主脚本统一从这里取解释器
# 复核欠账闸（2026-12-25 防再欠机制）：review-queue.json 非空拦采样发车——卡表欠账先清完再烧 GPU。
# SOLOSTONE_REVIEW_DEBT_OK=1 显式豁免（欠账不阻塞采样时用，比如欠的是无关卡）。
if [ "${SOLOSTONE_REVIEW_DEBT_OK:-0}" != "1" ] && [ -s facts/league/review-queue.json ]; then
  debt=$("$PY" -I -B -c "import json;print(len(json.load(open('facts/league/review-queue.json', encoding='utf-8')).get('cards',[])))" 2>/dev/null || echo "?")
  if [ "$debt" != "0" ]; then
    echo "采样发车被闸：复核欠账 $debt 张（facts/league/review-queue.json）。清完清单或 SOLOSTONE_REVIEW_DEBT_OK=1 豁免。" >&2
    exit 3
  fi
fi
LOOP_SCRIPT=sample
source tools/league/container_common.sh
source private/train-run/loop/lib.sh

ROUND=0
while [ $# -gt 0 ]; do
  case "$1" in
    --round) ROUND=${2:-0}; shift 2 ;;
    *) die "不认识的参数：$1（用法：sample.sh --round N）" ;;
  esac
done
loop_init "$ROUND"

TASKS=$HOSTD/tasks-r$LOOP_N.tsv
TASKS_FALLBACK=$HOSTD/tasks.tsv      # 旧表名（历史轮）；生成器只认新名，旧表仅作提示
PAIRS_TOOL=private/train-run/loop/pairs.py
META=data/league/wild-meta-2026-12.json
STAMP_FILE=$HOSTD/sampling.stamp
WAVE_MARKER=$HOSTD/.wave.stamp
TOTAL_GAMES=4200
GPP=${GPP:-30}                       # 每个抽样点的局数（3 的倍数）
FLOOR=${FLOOR:-30}                   # 尾部保底：每可玩原型参与轮换的局数下限
PREV_TABLE=$PREV_HOSTD/tasks.tsv     # 上一轮的表，只用来报配对集重合度（缺了 pairs.py 自己跳过）
WAVE=5                               # 一波并发数（3→5：6 核 12 线程实测 3 波负载 74%，5 波吃满余量）
WAVE_CAP_MIN=240
MCTS_SIMS=${MCTS_SIMS:-64}
MCTS_WAVE=${MCTS_WAVE:-32}
LOG=$HOSTD/sample.log

echo "== round-$LOOP_N 采样（seed 基 $SEED_BASE；上一代模型 $PREV_MODEL）=="
if dry_run; then
  echo "[DRY] SEED_BASE=$SEED_BASE（= 42000 + ($LOOP_N-2)*42000）；任务种子 = SEED_BASE + (行号-1)×1000"
  echo "[DRY] 数据目录 $HOSTD（容器视角 $D）；任务表 $TASKS"
  echo "[DRY] 采样模型 $PREV_MODEL：$([ -f "$PREV_MODEL" ] && echo 在 || echo 不在)"
  echo "[DRY] 冻结词表 $VOCAB_C：$([ -f "$VOCAB_C" ] && echo 在 || echo 缺) / $VOCAB_A：$([ -f "$VOCAB_A" ] && echo 在 || echo 缺)"
  echo "[DRY] 上一轮任务表（配对重合度用）$PREV_TABLE：$([ -f "$PREV_TABLE" ] && echo 在 || echo 缺)"
  echo "[DRY] 总局数 $TOTAL_GAMES，GPP=$GPP FLOOR=$FLOOR，每任务 2 份样本（seat1/seat2）；$WAVE 并发一波，波封顶 $WAVE_CAP_MIN 分钟；MCTS $MCTS_SIMS/$MCTS_WAVE"
  echo "[DRY] 任务表生成（pairs.py，out=- 只打印，不落盘）："
  "$PY" -I -B -X utf8 "$PAIRS_TOOL" "$META" "$TOTAL_GAMES" "$GPP" "$FLOOR" "$SEED_BASE" "-" "$PREV_TABLE"
  echo "[DRY] 结束（不落盘、不碰容器）"
  exit 0
fi

mkdir -p "$HOSTD" "$LOOPDIR"
if ! lock_acquire sample; then exit 1; fi
trap 'lock_release sample' EXIT
: > "$LOG"
{
  status_write "sample-start"
  echo "===== round-$LOOP_N sampling ====="
  echo "锁 $(lock_path sample)；任务表 $TASKS；总预算 $TOTAL_GAMES 局；GPP=$GPP FLOOR=$FLOOR"

  # 任务清单：已有沿用（续采一致）；没有才按轮次种子生成，写完压成 LF（CRLF 是多代事故的根）。
  if [ -s "$TASKS" ]; then
    echo "任务表已在，沿用：$TASKS"
  else
    echo "生成任务表：$TASKS（轮次种子 $SEED_BASE 驱动的全池轮换）"
    "$PY" -I -B -X utf8 "$PAIRS_TOOL" "$META" "$TOTAL_GAMES" "$GPP" "$FLOOR" "$SEED_BASE" "$TASKS" "$PREV_TABLE" || exit 1
    lf_write "$TASKS"
    echo "  任务表 $(wc -l < "$TASKS") 行；旧表（如还在）$TASKS_FALLBACK 不再使用"
  fi
  [ -s "$TASKS" ] || { echo "任务清单是空的，停"; exit 1; }
  n_tasks=$(wc -l < "$TASKS")

  # 模型与词表预检：模型不在就报重建命令；词表漂了就停（评估器词表闸会整轮拒载）。
  [ -f "$PREV_MODEL" ] || die "采样模型不在：$PREV_MODEL；重建：python -I -B -X utf8 tools/train_league.py export --model $PREV_HOSTD/round$PREV.pt --card-vocab $VOCAB_C --arch-vocab $VOCAB_A --out $PREV_HOSTD/aligned-20261222"
  if ! resident_running; then
    status_write "sample-resident"
    echo "常驻容器不在，起一个（GPU 注入照既有口径）"
    SOLOSTONE_GPU=1 SOLOSTONE_ORT_DEVICE=cuda bash tools/league/resident.sh start || exit 1
    sleep 5
  fi

  kill_leftovers
  warm_build
  status_write "sample-vocab"
  echo "词表预检：dump-vocab 对冻结词表 diff"
  bash tools/league/resident.sh exec "dotnet run -c Release --project sim/league/LeagueSim.csproj -- --dump-vocab $D/vocab-check" >> "$HOSTD/vocab-check.log" 2>&1
  rc=$?
  [ "$rc" = 0 ] || { echo "dump-vocab 失败 rc=$rc；日志 $HOSTD/vocab-check.log"; exit 1; }
  diff -q "$VOCAB_C" "$HOSTD/vocab-check-cards.txt" > /dev/null || { echo "引擎卡牌词表与冻结词表（$VOCAB_C）不一致：先重冻结并重导出采样模型，再跑采样"; exit 1; }
  diff -q "$VOCAB_A" "$HOSTD/vocab-check-archs.txt" > /dev/null || { echo "引擎原型词表与冻结词表（$VOCAB_A）不一致：同上"; exit 1; }

  touch "$STAMP_FILE"

  # 待发任务（重跑续采：这份种子的两个样本文件都在就跳过；中断的残文件要手动删才会重采）。
  pending=()
  line_no=0
  skipped_games=0
  while IFS='|' read -r TAG DECK OPP GRaw; do
    G=${GRaw%$'\r'}
    line_no=$((line_no + 1))
    SEED=$((SEED_BASE + (line_no - 1) * 1000))
    if [ -s "$HOSTD/games-$SEED-seat1.ls4" ] && [ -s "$HOSTD/games-$SEED-seat2.ls4" ]; then
      skipped_games=$((skipped_games + G))
      continue
    fi
    pending+=("$TAG|$DECK|$OPP|$G|$SEED")
  done < "$TASKS"
  echo "待发 ${#pending[@]} 个任务（清单 $n_tasks，已齐 $skipped_games 局）"
  status_write "sample-pending"

  wave=0
  # 步进必须用本波实发数（wave_step）：for 的更新子句在迭代尾求值，若直接 start += WAVE，自适应
  # 在迭代内把 WAVE 改小后下一波就会与本波重叠（2026-12-24 deconfound 实测：4→3→2 重叠重跑、白烧 GPU）。
  for ((start = 0; start < ${#pending[@]}; start += wave_step)); do
    wave_step=0
    wave=$((wave + 1))
    status_write "sample-wave-$wave"
    echo "===== 第 $wave 波 ====="
    touch "$WAVE_MARKER"
    wave_specs=()
    for ((k = 0; k < WAVE && start + k < ${#pending[@]}; k++)); do
      IFS='|' read -r TAG DECK OPP G SEED <<< "${pending[start + k]}"
      # DLL 直跑（launcher=dll）：跳过 dotnet run 的每任务构建检查（构建在发车前的 proofs/gauge 已完成；树有引擎改动时
      # 要先重构建再发车，DLL 在常驻的构建缓存里）。
      # fp16 旁挂（ort_pack.py 造的 <模型>.fp16.onnx，Evaluator 按 SOLOSTONE_ORT_FP16=1 找）：按任务注入，
      # 不 bake 进常驻容器环境——ab 的基线侧要留在 fp32，容器级环境会两边都污染。旁挂缺了 Evaluator 自己回退 fp32。
      # 命令串统一走 fire_sim：口径 env（GUMBEL/RECORD_Q/GPU）在 lib.sh 定义一次，漏带靠构造上不可能；
      # record_q 固定 1 是采样口径（逐动作搜索均值进样本），不再看操作者环境变量。
      CMD=$(fire_sim launcher=dll games="$G" seed="$SEED" deck="$DECK" opponent="$OPP" \
        model="$PREV_D/aligned-20261222.onnx" sims="$MCTS_SIMS" wave="$MCTS_WAVE" \
        samples_dir="$D" record_q=1 \
        fp16="${SOLOSTONE_ORT_FP16:-}" noise="${SOLOSTONE_ROOT_NOISE:-}")
      bash tools/league/resident.sh detach "$CMD"
      echo "  fired $TAG seed $SEED（$G 局）"
      sleep 1
      wave_specs+=("$TAG|$DECK|$OPP|$G|$SEED")
    done
    mapfile -t wave_logs < <(wave_logs_collect "$WAVE_MARKER" "${#wave_specs[@]}")
    [ "${#wave_logs[@]}" = "${#wave_specs[@]}" ] || { echo "本波 ${#wave_specs[@]} 个任务的 detach 日志没找齐（${#wave_logs[@]} 份），停"; exit 1; }
    barrier_wait "$WAVE_CAP_MIN" "${wave_logs[@]}" || exit 1
    # 逐任务核对汇总行（跨本波日志按内容找，不按下标对位）。
    for spec in "${wave_specs[@]}"; do
      IFS='|' read -r TAG DECK OPP G SEED <<< "$spec"
      hit=$(grep -l "finished $G of $G;" "${wave_logs[@]}" 2>/dev/null | head -1)
      [ -n "$hit" ] || { echo "任务 $TAG（seed $SEED，$G 局）没有 finished=$G 的汇总行：查 ${wave_logs[*]}"; exit 1; }
      echo "  done $TAG seed $SEED（$G/$G）"
    done
    # 负载自适应（负责人 2026-12-23：空闲加、负载大减）：波屏障处量一次宿主 CPU，
    # <60% 下一波 +1（上限 8）、>88% 下一波 -1（下限 2）；for 的算术条件每波重读 WAVE，下一波即生效。
    LOAD=$(powershell.exe -NoProfile -Command '(Get-CimInstance Win32_Processor).LoadPercentage' 2>/dev/null | tr -d '\r' | head -1)
    if [[ "$LOAD" =~ ^[0-9]+$ ]]; then
      if [ "$LOAD" -lt 60 ] && [ "$WAVE" -lt 8 ]; then WAVE=$((WAVE + 1)); echo "  [adapt] load ${LOAD}% < 60：下一波并发 -> $WAVE"; fi
      if [ "$LOAD" -gt 88 ] && [ "$WAVE" -gt 2 ]; then WAVE=$((WAVE - 1)); echo "  [adapt] load ${LOAD}% > 88：下一波并发 -> $WAVE"; fi
    else
      echo "  [adapt] 宿主负载读不到（$LOAD），本波并发不变 $WAVE"
    fi
    wave_step=${#wave_specs[@]}   # 本波实发数（n_fires 是 linepool/deconfound 循环的变量，这里没有）
  done

  # 总收尾：逐文件 measure 校验（截断即红）+ 文件数对账。
  status_write "sample-verify"
  echo "逐文件 measure 校验（截断的样本在这里红）："
  verify_samples "$HOSTD" "$n_tasks" || {
    # 红文件当场删掉再退：截断的残片骗得过续采的「文件存在=任务完成」（2026-12-24 补采踩过——
    # 被掐断的任务留下半截 .ls4，重发时被当成已齐，直到 measure 才红）。删了重发才能拿到完整重写。
    echo "verify_samples 没过：删掉红文件（下次发车会重发这些任务）"
    "$PY" -I -B -X utf8 - "$HOSTD" <<'PY2'
import sys
sys.path.insert(0, "tools")
from pathlib import Path
from league.train.samples import measure
for path in sorted(Path(sys.argv[1]).glob("*.ls4")):
    try:
        measure(str(path))
    except Exception:
        path.unlink()
        print("  removed", path.name)
PY2
    exit 1
  }
  status_write "sample-done"
  echo "采样 OK（常驻容器留给 fit-container.sh --round $LOOP_N 用：owner 转换与词表核对；全链结束再停）"
} >> "$LOG" 2>&1
rc=$?
[ "$rc" = 0 ] && echo "sample done rc=$rc" || echo "sample FAILED rc=$rc"
tail -6 "$LOG" | cut -c1-240
exit $rc
