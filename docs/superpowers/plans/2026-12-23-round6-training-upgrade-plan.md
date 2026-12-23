# round-6 训练升级实施计划（2026-12-23，实施计划，输入是同日调研 `2026-12-23-training-acceleration-research.md`）

现状链路：sample.sh（mcts 64 sims，MctsPolicy 写访问数）→ fit-container.sh（fit --heads v2 --init 上一轮）→ ab.sh
（镜像 402 + 钉快照 + 矩阵）→ hsmonk_compare.py 逐原型主锚 + diagnostics.py L2。round-5 fit（--init round-4.pt）
正在跑；本计划的改动都在 round-5 链收尾之后落地，round-6 从 round-5.pt 接 --init。

# 0. 三件套总览与落地顺序（先读）

| 件 | 改哪侧 | 动数据流吗 | 动 --init 链吗 | 建议顺序 |
|---|---|---|---|---|
| ③ ORT 提速包（fp16 先行） | C# Evaluator + 新 Python 工具 | 否（模型语义不变） | 否（.pt 不动） | **第 1**（纯提速，先做让后面全部受益） |
| ② value 头 two-hot | 训练侧 Python | 头形状变，`.ls4` 不动 | **要移植手术**（见 §2.3） | **第 2**（可用 round-5 旧样本影子验证） |
| ① Gumbel AlphaZero 根目标 | 采样侧 C#（Search/MctsPolicy） | 访问数字段语义变，`.ls4` 格式不动 | 否（模型不变） | **第 3**（round-6 采样前落） |
| rider bf16 AMP/EMA/compile | 训练侧 Python | 否 | EMA 要接 --init（见 §4） | 随 ② 之后、旗标默认关 |

② 和 ① 改的文件不相交（Python 训练侧 vs C# 采样侧），可并行分支开发；但都赶在 round-6 的采样/fit 之前合入。
③ 与谁都独立，随时可进。

# 1. 件③ ORT 提速包（fp16 → IO binding → CUDA graph 分步）

现状：C# 会话建在 `sim/league/Evaluator.cs:142-163`（SessionOptions，`IntraOpNumThreads=1`；CUDA 提供者在
:150，`SOLOSTONE_ORT_DEVICE=cuda`）；每次评估现场组 13 个 `NamedOnnxValue`（:266-280）；动态批 axes
（model.py:309-315 导出）。采样决策均时 91ms 是每轮 4200 局的墙钟瓶颈。

## 1.1 第一步 fp16（最低风险）
- 新工具 `tools/league/ort_pack.py`（onnx/onnxconverter_common，跑在训练 venv）：`fp16 <aligned.onnx> <out>`，
  输出旁挂文件 `aligned-20261222.fp16.onnx`，**不覆盖**对齐导出。
- C# 只加一个读法：`Evaluator.cs:142` Session 处按 `SOLOSTONE_ORT_FP16=1` 优先找 `.fp16.onnx`（找不到回退 fp32），
  不改任何推理逻辑。
- 语义风险：value/logits 全 fp16 精度。闸门：parity 变体（`tools/train_league.py parity`，cli.py:407 起）加
  `--tol`，fp16 对 fp32 逐输出偏差须 < 2e-2；再跑一次 ab.sh 镜像 402 对 fp32 版（新 fp16、基线 fp32），
  胜率差落在种子噪声内才算过。

## 1.2 第二步 IO binding（1.1 过了再做）
- `Evaluator.cs` Evaluate 改预分配 OrtValue + 绑定显存（键序固定即输入序固定，`model.INPUTS` model.py:64-65）。
  保留现路径作回退（环境变量旗标）。
- 闸门：同一批 Observation 编码新旧路径逐输出比对（临时 C# 探针或 parity 复用）；ab.sh 快照线不红。

## 1.3 CUDA graph / 静态批：推迟 round-7
- 需要固定批 32（尾波补 pad）+ 静态 shape + IO binding 三者齐；收益再一层，复杂度最高，调研同列二步。

