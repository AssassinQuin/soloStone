# 速度与内存（S1–S5、M1–M3）Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 在功能不变或效果不降的前提下，把 mcts 采样和训练的吞吐提上去、内存降下来。

**Architecture:** 2026-12-19 的实测把方向定了：GPU 模式下每个决定 96.6 毫秒里，网络评估只占 26%，约 65% 是引擎侧的 CPU 工作
（每次模拟克隆一局、走动作、在树上选）。所以先做不占 GPU 的三样——多开进程吃满 CPU 核、给 CPU 热路径减负、跨局混批把
GPU 的评估吞吐提上去；改搜索行为的几样（树复用、按决定定世界、自适应模拟数）排在后面，每一项都要配对 A/B 不降才留。

**Tech Stack:** C#（.NET 10，`sim/league/Search.cs`、`MctsPolicy.cs`、`Program.cs`、`Evaluator.cs`，只读地碰引擎的
`Model/Game.cs`）、bash（`tools/league/bench.sh`）、Python（训练器）。

**Spec:** `docs/superpowers/specs/2026-12-19-optimization-slimming-invariants-design.md` 第 1 节。**入口条件：第 0 步的计划
（`2026-12-19-optimization-step0-benchmark.md`）做完**——它的五段耗时、并发扫描、内存分区和不变值 ①② 的读数是这里每一步的依据。

## Global Constraints

- 三个判据（spec 1.1 节）：逐字节（243+ 个 proof、工具测试、同种子逐局日志、样本文件）、容差内（parity、留出 Brier 不变差超过
  0.001）、效果不降（同种子配对 A/B，`--model2`，先手交替配平，至少 400 局，胜率的 95% 置信区间包含 50% 或下界不低于 50%）。
  每一步开工前先声明自己是哪一级。
- **K=1 走原来的代码路径，一行不改**；改搜索行为的改动都放在开关后面，默认关。
- 评估器的输出若与批组成有关（不变值 ① 的读数），混批的改动按「效果不降」验收，不按逐字节。
- 容器要 GPU：`SOLOSTONE_GPU=1 bash tools/league/resident.sh start`，每个命令再带 `SOLOSTONE_GPU=1 SOLOSTONE_ORT_DEVICE=cuda`。
- 每一步前后都跑 `bash tools/league/resident.sh exec 'bash tools/league/bench.sh'`，数字进 tracker；长跑留日志、报进度。
- 引擎代码不认卡牌 ID；动引擎的地方带盖住它的 proof；不猜规则。
- 同一样东西修两三轮还不过就停下来报告。
- 提交在 `main`，说明一行；提交说明里写耗时的前后数。
- 检查信息用英文；代码注释用中文。

## 底数（2026-12-19 实测，单独占 GPU、6 局、367 个决定，`--mcts-simulations 64 --mcts-wave 32`）

| 量 | 数 |
|---|---|
| 每个决定 | 96.6 毫秒（64 次模拟） |
| 分段（每决定） | clone 28.6（含 world 7.9）/ tree 34.0（含叶子编码）/ eval 25.5 / 其余 8.3 毫秒 |
| 每次模拟 | 克隆 0.33、抽世界 0.12、树上下行与走动作 0.53、评估 0.40 毫秒 |
| 每局 | 6.6 秒（单进程）；3 个进程并发时合计 20–22 局/分钟（折合 2.8 秒/局，2.3 倍） |
| 根上的候选 | 平均约 11 个（中位 12、最多 16）；64 次模拟里 91% 的候选被访问过——浅在深度，不在宽度 |
| 评估器 | 每次调用（32 片叶子）约 12.8 毫秒，每个进程对 GPU 的需求约 26%——**3.8 个进程左右 GPU 就满了**，多开进程的收益到此为止 |

由此修正过的预期（向负责人报的「GPU ×5–10」是根据「评估占 85%」那个错推断给的，这里按实测重写）：功能不变的前提下
**吞吐 ×2–3（对 3 进程的现状）、单个决定 ×1.3–1.6**；要到 ×5 以上得动搜索的行为（按效果不降验收）。

