#!/usr/bin/env bash
# base-v1 首测（停机计数 2→3 判定点的测量件）：同基 gate 配对 + OTK 探针 + 三数。
# 口径照 linepool/gate.sh quick：我方驾 Boarlock 金丝雀那副（e79e47d1e5e0），对手侧 = round-5 aligned
# 的 mcts 64 sims wave 32（池子尺子），每对手 20 局先手交替，种子基 201000 + i*100——与 gate 行同种子
# 同对阵，可对读。两遍跑同一批种子：bv1 遍 seat1 = base-v1(neural)，r5 遍 seat1 = round-5(neural)——
# 同基配对差值就是 base-v1 对 round5 的净增益，池化 Brier 选型丢了行为头增益的问题由实测回答。
# 对手清单 = 快筛 10（meta games 降序、排除我方那副）+ 克苏恩法术OTK牧探针（a8a9185b55be，held-out
# 可用性度量，单独一行判读，不进总胜率）。
# 三数（对手空过/空费/blunder）走 --log-dir → trace_metrics，在 result 文件里逐对手给出。
# 输出 expert-lines/firsttest-{bv1,r5}-quick-<idx>.tsv 与 firsttest-result.txt（含配对差值判读行）。
# 用法：bash private/train-run/basesample/first-test.sh [--games N] [--seed-offset N] [--concurrency N]
#       [--tag 后缀] [--force]；SOLOSTONE_FRESH_PIN=1 穿透（诊断钉二进制）。
set -u
cd "$(git rev-parse --show-toplevel)" || exit 1
PY=$(command -v python || command -v python3) || { echo "无 python"; exit 1; }
export SOLOSTONE_GUMBEL=0
source tools/league/container_common.sh
source private/train-run/loop/lib.sh

GAMES=20; SEED_OFFSET=0; WAVE=${WAVE:-2}; WAVE_CAP_MIN=${WAVE_CAP_MIN:-60}; TAG_SUFFIX=""; FORCE=0
while [ $# -gt 0 ]; do
  case "$1" in
    --games) GAMES=${2:?--games 需要数字}; shift 2 ;;
    --seed-offset) SEED_OFFSET=${2:?--seed-offset 需要数字}; shift 2 ;;
    --concurrency) WAVE=${2:?--concurrency 需要数字}; shift 2 ;;
    --tag) TAG_SUFFIX=${2:?--tag 需要后缀}; shift 2 ;;
    --force) FORCE=1 ;;
    *) die "未知参数 $1" ;;
  esac
done
[ $((GAMES % 2)) -eq 0 ] || die "--games 必须为偶数（先手交替配平）"

MODEL_BV1=${MODEL_BV1:-/src/private/train-run/basesample/fit-base-v1/base-v1.onnx}
MODEL_R5=/src/private/train-run/selfplay/round5/aligned-20261222.onnx
META=data/league/wild-meta-2026-12.json
MINE_KEY=e79e47d1e5e0          # Boarlock 金丝雀那副（模型的主驾甲板）
PROBE_KEY=a8a9185b55be         # 克苏恩法术OTK牧（held-out 探针，不进总账）
SEED_BASE=$((201000 + SEED_OFFSET))
OUT=private/train-run/expert-lines
DOUT=/src/$OUT
SFX=${TAG_SUFFIX:+-$TAG_SUFFIX}

[ -f "${MODEL_BV1#/src/}" ] || die "base-v1 模型不在：$MODEL_BV1"
[ -f "${MODEL_R5#/src/}" ] || die "round-5 模型不在：$MODEL_R5"

# 对手清单：meta games 降序前 10，排除我方那副；尾插 OTK 探针。
mapfile -t TASKS < <( "${PY}" -I -B -X utf8 - "$META" "$MINE_KEY" "$PROBE_KEY" "$SEED_BASE" <<'PY'
import hashlib, json, sys
meta = json.load(open(sys.argv[1], encoding="utf-8"))
mine, probe, base = sys.argv[2], sys.argv[3], int(sys.argv[4])
cands = []
for a in meta["archetypes"]:
    if a.get("name") == "Boarlock":   # 镜像按名排除（我方驾金丝雀那副，同 gate 口径：镜像测不出跨对阵）
        continue
    best = 0
    for v in a.get("versions", []):
        if v.get("code") and (v.get("games", 0) or 0) > best:
            best = v.get("games", 0) or 0
    if best > 0:
        code = next(v["code"] for v in a["versions"] if v.get("code") and (v.get("games", 0) or 0) == best)
        key = hashlib.sha1(code.encode("utf-8")).hexdigest()[:12]
        cands.append((best, a.get("name", ""), key))
cands.sort(reverse=True)
n = 0
for _, name, key in cands:
    if key == mine or n >= 10:
        continue
    print(f"{n}|@{name}|{key}|{base + n * 100}")
    n += 1
print(f"{n}|@克苏恩法术OTK牧探针|{probe}|{base + n * 100}")
PY
) || die "对手清单生成失败"
for _i in "${!TASKS[@]}"; do TASKS[$_i]=${TASKS[$_i]%$'\r'}; done
[ "${#TASKS[@]}" -gt 0 ] || die "对手清单为空"