回滚：三步都旗标化（默认关/回退 fp32），`git revert` 单 commit 可撤。风险登记：fp16 在 PUCT 期望值上的
漂移被 A/B 兜底；IO binding 的显存驻留要确认与多进程采样（sample.sh WAVE=5）共存不溢 8GB——先在单进程
压测，再开 5 并发压测一轮。

# 2. 件② value 头 two-hot 分布化

现状：value 头是 `model.py:183` `Sequential(Linear(dim,dim), GELU, Linear(dim,1))` + `:256` Sigmoid，标量 0..1；
损失 `batches.py:366-368` `_value_loss` 用 `F.binary_cross_entropy` 对 `batch.outcome`；标签来自
`samples.py:216-225` outcome()（trailer 的 winner/finished，1/0/0.5 平局）——**`.ls4` 不用动，调研的判断成立**。

## 2.1 设计（三个关键决定之一：ONNX 语义不变）
- 分布 logits = `Linear(dim, value_bins)`（替换 `:183` 最后一个 Linear）；支持点 `support_b = linspace(0,1,B)`，
  建议 B=17（0.5 恰是第 9 格，平局可整格落点）。
- 模型对外仍输出**标量期望**：`out["value"] = Σ softmax(logits_b)·support_b`，名字、形状、语义（0..1 胜率）
  全部照旧。C# 一行不改（`Evaluator.cs:292` 平面读 `value`、`Search.cs` PUCT 读 `EvaluatorResult.Value`、
  评估五条线、hsmonk 表、Brier 读数全不感知）。
- 分布 logits 只给损失用：fit 路径加一个模块旗标（如 `model.loss_mode`），开着时 forward 额外回 `value_logits`；
  导出（model.py:292 export）、predict/score、parity 全走缺省旗标，输出元组与今天逐位一致。
- 标签构造：outcome y∈{0,0.5,1} → 相邻两格分质量（two-hot；0.5 且 B=17 时单格）。损失 = CE(logits, target)，
  掩码照 `has_outcome`（`_masked_mean` batches.py:357-363 原样复用）；可加 0.2 权重的期望值 MSE 项锚标量。
- 改动点：`heads.py:16-35`（HEAD_TABLE 不动，"value" 头名照旧）、`model.py:183/255-256/196`（构造/forward/
  loss_mode）、`batches.py:366-368`（`_value_loss` 改 CE，读 `value_logits`）、`checkpoints.py`（见 2.3）、
  `cli.py` fit（fit_record 记 `value_bins`）。

## 2.2 数据流影响
- 词表/样本格式：不动。检查点 schema 加一个键 `value_bins`（int；旧检查点没有 = 标量头）。
- 读数面：Brier/log loss（batches.py:499-501）、五条验收线、diagnostics L2 全部继续吃标量 value，零改动。
- 新读数（可选）：留出上加分布 NLL 与期望校准，进 fit_record.history，不进闸门。

## 2.3 --init 兼容性（三个关键决定之二：移植手术在 checkpoints.load_model）
- 旧检查点（round-5 及更早，无 `value_bins`）→ 新模型：`checkpoints.py:57-84` 的对齐装载处加迁移分支——
  `old` 网络照旧按旧形状建（:59），拷贝完公共张量后改写 state dict 的 value 尾层：
  新 `value.<末层>.weight`[B,dim] ← 旧 `[1,dim]` **逐行广播**；bias_b = γ·(support_b − 0.5)，γ=4 起步
  （z=0 时 E=0.5 对称，单调性靠 γ；γ 记进 fit_record）。
- 校验闸：迁移后在一小批留出决定上比对 新值 vs 旧值，平均 |Δ| < 0.02 才收；超了降级「只带主干、value 尾层
  零初始化（初始 E≡0.5）」并在 fit 日志明记走了哪条路。两条路的损失从标量 BCE 换 CE 后，头几轮 Brier 会
  短暂波动，早停 patience=5（cli.py:255-262）兜住。
- load_state_dict 是 strict（checkpoints.py:82）：迁移分支必须**先改形状再装载**，且 `save_model`（:14-22）
  从此写 `value_bins`；round-6 之后每轮原生装载，手术代码保留（历史检查点还要能读）。
