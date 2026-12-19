# 代码瘦身（行为不变）Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 在行为不变的前提下把自研代码砍 12–17%：删无主的工具、把两条重放谱系和训练器的多条路径并成一条、把 proof 里
重复的样板并成共用脚手架。

**Architecture:** 砍的是结构和无主的代码，不是行数本身。每一项先做纯搬运（代码搬家、一行不改），过了闸门再去重；
去重的收益靠「同一份输入、改前改后产物逐字节相同」来证明行为没变。行数由量具记（`python -I -B tools/league/numbers.py --no-container`
的 `lines` 一行，第 0 步的计划 Task 7 建的），每项做完在提交说明里写前后数。

**Tech Stack:** C#（`sim/league`、`tests/league`）、Python（`tools/league`、`tools/league/train`、`tests/league-tools`）。

**Spec:** `docs/superpowers/specs/2026-12-19-optimization-slimming-invariants-design.md` 第 2 节

## Global Constraints

- **行为不变的判据是「逐字节」**（spec 1.1 节）：243 个 league proof 和工具测试全绿、期望值一个不改；样本文件、记录文件、
  缓存文件、评估表在固定输入上逐字节相同；同种子逐局重跑的日志逐字节相同。
- 不删规则出处的注释；不为行数把多行压成一行；不动单卡 proof（`tests/league/Cards/<ID>.cs`）的断言；不删功能。
- 引擎（`engine/SabberStoneCore`）在这个计划里不动——上游卡池和本仓库的联赛卡都不在范围内。
- 同一样东西修两三轮还不过就停下来报告，不继续绕（负责人的规矩）。
- 编译、proof 在容器里（`bash tools/league/container.sh --fast '…'`）；训练器的验证用 `private/venv-train`（常驻容器或宿主机的 venv，见 `training-pipeline-env` 的记忆和 PITFALLS「Training, samples and the evaluator」）。
- 工具测试数会因为删文件变少——提交说明里写明少了几个、为什么；其余量具数字不变。
- 提交在 `main`，说明一行 `<type>: <change>; <change>`。纯搬运和去重分开提交，搬运的提交说明里写「pure move」。
- 分工照负责人的规矩：子代理只在自己的文件集里产文件，不碰容器、不提交；编译、测试、修复由主会话做。
- 检查信息用英文；代码注释用中文。

---

### Task 0: 行数的起点

- [ ] 记下起点：`python -I -B tools/league/numbers.py --no-container` 的 `lines` 一行抄进 tracker 2.1「瘦身」那一行。
  2026-12-19 的底数（按目录数行，含注释和空行）：`sim/league` 10,118、`tools/league` 7,446（其中 `train/` 3,507）、
  `tests/league` 42,458、`tests/league-tools` 5,048。

### Task 1: 删无主的工具

**Files:**
- Delete: `tools/league/coverage/batches.py`（73 行）、`tools/league/coverage/drift.py`（87 行）、`tools/league/coverage/mechanics.py`（81 行）
- Delete: `tools/league/brief.py`（363 行）、`tests/league-tools/test_brief.py`

- [ ] **Step 1: 再查一遍引用。** `grep -rn "coverage.batches\|coverage/drift\|coverage.mechanics\|coverage import \(batches\|drift\|mechanics\)\|league.brief\|import brief\|from league import brief" tools tests sim --include=*.py --include=*.sh --include=*.cs`。
  2026-12-19 查的结果：前三个无人引用；`brief` 只被 `tests/league-tools/test_brief.py` 引用（`tools/league/train/train.py:499` 的 `brief` 是一个同名的局部函数，不是它）。有新引用就停下来报告。
- [ ] **Step 2: 删，跑工具测试。** `python -I -B -m unittest discover -s tests/league-tools -p "test_*.py"`：数量比 210 少（少了 `test_brief` 的那些），全绿。
- [ ] **Step 3: 量具。** `python -I -B tools/league/numbers.py --gauge`：proof 246（第 0 步之后）、量具三样不变。
- [ ] **Step 4: 提交。** `chore: remove the ownerless tools (coverage batches/drift/mechanics, brief and its test) - the card-batch workflow they served stopped on 2026-12-12; tool tests n → m`.

### Task 2: 训练器——一条解码路径、一张头集表、按职责分模块

**现状（2026-12-19 读的结构）。** `tools/league/train/train.py` 1,679 行里：切分与目标（`split_rule`…`Targets`、98–153）、取批与预取
（`_take`…`prefetch`，154–339）、损失与评分（`loss_of`…`score`，369–498）、检查点（`save_model`/`read_checkpoint`/`load_model`，553–627）、
评估表（`auc`…`print_evaluation`，639–1,077）、命令（`evaluate` 1,078 起、fit、export、parity、winloss…在文件后半）。
`samples.py` 1,154 行里有两条加载路径（落盘缓存、内存解码），词表并集 `_union_of` 两边共用。已知缺口（tracker 2.1）：
验收函数 `acceptance` 只认头集名字「v2」。

