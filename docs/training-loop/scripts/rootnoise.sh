#!/usr/bin/env bash
# adv-root-noise（对抗轮②）：根噪声两臂 A/B——同模型同种子配对对打，无 fit 无导出（λ 格刚立的新基直接用）。
# 两臂同驾 fit-base-v1-lambda05/base-v1-lambda05.onnx：off 臂=现行（噪声关），on 臂=noise=1
# （SOLOSTONE_ROOT_NOISE=1；ALPHA/EPS 走代码缺省 0.3/0.25，PICK_TEMP 关——终选温度是下一项，一次只改一项）。
# 对老师 line-boarlock（野猪术镜像 db69f7397791），mcts 64/32 修后搜索，SOLOSTONE_GUMBEL=0，先手逐局交替、
# 两臂逐局同种子同先手——口径照 searchfix.sh/lambda.sh；种子基 51000 同 lambda.sh：off 臂兼作 λ05 臂的
# 逐位复现核对（HEAD 自 λ 对局后仅 docs 提交，二进制未漂则 off 应逐局复现 356/600）。
# GPU 独占两臂串行：发车表先 off 后 on，WAVE=2 下 on 的片不与 off 同波。
# 产出 expert-lines/rootnoise-result.txt：两臂胜率 Wilson + 配对 Δ + 分歧 b/c + McNemar 精确 p + 判定行（尾）。
# 判定线 = on ≥ off（照 λ 字面线；分歧+McNemar 照 fitagr-judge 手法，p 不显著照 searchfix-ab/lambda 先例
# 如实记录不升级）。过线=噪声 env 进采样配方、停机计数保持 0；不过线=停机计数 +1（0→1，线 3 不变）、噪声不采纳。
# 用法：bash private/train-run/expert-lines/rootnoise.sh all|play|collect
set -u
cd "$(git rev-parse --show-toplevel)" || exit 1
PY=$(command -v python || command -v python3) || { echo "无 python"; exit 1; }
export SOLOSTONE_GUMBEL=0
LOOP_SCRIPT=rootnoise
source tools/league/container_common.sh
source private/train-run/loop/lib.sh

BASE=private/train-run/basesample
OUT=private/train-run/expert-lines
MODEL=$BASE/fit-base-v1-lambda05/base-v1-lambda05.onnx
DOUT=/src/$OUT
KEY=db69f7397791                       # 野猪术镜像（同 searchfix/lambda）
GAMES=60; SHARDS=10; WAVE=2; WAVE_CAP_MIN=90; SIMS=64; MWAVE=32; SEED_BASE=51000
PROG=$OUT/rootnoise-progress.log
STAMP=$OUT/.rootnoise-play.stamp

note() { echo "[$(date -u +%H:%M:%S)] $*" | tee -a "$PROG"; }

