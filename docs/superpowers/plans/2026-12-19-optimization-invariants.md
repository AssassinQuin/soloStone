# 隐形不变值 ③–⑫ Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 把设计文档第 3.2 节里还没做的十二条隐形不变值做成可执行的证明：有限集合上的穷举证明，其余是断言加属性 proof；
找到反例如实报，不改期望值。

**Architecture:** 每条不变值两样东西——挂在她成立那一处的断言（`--check` 或一个静态开关后面，平时零开销），和一个撞她的
proof（定种子的随机局、随机批、故障注入）。断言和 proof 都进现有的 proof 套件（`tests/league`，`[GroupProof]`）。
①② 已在《优化第 0 步》的计划里（`2026-12-19-optimization-step0-benchmark.md`，Task 5、6）。

**Tech Stack:** C#（.NET 10），`tests/league/LeagueProof.csproj` 引用 `sim/league` 和引擎；Python 只在 ⑪ 用。

**Spec:** `docs/superpowers/specs/2026-12-19-optimization-slimming-invariants-design.md` 第 3 节

## Global Constraints

- 编译、proof 在容器里跑（宿主机没有 SDK）：`bash tools/league/container.sh --fast 'dotnet run -c Release --project tests/league/LeagueProof.csproj -- --<proof 名>-only 2>&1 | tail -20'`。
- 引擎代码不认卡牌 ID；引擎层的改动走 `Actions/<机制>Rules.cs` 并带 proof；这个计划原则上不改引擎的行为，只加断言和只读的钩子。
- proof 的期望值不为了变绿而改。契约类 proof 红了就是反例：记下 FAIL 的原文，按 spec 第 3.3 节报；不提交红的 proof（把它留在工作树里等裁定，或在提交说明里写明「已知反例，proof 标成预期失败」由负责人定）。
- 一卡一 proof 的规矩不动；`MechanicProof.Registered` 只认联赛登记的卡。
- 提交在 `main`，说明一行；每做完一条不变值一个提交。
- 长跑（整套 proof 是几十分钟）留日志、报进度。
- 检查信息用英文；代码注释用中文。

---

### Task 1: ③ 虚拟损失守恒

**statement.** 每一次 `slot.VirtualLosses.Add(child)`（`sim/league/Search.cs:510`，占边）都有恰好一次撤销（`RemoveVirtualLoss`，`Search.cs:522`，调用点在 387、399、416、448），作废和故障的槽也不例外。

**Files:**
- Modify: `sim/league/Search.cs`（`RunWave` 末尾一个检查，`Search` 一个只读计数）
- Create: `tests/league/SearchInvariantsProof.cs`（`league-search-invariants`，Task 1、4 共用）

- [ ] **Step 1: 断言。** `RunWave` 的「4 收尾各槽」循环（`foreach (WaveSlot slot in slots) { try { FinishSlot(...) } catch … }`）之后加：

```csharp
        // ③ 虚拟损失守恒：这一波的每个槽到收尾时都不该还占着边（占一次撤一次，作废和故障的槽也走撤销）。
        foreach (WaveSlot slot in slots)
            if (slot.VirtualLosses.Count != 0)
            {
                _virtualLossLeft += slot.VirtualLosses.Count;
                Fault(slot, "virtual loss", new InvalidOperationException(slot.VirtualLosses.Count + " virtual losses were never removed"));
            }
```

`Search` 加字段和属性：`private int _virtualLossLeft;`、`public int VirtualLossLeft => _virtualLossLeft;`。先看 `RemoveVirtualLoss`（522–530）在节点上动的是哪个量，在 `Fault` 之前把那几个节点的量也累加进一条日志行（`Fault` 的第二条参数带出来），这样反例出现时能直接看到残留在哪条边上。

- [ ] **Step 2: 属性 proof。** 新建 `tests/league/SearchInvariantsProof.cs`，登记 `[GroupProof("league-search-invariants")]`，骨架照 `tests/league/BenchProof.cs`（取牌表 `953d43b55ac7` 对 `067cbecd0b99`、`Archetypes.Load`、`Runner.Play`）。第一个场景：带世界的 mcts（`new MctsPolicy(new OnnxEvaluator(model), seed, 16, theirsDeckList.Cards 的 ID 列表)`——`theirTrueList` 的形状看 `Search.cs` 构造器和 `SeatPolicies.Seat` 传进来的东西）打 6 局，两个座位的 `VirtualLossLeft` 都是 0。

- [ ] **Step 3: 故障注入。** 同一个 proof 里写一个评估器：

