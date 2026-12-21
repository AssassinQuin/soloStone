#!/bin/sh
# C# LSP 桥（2026-12-21）：Claude Code 的 LSP 配置指向本脚本（stdio）。
# Windows 宿主的调用方必须用 Git Bash 的绝对路径（如 "D:\Program Files\Git\bin\bash.exe"
# tools/league/lsp.sh）：PATH 里的 bash 在别的进程（python 子进程等）里解析到 System32 的
# WSL 启动器，docker 不在那边，脚本无声死掉、stdio 零字节（2026-12-21 的三轮探针教训；
# numbers.py 的 git_bash() 是同一个坑的同一个解）。首次启动要加载整个仓库，可能要几分钟。
# solostone-dev 镜像里有 SDK；csharp-ls 装进专用卷 solostone-lsp-dotnet（跨容器重建存活），
# 容器按需起、名字固定，仓库挂到 /src。
set -e
ROOT=$(cd "$(dirname "$0")/../.." && pwd)
# Windows 宿主（Git Bash）：MSYS 会把 docker 参数里的 /src 改写成宿主路径（D:/Program Files/Git/src，
# 2026-12-21），挂载卷的仓库路径要 D:/ 形式——container_common.sh 对 container.sh/resident.sh 的同一条处理。
ROOT_WIN=$ROOT
case $(uname -s) in
  MINGW*|MSYS*)
    export MSYS_NO_PATHCONV=1
    ROOT_WIN=$(cygpath -m "$ROOT") ;;
esac
NAME=solostone-lsp

docker inspect "$NAME" >/dev/null 2>&1 || \
  docker run -d --name "$NAME" \
    -v "$ROOT_WIN:/src" \
    -v solostone-work:/cache \
    -v solostone-lsp-dotnet:/home/app/.dotnet \
    -e NUGET_PACKAGES=/cache/.nuget/packages \
    -e SOLOSTONE_BUILD_CACHE=/cache/build-src -e SOLOSTONE_REPO=/src \
    -e DOTNET_ROLL_FORWARD=LatestMajor \
    -w /src solostone-dev sleep infinity >/dev/null

# 新建的命名卷是 root 属主，app（uid 1654）写不进 /home/app/.dotnet（sentinel/tools）——首跑归正一次。
docker exec -u root "$NAME" sh -c 'mkdir -p /home/app/.dotnet && chown app:app /home/app/.dotnet'

# 存在性按全路径查（镜像的 PATH 不带 ~/.dotnet/tools，command -v 永远不中）。默认源装不上就换镜像源：
# 本仓库这台 Windows 宿主的网络把 nuget.org 302 到 nuget.azure.cn，dotnet 的 feed 查询被重定向搞坏
# （版本查不到、包校验失败）；macOS 宿主不在这条网络里，默认源就够。
docker exec "$NAME" sh -c 'test -x /home/app/.dotnet/tools/csharp-ls || dotnet tool install --global csharp-ls --version 0.28.0' >/dev/null \
  || docker exec "$NAME" sh -c 'test -x /home/app/.dotnet/tools/csharp-ls || dotnet tool install --global csharp-ls --version 0.28.0 --source https://nuget.azure.cn/v3/index.json'

[ "$#" -eq 0 ] && set -- --solution /src
exec docker exec -i -e DOTNET_ROLL_FORWARD=LatestMajor "$NAME" /home/app/.dotnet/tools/csharp-ls "$@"
