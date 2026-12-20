#!/usr/bin/env bash

# 对手池覆盖率问答（负责人 2026-12-20：机械交互脚本化）。跑 cardcov（容器，挂在树上），
# tsv 落 private/logs/gauge/，按旗子只打印想要的行——不再每次手拼 awk/cut。
# 用法:
#   bash tools/league/cardcov-ask.sh                # 摘要三行（cards/decks/games）
#   bash tools/league/cardcov-ask.sh --no-behaviour # 无行为的池卡清单
#   bash tools/league/cardcov-ask.sh --unplayable   # 开不了的牌表清单（含 blocked/approx）
#   bash tools/league/cardcov-ask.sh --all-rows     # 全量 tsv 路径提示（自己看）
set -uo pipefail
ROOT=$(git rev-parse --show-toplevel)
STAMP=$(date -u +%Y%m%dT%H%M%SZ)
CARDS="private/logs/gauge/cards-$STAMP.tsv"
DECKS="private/logs/gauge/decks-$STAMP.tsv"
cd "$ROOT"
COPYFILE_DISABLE=1 bash tools/league/container.sh "cd /src && dotnet run -c Release --project tools/league/coverage/cardcov.csproj -- data/league/wild-meta-2026-12.json $CARDS $DECKS 2>/dev/null | grep -E '^(SUMMARY|DECKS|GAMES)' || true"
rc=${PIPESTATUS[0]}
case ${1:-} in
  --no-behaviour) awk -F'\t' 'NR>1 && $1!="impl"' "$CARDS" | cut -f1,2,4,5 ;;
  --unplayable)   awk -F'\t' 'NR>1 && $1!="playable"' "$DECKS" | cut -f1,2,3 ;;
  --all-rows)     echo "cards: $CARDS"; echo "decks: $DECKS" ;;
  *) : ;;
esac
exit "$rc"
