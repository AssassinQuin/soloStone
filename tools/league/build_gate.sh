#!/usr/bin/env bash

# 容器挂载和同步可能保留旧时间戳，按源码、资源与项目引用的内容判断是否重编。
# 只在构建成功后写戳，防止失败重试直接使用上次的 DLL。

set -uo pipefail
: "${SOLOSTONE_BUILD_CACHE:?build-gate: use container.sh or resident.sh}"

# 配置（tools/league/logging.conf 是唯一配置处；环境变量已设的优先于 conf）。
while IFS='=' read -r key value; do
  [[ $key =~ ^[A-Z_]+$ && -z ${!key:-} ]] && export "$key=$value"
done < <(grep -E '^[A-Za-z_]+=' "$(dirname "${BASH_SOURCE[0]}")/logging.conf" 2>/dev/null)

# 只扫描正式源码树。缺少必需工程时不能沿用其旧输出。
for project in ${SOLOSTONE_GATE_REQUIRED:?missing gate configuration}; do
  [[ -f $project ]] || { echo "build-gate: missing $project" >&2; exit 1; }
done
projects=$(find ${SOLOSTONE_GATE_ROOTS:?missing gate roots} -name '*.csproj' -not -path '*/bin/*' -not -path '*/obj/*' | LC_ALL=C sort -u) || exit 1
python3 -I -B "$(dirname "${BASH_SOURCE[0]}")/build_inputs.py" --verify <<< "$projects" || exit 1

# ONNX 原生库平铺（2026-12-21，归一构建的最后一环）：gpu.linux 包不带 runtime.json，deps.json 里永远没有
# 原生条目，hostpolicy 只按输出根平铺探测 libonnxruntime.so。且官方包只带 linux-x64：aarch64 机器（这台
# Mac 的容器）上 x64 的 .so 根本加载不了（dlopen 报 ENOENT），要 用播种到卷上的 CPU 版（private/train-venv
# 里 pip onnxruntime 的 aarch64 库，2026-12-21 播种 /cache/libonnxruntime-aarch64/）；x86_64 的 GPU 机器用包。
if [[ -n ${SOLOSTONE_BUILD_CACHE:-} ]]; then
  arch=$(uname -m)
  if [[ $arch == aarch64 ]]; then
    seed=/cache/libonnxruntime-aarch64
    [[ -e $seed/libonnxruntime.so ]] || ln -s libonnxruntime.so.1.32.0 "$seed/libonnxruntime.so" 2>/dev/null
  fi
  while IFS= read -r dll; do
    dir=$(dirname "$dll")
    if [[ $arch == aarch64 ]]; then
      cp -u "$seed/libonnxruntime.so" "$dir/libonnxruntime.so" 2>/dev/null
      cp -u "$seed"/libonnxruntime_providers_shared.so "$dir/" 2>/dev/null
    else
      find "${NUGET_PACKAGES:-/cache/.nuget/packages}"/microsoft.ml.onnxruntime.gpu.linux -path "*linux-x64/native/*.so" \
        -exec cp -u {} "$dir/" \; 2>/dev/null
    fi
  done < <(find "$SOLOSTONE_BUILD_CACHE/artifacts/bin" -name "Microsoft.ML.OnnxRuntime.dll" 2>/dev/null)
fi
exit 0