**Files:**
- Modify: `tools/league/train/train.py`、`tools/league/train/samples.py`、`tools/league/train/model.py`
- Create: `tools/league/train/heads.py`、`batches.py`、`checkpoints.py`、`evaluation.py`、`cli.py`（名字可按执行时读到的职责调整，但**`train.py` 保留为入口并再导出测试和 `tools/train_league.py` 用到的名字**）
- Test: `tests/league-tools/test_train.py`

- [ ] **Step 1: 钉住行为的夹具。** 改之前在 `private/train-run/slimming-baseline/` 存四样，每样记 sha256：
  (a) 第 0 轮 + 第 1 轮样本的缓存目录整份哈希（`private/train-run/cache/` 下那份）；
  (b) 固定种子从 `round0-fit/v1.pt` 用 `--init` fit **一个 epoch**（`--epochs 1` 或等价的最小轮数）得到的 `.pt`，以及它的 `export` ONNX；
  (c) `evaluate` 在同一留出上的 `table.json`；
  (d) `parity` 的输出。
  这些命令照 `private/train-run/round1/chain.sh` 里的写法，长跑留日志、报进度。
- [ ] **Step 2: 纯搬运。** 把 train.py 按上面五块搬进五个模块，`train.py` 只留 `from league.train.xxx import *` 式的再导出和 `main`。
  每搬一块编译一次（`private/venv-train/Scripts/python.exe -B -c "import league.train.train"`），搬完跑 `test_train.py`。
  提交说明写 pure move。
- [ ] **Step 3: 一张头集表。** `heads.py` 里一张表：头集名字 → 头的名字清单 → 每个头的损失权重默认值 → 导出的 `outputs` 顺序。
  `model.py` 的 `Net`、`loss_of`、`export`、`acceptance`、`OnnxEvaluator` 读元数据的那几处都从表里取，不再按名字分支；
  `acceptance` 对显式头集（摘了路线头的六头）照表出验收行——这是 tracker 2.1 记的待修项，在这里一并修，并在 `test_train.py`
  加一条「显式头集出验收行」的测试（先红后绿）。
- [ ] **Step 4: 一条解码路径。** `samples.py` 的缓存构建和内存解码并成一个解码函数，两条路都调它（缓存路把结果落盘再映射，
  内存路直接用）。`_union_of` 的测试（`VocabularyUnion`）和缓存有效性的测试照旧要过。
- [ ] **Step 5: 对拍 Step 1 的四样。** (a) 缓存逐字节相同；(b) 一个 epoch 的 `.pt` 权重逐元素相同（同一台机器、同一个 venv、
  同一个种子：应当逐位相同；不同就报出差在哪一层、多大）；导出的 ONNX 走 `parity`；(c) `table.json` 的数字相同；
  (d) `parity` 结果相同。
- [ ] **Step 6: 提交 + 记行数。** `refactor: the trainer decodes samples on one path and names its head sets in one table (acceptance now covers explicit head sets); train.py split by responsibility; behaviour pinned by byte-identical caches, one-epoch weights, evaluation table and parity`.

### Task 3: 重放栈——先画地图，再搬，再去重

**现状。** `sim/league/ReplayPlayer.cs` 2,379 行一个文件；`RecordedGame.cs` 431、`ReplayRecord.cs` 295、`ReplayCapture.cs` 268、
`ReplaySamples.cs` 158；Python 侧 `replay_from_log.py` 710、`replay_store.py` 518。两条谱系（引擎自己录的记录、负责人的
Power.log 转的记录）最后都由 `ReplayPlayer` 按步重放。PITFALLS 里这一栈的坑最多（重试路、硬币、按步对齐、替代牌），
**每一条坑的注释都要原样跟着代码走**。

**Files:**
- Modify: `sim/league/ReplayPlayer.cs`（拆分）、`sim/league/ReplayCapture.cs`、`tools/league/replay_from_log.py`、`tools/league/replay_store.py`
- Create: `sim/league/Replay/*.cs`（拆出来的几个文件）
- Test: `league-replay*` 的全部 proof、`tests/league-tools/test_replay*.py`

- [ ] **Step 1: 钉住行为的夹具。** `private/replay-store` 的检查结果存一份（现在：39 条记录、完全对上 5 局、抛异常 0——`local-replay-store`
  的记忆）；固定 20 条记录用 `--samples-from-replay` 转出的样本文件整份哈希；`--record-dir` 录 3 局引擎记录的哈希。
