#!/usr/bin/env bash
# 配对 A/B（参数化）：bash private/train-run/loop/ab.sh --round N    （DRY_RUN=1 只打印）
# 发车协议：主会话用 run_in_background 发本脚本——内部命令前台（脚本退出即收表完成，原生通知）；
#   失败发现 = 退出码 + private/train-run/round<N>/status.json；无 watcher。
# 判定三块（判定线改革：主锚 = tools/league/train/hsmonk_compare.py 的 HSMonk 逐原型对照，另行跑；
#   这里的三块是防漂移的钉快照线与金丝雀）：
#   1) 镜像 402 局：野猪术镜像锚（KEY）三片 × 67 局——新模型（selfplay/round<N>/aligned-20261222.onnx）
#      对基线（baseline-round<N-1>），加新模型对老师（line-boarlock）。A/B 种子固定 41001..46001：
#      配对比较要同一批镜像局，换种子反而给差值加噪声（沿用既有口径）。
#   2) 钉快照对位：private/train-run/loop/snapshot.pin 指向验收过的最优历史模型（单行宿主路径；pin 缺、
#      指向的文件缺都打印警告并跳过，不中断；快照与基线是同一文件就跳过重复对位），3 片 × 67 局，
#      种子 47001/48001/49001（续接镜像种子，不相交）——A/B 相对量防共谋漂移的绝对钉子。
#      输出 ab-snapshot-$s.tsv，合表 snapshot-r<N>.tsv。
#   3) 多原型矩阵：从 selfplay/round<N>/tasks-r<N>.tsv 抽前 MATRIX_PAIRS 个配对（按总局数排；缺新表
#      退旧 tasks.tsv，历史轮），每配对 30 局 × 新旧各坐一次一号位（--model/--model2 对换）。矩阵种子
#      50001 + 配对×300 + 座位×100，与镜像种子不相交。矩阵的胜负按 manifest（每发一份记「文件|配对|座位」）
#      算——winrates 读不了换座矩阵（座位绑模型，同键合并会把两种座序混成一格）；winrates 只出镜像的表。
# 收表：逐文件核对行数（表头 key1 不算局——cat | wc -l 把表头也数进去的老毛病）；屏障以 logsetup 收尾行
#   为任务边界（矩阵模式没有 finished 汇总行，收尾行 rc≠0 立刻停）。输出按轮次命名：镜像合成
#   ab-r<N>.tsv / teacher-r<N>.tsv（winrates 出 ab-table-r<N>.md），快照合成 snapshot-r<N>.tsv，
#   矩阵合成 ab-matrix-r<N>.tsv + ab-matrix-r<N>-summary.txt（新模型跨座位总胜率与逐配对表）。
set -u
cd "$(git rev-parse --show-toplevel)" || exit 1
LOOP_SCRIPT=ab
source tools/league/container_common.sh
source private/train-run/loop/lib.sh

ROUND=0
while [ $# -gt 0 ]; do
  case "$1" in
    --round) ROUND=${2:-0}; shift 2 ;;
    *) die "不认识的参数：$1（用法：ab.sh --round N）" ;;
  esac
done
loop_init "$ROUND"

KEY=db69f7397791             # 野猪术镜像的牌表键（round-1 以来的 A/B 锚）
MIRROR_SHARDS=3
MIRROR_GAMES=67              # 3 × 67 × 2（对基线 + 对老师）= 402 局
MIRROR_SEED=40001            # 固定：每轮同一批镜像局
MATRIX_PAIRS=${MATRIX_PAIRS:-12}
MATRIX_GAMES=30
MATRIX_SEED=50001            # 50001 + 配对×300 + 座位×100
PIN_FILE=${SNAPSHOT_PIN:-private/train-run/loop/snapshot.pin}   # 钉快照的 pin：单行宿主路径（SNAPSHOT_PIN 给测试换）
WAVE=3
WAVE_CAP_MIN=120
MCTS_SIMS=${MCTS_SIMS:-64}
MCTS_WAVE=${MCTS_WAVE:-32}
NEW_HOST=$HOSTD/aligned-20261222.onnx
OLD_HOST=$HOSTD/$BASELINE.onnx
TASKS=$HOSTD/tasks-r$LOOP_N.tsv
TASKS_FALLBACK=$HOSTD/tasks.tsv   # 历史轮的旧表名
PAIRS_FILE=$HOSTD/ab-matrix-pairs-r$LOOP_N.tsv
MANIFEST=$HOSTD/ab-matrix-manifest-r$LOOP_N.tsv
LOG=$HOSTD/ab-chain.log

