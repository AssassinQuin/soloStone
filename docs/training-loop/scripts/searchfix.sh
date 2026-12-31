#!/usr/bin/env bash
# searchfix-ab（停机计数解冻判定件，binding §3 / RESUME-round8「搜索尺子修复」协议步骤 1）：
# 同一模型（round-5 aligned）修前/修后两臂对老师线（line-boarlock）各 600 局同种子配对。
# 修前二进制 = fec84589 worktree（.worktrees/searchfix-pre）构建，构建缓存 /cache/build-searchfix-pre
# （不碰 /cache/build-src 现役产物）；修后 = 现役产物（warm_build 闸保证与现役源一致）。对阵 = 野猪术
# 镜像 db69f7397791（同 deconfound t0 格），seat1 = mcts 64/32 驾模型，seat2 = line-boarlock；
# 10 片 × 60 局 = 600 局/臂，逐局种子 = 种子基+i、先手逐局交替（--seed/--games 定，两臂逐局同种子同先手）。
# 配对差值 = 搜索修复的净效应；过线 = 修后 ≥ 修前（协议预期显著正）。产出 expert-lines/searchfix-result.txt。
# 参数一次只改一项纪律：本脚本不动任何搜索参数（sims/wave 与历史 gate 同档 64/32）。
# 用法：bash private/train-run/expert-lines/searchfix.sh [--games N] [--shards N] [--concurrency N] [--force]
set -u
cd "$(git rev-parse --show-toplevel)" || exit 1
PY=$(command -v python || command -v python3) || { echo "无 python"; exit 1; }
LOOP_SCRIPT=searchfix
source tools/league/container_common.sh
source private/train-run/loop/lib.sh

KEY=db69f7397791
MODEL=/src/private/train-run/selfplay/round5/aligned-20261222.onnx
WT_HOST=.worktrees/searchfix-pre
WT=/src/$WT_HOST
PRE_BIN=/cache/build-searchfix-pre/artifacts/bin/LeagueSim/release/LeagueSim
POST_BIN=/cache/build-src/artifacts/bin/LeagueSim/release/LeagueSim
GAMES=60; SHARDS=10; WAVE=${WAVE:-2}; WAVE_CAP_MIN=${WAVE_CAP_MIN:-90}
SIMS=64; MWAVE=32; SEED_BASE=51000
OUT=private/train-run/expert-lines
DOUT=/src/$OUT
FORCE=0
while [ $# -gt 0 ]; do
  case "$1" in
    --games) GAMES=${2:?--games 需要数字}; shift 2 ;;
    --shards) SHARDS=${2:?--shards 需要数字}; shift 2 ;;
    --concurrency) WAVE=${2:?--concurrency 需要数字}; shift 2 ;;
    --force) FORCE=1 ;;
    *) die "未知参数 $1" ;;
  esac
done
[ $((GAMES % 2)) -eq 0 ] || die "--games 必须为偶数（先手交替配平）"

[ -f "${MODEL#/src/}" ] || die "round-5 模型不在：$MODEL"
git cat-file -t fec84589 >/dev/null 2>&1 || die "fec84589 不在仓库里"
HEAD_SHORT=$(git rev-parse --short HEAD)

echo "== searchfix-ab：round5 aligned（mcts $SIMS/$MWAVE，SOLOSTONE_GUMBEL=0）对 line-boarlock，野猪术镜像 $KEY，修前(fec84589)/修后($HEAD_SHORT 现役) 两臂 × $SHARDS 片 × $GAMES 局，种子 $((SEED_BASE+1)) 起步进 100，$WAVE 并发 =="
if dry_run; then
  echo "[DRY] 修前二进制：$PRE_BIN"
  echo "[DRY] 修后二进制：$POST_BIN"
  echo "[DRY] 结束（不落盘、不碰容器）"
  exit 0
fi

# 修前 worktree：宿主 git 起，挂载进容器就是 $WT。
if [ ! -d "$WT_HOST" ]; then
  git worktree add --detach "$WT_HOST" fec84589 || exit 1
fi