- 影子验证（不占 round-6）：拿 round-5 样本跑一次「--init round-4.pt + two-hot」对「round-5 实际那次」的
  evaluate 表 + ab.sh 镜像 402——既验手术，又验 CE 相对 BCE 无退化，round-6 采样不用等它。

## 2.4 风险与回滚
- 风险：CE 的 Brier 早期抖动误导早停；γ 标定把 warm start 打歪（有 <0.02 探针与降级路）；`loss_mode` 旗标
  泄漏进导出（parity 会当场抓住形状/数值差）。
- 回滚：单 commit revert 后 round-6 直接用旧损失接 --init，样本不受影响；影子 fit 的产物放 private 影子目录，
  不占正式轮目录。

# 3. 件① Gumbel AlphaZero 根目标

现状：根选择与非根共用 PUCT——`Search.cs:736-798` SelectForSlot（先访问后利用 ：749-754、FPU :741、
U 项 :759）；终选 `ChosenIndex`（:243-255，访问并列取先验）；样本答案 = 访问数（MctsPolicy.cs:251-267
写 `-2` + int 数组；Samples.cs:93-133 落盘；训练侧 `batches.py:174-182` 归一成 visit_target）。

## 3.1 设计（三个关键决定之三：根-only + 访问数字段携带改进策略）
- **只改根**：搜索开始时按 Gumbel-top-k 选候选集（k = max(2, min(16, |A|))，噪声从既有槽 RNG 出，种子
  确定性不变），候选集内 sequential halving 按波分配访问；非根一律维持今天的 PUCT（SelectForSlot 不动，
  FPU/虚损失/波语义全保留）。
- 终选：`ChosenIndex` 改算 argmax over 候选集 σ(logit+g+c_visit·completedQ)（completedQ 用 `RootMeans`
  Search.cs:290-296 的真值均值，无真值的子按根均值 FPU 起底）；c_visit 沿调研口径，Exploration（:118）
  只管非根。API 不动（MctsPolicy.cs:281 还读 ChosenIndex）。
- **样本答案 = 改进策略**：MctsPolicy 写出的仍是 `-2` + int 数组，但内容从原始访问数换成改进分布
  softmax(logit+g+c_visit·completedQ) 与访问数按论文比例混合后的量化计数（×256 取整，保证和 ≥ 合法数、
  无一合法动作为 0 质量时给 1）。`.ls4` 格式零改动；文件 tag（Samples.cs:80）追加 `gumbel=1` 供训练侧
  记录与诊断分桶。
- 不变量：每个完成模拟仍恰好访问一个根子（halving 只改选谁），「候选访问数和 = 根访问数」的
  SearchInvariantsProof 断言天然保持（Search.cs:655 注释里的开口子边缘情况照旧按空根收尾）。

## 3.2 改动点与证明同步
- `Search.cs`：根建子处（:580-587 / ExpandRootOfWorld :683-722）加候选集标记；`ChosenIndex`（:243-255）、
  `VisitCounts`（:213-221，返回量化计数）、新增 `ImprovedPolicy`。
- `MctsPolicy.cs:251-267`：写改进策略计数；`LastPriors` 语义照旧。
- 证明（同一 commit 重测阈值，不许只放宽）：`league-mcts-canary`（MctsCanaryProof.cs:21-25 的
  Simulations=8 与 END_TURN 上限——8 sims 下 Gumbel 正是强项，金丝雀只会更健康，但数值要重钉）；
  `league-search`（SearchProof.cs:46）；`league-search-invariants`（SearchInvariantsProof.cs:111）。
- 诊断语义：访问数熵类读数从「访问分布」变「改进策略」，`ab.sh`/profile 输出处标注；hsmonk 主锚
  （hsmonk_compare.py:159-167）不读访问数，不受影响。

