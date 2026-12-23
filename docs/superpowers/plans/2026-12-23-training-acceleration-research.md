# 训练加速与架构调研（2026-12-23，调研 agent 产出，自主循环 round-6 规划输入）

评估基线（仓库只读抽查）：`tools/league/train/batches.py` 现无 AMP/torch.compile/EMA（pin_memory 已有），value
损失是 BCE-scalar（`batches.py:366`）；`sim/league/Search.cs` 已有 wave=32 攒批+虚损失。单卡 RTX 4060 8GB，
采样决策均时 91ms（CUDA EP）是每轮 4200 局的墙钟瓶颈。

## Ranked 清单

1. **Gumbel AlphaZero 目标（采样目标，M）** — Danihelka et al., ICLR 2022（[OpenReview](https://openreview.net/forum?id=bERaNdoegnO)；
   实现：[mctx](https://github.com/google-deepmind/mctx)、[LightZero](https://github.com/opendilab/LightZero)）。
   64 模拟下纯访问分布不保证策略改进；根节点 Gumbel top-k + sequential halving，目标 = softmax(logit+g+c_visit·completedQ)
   与访问数混合。2 sims 也保证改进。收益：样本效率粗估 +30~100%（论文口径 16 sims ≈ AZ 800 的一半档）。
   陷阱：n=max(2,min(16,|A|))；落子规则变化会破 `league-mcts-canary` 等断言（需同步更新）；保留温度/ε 调度；
   种子确定性；visits_entropy 语义变化要标注。
2. **Value 头 two-hot 分布化（fit，S-M）** — LC0 WDL 头（[2020](https://lczero.org/blog/2020/04/wdl-head)、
   [v0.30 rescale](https://lczero.org/blog/2023/07/the-lc0-v0.30.0-wdl-rescale/contempt-implementation)）、
   MuZero two-hot（[arXiv 1911.08265](https://arxiv.org/abs/1911.08265)）、DreamerV3 symexp two-hot
   （[arXiv 2301.04104](https://arxiv.org/abs/2301.04104)）。value 从 BCE-scalar 改 [-1,1] two-hot 分布（CE 训练、期望还原）。
   **直击审计缺口 within-matchup concordance**（「读对阵表不读局面」正是均值回归失效形态）。`.ls4` 不用改（outcome 已含平局位）。
   陷阱：炉石平局罕见→选 two-hot 标量分布而非 WDL 三头；PUCT 期望值反变换数值稳定；重跑对齐测试。
3. **ORT 推理提速包（推理，S-M）** — [ORT 调优文档](https://onnxruntime.ai/docs/performance/tune-performance.html)、
   [IO binding](https://github.com/microsoft/onnxruntime/issues/10000)。fp16 转换 + 静态批 shape + IO binding（张量驻留显存），
   CUDA graph 二步（需静态 shape+掩码 pad）。小模型推理是 kernel 启动+拷贝开销主导；经验 1.3–2×，91ms→估 45–65ms。
   **最重要的一条实践：6 核宿主多进程共享单卡会互相打架——少进程+大 wave 优于多进程+逐叶。**
4. **KataGo 式辅助目标（fit+采样，M）** — [KataGoMethods.md](https://github.com/lightvector/KataGo/blob/master/docs/KataGoMethods.md)。
   加终局生命差/双方手牌数/场面随从价值等回归辅助头，同批样本白捡监督，逼 trunk 编码局面细节。
   `.ls4` 需加字段（v4→v5 决策）；identity dropout 必须覆盖新字段（防对位泄漏重演 star-data 事故）。
5. **Reanalyze / EZ V2 + ReZero（采样↔fit 耦合，L）** — [EZ V2](https://arxiv.org/abs/2403.00564)、
   [ReZero](https://arxiv.org/abs/2404.16364)。当前模型对旧样本重跑小预算搜索重算目标，整缓冲重算+backward-view 复用。
   依赖第 1 条 Gumbel 先落地（16 sims 预算才便宜）；GPU 与新鲜采样争用要调度。
6. **fit 白捡包（fit，S）** — bf16 AMP+TF32+torch.compile+EMA 权重导出（[混合精度](https://pytorch.org/blog/what-every-user-should-know-about-mixed-precision-training-in-pytorch)）。
   经验 1.3–2×；4060(Ada) bf16 原生。compile 对动态 batch/词表查找要 pin shape；EMA 要与早停/ONNX 导出接对。
7. **位置优先级重放（fit/数据窗口，S-M）** — [Uncertainty-Guid Exploration](https://openreview.net/pdf/3acc2cad52bf1ce5514cd2abf2d4d3c0c542e199.pdf)、
   [Engineering Efficient Self-Play Chess 2026](https://arxiv.org/abs/2609.37447)。优先级用采样频率而非逐样本损失（炉石单样本 value 噪声大，滑窗平均）。
8. **Trust-Region Twisted PI（ICML 2025，M-L）** — [arXiv 2504.06048](https://arxiv.org/2504.06048)。Gumbel 后继，
   无第三方复现，先落地 Gumbel 再观察。
9. **锚点防针对性过拟合（循环组织，S）** — [Self-Play 综述 §6.4](https://victorchen96.github.io/auto_research/self_play_survey.pdf)、
   [ByteRL](https://arxiv.org/abs/2404.16689)（BC+微调针对性对手血洗 RL agent）。锚点里固定真实天梯卡组+固定 seed 集保证轮间可比。
10. **卡牌游戏架构（暂缓）** — [Tales of Tribute transformer](https://arxiv.org/abs/2612.18784)、
    [AutoTavern](https://arxiv.org/abs/2610.33845)。transformer 状态编码优于扁平 MLP 有初步证据但真实棋力对照薄；
    单卡上吃 91ms 预算；audit 缺口是 value 目标不是容量——trunk 换架构排最后。

## round-6 建议组合（top-3 + rider）

- **Gumbel 根目标**（M）——样本信息量地基；**value 头 two-hot**（S-M）——直击 concordance；**ORT 提速包**（S-M）——缩采样墙钟。
  三项互不耦合可并行分支。rider（S）：bf16 AMP+TF32+compile+EMA。
- 判定线不变：逐原型 vs HSMonk + brier/concordance 诊断。

## 再往后（round-7+）

辅助目标头（先定 .ls4 v5 字段）→ Reanalyze/ReZero → 位置优先级重放 → Trust-Region Twisted PI → trunk 架构评估。

## 明确无新进展的方向

分位数 value 头（经典 two-hot/quantile 即可）；MCTS 自博弈 GPU 加速（实践收敛在 batch+virtual loss，增量全在 ORT 层）；
Hearthstone in-match 架构对照（近两年无，只有竞赛/LLM 路线）。