tasks_table() {
  # 任务表：新名优先，缺了退旧名（历史轮）。打印宿主路径。
  if [ -s "$TASKS" ]; then echo "$TASKS"
  elif [ -s "$TASKS_FALLBACK" ]; then echo "$TASKS_FALLBACK"
  else echo ""; fi
}

resolve_pin() {
  # resolve_pin [前缀]：读钉快照的 pin 到 SNAP_HOST/SNAP_D。可用回 0；pin 缺、空或指向的文件缺
  # 都打印原因（带前缀）回 1——快照对位整个跳过，不 die。
  local prefix=${1:-} line
  if [ ! -s "$PIN_FILE" ]; then echo "${prefix}快照 pin 缺失（$PIN_FILE）：跳过快照对位"; return 1; fi
  line=$(head -n 1 "$PIN_FILE" | tr -d '\r\n \t')
  if [ -z "$line" ]; then echo "${prefix}快照 pin 是空的（$PIN_FILE）：跳过快照对位"; return 1; fi
  if [ ! -f "$line" ]; then echo "${prefix}快照 pin 指向的文件不在（$line）：跳过快照对位"; return 1; fi
  SNAP_HOST=$line
  case "$SNAP_HOST" in /*) SNAP_D=$SNAP_HOST ;; *) SNAP_D=/src/$SNAP_HOST ;; esac
  return 0
}

# 矩阵配对解析：原型名 → 代表牌表（该原型占比最高的版本；deck_id 缺了用牌表代码的 sha1 键，
# --matrix 两样都认）。输出 行|tag|键1|键2|局数；out=- 只打印。
resolve_pairs() {
  local table=$1 count=$2 out=$3
  python -I -B -X utf8 - "$table" "$count" "$out" <<'PY'
import csv, hashlib, io, json, sys

table, want, out = sys.argv[1], int(sys.argv[2]), sys.argv[3]
meta = json.load(open("data/league/wild-meta-2026-12.json", encoding="utf-8"))
by_name = {a["name"]: a for a in meta["archetypes"]}

def deck_id(side):
    # '@原型名' 取该原型占比最高的版本的牌表（--matrix 认 deck_id 或牌表代码的键）；裸 ID 原样用。
    if not side.startswith("@"):
        return side, side
    arch = by_name.get(side[1:])
    if arch is None:
        return None, None
    best, best_share = None, -1.0
    for v in arch["versions"]:
        if not v.get("code"):
            continue
        s = float(v.get("share_all") or 0)
        if s > best_share:
            best, best_share = v, s
    if best is None:
        return None, None
    ident = best.get("deck_id") or hashlib.sha1(best["code"].encode()).hexdigest()[:12]
    return ident, arch["name"]

pairs = {}
with open(table, encoding="utf-8") as handle:
    for row in csv.reader(io.StringIO(handle.read().replace("\r\n", "\n")), delimiter="|"):
        if len(row) != 4 or not row[0]:
            continue
        pairs[(row[1], row[2])] = pairs.get((row[1], row[2]), 0) + int(row[3])
picked = sorted(pairs.items(), key=lambda kv: (-kv[1], kv[0]))[:want]
lines, dropped = [], []
for p, ((deck, opp), games) in enumerate(picked):
    d1, a1 = deck_id(deck)
    d2, a2 = deck_id(opp)
    if d1 is None or d2 is None:
        dropped.append(f"{deck} 对 {opp}")
        continue
    lines.append(f"{p}|{deck.strip('@')}对{opp.strip('@')}|{d1}|{d2}|{games}")
print(f"矩阵配对：取前 {len(lines)} 个（请求 {want}；{', '.join(dropped) if dropped else '无跳过'}）")
for line in lines:
    p, tag, d1, d2, games = line.split("|")
    print(f"  #{p} {tag.replace('_', ' ')}：{d1} vs {d2}（源配对 {games} 局）")
if out == "-":
    print("配对表（行|tag|键1|键2|源局数）：")
    for line in lines:
        print("  " + line)
else:
    with open(out, "w", encoding="utf-8", newline="\n") as handle:
        handle.write("\n".join(lines) + ("\n" if lines else ""))
PY
}

echo "== round-$LOOP_N 配对 A/B（镜像 $((MIRROR_SHARDS * MIRROR_GAMES * 2)) 局 + 矩阵 $MATRIX_PAIRS 配对 × $MATRIX_GAMES 局 × 双座）=="
if dry_run; then
  echo "[DRY] NEW=$NEW_HOST：$([ -f "$NEW_HOST" ] && echo 在 || echo 不在)（容器视角 $D/aligned-20261222.onnx）"
  echo "[DRY] OLD=$OLD_HOST：$([ -f "$OLD_HOST" ] && echo 在 || echo 不在)（基线 = baseline-round$PREV，由 fit-container.sh 的快照步骤放进来）"
  if resolve_pin "[DRY] "; then
    if [ -f "$OLD_HOST" ] && cmp -s "$SNAP_HOST" "$OLD_HOST"; then
      echo "[DRY] 快照 = 基线（$OLD_HOST 同一文件）：实跑会跳过重复对位（快照 3 发不发）"
    else
      echo "[DRY] 快照 = $SNAP_HOST（容器视角 $SNAP_D）：$MIRROR_SHARDS 片 × $MIRROR_GAMES 局，种子 $((MIRROR_SEED + 7 * 1000))/$((MIRROR_SEED + 8 * 1000))/$((MIRROR_SEED + 9 * 1000))"
    fi
  fi
  table=$(tasks_table)
  echo "[DRY] 任务表：${table:-两代表名都不在}（$([ -n "$table" ] && echo "用 $table")）"
  echo "[DRY] 镜像：$MIRROR_SHARDS 片 × $MIRROR_GAMES 局 × {对基线, 对老师}；种子 $((MIRROR_SEED + 1000)) 起每发 +1000（共 6 发）"
  if [ -n "$table" ]; then
    echo "[DRY] 矩阵配对解析（读 $table）："
    resolve_pairs "$table" "$MATRIX_PAIRS" "-"
  else
    echo "[DRY] 矩阵：无任务表可读，跳过解析"
  fi
  echo "[DRY] 结束（不落盘、不碰容器）"
  exit 0
fi

mkdir -p "$HOSTD"
: > "$LOG"
{
  status_write "ab-start"
  echo "===== round-$LOOP_N paired A/B ====="
  [ -f "$NEW_HOST" ] || die "新模型不在：$NEW_HOST（先跑 fit-container.sh --round $LOOP_N）"
  [ -f "$OLD_HOST" ] || die "基线不在：$OLD_HOST（fit-container.sh 的基线快照步骤会把它放进来）"
  table=$(tasks_table)
  [ -n "$table" ] || die "任务表不在（$TASKS 与 $TASKS_FALLBACK 都缺）：矩阵配对没有来源"
  echo "NEW=$NEW_HOST OLD=$OLD_HOST 任务表=$table"
  snap_shards=0
  if resolve_pin; then
    if cmp -s "$SNAP_HOST" "$OLD_HOST"; then
      echo "快照=基线（$SNAP_HOST 与 $OLD_HOST 同一文件），跳过重复对位"
    else
      snap_shards=$MIRROR_SHARDS
      echo "快照=$SNAP_HOST（容器视角 $SNAP_D）：$snap_shards 片 × $MIRROR_GAMES 局，种子 $((MIRROR_SEED + 7 * 1000))/$((MIRROR_SEED + 8 * 1000))/$((MIRROR_SEED + 9 * 1000))"
    fi
  fi
  if ! resident_running; then
    status_write "ab-resident"
    echo "常驻容器不在，起一个"
    SOLOSTONE_GPU=1 SOLOSTONE_ORT_DEVICE=cuda bash tools/league/resident.sh start || exit 1
    sleep 5
  fi

  kill_leftovers
  warm_build
  rm -f "$HOSTD"/ab-*.tsv "$HOSTD"/ab-table-*.md
  : > "$MANIFEST"

  # 发车清单：名字|CMD|期望局数|宿主输出路径。镜像 6 发（种子 41001..46001，沿用既有口径）+ 矩阵 24 发。
  fire_names=(); fire_cmds=(); fire_rows=(); fire_outs=()
  i=0
  for s in $(seq 0 $((MIRROR_SHARDS - 1))); do
    i=$((i + 1))
    out_host=$HOSTD/ab-mirror-$s.tsv
    fire_names+=("mirror-ab-$s")
    # 命令串走 fire_sim（lib.sh）：搜索档口径随命令串显式进容器（env 不随 detach 过去），launcher=run 保留
    # dotnet run 的构建检查。
    fire_cmds+=("$(fire_sim launcher=run matrix="$KEY" vs="$KEY" \
      games="$MIRROR_GAMES" seed=$((MIRROR_SEED + i * 1000)) policy=mcts opp_policy=mcts \
      model="$D/aligned-20261222.onnx" model2="$D/$BASELINE.onnx" \
      sims="$MCTS_SIMS" wave="$MCTS_WAVE" out="$D/ab-mirror-$s.tsv")")
    fire_rows+=("$MIRROR_GAMES"); fire_outs+=("$out_host")
  done
  for s in $(seq 0 $((MIRROR_SHARDS - 1))); do
    i=$((i + 1))
    out_host=$HOSTD/ab-teacher-$s.tsv
    fire_names+=("mirror-teacher-$s")
    fire_cmds+=("$(fire_sim launcher=run matrix="$KEY" vs="$KEY" \
      games="$MIRROR_GAMES" seed=$((MIRROR_SEED + i * 1000)) policy=mcts opp_policy=line-boarlock \
      model="$D/aligned-20261222.onnx" \
      sims="$MCTS_SIMS" wave="$MCTS_WAVE" out="$D/ab-teacher-$s.tsv")")
    fire_rows+=("$MIRROR_GAMES"); fire_outs+=("$out_host")
  done
  if [ "$snap_shards" -gt 0 ]; then
    # 钉快照：参数形状照镜像对基线那组，对手换成快照模型（种子续接 i=7..9 → 47001/48001/49001，与镜像/矩阵不相交）。
    for s in $(seq 0 $((snap_shards - 1))); do
      i=$((i + 1))
      out_host=$HOSTD/ab-snapshot-$s.tsv
      fire_names+=("mirror-snapshot-$s")
      fire_cmds+=("$(fire_sim launcher=run matrix="$KEY" vs="$KEY" \
        games="$MIRROR_GAMES" seed=$((MIRROR_SEED + i * 1000)) policy=mcts opp_policy=mcts \
        model="$D/aligned-20261222.onnx" model2="$SNAP_D" \
        sims="$MCTS_SIMS" wave="$MCTS_WAVE" out="$D/ab-snapshot-$s.tsv")")
      fire_rows+=("$MIRROR_GAMES"); fire_outs+=("$out_host")
    done
  fi
  resolve_pairs "$table" "$MATRIX_PAIRS" "$PAIRS_FILE" || die "矩阵配对解析失败"
  [ -s "$PAIRS_FILE" ] || die "矩阵配对表是空的（原型都解析不出牌表？）：$PAIRS_FILE"
  while IFS='|' read -r p tag d1 d2 games; do
    for s in 0 1; do
      seed=$((MATRIX_SEED + p * 300 + s * 100))
      if [ "$s" = 0 ]; then seat=new1; m1=$D/aligned-20261222.onnx; m2=$D/$BASELINE.onnx
      else seat=old1; m1=$D/$BASELINE.onnx; m2=$D/aligned-20261222.onnx; fi
      out_host=$HOSTD/ab-matrix-p$p-$seat.tsv
      shard=""
      [ "$d1" != "$d2" ] && shard=1/2   # 同键两副去重后只剩镜像对，不能再切片
      fire_names+=("matrix-p$p-$seat")
      fire_cmds+=("$(fire_sim launcher=run matrix="$d1,$d2" vs="$d1" shard="$shard" \
        games="$MATRIX_GAMES" seed="$seed" policy=mcts opp_policy=mcts \
        model="$m1" model2="$m2" \
        sims="$MCTS_SIMS" wave="$MCTS_WAVE" out="$D/ab-matrix-p$p-$seat.tsv")")
      fire_rows+=("$MATRIX_GAMES"); fire_outs+=("$out_host")
      printf '%s|%s|%s\n' "$out_host" "$tag" "$seat" >> "$MANIFEST"
    done
  done < "$PAIRS_FILE"
  echo "发车 ${#fire_names[@]} 份（镜像 6 + 快照 $snap_shards + 矩阵 $(( ${#fire_names[@]} - 6 - snap_shards ))），$WAVE 并发一波"
  status_write "ab-pending"

  wave=0
  for ((start = 0; start < ${#fire_names[@]}; start += WAVE)); do
    wave=$((wave + 1))
    status_write "ab-wave-$wave"
    echo "===== 第 $wave 波 ====="
    n_fires=$(( ${#fire_names[@]} - start ))
    [ "$n_fires" -gt "$WAVE" ] && n_fires=$WAVE
    marker=$HOSTD/.ab-wave.stamp
    touch "$marker"
    for ((k = 0; k < n_fires; k++)); do
      idx=$((start + k))
      bash tools/league/resident.sh detach "${fire_cmds[idx]}"
      echo "  fired ${fire_names[idx]}（${fire_rows[idx]} 局）"
      sleep 1
    done
    mapfile -t wave_logs < <(wave_logs_collect "$marker" "$n_fires")
    [ "${#wave_logs[@]}" = "$n_fires" ] || { echo "本波 $n_fires 份 detach 日志没找齐（${#wave_logs[@]} 份），停"; exit 1; }
    barrier_wait "$WAVE_CAP_MIN" "${wave_logs[@]}" || exit 1
    for ((k = 0; k < n_fires; k++)); do
      idx=$((start + k))
      rows=$(awk -F'\t' '$1 != "key1"' "${fire_outs[idx]}" 2>/dev/null | wc -l)
      [ "$rows" = "${fire_rows[idx]}" ] || { echo "${fire_names[idx]} 的 ${fire_outs[idx]} 是 $rows 行、期望 ${fire_rows[idx]}：查 ${wave_logs[*]}"; exit 1; }
      echo "  done ${fire_names[idx]}（$rows/$((fire_rows[idx]))）"
    done
  done

  # 合表与判定（矩阵 tsv 的胜负按 manifest 算：座位绑模型，winrates 读不了换座矩阵）。
  status_write "ab-collect"
  cat "$HOSTD"/ab-mirror-*.tsv > "$HOSTD/ab-r$LOOP_N.tsv"
  cat "$HOSTD"/ab-teacher-*.tsv > "$HOSTD/teacher-r$LOOP_N.tsv"
  if [ "$snap_shards" -gt 0 ]; then
    cat "$HOSTD"/ab-snapshot-*.tsv > "$HOSTD/snapshot-r$LOOP_N.tsv"
    s_rows=$(awk -F'\t' '$1 != "key1"' "$HOSTD/snapshot-r$LOOP_N.tsv" | wc -l)
  else
    s_rows=0
  fi
  cat "$HOSTD"/ab-matrix-p*.tsv > "$HOSTD/ab-matrix-r$LOOP_N.tsv"
  ab_rows=$(awk -F'\t' '$1 != "key1"' "$HOSTD/ab-r$LOOP_N.tsv" | wc -l)
  t_rows=$(awk -F'\t' '$1 != "key1"' "$HOSTD/teacher-r$LOOP_N.tsv" | wc -l)
  m_rows=$(awk -F'\t' '$1 != "key1"' "$HOSTD/ab-matrix-r$LOOP_N.tsv" | wc -l)
  echo "合表：ab-r$LOOP_N.tsv（$ab_rows 局）、teacher-r$LOOP_N.tsv（$t_rows 局）、snapshot-r$LOOP_N.tsv（$s_rows 局）、ab-matrix-r$LOOP_N.tsv（$m_rows 局）"
  echo "镜像判定（新模型坐一号位，winner=1 即新模型胜；≥50% 线标 PASS/FAIL）："
  judge_files=("$HOSTD/ab-r$LOOP_N.tsv" "$HOSTD/teacher-r$LOOP_N.tsv")
  [ "$snap_shards" -gt 0 ] && judge_files+=("$HOSTD/snapshot-r$LOOP_N.tsv")
  python -I -B -X utf8 - "${judge_files[@]}" <<'PY'
import csv, io, sys
from pathlib import Path

def score(path):
    rows = [r for r in csv.DictReader(io.StringIO(Path(path).read_text(encoding="utf-8")), delimiter="\t") if r.get("key1")]
    games = [r for r in rows if r.get("finished") == "1" and r.get("tied") != "1"]
    wins = sum(1 for r in games if r.get("winner") == "1")
    name = Path(path).name
    return name, wins, len(games), len(rows)

for path in sys.argv[1:]:
    name, wins, games, total = score(path)
    label = "对基线" if "ab-r" in name else "对老师" if "teacher-r" in name else "对快照"
    pct = 100 * wins / max(1, games)
    mark = "PASS" if pct >= 50.0 else "FAIL"
    print(f"  {name}：{label} {wins}/{games} = {pct:.1f}% [{mark}]（{total} 行）")
PY
  python -I -B -X utf8 tools/league/winrates.py "$HOSTD/ab-r$LOOP_N.tsv" --lists "$HOSTD/ab-table-r$LOOP_N.md" > /dev/null 2>&1 \
    && echo "镜像胜率表：$HOSTD/ab-table-r$LOOP_N.md"
  echo "矩阵判定（新模型跨座位总胜率）："
  python -I -B -X utf8 - "$MANIFEST" "$HOSTD/ab-matrix-r$LOOP_N-summary.txt" <<'PY'
import csv, io, sys
from pathlib import Path

manifest, out = Path(sys.argv[1]), sys.argv[2]
new_games = new_wins = 0
per = {}
for line in manifest.read_text(encoding="utf-8").splitlines():
    if not line.strip():
        continue
    file, pair, seating = line.split("|")
    text = Path(file).read_text(encoding="utf-8")
    lines = text.splitlines()
    start = next(i for i, l in enumerate(lines) if l.startswith("key1\t"))
    for row in csv.DictReader(io.StringIO("\n".join(lines[start:])), delimiter="\t"):
        if row.get("finished") != "1" or row.get("tied") == "1" or not row.get("winner"):
            continue
        new_seat = "1" if seating == "new1" else "2"
        win = row["winner"] == new_seat
        new_games += 1
        new_wins += win
        cell = per.setdefault(pair, [0, 0])
        cell[0] += 1
        cell[1] += win
report = [f"矩阵 A/B：新模型跨 {len(per)} 个配对共 {new_games} 局，胜 {new_wins}（{100 * new_wins / max(1, new_games):.1f}%）"]
for pair, (games, wins) in sorted(per.items()):
    report.append(f"  {pair.replace('_', ' ')}：{wins}/{games} = {100 * wins / games:.1f}%")
print("\n".join(report))
Path(out).write_text("\n".join(report) + "\n", encoding="utf-8", newline="\n")
PY
  status_write "ab-done"
  echo "A/B 完成：$HOSTD/ab-r$LOOP_N.tsv（镜像）、$HOSTD/snapshot-r$LOOP_N.tsv（快照）与 $HOSTD/ab-matrix-r$LOOP_N-summary.txt（矩阵）"
} >> "$LOG" 2>&1
rc=$?
[ "$rc" = 0 ] && echo "ab done rc=$rc" || echo "ab FAILED rc=$rc"
tail -8 "$LOG" | cut -c1-240
exit $rc
