#!/usr/bin/env bash
# 默认验证工作区快照。--tree 在挂载树执行，--head 只验证已提交内容。
# bash tools/league/proof-run.sh [--fast|--tree|--head] [--all|league-samples card-AV_293 ...]
set -uo pipefail
cd "$(git rev-parse --show-toplevel)" || exit 1
source tools/league/container_common.sh
mode=--fast
case ${1:-} in --fast|--tree|--head) mode=$1; shift ;; esac
if [[ ${1:-} == --all ]]; then
  shift
  [[ $# == 0 ]] || { echo "proof-run: --all takes no names" >&2; exit 2; }
fi
cmd='dotnet "$SOLOSTONE_BUILD_CACHE/artifacts/bin/LeagueProof/release/LeagueProof.dll"'
for name in "$@"; do
  [[ $name =~ ^[a-zA-Z0-9_][a-zA-Z0-9_.-]*$ ]] || { echo "proof-run: invalid name $name" >&2; exit 2; }
  cmd+=" --$name-only"
done
runner=(bash tools/league/rc.sh "$mode")
if [[ $mode == --tree ]]; then
  runner=(bash tools/league/container.sh)
  if resident_running; then runner=(bash tools/league/resident.sh exec); fi
fi
# 保留入口的失败码。即使命令返回零，也必须看到 runner 的非空通过汇总。
"${runner[@]}" "$cmd" 2>&1 | awk '
  /^PASS [1-9][0-9]* league proofs( |$)/ { passed=1 }
  /^FAIL/ { failed=1 }
  /build-gate:|^container:|^rc:|build: |^PASS|^FAIL|error CS|error MSB|Proof.Failure|无法|Exception|Error:/ { remaining=3 }
  remaining>0 { print; remaining--; fflush() }
  END { if (!passed || failed) { print "proof-run: missing successful proof summary"; exit 1 } }'
status=("${PIPESTATUS[@]}")
if (( status[0] )); then exit "${status[0]}"; fi
exit "${status[1]}"