---

### Task 1: 把 CPU 的热路径拆开量（第 0 步的补充）

**Files:**
- Modify: `sim/league/Search.cs`（只在 `--bench`/静态开关后面的计时点）
- Test: `league-bench`、`league-search`

- [ ] **Step 1: 工具在不在。** 容器里 `dotnet --list-sdks; ls "$(dirname "$(command -v dotnet)")"/sdk/*/DotnetTools`——SDK 自带
  `dotnet-counters`、`dotnet-trace` 的话，对基准的 20 局各采一份（分配率、GC 代数、CPU 火焰图），存 `private/bench/<时刻>/`。
- [ ] **Step 2: 三处计时点（静态开关后面）。** `Search` 里加 `public static bool Profile;`，开着时分别累加三样：
  (a) `SelectForSlot` 里给这个世界的每个合法动作算身份键的那一段（`Search.cs:644–650`，每次下行对全部动作做 `string.Join`）；
  (b) 在副本上走动作的那一段（`Descend` 里把任务交给引擎处理的那几行）；(c) 叶子上的 `Runner.Legal` 和 `Observation.Build`。
  基准跑完打出 `profile keys … / steps … / legal+encode … ms`。
- [ ] **Step 3: 克隆本身。** 在 proof 里做微基准：对一个真实的局面（打 10 步之后）调 `Game.CloneForSimulation` 1,000 次，
  报每次的毫秒和分配的字节数（`GC.GetTotalMemory` 前后差 / `GC.GetAllocatedBytesForCurrentThread()`）；对 `Controller.Options()`
  和 `Observation.Build` 各量同样的一组。
- [ ] **Step 4: 记录。** 三样的占比写进 tracker；Task 4 按占比排先后。提交：
  `feat: optional profiling points in the search (identity keys, stepping the clone, legal list and leaf encoding) and a clone micro-benchmark`。

### Task 2: 采样多开进程（零代码）

**Files:**
- Modify: 采样驱动（现在在 `private/train-run/round1/waves.sh`，不入库）——把并发的任务数做成参数；或者把它收成 `tools/league/sample-round.sh`

- [ ] **Step 1: 看第 0 步的并发扫描。** 1/3/5/6 个进程的每分钟局数。如果 5–6 个进程比 3 个快、且内存容得下（每个进程约 490 MB，
  容器里可用内存约 5.8 GB），采样就用那个数；第 1 轮「21 个并发把 6 核碾碎」的教训是上限，不是这个。
- [ ] **Step 2: 一轮小采样验证。** 用新的并发数跑 3 任务 × 30 局，核对：每任务耗时、GPU 利用率、`.ls4` 的行数和 readback 自洽
  （不变值 ⑪）、同种子同局数重跑样本逐字节相同。
- [ ] **Step 3: 记录。** 吞吐的前后数写进 tracker 和 `training-pipeline-env` 的记忆。

### Task 3: S1 跨局混批（GPU 的评估吞吐）

**设计（spec 1.3 节，齐步，不是多线程）。** 每局的搜索改成可以一步步拉的：`Search` 现在按波推进（`RunWave`：占号、克隆、装世界、
下行、编码、评估、收尾），把「攒一批叶子、一次评估」那一格做成 `IEnumerable<_wave>` 式的拉取——驱动器轮流从 K 局里各拉一波，
把 K 波叶子并成一次 `Evaluate`，结果发回各局。

**Files:**
- Create: `sim/league/Lockstep.cs`（K 局的驱动器）、`sim/league/SearchSteps.cs`（把 `Search.RunBatch` 拆成可拉的步）
- Modify: `sim/league/Search.cs`（波循环抽成步，K=1 时 `RunBatch` 仍是一步到底的旧路径）、`sim/league/MctsPolicy.cs`（`Choose` 之外的入口：
  `BeginSearch`/`FinishSearch`）、`sim/league/Program.cs`（`--games-parallel K`）
- Test: `league-search`（K=1 逐字节不变）、新 proof `league-lockstep`

