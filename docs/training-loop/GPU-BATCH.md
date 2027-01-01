# 单卡批量验证

## 在 Windows 目标机运行

在仓库根目录的 Git Bash 执行。使用现有 Docker、NVIDIA 容器支持和训练 Python。完整矩阵需要一张可见、支持 TF32 的 NVIDIA 卡，训练环境的 PyTorch 与 ONNX Runtime 都要支持 CUDA。宿主和容器内都要能通过 nvidia-smi 读取显存和利用率。没有安装步骤。脚本按 [RUN](RUN.md) 选择解释器。

```bash
git pull --ff-only
./solo trainer gpu-preflight
./solo gpu-batch private/gpu-01
```

若训练 Python 在容器中，先按实际路径设定环境。下面的路径仅适用于已准备好对应虚拟环境的容器。

```bash
export SOLOSTONE_GPU=1 SOLOSTONE_ORT_DEVICE=cuda
export SOLOSTONE_TRAIN_PYTHON=docker:/cache/venv-train-linux/bin/python
```

每次指定新目录。默认从头造一套诊断输入，只用于工程对照。脚本用 tiny-evaluator 采四组双座搜索样本，模拟 16 次、波宽 4。两个训练家族对阵各 16 局，另各 2 个固定哈希留出种子。严格冻结后冷启动 S 型 plan 四头，FP32 训练一轮并对拍，再依次测 Python 批推理、C# 单树波宽、训练批量。三个阶段串行，实验不发布模型。要降低重复生成成本，可复用首次生成的 seed 目录。

```bash
./solo gpu-batch private/gpu-02 --run private/gpu-01/seed
./solo trainer gpu-report --run private/gpu-02
```

复用目录需要同一轮的 corpus.json、model.pt、model.onnx 和原清单引用的样本、分区。要求 plan 分布头、严格准入、至少 1,536 个训练决定，建议至少 256 个验证决定。不同机器比较时保留相对目录结构、同一提交和模型摘要。旧模型若有额外的未命名训练输出，应从原检查点重新导出或重建基准。不得删掉校验来放行。

## 分项复测

```bash
run=private/gpu-01/seed
export SOLOSTONE_GPU=1 SOLOSTONE_ORT_DEVICE=cuda
./solo trainer gpu-infer --model "$run/model" --corpus "$run/corpus.json" \
    --batches 1,8,32,64,128,256 --limit 1024 --repeats 3 --out private/infer-01
./solo gpu-wave --model "$run/model.onnx" --deck 3123e8b7505f --opponent 114a41aca501 \
    --seed 9800101 --games 1 --repeats 3 --out private/wave-01
./solo trainer gpu-fit --model "$run/model" --corpus "$run/corpus.json" \
    --decisions 1536 --repeats 3 --out private/fit-01
```

| 阶段 | 固定项和变量 | 读数与边界 |
|---|---|---|
| infer | 同一批验证决定按位置等距抽样，最多 1,024 个。每档先用首批预热两次，再跑完整集合三次 | ORT 的实际节点分配、逐头最大绝对误差、合法多选动作分歧、填充率、全部与只含已见卡的决定数/秒、调用 P95。计时含主机往返，不含编码。检查 actual_max_batch，尾批不补假决定 |
| wave | 同一模型、牌表、种子，每决定预算 64，wave 4/8/32。关闭根噪声、温度和 Gumbel。每档另起进程预热一轮，再测三轮 | 进程墙钟含启动和装载。看有效树选决定/秒、实际根访问、拒答叶、回退、推理行复用和分段计时。P95 是整轮进程的 P95。三次样本的 P95 接近最慢一次。C# 日志确认提供器启用，逐节点证据只来自 Python |
| fit | 同一初始化、训练决定集合和顺序种子。128/256/512 三档 FP32，默认预取开、分桶关。在 256 上分别打开分桶、关闭预取、启用 TF32。每档独立预热一轮，再重新装载权重各测三轮 | 计时覆盖取批、前后向、梯度监测、裁剪和 AdamW 更新，排除加载与验证。记录每步损失、总梯度范数、四头梯度范数、步间隔 P95、决策吞吐、分配峰值。统一用 FP32 评估同一留出子集的访问交叉熵和 Brier。固定决定数下，批量改变会改变更新步数 |

训练基准默认不保存更新后的权重。没有在正式 fit 内增加每步同步。fit 的实际步间隔由 CUDA event 量测，吞吐分母为同步后的墙钟时间。每个阶段的 gpu 记录来自 nvidia-smi，包含运行前后及运行中约每 0.5 秒一次的全卡采样。短时峰值可能漏采，其他进程也会计入。另看训练的 peak_allocated_bytes，单位字节。GPU 跑分时避免其他工作负载。

## 判读与失败证据

- 根目录的 status.txt 记录最后阶段和退出码，commit.txt、worktree.txt、console.log 保留版本与运行上下文。成功后检查 summary.json，原始计时、显存、验证指标分别在 infer、wave、fit 的 report.json。保留整个实验目录，失败目录不要复用。
- CUDA 不可用、实际计算回落 CPU、缺少矩阵内核证据、模型或清单不一致、数值非有限时停止。形状查询和限定的整数辅助计算可留在 CPU。推理逐头误差须小于 1e-4，未见卡计数及合法多选动作必须一致。有效决定为零时不能做质量结论。显存不足或设备监控失败需查看错误日志，不能静默缩小批量。
- 先查 warnings、回退和样本覆盖，再比较同机同模型的中位吞吐与 P95。首轮参考目标是吞吐提高至少 25%，同口径 P95 增幅至多 10%。需要同时复核 CE、Brier、题库和换座，脚本不按速度自动选模型。不同 wave 会改变树搜索结果，不能据此断言同一批推理语义等价。
- 这里验证单树基线和独立批处理。跨局队列、等待 1/2/4 ms、队列取消与错误回传、混合精度和精确续训没有实现，本报告不提供这些结果。

## 无显卡先测流程

```bash
./solo gpu-batch private/gpu-smoke-01 --cpu-smoke
./solo check
```

CPU 模式每组采两局，推理用 33 个决定测 1/8/32，波宽三档各一轮，训练用 64 个决定测两档。它检查命令、尾批、对拍、结果解析、梯度与报告，不能用于推算 GPU 收益。

本机 arm64 CPU 自检使用 8 局、612 个决定。三档推理各重复 3 次，25 个合法多选决定均无动作分歧，最大绝对误差 2.39e-7 以内。训练批量 8 和 16 各完成 8 步和 4 步，四头梯度检查通过。原样复用权重和赛程，两次搜索的以下计数一致。

| wave | 树选决定 | 直接回退 | 根访问 | 拒答叶 / 尝试 | 复用推理行 |
|---:|---:|---:|---:|---:|---:|
| 4 | 46 | 0 | 2,073 | 5,202 / 7,275 | 89 |
| 8 | 54 | 0 | 2,246 | 7,464 / 9,710 | 343 |
| 32 | 44 | 0 | 2,239 | 5,138 / 7,377 | 1,196 |

即使没有直接回退，约七成尝试也可能以拒答叶结束。此小模型仅供验证计数、日志和流程。正式测速应复用覆盖足够的模型，并检查实际有效决定数。
