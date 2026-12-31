#!/usr/bin/env bash
# adv-lambda-ab（对抗轮①）：λ 混合价值目标两臂 fit A/B + 配对对打。
# λ0（现行，VALUE_LAMBDA 缺省 1.0=关）vs λ05（VALUE_LAMBDA=0.5），其余超参全同：
# INIT=fit-base-v1-r8/base-v1-r8.pt（新基）、SELECT=agreement、EPOCHS=25、UNFINISHED_WEIGHT=0.5、
# EXTRA_DIRS 四层同（含 arm1-r8stage 738 份 staging）、seed 1——两臂同语料同 build，单项差异只 λ。
# 两臂 fit GPU 独占串行；两臂各导 onnx（vocab-20261230，lib.sh 冻结词表）后宿主编排配对对打：
# 各 10 片×60=600 局对老师线 line-boarlock（野猪术镜像 db69f7397791，mcts 64/32 修后搜索，
# SOLOSTONE_GUMBEL=0，先手逐局交替、两臂逐局同种子同先手——口径照 searchfix.sh）。
# 产出 expert-lines/lambda-result.txt：两臂胜率 Wilson + 配对 Δ + 分歧 b/c + McNemar 精确 p + 判定行。
# 判定线 = λ05 ≥ λ0（过线=λ=0.5 进配方、产物接新基；不过线=停机计数 +1、λ 不采纳）。
# 用法：bash private/train-run/expert-lines/lambda.sh all
#       all 逐步幂等推进；wait-fit 110 分钟没等到就 rc=42 退出——外层原样重发即续，别改参数。
set -u
cd "$(git rev-parse --show-toplevel)" || exit 1
PY=$(command -v python || command -v python3) || { echo "无 python"; exit 1; }
export SOLOSTONE_GUMBEL=0
source tools/league/container_common.sh
source private/train-run/loop/lib.sh

BASE=private/train-run/basesample
OUT=private/train-run/expert-lines
# 冻结词表：与 loop/lib.sh loop_init 同源同步（那边重冻结，这里跟着改）——lambda.sh 不跑采样轮，不走 loop_init
VOCAB_C=private/train-run/vocab-20261230-cards.txt
VOCAB_A=private/train-run/vocab-20261230-archs.txt
DOUT=/src/$OUT
KEY=db69f7397791                       # 野猪术镜像（同 searchfix/deconfound t0）
M0=$BASE/fit-base-v1-lambda0/base-v1-lambda0
M5=$BASE/fit-base-v1-lambda05/base-v1-lambda05
INIT=private/train-run/basesample/fit-base-v1-r8/base-v1-r8.pt
EXTRA_DIRS="$BASE/distill/mirror $BASE/distill/pool private/train-run/selfplay/c-layer-fit $BASE/arm1-r8stage"
FIT_SH=private/train-run/basesample/fit-base-v1.sh
GAMES=60; SHARDS=10; WAVE=2; WAVE_CAP_MIN=90; SIMS=64; MWAVE=32; SEED_BASE=51000
PROG=$OUT/lambda-progress.log

note() { echo "[$(date -u +%H:%M:%S)] $*" | tee -a "$PROG"; }