LOGDIR=private/train-run/expert-lines/firsttest-logs
DLOG=/src/$LOGDIR
echo "== base-v1 首测：${#TASKS[@]} 对手 × $GAMES 局 × 2 遍（bv1/r5 同基配对），对手 = round-5 mcts，种子基 $SEED_BASE =="

if dry_run; then
  for t in "${TASKS[@]:0:4}"; do echo "[DRY] $t"; done
  echo "[DRY] 结束"; exit 0
fi

if ! resident_running; then
  echo "常驻容器不在，起一个"
  SOLOSTONE_GPU=1 SOLOSTONE_ORT_DEVICE=cuda bash tools/league/resident.sh start || exit 1
  sleep 5
fi
kill_leftovers
warm_build
bash tools/league/resident.sh exec "PIN=${SOLOSTONE_FRESH_PIN:-0} bash /src/private/train-run/linepool/sim_fresh_check.sh" || exit 1

fire_names=(); fire_cmds=(); fire_rows=(); fire_outs=()
for pass in bv1 r5; do
  [ "$pass" = bv1 ] && MODEL=$MODEL_BV1 || MODEL=$MODEL_R5
  for t in "${TASKS[@]}"; do
    IFS='|' read -r idx opp okey seed <<< "$t"
    rows=$(awk -F'\t' '$1 != "key1"' "$OUT/firsttest-$pass$SFX-quick-$idx.tsv" 2>/dev/null | wc -l)
    if [ "$rows" = "$GAMES" ] && [ "$FORCE" = 0 ]; then echo "  skip $pass:$idx:$opp（已有 $rows/$GAMES 行）"; continue; fi
    rm -f "$OUT/firsttest-$pass$SFX-quick-$idx.tsv"
    mkdir -p "$LOGDIR/$pass/$idx"    # 引擎对不存在的目录静默不写，宿主侧先建
    fire_names+=("$pass:$idx:$opp")
    fire_cmds+=("$(fire_sim matrix="$MINE_KEY,$okey" vs="$okey" shard=0/2 \
      games="$GAMES" seed="$seed" policy=neural opp_policy=mcts \
      model="$MODEL" model2="$MODEL_R5" sims=64 wave=32 \
      extra="--trace-dir $DLOG/$pass/$idx --trace-games $GAMES" \
      out="$DOUT/firsttest-$pass$SFX-quick-$idx.tsv")")
    fire_rows+=("$GAMES"); fire_outs+=("$OUT/firsttest-$pass$SFX-quick-$idx.tsv")
  done
done