if ! resident_running; then
  echo "常驻容器不在，起一个"
  SOLOSTONE_GPU=1 SOLOSTONE_ORT_DEVICE=cuda bash tools/league/resident.sh start || exit 1
  sleep 5
fi
# 修前二进制：worktree 源走自己的构建缓存；闸是源哈希的，重跑无变化时是 no-op。
bash tools/league/resident.sh exec "cd $WT && SOLOSTONE_BUILD_CACHE=/cache/build-searchfix-pre SOLOSTONE_GATE_ROOTS='engine sim' bash tools/league/build_gate.sh" || exit 1
bash tools/league/resident.sh exec "test -x $PRE_BIN" || { echo "修前二进制没落地：$PRE_BIN"; exit 1; }
# 修后二进制：主树构建闸（源变了重编，没变 no-op）。
warm_build
kill_leftovers

fire_names=(); fire_cmds=(); fire_rows=(); fire_outs=()
for pass in pre post; do
  for ((i = 0; i < SHARDS; i++)); do
    rows=$(awk -F'\t' '$1 != "key1"' "$OUT/searchfix-$pass-$i.tsv" 2>/dev/null | wc -l)
    if [ "$rows" = "$GAMES" ] && [ "$FORCE" = 0 ]; then echo "  skip $pass-$i（已有 $rows/$GAMES 行）"; continue; fi
    rm -f "$OUT/searchfix-$pass-$i.tsv"
    seed=$((SEED_BASE + 1 + i * 100))
    if [ "$pass" = pre ]; then
      # 修前臂：LEAGUESIM_BIN 在 fire_sim 调用时展开，局部覆盖即指向旧二进制（launcher=bin）。
      cmd="$(LEAGUESIM_BIN=$PRE_BIN fire_sim gumbel=0 matrix="$KEY" vs="$KEY" \
        games="$GAMES" seed="$seed" policy=mcts opp_policy=line-boarlock \
        model="$MODEL" sims="$SIMS" wave="$MWAVE" out="$DOUT/searchfix-$pass-$i.tsv")"
    else
      cmd="$(fire_sim gumbel=0 matrix="$KEY" vs="$KEY" \
        games="$GAMES" seed="$seed" policy=mcts opp_policy=line-boarlock \
        model="$MODEL" sims="$SIMS" wave="$MWAVE" out="$DOUT/searchfix-$pass-$i.tsv")"
    fi
    fire_names+=("$pass-$i")
    fire_cmds+=("$cmd")
    fire_rows+=("$GAMES"); fire_outs+=("$OUT/searchfix-$pass-$i.tsv")
  done
done