```csharp
    // 第 k 次评估抛异常的评估器：制造「评估失败」的槽（Search 里 results == null 的那条路），看虚拟损失撤不撤。
    private sealed class FlakyEvaluator : IEvaluator
    {
        private readonly IEvaluator _inner;
        private int _calls;
        private readonly int _throwsAt;
        public FlakyEvaluator(IEvaluator inner, int throwsAt) { _inner = inner; _throwsAt = throwsAt; }
        public EvaluatorResult[] Evaluate(IReadOnlyList<Observation> batch) => ++_calls == _throwsAt ? throw new InvalidOperationException("injected") : _inner.Evaluate(batch);
        public void Dispose() => _inner.Dispose();
    }
```

对 `throwsAt` 取 3、5、9 各打 2 局，断言 `VirtualLossLeft == 0`，且 `EvalFailures > 0`（注入确实走到了那条路）。克隆失败、装世界失败的路径没有现成的注入口，如实记为没覆盖。

- [ ] **Step 4: 跑、提交。** `--league-search-invariants-only --league-search-only` 绿了提交：`feat: invariant 3 - virtual losses are conserved (a search never leaves an edge taken; checked at the end of every wave, proof league-search-invariants with an injected evaluator failure)`。

### Task 2: ④ 合法清单是同一批实例

**statement.** 录下的每个样本，答案下标落在当次合法清单的范围内，指向的就是策略交回来的那个任务对象；观察的动作行数等于 `min(合法动作数, 512)`。

**Files:**
- Modify: `sim/league/Sampling.cs`（`RecordingPolicy.Choose`，`Sampling.cs:259`）
- Test: `tests/league/SamplesProof.cs`（现有的 `league-samples`）加场景

- [ ] **Step 1: 断言。** `RecordingPolicy` 收下答案的地方（`Choose` 里拿到内层策略交回的 `PlayerTask` 并换算成下标那几行——先读 259–320），在下标算出来之后加：`if (LeagueInvariants.Check) LeagueInvariants.AnswerPointsAtTask(legal, task, index);`。新建 `sim/league/LeagueInvariants.cs`：

```csharp
using System;
using System.Collections.Generic;
using SabberStoneCore.Tasks.PlayerTasks;

namespace LeagueSim;

/// <summary>模拟器的断言（设计文档第 3 节的不变值④⑤⑬⑭）。<see cref="Check"/> 由 --check 打开；开着时每一步都查，关着时只有一次字段读。</summary>
public static class LeagueInvariants
{
    public static bool Check { get; set; }

    /// <summary>样本的答案下标指回合法清单里策略交回来的那一个任务（同一批实例）。</summary>
    public static void AnswerPointsAtTask(IReadOnlyList<PlayerTask> legal, PlayerTask task, int index)
    {
        if (!Check) return;
        if (index < 0 || index >= legal.Count || !ReferenceEquals(legal[index], task))
            throw new InvalidOperationException($"sample answer {index} does not point at the chosen task (legal count {legal.Count})");
    }
}
```

`Program` 在解析到 `--check` 时置 `LeagueInvariants.Check = options.Check`（`Check` 已经传进 `Runner.Play`，找到那一处旁边加）。

- [ ] **Step 2: proof。** `league-samples` 里已有的场景都带 `check: true` 再跑一遍（line、greedy、neural fixture、mcts fixture 四种策略各 3 局、两个座位都录）；换牌决定的掩码另查：长度不超过手牌行数、每格是 0 或 1。

- [ ] **Step 3: 跑、提交。** `feat: invariant 4 - a recorded sample's answer index points at the chosen task in the same legal list (LeagueInvariants under --check; league-samples covers four policy kinds)`。

### Task 3: ⑤ 座位与实体号的算术

**statement.** 开局时 `game.Player1.PlayerId == 1`、`game.Player2.PlayerId == 2`；模拟器里一切「对手座位」都由同一个函数算。

**Files:**
- Modify: `sim/league/LeagueInvariants.cs`、`sim/league/Runner.cs`（开局调一次）、`sim/league/*.cs`（把 `3 - seat`、`2 - number` 的手写算术并到一个 `Other` 上）
- Test: `runner-invariant` proof 加一条