- [ ] **Step 2: 画地图。** 给 `ReplayPlayer.cs` 列一张节表（每个方法或区域的起止行、职责、它对应的 PITFALLS 条目），放进提交说明或
  tracker；这张表决定拆成哪几个文件。预期的大块（按文件头的说明和 PITFALLS 的记载）：开局摆场（plants、牌库底、手牌对齐）、
  按步执行与候选匹配（`FindPick`、合法签名的比对）、重试路（`TryRetry`/`TryForcedSummon`/`TryDeckOuts`）、替代牌（没揭示的牌按规则抽）、
  选择与硬币（`MatchKeepTask`、带硬币的掩码）、采样钩子。
- [ ] **Step 3: 纯搬运。** 按节表拆文件，`ReplayPlayer` 留门面；`partial` 不用，用静态类按职责分。每拆一块编译并跑
  `--league-replay-only --league-replay-samples-only --league-replay-record-only`（名字以 `tests/league` 里登记的为准）。
- [ ] **Step 4: 对拍。** 存记录检查逐条相同；样本文件哈希相同；引擎记录哈希相同；`--league-determinism-only` 绿。
- [ ] **Step 5: 去重（只有读到了真重复才做）。** 候选：卡牌 ID 的规范化（`ReplayCapture.EngineId/SameCard/Cosmetic` 与
  `replay_from_log.py`/`replay_store.py` 里各自的一套——别名已经在 `facts/league/aliases.json`，两边都该只读它）；
  「合法签名」的生成与比对在 C# 和 Python 两边各一份。**每处去重前先写下两边各做什么、差在哪**；差得不一致就不并，记进报告。
  预计的 950–1,400 行是估计——地图画完后如实报能砍多少，砍不到就不硬砍。
- [ ] **Step 6: 提交 + 记行数。**

### Task 4: proof 的共用脚手架

**现状。** `tests/league` 的跨文件重复 5.8%，集中在旧的多卡 proof：`LeaguePriest2Proof.cs`↔`LeagueShamanProof.cs` 52 处、
`LeagueWarrior1Proof.cs`↔`LeagueWarrior2Proof.cs` 44 处、`LeagueDeathknightProof.cs`↔`LeagueHunterProof.cs` 38 处
（去注释后 6 行窗口的哈希，2026-12-19 量）。

**Files:**
- Create: `tests/league/ProofScaffold.cs`（不带 `[GroupProof]`，proof 的发现按那个特性来，不会被当成一个 proof）
- Modify: 上面点到名的多卡 proof（每个文件一次提交或一批一次提交）

- [ ] **Step 1: 读出重复的到底是什么。** 对每一对，把重复窗口归成几类样板（预计：卡表数值的断言——费用、攻血、职业、种族、传说；
  「打一局冒烟、每张至少打出一次」的骨架；建局和上场面）。把归出来的类写进 `ProofScaffold.cs` 的注释。
- [ ] **Step 2: 写脚手架，一次换一对。** 每换一对：proof 的名单不变、每条期望值不变（`git diff` 里只看得到搬运和调用替换），
  `--<那两个 proof 名>-only` 绿。
- [ ] **Step 3: 全套。** `python -I -B tools/league/numbers.py --gauge`：proof 数不变、全绿。
- [ ] **Step 4: 提交 + 记行数。**

### Task 5: 收尾

- [ ] `numbers.py --gauge` 全绿；`lines` 一行的前后对比写进 tracker 2.1「瘦身」那一行（各块的前后数、合计的百分比）。
- [ ] 没做到的如实写（哪一项砍不到估计的一半、为什么），不拿别的项去凑数。

---

## Self-Review

**Spec coverage：** 第 2 节表里的五项——无主工具（Task 1）、重放栈（Task 3）、训练器（Task 2）、proof 脚手架（Task 4）；
「`sim/league` 其余」那项没有单独的任务：量出来文本重复只有 0.5%，没有可指名的重复，按 YAGNI 不排任务，留到别的项做完后
按地图再看（在 Task 5 里如实记为「没排」）。行数量具在第 0 步的计划里（Task 7）。第 4 节「不做的事」在 Global Constraints。
**顺序：** Task 1 → Task 2 → Task 4 → Task 3（重放栈风险最大、坑最多，排在有经验之后）；Task 2 和 Task 4 的文件集不相交，可以并行。
**和别的计划的关系：** 不变值计划（`2026-12-19-optimization-invariants.md`）的 Task 9 会把 `private/train-run/step6/readback.py`
收成 `tools/league/train/readback.py`——它和 Task 2 都动 `train/` 目录，先做不变值计划的 Task 9，或者把它的落点放到 `tools/league/` 下。
