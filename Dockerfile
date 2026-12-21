# 开发用的工具链镜像: 宿主机不装 SDK 时, 编译和 proof 都在容器里做, 宿主机只需要 Docker。
# 仓库不打进镜像, 运行时再挂载。用法见 docs/WILD_LEAGUE_TRACKER.md 的“常用命令”。
#
# SDK 版本钉在下面 FROM 的标签上。global.json 不许换 SDK 版本, 所以改了 global.json 就要一起改这里,
# 忘了改的话接下来那条 dotnet --version 会直接失败。
#
# REGISTRY 是镜像仓库, 默认官方源。国内网络拉不动时在构建时换加速站, 例如
#   docker build --build-arg REGISTRY=mcr.dockerproxy.net -t solostone-dev .
# 加速站会失效也会变慢, 用之前先测一下速度; 哪个能用来回换, 只改这个参数。
ARG REGISTRY=mcr.microsoft.com
FROM ${REGISTRY}/dotnet/sdk:10.0.402

ENV DOTNET_CLI_TELEMETRY_OPTOUT=1 \
    DOTNET_NOLOGO=1 \
    DOTNET_SKIP_FIRST_TIME_EXPERIENCE=1

# 构建上下文里只有 global.json(见 .dockerignore)。版本对不上时这一步失败, 镜像建不出来。
COPY global.json /opt/solostone/global.json
RUN cd /opt/solostone && dotnet --version

# CI 在 runner 上另装的两样: Python(跑 tests/run.py 和联赛工具), mono(fx-harmony 套件)。
RUN apt-get update \
 && apt-get install -y --no-install-recommends python3 python3-venv mono-runtime \
 && rm -rf /var/lib/apt/lists/*

# GPU 路线(负责人 2026-12-18): onnxruntime-gpu 的 CUDA 提供者要这几样运行库, NVIDIA 的 Ubuntu 仓库装。
# noble 的仓库只带 CUDA >= 12.6 的包(12-4 那套不存在); ORT 按 soname 主版本加载(.12/.9), 小版本无关。
# 只装运行库不装 toolkit; 哪个 .so 缺了, ORT 挂提供者时会在回退信息里点名(Evaluator.cs 的 SOLOSTONE_ORT_DEVICE)。
# docker run 侧的 --gpus all 由 container.sh 的 SOLOSTONE_GPU=1 打开。
RUN apt-get update \
 && apt-get install -y --no-install-recommends ca-certificates wget \
 && wget -q https://developer.download.nvidia.com/compute/cuda/repos/ubuntu2404/x86_64/cuda-keyring_1.1-1_all.deb \
 && dpkg -i cuda-keyring_1.1-1_all.deb && rm -f cuda-keyring_1.1-1_all.deb \
 && apt-get update \
 && apt-get install -y --no-install-recommends \
      cuda-cudart-12-6 cuda-nvrtc-12-6 libcublas-12-6 libcufft-12-6 libcurand-12-6 \
      libcusolver-12-6 libcusparse-12-6 libcudnn9-cuda-12 \
 && rm -rf /var/lib/apt/lists/*

# 不用 root: 挂载进来的目录里生成的文件不会属于 root。仓库只读挂载到 /src, 复制到 /work 再编译。
# 基础镜像已经带了非 root 用户 app(.NET 镜像的惯例, uid 1654), 还有一个 uid 1000 的 ubuntu;
# 再建 uid 1000 的用户会失败(“UID 1000 is not unique”), 所以直接用 app。
RUN mkdir /work && chown app:app /work
USER app
WORKDIR /work

# C# LSP (2026-12-21): csharp-ls 给宿主 Claude Code 的 LSP 桥用(docker exec 进来跑 stdio)。
# 若工具的目标框架落后于 SDK 10, 启动侧用 DOTNET_ROLL_FORWARD=LatestMajor 顶上(见 tools/league/lsp.sh)。
# 钉 0.28.0：0.29+ 的包目标 net11，SDK 10 的 tool install 拒装（SDK 升 11 时一起升）。默认源装不上
# 就走镜像源兜底：这台 Windows 宿主的网络把 nuget.org 302 到 nuget.azure.cn（dotnet 的 feed 查询被
# 重定向搞坏），azure.cn 直连可用；macOS 宿主的默认源不受影响（|| 只在失败时走）。
RUN dotnet tool install --global csharp-ls --version 0.28.0 \
  || dotnet tool install --global csharp-ls --version 0.28.0 --source https://nuget.azure.cn/v3/index.json