# wait-fit <tag>：.pt + 结果 json 齐=完成（合并后 fit 写 {out}.json=全量结果，旧名 .fit-result.json 兼容）；
# 进程没了且产物缺=崩（rc1）；110 分钟没等到=rc42（重发即续）。
wait_fit() {
  local tag=$1 m dir
  m=$BASE/fit-base-v1-$tag/base-v1-$tag
  for ((i = 0; i < 110; i++)); do
    if [ -f "${m}.pt" ] && { [ -f "${m}.json" ] || [ -f "${m}.fit-result.json" ]; }; then note "wait-fit $tag：产物齐"; return 0; fi
    if ! docker exec "$RESIDENT_NAME" bash -lc "pgrep -f 'train_league.py fit.*fit-base-v1-$tag/'" >/dev/null 2>&1; then
      # 进程没了：等 20 秒再核对一次（收尾写盘窗口与 docker 瞬断都不误报），仍缺就是崩
      sleep 20
      docker exec "$RESIDENT_NAME" bash -lc "pgrep -f 'train_league.py fit.*fit-base-v1-$tag/'" >/dev/null 2>&1 && continue
      if [ ! -f "${m}.pt" ] || { [ ! -f "${m}.json" ] && [ ! -f "${m}.fit-result.json" ]; }; then
        note "wait-fit $tag：fit 进程退出且产物缺（崩）——看 private/logs/train/ 最新日志"
        return 1
      fi
      note "wait-fit $tag：产物齐"; return 0
    fi
    sleep 60
  done
  note "wait-fit $tag：110 分钟未完成，rc=42（外层重发即续）"
  return 42
}

# launch-l05：清半截产物 → 补 .launched 护栏 → resident detach 发车（env 前缀进命令串）。
launch_l05() {
  local dir=$BASE/fit-base-v1-lambda05
  [ -f "${M5}.pt" ] && { note "launch-l05：λ05 已有产物，跳过"; return 0; }
  [ -f "$dir/.launched" ] && docker exec "$RESIDENT_NAME" bash -lc "pgrep -f 'train_league.py fit.*fit-base-v1-lambda05/'" >/dev/null 2>&1 \
    && { note "launch-l05：λ05 在跑，跳过"; return 0; }
  rm -rf "$dir"; mkdir -p "$dir"; touch "$dir/.launched"
  bash tools/league/resident.sh detach "TAG=lambda05 VALUE_LAMBDA=0.5 SELECT=agreement EPOCHS=25 UNFINISHED_WEIGHT=0.5 INIT=$INIT EXTRA_DIRS=\"$EXTRA_DIRS\" bash /src/$FIT_SH" \
    || { note "launch-l05：发车失败"; return 1; }
  sleep 10
  docker exec "$RESIDENT_NAME" bash -lc "pgrep -f 'train_league.py fit.*fit-base-v1-lambda05/'" >/dev/null 2>&1 \
    || { note "launch-l05：detach 后 10 秒未见 fit 进程——发车没生效，查 detach 日志"; return 1; }
  note "launch-l05：λ05 发车（VALUE_LAMBDA=0.5，其余同 λ0）"
}

# verify <tag>：读 fit 结果 json 的配置指纹与读数；两臂语料计数必须一致（A/B 内部有效性）。
verify_arm() {
  local tag=$1 rj
  rj=$BASE/fit-base-v1-$tag/base-v1-$tag.json
  [ -f "$rj" ] || rj=$BASE/fit-base-v1-$tag/base-v1-$tag.fit-result.json
  "$PY" -I -B -X utf8 - "$rj" "$tag" <<'PY'
import json, sys
r, tag = json.load(open(sys.argv[1], encoding="utf-8")), sys.argv[2]
fit = r.get("fit", {})
d = r.get("data", {})
h = fit.get("held-out result", {})
line = (f"{tag}: value_lambda={fit.get('value_lambda')} select={fit.get('select')} seed={fit.get('seed')} "
        f"epochs_run={fit.get('epochs run')} best_epoch={fit.get('best epoch')} "
        f"holdout_agreement={h.get('agreement')} "
        f"holdout_brier={h.get('brier')} "
        f"files={d.get('files')} records={d.get('records')} decisions={d.get('decisions')}")
print(line)
sys.stderr.write(line + "\n")
PY
  [ $? -eq 0 ] || { note "verify $tag：fit-result.json 读不出来"; return 1; }
}

