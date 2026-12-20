#!/usr/bin/env bash

# 跑 league proof 只回有用行（负责人 2026-12-20：「耗费 token 的机械化、重复步骤流程，全部使用本地脚本实现」）。
# 用法:
#   bash tools/league/proof-run.sh [--fast] [--all] [<proof 名>...]   # 名字不带 -only 后缀
# 输出只保留：build-gate 重编行、build 戳、PASS/FAIL 行和失败信息（FAIL 后两行）、error CS 行；
# MSBuild 警告、restore、workload 提示全部滤掉。退出码 = proof 的退出码。
# 例: bash tools/league/proof-run.sh --fast league-facts card-AV_293

set -uo pipefail
MODE=--fast
if [[ ${1:-} == --fast ]]; then MODE=--fast; shift; fi
if [[ ${1:-} == --tree ]]; then MODE=; shift; fi

ROOT=$(git rev-parse --show-toplevel)
ARGS=()
if [[ ${1:-} == --all ]]; then
  shift
else
  for name in "$@"; do ARGS+=("--$name-only"); done
fi

cd "$ROOT"
# 常驻容器在位时走 exec（输出自动 tee + console 循环镜像进 docker logs——负责人 2026-12-20：
# 短时间验证也要默认打印日志）；不在位走 container.sh（临时容器，日志落 private/logs/container/）。
if docker ps -q -f name=solostone-resident 2>/dev/null | grep -q .; then
  # 走 resident.sh exec：stdout 保持原样给下面的过滤，日志按统一格式落盘（private/logs/container/exec-*.log）。
  bash tools/league/resident.sh exec \
    'cd /src && dotnet run -c Release --project tests/league/LeagueProof.csproj '"${ARGS[*]:-}"'' \
    | grep -E 'build-gate:|build: |^PASS|^FAIL|error CS|error MSB|Proof.Failure|无法|Exception' -A 2 \
    | grep -v -- '--$'
  exit "${PIPESTATUS[0]}"
fi
# 不写 cd /src：tree 模式容器的工作目录就是 /src（-w /src），fast 模式的同步段已经 cd 进 $SOLOSTONE_DIR
# （/cache/tree-*）；写死 cd /src 会在 fast 模式上炸（2026-12-20 实测：构建全绿、命令挂在这）。
COPYFILE_DISABLE=1 bash tools/league/container.sh $MODE 'dotnet run -c Release --project tests/league/LeagueProof.csproj '"${ARGS[*]:-}"' 2>&1' \
  | grep -E 'build-gate:|build: |^PASS|^FAIL|error CS|error MSB|Proof.Failure|无法|Exception' -A 2 \
  | grep -v -- '--$'
exit "${PIPESTATUS[0]}"