echo "发车 ${#fire_names[@]} 份，$WAVE 并发一波"
mkdir -p "$OUT/.pids"
for ((start = 0; start < ${#fire_names[@]}; start += wave_step)); do
  wave_step=0
  n_fires=$(( ${#fire_names[@]} - start ))
  [ "$n_fires" -gt "$WAVE" ] && n_fires=$WAVE
  admit "$n_fires" || exit 1
  marker=$OUT/.searchfix-wave.stamp
  touch "$marker"
  wave_pids=()
  for ((k = 0; k < n_fires; k++)); do
    idx=$((start + k))
    pidf="$DOUT/.pids/searchfix-$idx.pid"
    bash tools/league/resident.sh detach "echo \$\$ > $pidf; ${fire_cmds[idx]}"
    wave_pids+=("$OUT/.pids/searchfix-$idx.pid")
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

# 收表：两臂胜率（Wilson）、逐局同种子配对（先手一致性核对）、McNemar 精确检验、回合/平局/未完局。
set -o pipefail
"$PY" -I -B -X utf8 - "$OUT" "$GAMES" "$SHARDS" "$HEAD_SHORT" <<'PY' 2>&1 | tee "$OUT/searchfix-result.txt" || exit 1
import csv, io, math, sys
from pathlib import Path

out, games, shards, head = Path(sys.argv[1]), int(sys.argv[2]), int(sys.argv[3]), sys.argv[4]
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
        f = out / f"searchfix-{arm}-{i}.tsv"
        lines = f.read_text(encoding="utf-8").splitlines()
        start = next(j for j, l in enumerate(lines) if l.startswith("key1\t"))
        for r in csv.DictReader(io.StringIO("\n".join(lines[start:])), delimiter="\t"):
            seed = int(r["seed"])
            if seed in per:
                sys.exit(f"{f.name} 种子 {seed} 重复（旧文件混入？--force 重跑）")
            per[seed] = r
    return per

def decided(r): return r.get("finished") == "1" and r.get("tied") != "1"
def won(r): return decided(r) and r.get("winner") == "1"

pre, post = load("pre"), load("post")
if set(pre) != set(post):
    only_p = sorted(set(pre) - set(post))[:5]
    only_q = sorted(set(post) - set(pre))[:5]
    sys.exit(f"配对不完整：修前 {len(pre)} 局 / 修后 {len(post)} 局，种子集不一致（仅修前 {only_p}… 仅修后 {only_q}…）")

def stat(rows):
    n = sum(1 for r in rows.values() if decided(r))
    w = sum(1 for r in rows.values() if won(r))
    ties = sum(1 for r in rows.values() if r.get("tied") == "1")
    unf = sum(1 for r in rows.values() if r.get("finished") != "1")
    turns = sum(int(r.get("turns") or 0) for r in rows.values() if decided(r))
    return w, n, ties, unf, (turns / n if n else 0.0)

wp, np_, tp, up, tpn = stat(pre)
wq, nq, tq, uq, tqn = stat(post)
lop, hip = wilson(wp, np_)
loq, hiq = wilson(wq, nq)

# 配对分歧：双方都分出胜负的种子。b = 修前胜修后负，c = 修前负修后胜。
b = c = both = 0
first_bad = []
for seed in sorted(pre):
    rp, rq = pre[seed], post[seed]
    if int(rp["first"]) != int(rq["first"]):
        first_bad.append(seed)
    if decided(rp) and decided(rq):
        both += 1
        if won(rp) and not won(rq): b += 1
        elif won(rq) and not won(rp): c += 1
if first_bad:
    sys.exit(f"先手不一致的种子：{first_bad[:5]}…（配对失效，查两臂 --seed/--games）")

def binom_le(k, n):
    return sum(math.comb(n, i) for i in range(k + 1)) / 2 ** n

m = b + c
p_two = min(1.0, 2 * binom_le(min(b, c), m)) if m > 0 else 1.0

print(f"== searchfix-ab：round5 aligned（mcts 64/32，SOLOSTONE_GUMBEL=0）对 line-boarlock（野猪术镜像），同种子配对 ==")
print(f"修前 = fec84589 worktree 构建，修后 = {head} 现役产物；每臂 {len(pre)} 局（{shards} 片 × {games}），先手逐局交替两臂一致")
print(f"")
print(f"修前  对老师 {wp}/{np_} = {wp/np_*100:.1f}%  Wilson [{lop*100:.1f}, {hip*100:.1f}]   回合均值 {tpn:.1f}  平局 {tp}  未完 {up}")
print(f"修后  对老师 {wq}/{nq} = {wq/nq*100:.1f}%  Wilson [{loq*100:.1f}, {hiq*100:.1f}]   回合均值 {tqn:.1f}  平局 {tq}  未完 {uq}")
d = (wq / nq - wp / np_) * 100
print(f"配对差值 Δ = {d:+.1f}pp（修后 − 修前，正 = 搜索修复净增益）")
print(f"配对分歧（双方分出胜负 {both} 局）：修前独胜 {b} / 修后独胜 {c}，McNemar 精确 p = {p_two:.4g}")
if wq >= wp:
    print(f"过线判定：修后 {wq/nq*100:.1f}% ≥ 修前 {wp/np_*100:.1f}% → 过线（协议口径 修后 ≥ 修前；预期显著正，Δ 与 p 见上）")
else:
    print(f"过线判定：修后 {wq/nq*100:.1f}% < 修前 {wp/np_*100:.1f}% → 不过线（预期显著正未成立，走 NEEDS-ATTENTION）")
PY
echo "searchfix-ab 收表完成：$OUT/searchfix-result.txt"