- [ ] **Step 1: 审计。** `grep -n "3 - \|2 - " sim/league/*.cs`，把每个命中分成「座位算术」和「别的减法」，列一张表（文件、行、用的是 `PlayerId` 还是录音的座位号 `number`）。PITFALLS 里那条 `Controller.Id` 是实体号、座位看 `PlayerId` 就是这条不变值的来历。
- [ ] **Step 2: 实现。** `LeagueInvariants` 加 `public static void Seats(Game game)`（两个断言）和 `public static int Other(int seat) => 3 - seat;`（座位号 1、2；录音的 `number` 也是 1、2，`2 - number` 是数组下标的算法，下标 = `seat - 1`，那几处改成 `Other(seat) - 1` 的写法并加注释）。`Runner.Play` 开局调 `Seats`（`Check` 开着时）。表里的每一处手写算术换成 `Other`。
- [ ] **Step 3: 验。** 行为不变：`--league-runner-invariant-only --league-determinism-only --league-game-log-only --league-samples-only` 全绿，且 `--record-dir` 重录的三局记录和改前逐字节相同（改前先录一份存到 `private/`）。
- [ ] **Step 4: 提交。** `refactor: invariant 5 - seat arithmetic goes through one function (LeagueInvariants.Other), the seats are asserted at the start of a game under --check`。

### Task 4: ⑥ 先验和、价值域、零和翻转

**statement.** 根的子在全部对得上时先验和为 1（±1e-4）；评估器的 `Value`、`WinNow`、`LoseSoon` ∈ [0, 1]；对手行动的子在 `SelectForSlot`（`Search.cs:618`）里取 `1 − Q`，平局回传 0.5。

**Files:**
- Test: `tests/league/SearchInvariantsProof.cs`（Task 1 建的文件，加场景）；`tests/league/EvalBatchProof.cs` 的取样那一段复用（价值域）

- [ ] **Step 1: 先验。** `Search` 暴露 `public double RootPriorSum`（根的孩子建好后 `Children.Sum(c => c.Prior)`，构造里赋一次）。proof 两个场景：不抽世界的搜索（`theirTrueList == null`）先验和 ∈ [1 − 1e-4, 1 + 1e-4]；抽世界的搜索如实打印先验和的分布（最小、最大），**不断言**——已知偏差：采样的世界里对不上的根动作不重归一。把这个分布的读数写进提交说明和 tracker 第 9 节（待裁定：要不要按「对得上的子」重归一）。
- [ ] **Step 2: 价值域。** 在 `SearchInvariantsProof` 里用 `league-eval-batch` 同样的办法取 256 份观察，评估后断言三个输出都在 [0, 1]（模型有这些头时；fixture 有）。
- [ ] **Step 3: 翻转。** 读 `SelectForSlot`（`Search.cs:618–643`）与终局回传（`FinishSlot` 里 `EndKind == 2` 那一支）：proof 里摆一个根下有对手行动的子的局面（走一步 `END_TURN` 之后搜索），断言对手子被选中时它贡献的 Q 是 `1 − 平均值`——做法是在 proof 里复制一份同样的 Q/U 公式对树的公开读数重算，和搜索选中的下标对上（`Search` 需要暴露根的子的 `Visits`、`ValueSum`、`Prior`、`ActorId` 的只读视图）。
- [ ] **Step 4: 提交。** `test: invariant 6 - priors sum to one without sampled worlds, state outputs stay in 0..1, opponent nodes flip Q (league-search-invariants)`。

### Task 5: ⑦ 牌表的键无碰撞（穷举）

**statement.** 池里每副牌表（`data/league/wild-meta-*.json` 的全部 `versions`，连同没有 `deck_id` 的）的 `Key`（`Decks.KeyOf`，`sim/league/Decks.cs:72`）两两不同，都是 12 位小写十六进制。

**Files:**
- Test: `tests/league/LeagueFactsProof.cs` 或新文件 `DeckKeysProof.cs`（`league-deck-keys`）

- [ ] **Step 1: proof。** `DeckList.AllFromMetaFile(meta)` → `Select(d => d.Key)` → `Distinct().Count == Count`；每个键匹配 `^[0-9a-f]{12}$`；对 `KeyOf` 的输入（牌表代码）再验一遍 `KeyOf(code)` 和存下来的键相同。注释里写生日界：n 副牌表、48 位的键，碰撞概率约 n²/2⁴⁹，209 副时是 4×10⁻¹⁰。
- [ ] **Step 2: 提交。** `test: invariant 7 - deck keys are collision-free over the whole pool (exhaustive; the birthday bound for 48 bits written in the proof)`。

### Task 6: ⑧ 词表双射的闸（穷举 + 钉闸）

**statement.** 模型元数据里的卡牌词表、原型词表与引擎逐位相同才装载；错一位必须抛，错误信息说出第一处不同的位置。