- [ ] **Step 1: 前提。** 不变值 ① 的读数（第 0 步 Task 5）：fixture / 真模型 CUDA / 真模型 CPU 上，同一观察在不同批里输出的最大差。
  差为 0 → K>1 也按逐字节验收；差不为 0 → 按效果不降验收，并把容差写进 proof。
- [ ] **Step 2: 拆步，K=1。** `Search` 的 `RunWave` 拆成 `NextWave()`（产出一批观察）和 `TakeResults(EvaluatorResult[])`（收尾）；
  `RunBatch(WaveSize)` 改成 `while (!Done) { TakeResults(_evaluator.Evaluate(NextWave())); }`——行为和计时逐处相同。
  验：`--league-search-only --league-bench-only --league-game-log-only --league-determinism-only` 绿；`--log-dir` 重录 3 局与改前逐字节相同。
- [ ] **Step 3: 驱动器。** `Lockstep.Run(IReadOnlyList<游戏槽>)`：每一轮对每个没结束的局拉一波（局内到了不搜索的决定就先把这个决定
  走掉，直到下一个要搜索的决定或终局），把各局的波并成一个批交给一个共享的 `IEvaluator`，结果按局发回。
  `Program` 加 `--games-parallel K`（默认 1 = 原路径）；K>1 时 `--games` 要是 K 的整数倍，`--seed` 逐局加一，先手逐局交替。
- [ ] **Step 4: proof。** `league-lockstep`：K=3、fixture、3 局——(a) 每局的日志和同一局单独跑（K=1）相同到什么程度（逐字节，或
  Step 1 定下的容差）；(b) 评估器的调用次数 = 各局的波数之和 / K（向上取整）——批真的并了；(c) 三局都打完。
- [ ] **Step 5: 效果与耗时。** 配对 A/B：K=4 的采样对 K=1 的采样（同种子同局数，≥ 400 局，两个座位各坐一次先手）；
  `bench.sh` 加一段 `--games-parallel 4` 的 20 局。评估吞吐（每片叶子的毫秒）的前后数写进 tracker。
- [ ] **Step 6: 提交。** `feat: lockstep cross-game batching (--games-parallel K) - K games step in lockstep and their leaf waves share one evaluator call; K=1 keeps the old path byte for byte`。

### Task 4: CPU 热路径减负（功能不变）

**按 Task 1 量出的占比排先后；下面是已经看得见的三处。每一处单独一个提交，逐字节验收。**

- [ ] **Step 1: 身份键的缓存。** `SelectForSlot` 每次下行到一个节点，都给这个世界的每个合法动作重算 `KeyParts` 并 `string.Join`
  （`Search.cs:644–650`）。同一个节点在 64 次模拟里被经过很多次，合法清单在同一个世界里不变——把「节点 + 世界」到键的映射缓存在
  `WaveSlot`/节点上，键的字符串用 `string.Intern` 或结构化的比较代替拼接。验：`league-search` 逐项不变、`league-determinism` 绿、
  基准的 tree 段下降。
- [ ] **Step 2: 装世界前后的两次观察。** `Search.cs:297` 在装世界前把副本的观察整份编一遍存字节，`Search.cs:595` 再编一遍比对
  （装世界不许改变根方看得见的状态）。先读这段的语义：它是校验还是决定（`ResidualKept`、`refused leaves` 由它来吗）。
  是纯校验 → 挪到 `--check` 后面；参与决定 → 换成更便宜的等价检查（只比根方三区的实体号和位置），用 proof 钉住两种检查在
  随机局上结论相同。
- [ ] **Step 3: 克隆。** 按 Task 1 的微基准看 `Game.CloneForSimulation` 里什么最贵（实体、区域、`HiddenInfo`、触发管理器、随机流）。
  功能不变的改法只有两种：少分配（对象池、复用不被改动的数组）和少拷贝（不随模拟改变的东西共享）。**不做写时复制**——它改的是
  引擎的实体模型，风险和收益不成比例，除非微基准说克隆占了决定耗时的一半以上，那要先报负责人。动到 `engine/SabberStoneCore/src/Model/Game.cs`
  的改动带 `league-determinism`、`runner-invariant` 和不变值 ⑨⑩ 的 proof。
