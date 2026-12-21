#!/bin/sh
# C# LSP 桥（2026-12-21）：Claude Code 的 LSP 配置指向本脚本（stdio）。
# solostone-dev 镜像里有 SDK；csharp-ls 装进专用卷 solostone-lsp-dotnet（跨容器重建存活），
# 容器按需起、名字固定，仓库挂到 /src。首次启动要加载整个仓库，可能要几分钟。
set -e
ROOT=$(cd "$(dirname "$0")/../.." && pwd)
NAME=solostone-lsp

docker inspect "$NAME" >/dev/null 2>&1 || \
  docker run -d --name "$NAME" \
    -v "$ROOT:/src" \
    -v solostone-work:/cache \
    -v solostone-lsp-dotnet:/home/app/.dotnet \
    -e NUGET_PACKAGES=/cache/.nuget/packages \
    -e SOLOSTONE_BUILD_CACHE=/cache/build-src -e SOLOSTONE_REPO=/src \
    -e DOTNET_ROLL_FORWARD=LatestMajor \
    -w /src solostone-dev sleep infinity >/dev/null

docker exec "$NAME" sh -c 'command -v csharp-ls >/dev/null 2>&1 || dotnet tool install --global csharp-ls' >/dev/null

[ "$#" -eq 0 ] && set -- /src
exec docker exec -i -e DOTNET_ROLL_FORWARD=LatestMajor "$NAME" /home/app/.dotnet/tools/csharp-ls "$@"