**Files:**
- Create: `tests/league-tools/data/tiny-evaluator-wrong-vocab.onnx`（故意把卡牌词表的前两行对调后生成，生成命令照 `tools/league/train/fixture.py` 现有用法，词表文件从 `sim --dump-vocab` 导出后对调——导出要在挂载模式的容器里做，`--fast` 看不见 `private/`）
- Test: `tests/league/EvaluatorProof.cs` 加一个场景 `WrongVocabularyIsRefused`

- [ ] **Step 1: 生成夹具**（一次性；命令记在 PITFALLS「Training, samples and the evaluator」那条旁边）。
- [ ] **Step 2: proof。** `try { using var e = new OnnxEvaluator(wrongPath); Check(false, "…"); } catch (InvalidOperationException ex) { Check(ex.Message.Contains("card"), …); }`。
- [ ] **Step 3: 提交。** `test: invariant 8 - the vocabulary guard refuses a model whose card vocabulary is off by one and names the first differing position`。

### Task 7: ⑨ 区域不变量在克隆之后也成立

**statement.** `Invariants`（`sim/league/Runner.cs:264`）里查「一个实体不同时在两个区」「死亡结算后死者不在场上」的那几条，对搜索里的每个克隆（`Game.CloneForSimulation`，`Search.cs:277`）也成立。

**Files:**
- Modify: `sim/league/Search.cs`（一个静态钩子，默认 null）
- Test: `tests/league/SearchInvariantsProof.cs`

- [ ] **Step 1: 钩子。** `Search` 加 `public static Action<Game> AfterClone;`，在 `slot.State = _game.CloneForSimulation(...)` 之后调一次（`AfterClone?.Invoke(slot.State)`；null 时不分配）。
- [ ] **Step 2: proof。** 把 `AfterClone` 指到 `Invariants` 里那几条（先读 264 起，看她们是按 `Game` 还是按 `Controller` 查的，包一层），带世界的 mcts 打 6 局，违例数 0；proof 结束把钩子置回 null。再在 `--check` 的普通对局里把同一组检查跑在 `HiddenZoneRules.Install` 之后（世界装进副本之后区域还是自洽的）。
- [ ] **Step 3: 提交。** `test: invariant 9 - zone invariants hold on every simulation clone and after a world is installed (Search.AfterClone hook, league-search-invariants)`。

### Task 8: ⑩ HiddenInfo 的标记与 OrderOfPlay 随克隆走

**statement.** `SetKnownToOpponent`、`SetPositionKnownToOpponent`、`SetProvenance`（`engine/.../Actions/HiddenZoneRules.cs:86、96、107`）打下的标记，和实体的 `OrderOfPlay`，在 `CloneForSimulation` 的副本上逐实体相同（`Game.cs:453` 已有 `HiddenInfo = game.HiddenInfo.Clone()`，这里钉住它）。

**Files:**
- Test: `tests/league/HiddenZonesProof.cs`（`league-hidden-zones`）加一个场景 `MarksSurviveASimulationClone`

- [ ] **Step 1: 读查询面。** `HiddenZoneRules.cs` 里和三个 Set 配对的查询（`grep -n "public static bool Is\|public static .* ProvenanceOf" …`）叫什么；`IPlayable.OrderOfPlay` 是公开属性。
- [ ] **Step 2: 场景。** 一个局面里三种标记各打在一个已知实体上（照这个 proof 里现成的摆法），`CloneForSimulation(12345)` 之后逐实体查：三个标记、`OrderOfPlay`、`ZonePosition` 都和原本相同。
- [ ] **Step 3: 提交。** `test: invariant 10 - hidden-information marks and OrderOfPlay survive a simulation clone (league-hidden-zones)`。

### Task 9: ⑪ 样本格式自洽

**statement.** `.ls4` 文件尾的计数等于行数；一局的决定数等于对局日志的决定块数；结果格 ∈ {0, 0.5, 1}。

**Files:**
- Create: `tools/league/train/readback.py`（把 `private/train-run/step6/readback.py` 收成工具；那个脚本不在仓库里，执行时从负责人机器的 `private/` 取，取不到就照 `Samples.cs` 的格式注释重写）
- Test: `tests/league-tools/test_readback.py`；`tests/league/SamplesProof.cs` 加场景

- [ ] **Step 1: 工具 + 测试**（读一个 `.ls4`：头部、逐局、尾部；返回对账结果；测试用 `Samples.cs` 写出的小文件做夹具——夹具由 proof 套件之外的一条命令生成并入库，或在测试里用 `tests/league-tools/data/` 下已有的样本夹具，先 `ls` 那个目录）。
- [ ] **Step 2: proof。** `league-samples` 加：带 `--log-dir` 录 3 局样本和对局日志，决定块数 == 样本行数（两个座位各比）；结果格的取值集合 ⊆ {0, 0.5, 1}。
- [ ] **Step 3: 提交。** `test: invariant 11 - sample files are self-consistent (trailer counts equal rows, decisions equal the game log's decision blocks, outcome cells are 0, 0.5 or 1)`。