# export <tag>：备份 fit 的 {out}.json → 对 vocab-20261230 导 onnx → 落 .onnx。
export_arm() {
  local tag=$1 m=$2
  # fit 自己会吐一份 onnx（sample 派生词表）——不能拿它当已导出：判据是 {out}.json 已是导出元数据（card vocab 键）
  [ -f "${m}.json" ] && grep -q '"card vocab"' "${m}.json" && { note "export $tag：导出已完成，跳过"; return 0; }
  [ -f "${m}.fit-summary.json" ] || cp "${m}.json" "${m}.fit-summary.json"   # fit 全量结果只备一次：export 会覆写 {out}.json，重发不能再拿覆写后的盖备份
  bash tools/league/resident.sh exec "cd /src && /cache/venv-train-linux/bin/python -I -B -X utf8 tools/train_league.py export --model /src/${m}.pt --card-vocab /src/${VOCAB_C} --arch-vocab /src/${VOCAB_A} --out /src/${m}" \
    || { note "export $tag：导出失败"; return 1; }
  [ -f "${m}.onnx" ] || { note "export $tag：onnx 没落地"; return 1; }
  note "export $tag：onnx 落地"
}

# play：两臂配对对打（口径照 searchfix.sh，同一现役二进制，只换 --model）。
play() {
  if ! resident_running; then
    SOLOSTONE_GPU=1 SOLOSTONE_ORT_DEVICE=cuda bash tools/league/resident.sh start || return 1
    sleep 5
  fi
  warm_build || return 1
  kill_leftovers

  fire_names=(); fire_cmds=(); fire_rows=(); fire_outs=()
  for arm in l0 l5; do
    [ "$arm" = l0 ] && MODEL=/src/${M0}.onnx || MODEL=/src/${M5}.onnx
    for ((i = 0; i < SHARDS; i++)); do
      rows=$(awk -F'\t' '$1 != "key1"' "$OUT/lambda-$arm-$i.tsv" 2>/dev/null | wc -l)
      if [ "$rows" = "$GAMES" ]; then echo "  skip $arm-$i（已有 $rows/$GAMES 行）"; continue; fi
      rm -f "$OUT/lambda-$arm-$i.tsv"
      seed=$((SEED_BASE + 1 + i * 100))
      cmd="$(fire_sim gumbel=0 matrix="$KEY" vs="$KEY" \
        games="$GAMES" seed="$seed" policy=mcts opp_policy=line-boarlock \
        model="$MODEL" sims="$SIMS" wave="$MWAVE" out="$DOUT/lambda-$arm-$i.tsv")"
      fire_names+=("$arm-$i"); fire_cmds+=("$cmd"); fire_rows+=("$GAMES"); fire_outs+=("$OUT/lambda-$arm-$i.tsv")
    done
  done
  [ ${#fire_names[@]} -gt 0 ] || { note "play：两臂 20 片全齐，直接收表"; return 0; }

  echo "发车 ${#fire_names[@]} 份，$WAVE 并发一波"
  mkdir -p "$OUT/.pids"
  for ((start = 0; start < ${#fire_names[@]}; start += wave_step)); do
    wave_step=0
    n_fires=$(( ${#fire_names[@]} - start ))
    [ "$n_fires" -gt "$WAVE" ] && n_fires=$WAVE
    admit "$n_fires" || return 1
    marker=$OUT/.lambda-wave.stamp
    touch "$marker"
    wave_pids=()
    for ((k = 0; k < n_fires; k++)); do
      idx=$((start + k))
      pidf="$DOUT/.pids/lambda-$idx.pid"
      bash tools/league/resident.sh detach "echo \$\$ > $pidf; ${fire_cmds[idx]}"
      wave_pids+=("$OUT/.pids/lambda-$idx.pid")
      sleep 1
    done
    mapfile -t wave_logs < <(wave_logs_collect "$marker" "$n_fires")
    [ "${#wave_logs[@]}" = "$n_fires" ] || { note "本波 $n_fires 份 detach 日志没找齐（${#wave_logs[@]} 份），停"; return 1; }
    load_guard
    BARRIER_PIDS="${wave_pids[*]}" barrier_wait "$WAVE_CAP_MIN" "${wave_logs[@]}" || return 1
    for ((k = 0; k < n_fires; k++)); do
      idx=$((start + k))
      rows=$(awk -F'\t' '$1 != "key1"' "${fire_outs[idx]}" 2>/dev/null | wc -l)
      if [ "$rows" != "${fire_rows[idx]}" ]; then
        retry_task "${fire_names[idx]}" "${fire_cmds[idx]}" "${fire_rows[idx]}" "${fire_outs[idx]}" "$marker" "${wave_logs[@]}" \
          || { note "${fire_names[idx]} 重试后仍差（首跑日志 ${wave_logs[*]}）"; return 1; }
        rows=${fire_rows[idx]}
      fi
      echo "  done ${fire_names[idx]}（$rows/${fire_rows[idx]}）"
    done
    wave_step=$n_fires
  done
}

# collect：两臂胜率 Wilson、同种子配对（先手一致性核对）、McNemar 精确检验、判定行。
collect() {
  set -o pipefail
  "$PY" -I -B -X utf8 - "$OUT" "$GAMES" "$SHARDS" "$M0" "$M5" <<'PY' 2>&1 | tee "$OUT/lambda-result.txt"
import csv, io, math, sys
from pathlib import Path

out, games, shards, m0, m5 = Path(sys.argv[1]), int(sys.argv[2]), int(sys.argv[3]), sys.argv[4], sys.argv[5]
Z = 1.959963984540054

def wilson(w, n):
    if n <= 0:
        return 0.0, 1.0
    p, z2, den = w / n, Z * Z, 1 + Z * Z / n
    centre = (p + z2 / (2 * n)) / den
    half = Z / den * math.sqrt(p * (1 - p) / n + z2 / (4 * n * n))
    return max(0.0, centre - half), min(1.0, centre + half)

def load(arm):
    per = {}
    for i in range(shards):
        f = out / f"lambda-{arm}-{i}.tsv"
        lines = f.read_text(encoding="utf-8").splitlines()
        start = next(j for j, l in enumerate(lines) if l.startswith("key1\t"))
        for r in csv.DictReader(io.StringIO("\n".join(lines[start:])), delimiter="\t"):
            seed = int(r["seed"])
            if seed in per:
                sys.exit(f"{f.name} 种子 {seed} 重复（旧文件混入？清该臂重跑）")
            per[seed] = r
    return per

def decided(r): return r.get("finished") == "1" and r.get("tied") != "1"
def won(r): return decided(r) and r.get("winner") == "1"

a0, a5 = load("l0"), load("l5")
if set(a0) != set(a5):
    only0 = sorted(set(a0) - set(a5))[:5]
    only5 = sorted(set(a5) - set(a0))[:5]
    sys.exit(f"配对不完整：λ0 {len(a0)} 局 / λ05 {len(a5)} 局，种子集不一致（仅 λ0 {only0}… 仅 λ05 {only5}…）")

def stat(rows):
    n = sum(1 for r in rows.values() if decided(r))
    w = sum(1 for r in rows.values() if won(r))
    ties = sum(1 for r in rows.values() if r.get("tied") == "1")
    unf = sum(1 for r in rows.values() if r.get("finished") != "1")
    turns = sum(int(r.get("turns") or 0) for r in rows.values() if decided(r))
    return w, n, ties, unf, (turns / n if n else 0.0)

w0, n0, t0, u0, tn0 = stat(a0)
w5, n5, t5, u5, tn5 = stat(a5)
lo0, hi0 = wilson(w0, n0)
lo5, hi5 = wilson(w5, n5)

# 配对分歧：双方都分出胜负的种子。b = λ0 胜 λ05 负，c = λ0 负 λ05 胜。
b = c = both = 0
first_bad = []
for seed in sorted(a0):
    r0, r5 = a0[seed], a5[seed]
    if int(r0["first"]) != int(r5["first"]):
        first_bad.append(seed)
    if decided(r0) and decided(r5):
        both += 1
        if won(r0) and not won(r5): b += 1
        elif won(r5) and not won(r0): c += 1
if first_bad:
    sys.exit(f"先手不一致的种子：{first_bad[:5]}…（配对失效，查两臂 --seed/--games）")

def binom_le(k, n):
    return sum(math.comb(n, i) for i in range(k + 1)) / 2 ** n

m = b + c
p_two = min(1.0, 2 * binom_le(min(b, c), m)) if m > 0 else 1.0

print(f"== adv-lambda-ab：λ 混合价值目标两臂 A/B（λ0=现行 λ 关，λ05=VALUE_LAMBDA=0.5，其余超参全同）==")
print(f"两臂同语料同种子 fit（INIT=base-v1-r8 新基、select=agreement、unfinished 0.5、staging 738 份），")
print(f"对老师 line-boarlock（野猪术镜像 db69f7397791），mcts 64/32 修后搜索，SOLOSTONE_GUMBEL=0，每臂 {len(a0)} 局（{shards} 片 × {games}），先手逐局交替两臂一致")
print(f"")
print(f"λ0（现行）  对老师 {w0}/{n0} = {w0/n0*100:.1f}%  Wilson [{lo0*100:.1f}, {hi0*100:.1f}]   回合均值 {tn0:.1f}  平局 {t0}  未完 {u0}")
print(f"λ05（λ=0.5）对老师 {w5}/{n5} = {w5/n5*100:.1f}%  Wilson [{lo5*100:.1f}, {hi5*100:.1f}]   回合均值 {tn5:.1f}  平局 {t5}  未完 {u5}")
d = (w5 / n5 - w0 / n0) * 100
print(f"配对差值 Δ = {d:+.1f}pp（λ05 − λ0，正 = λ 混合净增益）")
print(f"配对分歧（双方分出胜负 {both} 局）：λ0 独胜 {b} / λ05 独胜 {c}，McNemar 精确 p = {p_two:.4g}")
if w5 >= w0:
    print(f"判定：过线——λ05 {w5/n5*100:.1f}% ≥ λ0 {w0/n0*100:.1f}%（判定线=λ 臂 ≥ 现行臂；分歧 b/c 与 p 见上）。λ=0.5 进配方，λ05 产物接新基（后续 INIT 指它，tracker 2.3 落条）")
else:
    print(f"判定：不过线——λ05 {w5/n5*100:.1f}% < λ0 {w0/n0*100:.1f}%。λ 不采纳，停机计数 +1（线 3 不变），转下一项根噪声")
PY
  [ $? -eq 0 ] && note "collect：lambda-result.txt 落盘" || { note "collect：收表失败"; return 1; }
}

case "${1:-}" in
  all)
    note "== adv-lambda-ab 开始（现状续跑：λ0 在跑则先等）=="
    # λ0 臂：上会话已发车（23:54），产物齐就跳过等待
    if [ -f "${M0}.pt" ] && { [ -f "${M0}.json" ] || [ -f "${M0}.fit-result.json" ]; }; then
      note "λ0 产物已在，跳过等待"
    else
      wait_fit lambda0 || { rc=$?; exit $rc; }
    fi
    verify_arm lambda0 || exit 1
    launch_l05 || exit 1
    wait_fit lambda05; rc=$?
    [ "$rc" -eq 0 ] || exit "$rc"
    verify_arm lambda05 || exit 1
    export_arm lambda0 "$M0" || exit 1
    export_arm lambda05 "$M5" || exit 1
    play || exit 1
    collect || exit 1
    note "== adv-lambda-ab 完成：$OUT/lambda-result.txt =="
    ;;
  wait-fit) wait_fit "${2:?tag}"; exit $? ;;
  launch-l05) launch_l05 ;;
  export) export_arm "${2:?tag}" "$BASE/fit-base-v1-${2}/base-v1-${2}" ;;
  play) play ;;
  collect) collect ;;
  *) echo "用法：lambda.sh all|wait-fit <tag>|launch-l05|export <tag>|play|collect"; exit 2 ;;
esac