echo "发车 ${#fire_names[@]} 份，$WAVE 并发一波"
mkdir -p "$OUT/.pids"
for ((start = 0; start < ${#fire_names[@]}; start += wave_step)); do
  wave_step=0
  n_fires=$(( ${#fire_names[@]} - start ))
  [ "$n_fires" -gt "$WAVE" ] && n_fires=$WAVE
  admit "$n_fires" || exit 1
  marker=$OUT/.firsttest-wave.stamp
  touch "$marker"
  wave_pids=()
  for ((k = 0; k < n_fires; k++)); do
    idx=$((start + k))
    pidf_c="$DOUT/.pids/firsttest-$idx.pid"
    bash tools/league/resident.sh detach "echo \$\$ > $pidf_c; ${fire_cmds[idx]}"
    wave_pids+=("$OUT/.pids/firsttest-$idx.pid")
    sleep 1
  done
  mapfile -t wave_logs < <(wave_logs_collect "$marker" "$n_fires")
  [ "${#wave_logs[@]}" = "$n_fires" ] || { echo "本波 $n_fires 份 detach 日志没找齐（${#wave_logs[@]} 份），停"; exit 1; }
  load_guard
  BARRIER_PIDS="${wave_pids[*]}" barrier_wait "$WAVE_CAP_MIN" "${wave_logs[@]}" || exit 1
  for ((k = 0; k < n_fires; k++)); do
    idx=$((start + k))
    rows=$(awk -F'\t' '$1 != "key1"' "${fire_outs[idx]}" 2>/dev/null | wc -l)
    if [ "$rows" != "${fire_rows[idx]}" ]; then
      retry_task "${fire_names[idx]}" "${fire_cmds[idx]}" "${fire_rows[idx]}" "${fire_outs[idx]}" "$marker" "${wave_logs[@]}" || { echo "${fire_names[idx]} 重试后仍差（首跑日志 ${wave_logs[*]}）"; exit 1; }
      rows=${fire_rows[idx]}
    fi
    echo "  done ${fire_names[idx]}（$rows/${fire_rows[idx]}）"
  done
  wave_step=$n_fires
done

# 汇总：两遍逐对手胜率 + 同基配对差值 + OTK 探针单独行 + 三数（trace_metrics）。
set -o pipefail
"$PY" -I -B -X utf8 - "$OUT" "$SFX" "$GAMES" "$MINE_KEY" "$LOGDIR" "${TASKS[@]}" <<'PY' 2>&1 | tee "$OUT/firsttest$SFX-result.txt" || exit 1
import csv, io, math, sys
from collections import defaultdict
from pathlib import Path

sys.path.insert(0, "tools/league")
import trace_metrics

out, sfx, games, mine_key, logdir = Path(sys.argv[1]), sys.argv[2], int(sys.argv[3]), sys.argv[4], Path(sys.argv[5])
tasks = sys.argv[6:]
Z = 1.959963984540054

def wilson(w, n):
    if n <= 0:
        return 0.0, 1.0
    p, z2, den = w / n, Z * Z, 1 + Z * Z / n
    centre = (p + z2 / (2 * n)) / den
    half = Z / den * math.sqrt(p * (1 - p) / n + z2 / (4 * n * n))
    return max(0.0, centre - half), min(1.0, centre + half)

def load(pass_name):
    rows = {}
    for t in tasks:
        idx, opp, okey, seed = t.split("|")
        f = out / f"firsttest-{pass_name}{sfx}-quick-{idx}.tsv"
        per = []
        lines = f.read_text(encoding="utf-8").splitlines()
        start = next(i for i, l in enumerate(lines) if l.startswith("key1\t"))
        for r in csv.DictReader(io.StringIO("\n".join(lines[start:])), delimiter="\t"):
            if (r.get("key1"), r.get("key2")) != (mine_key, okey):
                sys.exit(f"{f.name} 的对阵 {r.get('key1')} vs {r.get('key2')} 不是任务对阵（旧文件？--force 重跑）")
            per.append(r)
        rows[idx] = (opp, okey, per)
    return rows

# trace 三数：逐对手逐种子（对手空过/空费/blunder——口径在 trace_metrics.py）
trace = {}
for t in tasks:
    idx = t.split("|")[0]
    tdir = logdir / "bv1" / idx
    per = {}
    if tdir.is_dir():
        for p in sorted(tdir.glob("*.log")):
            try:
                per[p.stem.split("-")[-2]] = trace_metrics.game_metrics(str(p))
            except Exception:
                pass
    trace[idx] = per

bv1, r5 = load("bv1"), load("r5")
print(f"== base-v1 首测：同基配对（seat1 模型对换，对手侧恒 round-5 mcts 64/32，每对手 {games} 局）==")
print(f"{'对手':<24}{'bv1':>12}{'r5':>12}{'Δpp':>8}   空过/空费/blunder(bv1 视角)")
tot = defaultdict(lambda: [0, 0])
probe_row = None
for idx in sorted(bv1, key=int):
    opp, okey, per_b = bv1[idx]
    per_r = r5[idx][2]
    wb = sum(1 for r in per_b if r.get("finished") == "1" and r.get("winner") == "1")
    wr = sum(1 for r in per_r if r.get("finished") == "1" and r.get("winner") == "1")
    nb = nr = games
    turns = sum(int(r.get("turns") or 0) for r in per_b) / max(nb, 1)
    mvals = [trace.get(idx, {}).get(str(r.get("seed"))) for r in per_b]
    mvals = [m for m in mvals if m]
    if mvals:
        s = trace_metrics.summary(mvals)
        mstr = f"{s['opp_empty_passes_avg']}/{s['opp_unspent_total_avg']}/{s['blunder_ratio_avg']}"
    else:
        mstr = "-/-/-"
    is_probe = okey == "a8a9185b55be"
    if not is_probe:
        tot["bv1"][0] += wb; tot["bv1"][1] += nb
        tot["r5"][0] += wr; tot["r5"][1] += nr
    line = f"{opp:<24}{wb}/{nb} ({wb/nb*100:.1f}%){wr}/{nr} ({wr/nr*100:.1f}%){(wb-wr)/nb*100:>+7.1f}   {mstr} 回合{turns:.1f}"
    if is_probe:
        probe_row = line
    else:
        print(line)

for k in ("bv1", "r5"):
    w, n = tot[k]
    lo, hi = wilson(w, n)
    print(f"总胜[{k}] {w}/{n} = {w/n*100:.1f}%  Wilson [{lo*100:.1f}, {hi*100:.1f}]")
d = (tot["bv1"][0] - tot["r5"][0]) / max(tot["bv1"][1], 1)
w, n = tot["bv1"][0], tot["bv1"][1]
print(f"同基差值 Δ = {d*100:+.1f}pp（bv1 − r5，正=base-v1 净增益）")
print(f"OTK 探针（不进总账）: {probe_row}")
PY
echo "首测收表完成：$OUT/firsttest$SFX-result.txt"
