# 开发用的工具链镜像: 和 CI(.github/workflows/tests.yml)是同一套, 编译和测试都在容器里做, 宿主机只需要 Docker。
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

# 不用 root: 挂载进来的目录里生成的文件不会属于 root。仓库只读挂载到 /src, 复制到 /work 再编译。
# 基础镜像已经带了非 root 用户 app(.NET 镜像的惯例, uid 1654), 还有一个 uid 1000 的 ubuntu;
# 再建 uid 1000 的用户会失败(“UID 1000 is not unique”), 所以直接用 app。
RUN mkdir /work && chown app:app /work
USER app
WORKDIR /work