# play：两臂配对对打（口径照 lambda.sh play，同一现役二进制，off/on 只差 noise= 键）。
play() {
  [ -f "$MODEL" ] || { note "模型不在：$MODEL"; return 1; }
  if ! resident_running; then
    SOLOSTONE_GPU=1 SOLOSTONE_ORT_DEVICE=cuda bash tools/league/resident.sh start || return 1
    sleep 5
  fi
  warm_build || return 1
  kill_leftovers

  fire_names=(); fire_cmds=(); fire_rows=(); fire_outs=()
  for arm in off on; do
    for ((i = 0; i < SHARDS; i++)); do
      rows=$(awk -F'\t' '$1 != "key1"' "$OUT/rootnoise-$arm-$i.tsv" 2>/dev/null | wc -l)
      if [ "$rows" = "$GAMES" ]; then echo "  skip $arm-$i（已有 $rows/$GAMES 行）"; continue; fi
      rm -f "$OUT/rootnoise-$arm-$i.tsv"
      seed=$((SEED_BASE + 1 + i * 100))
      if [ "$arm" = on ]; then
        cmd="$(fire_sim noise=1 gumbel=0 matrix="$KEY" vs="$KEY" \
          games="$GAMES" seed="$seed" policy=mcts opp_policy=line-boarlock \
          model="/src/$MODEL" sims="$SIMS" wave="$MWAVE" out="$DOUT/rootnoise-$arm-$i.tsv")"
      else
        cmd="$(fire_sim gumbel=0 matrix="$KEY" vs="$KEY" \
          games="$GAMES" seed="$seed" policy=mcts opp_policy=line-boarlock \
          model="/src/$MODEL" sims="$SIMS" wave="$MWAVE" out="$DOUT/rootnoise-$arm-$i.tsv")"
      fi
      fire_names+=("$arm-$i"); fire_cmds+=("$cmd"); fire_rows+=("$GAMES"); fire_outs+=("$OUT/rootnoise-$arm-$i.tsv")
    done
  done
  [ ${#fire_names[@]} -gt 0 ] || { note "play：两臂 20 片全齐，直接收表"; return 0; }

  note "发车 ${#fire_names[@]} 份（off 臂在前=GPU 串行），$WAVE 并发一波"
  mkdir -p "$OUT/.pids"
  touch "$STAMP"
  for ((start = 0; start < ${#fire_names[@]}; start += wave_step)); do
    wave_step=0
    n_fires=$(( ${#fire_names[@]} - start ))
    [ "$n_fires" -gt "$WAVE" ] && n_fires=$WAVE
    admit "$n_fires" || return 1
    marker=$OUT/.rootnoise-wave.stamp
    touch "$marker"
    wave_pids=()
    for ((k = 0; k < n_fires; k++)); do
      idx=$((start + k))
      pidf="$DOUT/.pids/rootnoise-$idx.pid"
      bash tools/league/resident.sh detach "echo \$\$ > $pidf; ${fire_cmds[idx]}"
      wave_pids+=("$OUT/.pids/rootnoise-$idx.pid")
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
  # env 生效核对（辅助；主核对=collect 里两臂逐局一致性）：本轮新 detach 日志里 on 臂命令串必须带噪声 token。
  local total_new with_token=0
  mapfile -t new_logs < <(find private/logs/container -name "*-detach.log" -newer "$STAMP" 2>/dev/null)
  total_new=${#new_logs[@]}
  [ "$total_new" -gt 0 ] && with_token=$(grep -l "SOLOSTONE_ROOT_NOISE=1" "${new_logs[@]}" 2>/dev/null | wc -l)
  note "env 核对：本轮新 detach 日志 $total_new 份，带 SOLOSTONE_ROOT_NOISE=1 的 $with_token 份（on 臂 fired 数应与之相等）"
}

# collect：两臂胜率 Wilson、同种子配对（先手一致性核对）、McNemar 精确检验、判定行（尾）。
# 附两道内部核对：off 臂 vs λ05 历史（lambda-l5-*.tsv）逐局一致性；两臂逐局一致性（0=噪声确实改了行为，
# 满值=疑似噪声未生效）。λ 历史缺失不阻塞判定。
collect() {
  set -o pipefail
  "$PY" -I -B -X utf8 - "$OUT" "$GAMES" "$SHARDS" <<'PY' 2>&1 | tee "$OUT/rootnoise-result.txt"
import csv, io, math, sys
from pathlib import Path

out, games, shards = Path(sys.argv[1]), int(sys.argv[2]), int(sys.argv[3])
Z = 1.959963984540054

def wilson(w, n):
    if n <= 0:
        return 0.0, 1.0
    p, z2, den = w / n, Z * Z, 1 + Z * Z / n
    centre = (p + z2 / (2 * n)) / den
    half = Z / den * math.sqrt(p * (1 - p) / n + z2 / (4 * n * n))
    return max(0.0, centre - half), min(1.0, centre + half)

def load(prefix):
    per = {}
    for i in range(shards):
        f = out / f"{prefix}-{i}.tsv"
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

def stat(rows):
    n = sum(1 for r in rows.values() if decided(r))
    w = sum(1 for r in rows.values() if won(r))
    ties = sum(1 for r in rows.values() if r.get("tied") == "1")
    unf = sum(1 for r in rows.values() if r.get("finished") != "1")
    turns = sum(int(r.get("turns") or 0) for r in rows.values() if decided(r))
    return w, n, ties, unf, (turns / n if n else 0.0)

aoff, aon = load("rootnoise-off"), load("rootnoise-on")
if set(aoff) != set(aon):
    only0 = sorted(set(aoff) - set(aon))[:5]
    only1 = sorted(set(aon) - set(aoff))[:5]
    sys.exit(f"配对不完整：off {len(aoff)} 局 / on {len(aon)} 局，种子集不一致（仅 off {only0}… 仅 on {only1}…）")

woff, noff, toff, uoff, tno = stat(aoff)
won_, non_, ton_, uon, tnn = stat(aon)
lo0, hi0 = wilson(woff, noff)
lo1, hi1 = wilson(won_, non_)

# 配对分歧：双方都分出胜负的种子。b = off 胜 on 负，c = off 负 on 胜。
b = c = both = same = 0
first_bad = []
for seed in sorted(aoff):
    r0, r1 = aoff[seed], aon[seed]
    if int(r0["first"]) != int(r1["first"]):
        first_bad.append(seed)
    if decided(r0) and decided(r1):
        both += 1
        if (r0.get("winner"), r0.get("tied")) == (r1.get("winner"), r1.get("tied")):
            same += 1
        if won(r0) and not won(r1): b += 1
        elif won(r1) and not won(r0): c += 1
if first_bad:
    sys.exit(f"先手不一致的种子：{first_bad[:5]}…（配对失效，查两臂 --seed/--games）")

def binom_le(k, n):
    return sum(math.comb(n, i) for i in range(k + 1)) / 2 ** n

m = b + c
p_two = min(1.0, 2 * binom_le(min(b, c), m)) if m > 0 else 1.0

print(f"== adv-root-noise：根噪声两臂 A/B（off=现行噪声关，on=SOLOSTONE_ROOT_NOISE=1，ALPHA/EPS=缺省 0.3/0.25，PICK_TEMP 关）==")
print(f"同模型 base-v1-lambda05.onnx（λ05 现基）同二进制，对老师 line-boarlock（野猪术镜像 db69f7397791），")
print(f"mcts 64/32 修后搜索，SOLOSTONE_GUMBEL=0，每臂 {len(aoff)} 局（{shards} 片 × {games}），种子基 51000 同 lambda.sh，先手逐局交替两臂一致")
print(f"")
print(f"off（现行）  对老师 {woff}/{noff} = {woff/noff*100:.1f}%  Wilson [{lo0*100:.1f}, {hi0*100:.1f}]   回合均值 {tno:.1f}  平局 {toff}  未完 {uoff}")
print(f"on（噪声）   对老师 {won_}/{non_} = {won_/non_*100:.1f}%  Wilson [{lo1*100:.1f}, {hi1*100:.1f}]   回合均值 {tnn:.1f}  平局 {ton_}  未完 {uon}")
d = (won_ / non_ - woff / noff) * 100
print(f"配对差值 Δ = {d:+.1f}pp（on − off，正 = 根噪声净增益）")
print(f"配对分歧（双方分出胜负 {both} 局）：off 独胜 {b} / on 独胜 {c}，McNemar 精确 p = {p_two:.4g}")
print(f"行为证据：两臂逐局一致 {same}/{both}（0 = 噪声实质改变搜索行为非 no-op；≈{both} = 疑似噪声未生效，查 env）")

# off 臂 vs λ05 历史逐局复现核对（lambda-l5-*.tsv 同种子；缺失则跳过，不阻塞判定）。
try:
    al5 = load("lambda-l5")
    if set(al5) == set(aoff):
        agree = sum(1 for s in aoff if decided(aoff[s]) and decided(al5[s])
                    and (aoff[s].get("winner"), aoff[s].get("tied")) == (al5[s].get("winner"), al5[s].get("tied")))
        w5, n5 = sum(1 for r in al5.values() if won(r)), sum(1 for r in al5.values() if decided(r))
        print(f"复现核对：off 臂与 λ05 历史臂（{w5}/{n5}={w5/n5*100:.1f}%）逐局一致 {agree}/{len(aoff)}"
              f"（600 = 二进制未漂、off=λ05 臂逐位复现）")
    else:
        print(f"复现核对：λ05 历史种子集不一致（{len(al5)} 局），跳过")
except (FileNotFoundError, StopIteration):
    print("复现核对：λ05 历史 tsv 不全，跳过")

if won_ >= woff:
    print(f"判定：过线——噪声臂 {won_/non_*100:.1f}% ≥ 现行臂 {woff/noff*100:.1f}%（判定线=噪声臂 ≥ 现行臂，照 λ 字面线；"
          f"分歧 b/c 与 p 见上，p 不显著照 searchfix-ab/lambda 先例如实记录不升级）。"
          f"根噪声 env 进采样配方（sample.sh 缺省开），停机计数保持 0；两判定都转下一项=终选温度（留给后续格，不自行入队）")
else:
    print(f"判定：不过线——噪声臂 {won_/non_*100:.1f}% < 现行臂 {woff/noff*100:.1f}%。根噪声不采纳，"
          f"停机计数 +1（0→1，线 3 不变）；转下一项=终选温度（留给后续格，不自行入队）")
PY
  [ $? -eq 0 ] && note "collect：rootnoise-result.txt 落盘" || { note "collect：收表失败"; return 1; }
}

case "${1:-}" in
  all)
    note "== adv-root-noise 开始 =="
    play || exit 1
    collect || exit 1
    note "== adv-root-noise 完成：$OUT/rootnoise-result.txt =="
    ;;
  play) play ;;
  collect) collect ;;
  *) echo "用法：rootnoise.sh all|play|collect"; exit 2 ;;
esac