### Task 10: ⑫ 牌表合法（穷举）

**statement.** 池里每副带代码的牌表过 `DeckbuildingRules.Validate`（`engine/.../Actions/DeckbuildingRules.cs:81`）。

**Files:**
- Test: `tests/league/DeckKeysProof.cs`（Task 5 的文件，加场景 `EveryCodedListIsValid`）

- [ ] **Step 1: proof。** 对 `AllFromMetaFile(meta)` 的每一副：`Validate(deck.Cards 的 ID 清单, deck.Sideboards, complete: true)` 不抛；总数 30（雷纳索尔的 40 张牌表另有一条现成的规矩，先读 `DeckbuildingRules` 里 Renathal 的处理）；单卡不超过 2 张、传说 1 张。近似原型没有牌表代码，不在这个 proof 里（她们不是牌表）。
- [ ] **Step 2: 提交。** `test: invariant 12 - every coded deck list in the pool is a legal list (exhaustive)`。

### Task 11: ⑬ 实际费用不穿底、⑭ 截断只记不挡

**statement ⑬.** `--check` 下每一步之后，双方手牌里每张牌的实际费用 ≥ 0，且 ≥ 当时的费用下限（`CostRules` 里的下限出口，`grep -n "AtLeast" engine/SabberStoneCore/src/Actions/CostRules.cs`）。**statement ⑭.** 观察的截断位（`Observation.Overflow`，`Observation.cs:132`）亮着时，被选中的动作仍是合法清单里的一项；并量出截断在真实对局里多久出现一次。

**Files:**
- Modify: `sim/league/LeagueInvariants.cs`、`sim/league/Runner.cs`（`Invariants` 加一条）、`sim/league/NeuralPolicy.cs` 和 `sim/league/MctsPolicy.cs`（一个计数）
- Test: `runner-invariant`、`league-neural-policy`

- [ ] **Step 1: ⑬。** `Invariants` 加手牌费用的检查（`card.Cost`，不是 `card.Card.Cost`——AGENTS.md「Where things are」第一条），`--check` 下每步之后跑；`runner-invariant` 加正反两个场景（锋鳞 `TTN_924` 在场时手牌费用不低于 2）。
- [ ] **Step 2: ⑭。** `NeuralPolicy`、`MctsPolicy` 各加 `OverflowDecisions` 计数（`observation.Overflow` 为真的决定数），汇总行打出来；proof：构造超过 512 个合法动作的局面（照 `league-evaluator` 的「200 个动作」那个摆法放大），断言选中的下标 < 512 且 `legal[index]` 就是交回去的任务；`Decisions - OverflowDecisions` 之外的数不动。
- [ ] **Step 3: 记录。** 用第 0 步的 20 局基准集看 `overflow decisions` 是不是 0；不是 0 就把「第 513 个之后的动作网络选不到」如实写进 tracker 第 9 节。
- [ ] **Step 4: 提交。** `feat: invariants 13 and 14 - hand costs never go below zero or the floor under --check; the action limit only truncates (counted, and the chosen action stays inside the legal list)`。

---

## Self-Review

**Spec coverage：** 第 3.2 节的 ③（Task 1）、④（Task 2）、⑤（Task 3）、⑥（Task 4）、⑦（Task 5）、⑧（Task 6）、⑨（Task 7）、⑩（Task 8）、⑪（Task 9）、⑫（Task 10）、⑬⑭（Task 11）；①② 在第 0 步的计划里。第 3.3 节的反例规矩在 Global Constraints。
**没验证的名字：** `Invariants` 里各检查函数的名字、`HiddenZoneRules` 的查询函数名、`CostRules.AtLeast` 的可见性、`theirTrueList` 的形状——这些计划里写的是「先读再写」并给了行号，不是留空。
**顺序：** Task 1 先做（它建的 `SearchInvariantsProof.cs` 被 Task 4、7 复用）；Task 2、3 可以并行（文件不相交：Task 2 动 `Sampling.cs`，Task 3 动 `LeagueInvariants.cs`/`Runner.cs`——两者都往 `LeagueInvariants.cs` 加东西，所以 Task 3 排在 Task 2 之后）；其余互不依赖。
