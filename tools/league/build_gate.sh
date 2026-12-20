#!/usr/bin/env bash

# 源内容哈希闸（负责人 2026-12-20：「修复容器构建执行时不是新版本代码问题，这个出现好多次了，搜索通用方案」）。
# 业界的通用解：bind mount / tar 往返的 mtime 不可信（Docker 文档明载 macOS 事件不全、Windows 共享同类不可靠；
# rsync --checksum、Bazel 内容寻址、mutagen 全都收敛在「内容哈希做变更检测」），而 .NET 侧的根是 MSBuild 的
# 时间戳增量检查（FastUpToDateCheck/CoreCompile 都按时间戳跳过）。所以这里：每个项目 obj/ 里留一份「源内容
# 哈希」戳，运行前重算比对——不一致就 --no-incremental 强制全量重编（只在真变了时发生，慢一次买正确），
# 一致就直接跑，零开销。SOLOSTONE_NO_GATE=1 跳过（只想要速度、自己保证新鲜时用）。
# 依赖顺序：被依赖的项目先建。本仓库现在只有 SabberStoneCore 一个库，排第一；以后加库照这个规矩排。

set -u
if [[ ${SOLOSTONE_NO_GATE:-0} == 1 ]]; then exit 0; fi

# 配置（tools/league/logging.conf 是唯一配置处；环境变量已设的优先于 conf）。
while IFS='=' read -r key value; do
  [[ $key =~ ^[A-Z_]+$ && -z ${!key:-} ]] && export "$key=$value"
done < <(grep -E '^[A-Za-z_]+=' "$(dirname "${BASH_SOURCE[0]}")/logging.conf" 2>/dev/null)

# 只认真项目根（白名单 SOLOSTONE_GATE_ROOTS；.superpowers、private 等本地草稿区里的旧工程拷贝不进闸），
# SOLOSTONE_GATE_FIRST 指的库排最前（被依赖的先建）。
roots=${SOLOSTONE_GATE_ROOTS:-engine sim tests tools}
first=${SOLOSTONE_GATE_FIRST:-engine/SabberStoneCore/SabberStoneCore.csproj}
projects=$( { [[ -n $first ]] && find "$first" -name '*.csproj' -not -path '*/bin/*' -not -path '*/obj/*' 2>/dev/null; \
              for r in $roots; do find "$r" -name '*.csproj' -not -path '*/bin/*' -not -path '*/obj/*' 2>/dev/null; done; } \
            | LC_ALL=C sort -u )

while IFS= read -r proj; do
  [[ -n "$proj" ]] || continue
  hash=$( (find "$proj" -path "$proj/obj" -prune -o -path "$proj/bin" -prune -o \
             -type f \( -name '*.cs' -o -name '*.csproj' \) -print0 2>/dev/null \
           | LC_ALL=C sort -z | xargs -0 -r sha1sum | sha1sum) | awk '{print $1}')
  objdir="$(dirname "$proj")/obj"
  stamp="$objdir/$(basename "$proj" .csproj).sourcehash"
  if [[ -f "$stamp" && "$(cat "$stamp" 2>/dev/null)" == "$hash" ]]; then continue; fi
  echo "build-gate: ${proj#./} 的源内容与上次构建的哈希戳不一致，--no-incremental 重编（内容变了就一定要重编，mtime 靠不住）"
  dotnet build "$proj" -c Release --no-incremental --nologo -v minimal || exit 1
  mkdir -p "$objdir"
  printf '%s' "$hash" > "$stamp"
done <<EOF
$projects
EOF
exit 0