- [ ] **Step 4: GC。** 基准上试三个环境变量各跑一遍 20 局：`DOTNET_gcServer=1`、`DOTNET_GCConserveMemory=5`、`DOTNET_gcConcurrent=0`。
  有一个明显快（> 5%）就写进 `bench.sh` 的说明和采样的驱动里；都不快就不动。任何情况下结果逐字节不变（`league-determinism` 已验服务器 GC）。

### Task 5: 按决定定世界 + 树复用 + 状态缓存（改搜索的行为，效果不降才留）

**入口条件：** 第 0 步量出的树复用候选占比 ≥ 30%（不达标不建）；Task 3 已合入。

**设计。** 现在每次模拟抽一个对手世界，所以一个节点的状态在世界之间不一样，子树跨不了决定、克隆只能从根做起。改成**每个决定抽
W 个世界（W=4），每个世界各跑 64/W 次模拟**：同一个世界里状态一致——(a) 树里常去的节点可以存一份副本，模拟从最深的存着副本的
祖先克隆、只走剩下的动作；(b) 同一回合里对手可见信息没变的下一个决定，接着用上一个决定的子树（复用的那部分按世界分开存）。

**Files:**
- Modify: `sim/league/Search.cs`、`sim/league/MctsPolicy.cs`（开关 `--mcts-worlds W`、`--mcts-reuse`，默认 0 = 现状）
- Test: `league-search`（默认路径不变）、新 proof `league-worlds`

- [ ] **Step 1: 开关后实现 W 个世界。** 值是 W 个世界上的平均（按各世界的模拟数加权）；根的先验不变。proof：W=1 时和现状逐字节相同
  （同种子）；W=4 时每次模拟用的世界号可复现。
- [ ] **Step 2: 状态缓存与树复用。** proof：复用前后同一个决定的访问分布只多不少（复用的访问算进去）、不访问没对上的子。
- [ ] **Step 3: 配对 A/B（两场）。** (W=4 + 复用 + 缓存) 对现状；(W=4) 对现状。≥ 400 局、先手配平；同时报每决定的毫秒。
  胜率的置信区间包含 50% 或更好、且每决定快了 ≥ 30% 才留；否则关掉开关保留代码、在提交说明里写「验过，没留」。
- [ ] **Step 4: 训练样本的口径。** 采样时访问分布是搜索的目标——W 个世界的平均和单世界分布在数值上不同，**换口径的那一轮起
  样本要另起一个目录**，fit 的 `--extra` 跨轮要先确认 `samples.py` 读得懂（样本格式不变，只是分布的含义变了；写进 tracker）。

### Task 6: 自适应模拟数与探索常数（改搜索的行为）

**入口条件：** Task 3–5 做完之后再看；这一项由负责人决定要不要做（它改训练数据的分布）。

- [ ] **Step 1: 量不确定度。** 对基准的 20 局，每个决定记根上策略先验的前两名之差（或熵）。差大的决定（「显然」的）搜索多半只是
  确认先验——统计「先验第一名 == 搜索选择」的比例，按不确定度分档。
- [ ] **Step 2: 自适应。** `--mcts-adaptive margin`：先验前两名之差超过 margin 的决定不搜索、直接走先验第一名（换牌和单动作已经
  是这样）。配对 A/B 对现状；每决定省多少毫秒。
- [ ] **Step 3: 探索常数。** `Exploration`（`Search.cs:95`，现在 1.4）扫 0.7、1.0、1.4、2.0、2.8 各一场配对 A/B（各 ≥ 400 局）。
  长跑：留日志、报进度。最好的那个才换，换的话 `league-search` 里和它相关的期望值按新值改并在提交说明里写明是扫出来的。

### Task 7: S2 评估器（FP16、图化简）

**入口条件：** Task 3 之后——评估在 GPU 上的占比那时候才知道还有多少；占比 < 15% 就不做。