## 3.3 验证与回滚
- 采样冒烟：sample.sh 用小 GPP（如 9）+ 现任模型跑一轮新目标样本，verify_samples 全绿、visits 归一无 NaN。
- 训练面回归：visit_target 归一路径不变（batches.py:174-182），test_train.py 补「量化计数→归一」用例。
- 判定线照旧：round-6 末 ab.sh 三块 + hsmonk 逐原型（区间下沿 ≥ HSMonk）。
- 回滚：旗标 `SOLOSTONE_GUMBEL=0` 回退纯访问数路径（终选回访问最大、样本写原访问数），单 commit 可撤；
  round-6 样本若中途回退，混合两种语义的样本目录废弃重采（tag 里有 `gumbel=`，可甄别）。

# 4. rider（bf16 AMP / TF32 / compile / EMA）与三件套的冲突点

TF32 已在（cli.py:129-133，缺省开）。剩下三样都旗标化、默认关：

- **EMA × --init 链（真正的冲突点）**：`save_model`（checkpoints.py:14-22）加键 `"ema"`（EMA 影子张量）；
  `--init` 装载优先读 `"ema"`、缺了回 `"state"`（load_model :29-84 加几行）——链条传的是 EMA 权重才不丢
  平均。早停 Brier（cli.py:246 score）改为在 EMA 权重上打分、best_state 同时存两份；ONNX 导出
  （cli.py:288）喂 EMA。**parity 要对齐口径**：parity 拿 ONNX（EMA）对 torch 现场模型（快权重）会假红，
  parity 前把 torch 侧 load 成 EMA 状态。
- **bf16 AMP × two-hot 损失（dtype 冲突）**：`F.binary_cross_entropy` 在 autocast 下直接抛错（batches.py:367
  现走它；keep 头是 with_logits 版不受限）。做法：forward 在 `autocast(bfloat16)` 里，**损失段退出 autocast**
  并把 value/terminal/keep 输出 `.float()`；two-hot CE 同样 fp32。GradScaler 不需要（bf16）。
- **torch.compile × trim 分批**：Batch 按批内最大行数补（batches.py:117-135，rows/acts 每批变）→ 每个形状
  重编译，收益可能变负。缺省关；要开先量一个 epoch 的墙钟（`train seconds` cli.py:247-248 有现成读数），
  只有正向才进 fit-container.sh。
- 顺序依赖：EMA/bf16 等 ②（two-hot）合入后再上（损失 dtype 与 EMA 打分都要在最终损失形态上验）；
  compile 永远最后、实验位。

# 5. 落地顺序与依赖（一页结论）

1. **③ fp16**（C# + ort_pack.py + parity --tol）：独立，先合；采样墙钟立刻受益。
2. **② two-hot + 迁移手术**（Python 训练侧）：与 ① 并行分支；合入后先跑影子 fit（round-5 样本，--init
   round-4.pt）验手术与无退化，不占正式轮。
3. **① Gumbel**（C# 采样侧 + 三个 proof 重钉）：fp16 合入后做（调参跑得快）；round-6 采样必须带着它。
4. rider bf16+EMA：② 之后上，旗标关，影子 fit 各验一轮再进 fit-container.sh；compile 只做测量不入链。
5. round-6 正式循环 = Gumbel 采样（新语义样本）→ two-hot fit（--init round-5.pt 走迁移）→ ab.sh + hsmonk。
   中途任一件回滚都回退到「round-5 行为」，链条不断：③ 回滚只慢、② 回滚样本通用、① 回滚废当轮样本重采。

# 6. 验证闸门汇总

| 改动 | 闸门（全过才合） |
|---|---|
| ③ fp16 | parity --tol 2e-2；ab.sh 镜像 402 对 fp32 落噪声内；5 并发采样一轮不 OOM |
| ③ IO binding | 新旧路径逐输出一致；快照线不红 |
| ② two-hot | league-tools 全套（tests/league-tools，现 311 OK）+ 新迁移/损失用例；影子 fit 的 evaluate 表五条线与 Brier 不差于 round-5；parity 逐位；ab.sh 镜像 402 |
| ① Gumbel | proofs 340 全绿（canary/search/invariants 阈值同 commit 重钉）；采样冒烟 verify_samples；hsmonk 逐原型区间下沿 ≥ HSMonk（round-6 末） |
| rider | 单 epoch 墙钟与 Brier 双读数（正向才收）；parity 口径对齐 EMA |