- [ ] **Step 1: 导出 FP16。** `tools/league/train` 加 `export --fp16`（输入输出保持 float32，内部算子转半精度；转换库用 venv 里有的那个，
  先 `pip show onnxconverter_common onnx onnxruntime`）。产物另存，不覆盖 `aligned.onnx`。
- [ ] **Step 2: 容差。** `parity` 对 FP32 的导出：固定决定集上 logits 最大差、价值最大差；留出 Brier 的变化 ≤ 0.001；
  不变值 ① 的 proof 用 `SOLOSTONE_PROOF_MODEL` 指到 FP16 模型再跑一遍 CUDA。
- [ ] **Step 3: 化简。** ONNX 图的化简与常量折叠（onnxsim 在不在 venv 里先查）；`bench.sh` 上每次调用的毫秒。
- [ ] **Step 4: 配对 A/B**（FP16 对 FP32，≥ 400 局）不降才留。

### Task 8: 内存 M1–M3

- [ ] **Step 1（M1）: 看第 0 步的 `smaps.txt`。** 490 MB 里 CUDA 上下文/设备映射、匿名堆、托管堆各多少。CUDA 占大头 → 进程内并行
  （Task 3）是唯一的省法，口径按「每个并发局」报；托管堆占大头 → Task 4 的少分配顺带解决，再看 `DOTNET_GCConserveMemory`。
- [ ] **Step 2（M3）: 缓存换窄类型。** `samples.py` 建缓存时按通道量值域（min/max 写进缓存的元数据），能无损放进 int8/int16/float16
  的通道换窄类型，解码回原类型；工具测试：对第 0 轮、第 1 轮的真实样本，新旧缓存的解码结果逐元素相等；缓存目录的字节数前后比。
- [ ] **Step 3（M2）: 训练峰值。** 基准 fit 的峰值 2 GB（tracker）：bf16 混精（也是 S5）前后各量一次峰值（`torch.cuda.max_memory_allocated`
  和进程私有字节，`MemoryReport` 的 Python 对应物加进训练日志的每个 epoch 行）；预取深度（`prefetch(depth)`）做成参数。
  固定种子一步 fit 的权重对拍在容差内（bf16）或逐元素相同（只调预取）。

### Task 9: S5 训练提速

- [ ] **Step 1: 基准。** 第 0 轮 + 第 1 轮的全量样本，现在的每 epoch 秒数（54.8 秒是单分片的数，全量另量）。
- [ ] **Step 2: bf16 混精。** `torch.autocast("cuda", dtype=torch.bfloat16)` 包前向；留出 Brier 不变差超过 0.001；每 epoch 的秒数。
- [ ] **Step 3: `torch.compile`。** 在 Windows + torch 2.8 上先试能不能编（inductor）；能编就量，不能就记一笔不做。
- [ ] **Step 4: 记录 + 提交。** 每 epoch 的前后数进 tracker。

---

## Self-Review

**Spec coverage：** 1.2 的 S1（Task 3）、S2（Task 7）、S3（Task 5，含「够 30% 才建」的入口条件）、S4（Task 1、4）、S5（Task 9）；
1.4 的 M1（Task 8 Step 1 + Task 3）、M2（Task 8 Step 3）、M3（Task 8 Step 2）；1.3 的设计（Task 3）；1.1 的三个判据（Global
Constraints）。S0/M0 和 ①② 在第 0 步的计划里。
**和 spec 的出入：** spec 的 S1 预期是 ×1.5–1.9、S2 是 ×1.5–3——那是按「评估占 85%」估的；实测评估占 26%，这份计划把它们写成
「按第 0 步之后的实测再定」，并在底数一节写明了修正。spec 的数字等第 0 步做完后一并改（在那份文档里改，这里不覆盖）。
**顺序：** Task 1 → Task 2（零代码，可以立刻用）→ Task 3 → Task 4 →（Task 5、6、7、8、9 按入口条件）。Task 8 的 Step 2、3 和 Task 9
不占 GPU 的搜索时间，可以和 Task 3、4 并行。
