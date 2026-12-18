# V2 路径第 6 步：第 0 轮采样（往后模拟的标签）实现计划

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 第 0 轮（野猪术内战，两边都是线策略）的样本文件带上 12-16 设计第 2、3 节要的东西：每局的种子、先手、牌表号、终局痕迹，每个抽样决定的往后模拟结果（终结 / 威胁 / 都不是 / 崩了 / 没打完），文件尾带这一轮的读数；并在常驻容器里把这一轮采出来。

**Architecture:** 模拟器加一个标注器 `RolloutLabeler`（克隆当前局面 → 两边用线策略打到结束或步数上限 → 按结局和结束时轮到谁分格），`RecordingPolicy` 在抽中的决定上调用它、把结果交给 `SampleWriter`；样本文件升到 `solostone-samples/4`（补上 2b 漏写的字段，加文件尾），Python 读侧跟上；新脚本 `tools/league/resident.sh` 起常驻容器。引擎、编码、搜索、网络的训练都不动。

**Tech Stack:** C#/.NET 10（模拟器，warnings-as-errors）、现有的 proof 框架（`tests/league/`，`[GroupProof]`）、Python 3.11 + numpy（`tools/league/train/samples.py`）、`unittest`（`tests/league-tools/`）、容器（`bash tools/league/container.sh`，新的 `tools/league/resident.sh`）。

**Spec:** `docs/superpowers/specs/2026-12-16-value-network-v2-design.md` 第 2、3、7 节；`docs/superpowers/specs/2026-12-17-value-network-v2-revision-design.md` 第 3、5 节和「已定」第 3、10 条；`docs/superpowers/specs/2026-12-17-value-network-evaluator-design.md` 第 1 节（格式 3 的字段，含「往后模拟结果、终局痕迹照旧」）和路径表第 6 步。计划从 spec 论证，执行者两份都读。

## Global Constraints

- 没有 SDK 在宿主机上：构建、proof、模拟器全部走 `bash tools/league/container.sh '<command>'`（`--fast` 卷模式；锁，一次一个；25 分钟上限，长跑 `CONTAINER_TIMEOUT` 可盖）。读 `private/` 或要把文件留在树上，用不带标志的挂载盘模式或常驻容器。
- 引擎不改：这一步只动模拟器、训练器的读侧、proof、工具测试和两个容器脚本。
- 贪心和随机不参与往后模拟（修订稿「已定」第 3 条，负责人 2026-12-17）：标注策略只能是线策略（名字以 `line-` 开头），命令行上给了别的就报错，不退成贪心。线策略自带贪心做兜底（`Policies.Create("line-boarlock", …)`），所以「两边都是线策略走」不需要另外的贪心。
- 网络不参与往后模拟（12-16 第 3 节）；写进样本的输入仍是从原局面编的、看不见暗牌的那一份——标注只在副本上跑。
- 种子是每副牌表的一次洗牌（PITFALLS「Training, samples and the evaluator」）：往后模拟的随机数由（这局的种子、这是第几个决定、第几局）算出，同一个样本文件重跑得到同样的标签。
- 座位是 `Controller.PlayerId`（1、2），不是 `Controller.Id`，也不拿引用去比 `game.Player1`（PITFALLS 同一节；副本里的 Player1 是另一个对象）。
- 标注的预算是「不超过生成对局的耗时」（负责人 2026-12-17 已定）：抽样间隔由实测的耗时定，模拟器的汇总行算出来。
- proof 的期望值不许改就它（AGENTS.md）；检查信息用英文（有的 Windows 终端中文乱码）。
- warnings are errors；注释里卡牌用官方中文名（`cards.zh.json`），说明写在后面。
- 子代理预算：每组 ≤80 请求；整个文件一次 Write；grep 后读范围，报告说过的不再读；读文件和命令走 ctx MCP（JavaScript），找代码走 codebase-search；报告前结束自己的后台等待。子代理不碰容器、不提交、不动 tracker / AGENTS.md / PITFALLS。
- 文件组互不重叠（下面每组的 Modify/Create 清单就是边界）；子代理跑的时候 `AGENTS.md`、`docs/` 字节不动。
- 提交：计划一次（`docs:`），做完一次（`feat:`），message 风格 `<type>: <change>; <change>`；每完成一个单元推送一次 `main`（负责人 2026-12-09 已定）。

## 已核的事实（本会话读过源码，子代理不要重复侦查）

- **格式 3 没有这些字段。** `sim/league/Samples.cs` 的 `SampleWriter.End(bool finished, int winner, int turns, int steps, int[] stats, int mineArch = -1, int theirArch = -1)` 写的是：序号、finished、winner、turns、steps、两个原型序号、我的画像 52 个 short、8 个统计、决定数；决定的头是 48 字节 12 个 int/float（最后一个是 `actions`），尾巴只有 `Label == -2` 时的访问次数。没有种子、先手、牌表号、终局痕迹、往后模拟结果；文件头之后直接是第一局，没有文件尾。评估器稿第 1 节写的「往后模拟结果、终局痕迹照旧」在 2b 那一步没有落代码（格式 2 从没写过，2b 是从 1 直接到 3）。
- 所以这一步布局要变。旧 `.ls3` 不能被新读侧错读：魔数升到 `LSAMPLE4`、扩展名 `.ls4`、格式名 `solostone-samples/4`。评估器稿路径表那句「格式只升这一次」的前提（2b 把字段写全）没有成立，更正记进 tracker。
- `Game.CloneForSimulation(long derivedSeed, bool history = false)`（`Model/Game.cs:1976`）：带独立种子的随机数流克隆，不动原局面；搜索每次模拟都用它（`Search.cs:277`，种子 `_seedBase * 6364136223846793005L + simIndex * 1442695040888963407L`）。`Game.Seed` 是 `long`（`Game.cs:146`），`Game.FirstPlayer` 是 `Controller`（`Game.cs:2087`），`Game.CurrentPlayer` 是 `Controller`（`Game.cs:2097`）。
- `Runner.Play(Game game, IPolicy policy1, IPolicy policy2, Action<Game, PlayerTask, int> afterStep = null, bool check = false, Action<Game, PlayerTask, int, string> traced = null)`（`Runner.cs:146`）能把一个已经开好的对局打完：上限是常量 `MaxActions = 20000`、`MaxActionsPerTurn = 300`、`MaxRepeats = 30`、`MaxTurns = 200`；抛异常被接住写进 `GameResult.Error`（带步号和调用栈），停摆（超限、引擎拒绝、空转）也写进 `Error`——现在两者分不开，`Finished` 都是假。`GameResult` 是 `init` 属性的对象，只有 `Runner.cs:199/208` 和 `RecordedGame.cs:119/124` 构造它。
- `Controller.PlayHistory` 是 `List<PlayHistoryEntry>`（`Controller.cs:85`），`PlayHistoryEntry.SourceCard` 是 `Card`（`PlayHistory.cs:23`），只在 `PlayCard.cs:112` 打出牌时加一条——「我这个座位打过的牌各有几张」。`CardIndex.Of(id)` 给词表序号（`Observation.cs:13`）。
- `Policies.Create("line-boarlock", seed, settings)` = `new BoarlockLinePolicy(new GreedyPolicy(seed))`（`Policies.cs:40`）。`BoarlockLinePolicy : IJudging`（`Judge` / `Watch` / `Last`，`BoarlockLinePolicy.cs:13/37/65-88`），每个实例带着这一局的状态，副本里要用新建的实例。
- `SeatPolicies`（`Sampling.cs`）：`Open(options, tag)` 给每个要记的座位建 `RecordingPolicy(number, acting, new SampleWriter(stream, tag), Label, Watch, archetypes)`，文件名 `{tag}-seat{n}.ls3`；`Seat(seat, deck, theirDeck, seed)` 每局把两个座位的牌表和种子递进来（`_decks[seat-1] = deck`）。`Program.cs:92-141` 是对局循环（`seed = options.Seed + game - 1`，先手逐局轮流），`Program.cs:153-209` 是汇总。
- `DeckList`（`Decks.cs`）：`Id`（统计文件的 deck_id，有的牌表没有）、`Key`（牌表代码的指纹）、`Archetype`、`Name`；`FromMetaFile(path, deckId)`、`AllFromMetaFile(path)`（原型按文件次序、版本在原型里的次序，和 `Archetypes.Load` 的 `gamesByDeck` 一一对上，`Archetypes.cs:136-158` 读的是 versions 里的 `games`）。野猪术的原型名是 `"Boarlock"`（`SamplesProof.cs:69`）；`CommandLine.Boarlock = "db69f7397791"` 是一副默认牌表的 deck_id。
- Python：`tools/league/train/samples.py` 的 `HEAD` dtype 48 字节、`HEAD_BYTES`、`_decisions()`（`label == -2` 时读访问次数）、`read()`（`while at < len(data)` 一局一局读，结尾 `at != len(data)` 就报错；返回 `(vocab, tag, columns)`）、`files_in()`（找 `*.ls3` 和 `*.ls2`，按开头 8 个字节认，认不出的报错）。`tests/league-tools/test_train.py` 的 `write_samples()`（第 50 行）是测试自己手写的写侧，`decision()`（第 106 行）是造一个决定的帮手，`SampleFiles` 这一组要 torch 才跑（`@unittest.skipIf(torch is None, MISSING)`）：系统 Python 跳过，`private/venv-train/Scripts/python.exe` 里跑。`tools/league/train/winloss.py:53` 按名字 `shard{i}of6-{seed}-seat{n}.ls3` 找文件。
- proof 的注册法：`[GroupProof("league-xxx")] internal static void Run()` 的 `internal static class` + `Proof.Check(bool, string)`，参照 `tests/league/SamplesProof.cs`（`league-samples`，第 163 行和第 200 行直接建 `RecordingPolicy`）、`ReplaySamplesProof.cs`（`league-replay-samples`，第 138 行建 `RecordingPolicy`）。`tests/league/LinePolicyProof.cs` 也建了一次 `RecordingPolicy`。LeagueProof 工程按目录通配收 `.cs`，新文件放进去就编。
- `tools/league/container.sh`（208 行）：三种模式的锁都在 `acquire()`（第 94–114 行），持有人记在 `$LOCK/pid`，`kill -0` 判活；25 分钟等不到就退 124。挂载盘模式是 `docker run --rm -v "$ROOT_WIN:/src" -v "$CACHE:/cache" -w /src … bash -c "$*"`（第 175 行）。
- 样本的体量：一个决定约 3.3 KB（头 52 + 约 60 个状态行 × 44 + 约 15 个动作行 × 40），一局每个座位约 48 个决定，一局两个座位约 0.3 MB。12-16 稿粗算里的「4 万局」是约 12 GB，超过训练器「一份一两百兆、整个读进内存」的口径；第 0 轮采 **1 万局**（约 100 万个决定、约 3 GB，6 个分片 × 2 个座位 = 12 份文件，每份约 270 MB），不够再采很便宜。

## 文件组（互不重叠；接口契约在下面各任务的 Interfaces 里钉死）

| 组 | 文件 | 预算 |
|---|---|---|
| A 模拟器-格式与标注器 | Modify `sim/league/Samples.cs`、`sim/league/Runner.cs`、`sim/league/ReplaySamples.cs`；Create `sim/league/RolloutLabels.cs` | ≤80 req |
| B 模拟器-选项与接线 | Modify `sim/league/CommandLine.cs`、`sim/league/Sampling.cs`、`sim/league/Program.cs`、`sim/league/Decks.cs` | ≤70 req |
| C Python 读侧 | Modify `tools/league/train/samples.py`、`tools/league/train/winloss.py`、`tools/league/train/__init__.py`（只改第 3 行的说明）、`tests/league-tools/test_train.py` | ≤70 req |
| D proof | Create `tests/league/RolloutLabelsProof.cs`（`league-rollout-labels`）；Modify `tests/league/SamplesProof.cs`、`tests/league/ReplaySamplesProof.cs` | ≤70 req |
| 主代理 | `tools/league/resident.sh`（新）、`tools/league/container.sh`（`acquire` 加一段）、集成编译修复、全套 proof、工具测试、量具、耗时测量、第 0 轮采集、tracker 2.1 / 第 9 节、README M4、AGENTS.md、PITFALLS、提交推送 | — |

A、B、C、D 四组同时派：B 和 D 只用下面钉死的 A 的签名，C 只用钉死的字节排法。子代理不碰容器，所以「先写会红的测试、再让它绿」在集成时由主代理做：D 和 C 的断言先落，A、B 的实现跟上，主代理跑。

---

### Task 0: 格式 `solostone-samples/4` 的字节排法（钉死，四组共用的契约）

小端。开头和格式 3 相同，只换魔数：8 个字节 `"LSAMPLE4"`、每行几个数（int）、卡表词表（int 张数，每张一个 .NET 长度前缀串）、原型词表（int 个数；每个是名字串、职业串、占比万分比 int、画像 52 个 short）、这一个文件的说明（串）。

一局：序号、打完了没有、赢家（1、2，没有是 0）、回合数、记下的决定数、我的原型序号、对方的原型序号、我的画像（52 个 short）、8 个每局统计——以上和格式 3 一样；然后是**新加的**：种子（int）、先手（int，1 或 2）、我的牌表号（串：统计文件的 deck_id，没有就记牌表代码的键；不知道是空串）、对方的牌表号（串）、终局痕迹（int 个数，然后每张一对 int：卡牌序号、张数；按卡牌序号升序，没有是 0 个）、决定数（int）——然后是各个决定。

一个决定：**52 字节的头** = 格式 3 的 48 字节（在一局里是第几个决定、谁的、第几回合、种类、答案、阶段、胜率 float、手牌、我的随从、对方的随从、计数、动作张量几行）加一个 int **`rollouts`**（这个决定往后模拟了几局，没标是 0）；状态行块、动作块和格式 3 一样；然后是尾巴，次序固定：答案写 -2 的决定先有访问次数（int 个数 + 那几个 int），`rollouts > 0` 的决定再有四个 int：**终结的局数、威胁的局数、崩了的局数、没打完的局数**（「都不是」= rollouts 减这四个）。没标的决定两个尾巴都没有。

文件尾（最后一局之后）：int `-1`，然后 7 个 int：没打完的局数（这一份文件里 `finished == 0` 的局）、采集时抛了的局数（调用方给）、局数、决定数、往后模拟的局数、其中崩了的、其中没打完的；然后两个 long：打这些局的墙钟毫秒、往后模拟的墙钟毫秒。文件在文件尾的最后一个字节结束。没有文件尾的文件是被截断的，读侧报错。

作废规则（12-16 第 3 节）：崩了的和没打完的合起来**超过** `rollouts` 的一半，这个决定的两个标签作废——`LabelValid = Rollouts > 0 && (Crash + Unfinished) * 2 <= Rollouts`。

---

### Task 1: 组 A——格式 4、标注器、`Runner` 的步数上限和「抛了」标记

**Files:**
- Modify: `sim/league/Samples.cs`（`SampleWriter`、`SampleDecision`、`SampleGame`、`SampleSet`、`RecordingPolicy`、类头的说明）
- Modify: `sim/league/Runner.cs`（`GameResult.Crashed`、`Play` 的 `maxActions`）
- Modify: `sim/league/ReplaySamples.cs`（文件名 `.ls4`、`End` 的新参数、文件尾、头注释）
- Create: `sim/league/RolloutLabels.cs`

**Interfaces:**
- Consumes: 引擎的 `Game.CloneForSimulation(long)`、`Game.Seed`（long）、`Game.FirstPlayer`、`Game.CurrentPlayer`、`Controller.PlayHistory`、`CardIndex.Of(string)`。
- Produces（B、D 按这些签名写）:

```csharp
public enum RolloutOutcome { Finish, Threat, Other }

public sealed class RolloutLabel
{
    public const int DefaultK = 16, DefaultEvery = 64, DefaultSteps = 400;
    public int K, Finish, Threat, Crash, Unfinished;
    public long Ms;                                   // 这一组往后模拟的墙钟毫秒；只用来累文件尾的 label ms
    public int Other => K - Finish - Threat - Crash - Unfinished;
    public bool Valid => K > 0 && (Crash + Unfinished) * 2 <= K;
    /// <summary>终结：对局结束时轮到我出牌、赢的是我；威胁：轮到对方出牌、赢的是对方；其余打完了的都是 Other（赢家 0 一样）。</summary>
    public static RolloutOutcome Classify(int winner, int turnSeat, int mySeat);
    public override string ToString();               // "12/3/1/0/0 of 16"
}

public sealed class RolloutLabeler
{
    public RolloutLabeler(string policyKind, int k = RolloutLabel.DefaultK, int stepCap = RolloutLabel.DefaultSteps, PolicySettings settings = null);
    public RolloutLabeler(Func<int, IPolicy> factory, int k = RolloutLabel.DefaultK, int stepCap = RolloutLabel.DefaultSteps);
    public long Rollouts { get; }  public long Crashed { get; }  public long Unfinished { get; }
    /// <summary>第一次崩的那一局的原因（Runner 写的 Error：异常名、步号、调用栈），没崩是 null。</summary>
    public string FirstCrash { get; }
    /// <summary>在当前局面的副本上往后打 K 局。decision 是这一局里这是第几个决定（任何确定的数都行），和种子一起定随机数。</summary>
    public RolloutLabel Label(Game game, Controller me, int decision);
    public static long DerivedSeed(int seed, int decision, int rollout);
}
```

```csharp
// Runner.cs
public sealed class GameResult { … public bool Crashed { get; init; } }   // 抛了异常（Error 里是异常）；停摆的局 Finished 为假、Crashed 也为假
public static GameResult Play(Game game, IPolicy policy1, IPolicy policy2, Action<Game, PlayerTask, int> afterStep = null, bool check = false,
    Action<Game, PlayerTask, int, string> traced = null, int maxActions = MaxActions);

// Samples.cs
public sealed class SampleRunSummary { public int GamesCrashed; public long GameMs, LabelMs; }
public sealed class SampleWriter
{
    public const string Magic = "LSAMPLE4";
    public int Games { get; }  public int Decisions { get; }  public int UnfinishedGames { get; }
    public long Rollouts { get; }  public long RolloutCrashed { get; }  public long RolloutUnfinished { get; }
    public void Decision(int step, int seat, int turn, Observation observation, int label, int phase, float value, RolloutLabel rollout = null);
    public void Decision(int step, int seat, int turn, Observation observation, int[] visits, int phase, float value, RolloutLabel rollout = null);
    public void End(bool finished, int winner, int turns, int steps, int[] stats, int mineArch = -1, int theirArch = -1,
        int seed = 0, int first = 0, string mineDeck = "", string theirDeck = "", (int Card, int Copies)[] trace = null);
    /// <summary>写文件尾。Dispose 时没调过就写一份全 0 的（读得出，读数不可信）。调两次抛 InvalidOperationException。</summary>
    public void Finish(SampleRunSummary summary);
}
public sealed class SampleDecision
{
    … public int Rollouts, Finish, Threat, Crash, Unfinished;   // 没标是 0
    public bool Labelled => Rollouts > 0;
    public bool LabelValid => Rollouts > 0 && (Crash + Unfinished) * 2 <= Rollouts;
}
public sealed class SampleGame { … public int Seed, First; public string MineDeck, TheirDeck; public (int Card, int Copies)[] Trace; }
public sealed class SampleSet
{
    … public int GamesUnfinished, GamesCrashed, Rollouts, RolloutCrashed, RolloutUnfinished; public long GameMs, LabelMs;
    public static SampleSet Read(Stream stream);     // 没有文件尾抛 InvalidDataException（消息含 "trailer"）；开头是 LSAMPLE3 的消息含 "format-3"
}
public sealed class RecordingPolicy
{
    public RecordingPolicy(int seat, IPolicy inner, SampleWriter writer,
        Func<Game, Controller, IReadOnlyList<PlayerTask>, (PlayerTask Task, int Phase)> label = null,
        Action<Game, Controller, PlayerTask, int[]> watch = null,
        Func<Game, Controller, (int Mine, int Theirs)> archetypes = null,
        Func<Game, Controller, (string Mine, string Theirs)> decks = null,
        Func<Game, Controller, int, RolloutLabel> rollout = null);
    public int Labelled { get; }  public int LabelsVoid { get; }  public long LabelMs { get; }
    public void Finish(int gamesCrashed, long gameMs);   // 转给 writer.Finish
}
```

- [ ] **Step 1: `Runner.cs`——`Crashed` 和 `maxActions`**

`GameResult` 加 `public bool Crashed { get; init; }`（注释：抛了异常的局；停摆的局 `Finished` 为假而它是假）。`Play(Game game, …)` 的签名末尾加 `int maxActions = MaxActions`，循环里 `if (step >= MaxActions)` 改成 `if (step >= maxActions)`，停摆的话里照旧写 `more than {maxActions} actions`。`catch` 里返回的那个 `GameResult` 加 `Crashed = true`。`Play(GameSpec spec, …)` 那个重载不改。

- [ ] **Step 2: 新建 `RolloutLabels.cs`**

```csharp
using System.Diagnostics;
using SabberStoneCore.Model;

namespace LeagueSim;

/// <summary>往后模拟一局的结局，按结局和结束时轮到谁分（12-16 设计第 3 节）。终结：对局结束时轮到我出牌、赢的是我；
/// 威胁：轮到对方出牌、赢的是对方；都不是：其余打完了的（我自己回合里死掉——卖血、疲劳——在这一格，它不是对手的威胁）。
/// 没打完的（到步数上限）和崩了的（抛了异常）不在三格之内，各自计数。</summary>
public enum RolloutOutcome { Finish, Threat, Other }
// RolloutLabel、RolloutLabeler 按 Interfaces 的签名。
```

`Classify`: `winner == mySeat && turnSeat == mySeat → Finish`；`winner == 3 - mySeat && turnSeat == 3 - mySeat → Threat`；其余 `Other`。

`DerivedSeed(seed, decision, rollout) => unchecked((long)seed * 6364136223846793005L + (long)decision * 1442695040888963407L + (long)rollout * 2870177450012600261L)`（和搜索派生种子同一种乘法）。

`Label`:

```csharp
public RolloutLabel Label(Game game, Controller me, int decision)
{
    int seat = me.PlayerId, seed = (int)game.Seed;
    var watch = Stopwatch.StartNew();
    var label = new RolloutLabel { K = _k };
    for (int k = 0; k < _k; k++)
    {
        try
        {
            // 被标注的那一步也由标签策略在副本里重新走：标签说的是「这个局面」，不是「这一步之后」。
            Game clone = game.CloneForSimulation(DerivedSeed(seed, decision, k));
            // 两边都是新建的标签策略：线策略带着上一局的状态，副本里不能用外面那个。
            IPolicy policy1 = _factory(unchecked(seed * 7919 + decision * 104729 + k * 2 + 1));
            IPolicy policy2 = _factory(unchecked(seed * 7919 + decision * 104729 + k * 2 + 2));
            GameResult result = Runner.Play(clone, policy1, policy2, maxActions: _stepCap);
            if (result.Crashed)
            {
                label.Crash++;
                FirstCrash ??= result.Error;
            }
            else if (!result.Finished) label.Unfinished++;
            else if (RolloutLabel.Classify(result.Winner, clone.CurrentPlayer.PlayerId, seat) == RolloutOutcome.Finish) label.Finish++;
            else if (RolloutLabel.Classify(result.Winner, clone.CurrentPlayer.PlayerId, seat) == RolloutOutcome.Threat) label.Threat++;
        }
        catch (Exception error)
        {
            // 克隆本身抛了也算崩：每一局都归到一格，五格加起来永远等于 K。
            label.Crash++;
            FirstCrash ??= $"{error.GetType().Name}: {error.Message}";
        }
    }
    watch.Stop();
    label.Ms = watch.ElapsedMilliseconds;
    Rollouts += _k; Crashed += label.Crash; Unfinished += label.Unfinished;
    return label;
}
```

两个构造器都核对 `k > 0`、`stepCap > 0`（`ArgumentOutOfRangeException`）；名字那个把 `Policies.Create(policyKind, seed, settings)` 包成工厂。`FirstCrash` 是私有 setter 的属性。`RolloutLabel.ToString()` 是 `$"{Finish}/{Threat}/{Other}/{Crash}/{Unfinished} of {K}"`。

- [ ] **Step 3: `Samples.cs`——写侧和读侧**

`Magic = "LSAMPLE4"`。类头的说明改成 Task 0 的排法（文件头、一局、一个决定、文件尾各一段，中文）。

`SampleWriter`: 加字段 `_finished`（bool）、`_labelMs`（long）；属性 `UnfinishedGames`、`Rollouts`、`RolloutCrashed`、`RolloutUnfinished`。两个 `Decision` 重载末尾加 `RolloutLabel rollout = null`，`Write` 的签名加 `RolloutLabel rollout`：头的 `actions` 之后写 `rollout?.K ?? 0`；访问次数的尾巴之后，`rollout != null && rollout.K > 0` 时写 `Finish, Threat, Crash, Unfinished` 四个 int，并累 `Rollouts += rollout.K`、`RolloutCrashed += rollout.Crash`、`RolloutUnfinished += rollout.Unfinished`、`_labelMs += rollout.Ms`。`rollout != null && rollout.K == 0` 抛 `ArgumentException`（没标的决定传 null）。`End` 按新签名：8 个统计之后写 `seed, first, mineDeck, theirDeck`，再写 `trace?.Length ?? 0` 和每一对；`!finished` 时 `UnfinishedGames++`。

`Finish(SampleRunSummary summary)`（`summary == null` 当全 0）：`_finished` 已是真就抛 `InvalidOperationException`；写 `-1`、`UnfinishedGames, summary.GamesCrashed, Games, Decisions, Rollouts, RolloutCrashed, RolloutUnfinished`（7 个 int）、`summary.GameMs, summary.LabelMs`（2 个 long），`_out.Flush()`，`_finished = true`。`Dispose` 里先 `Finish(null)`（没写过的话）。

`SampleDecision` 加 `Rollouts, Finish, Threat, Crash, Unfinished`、`Labelled`、`LabelValid`。`SampleGame` 加 `Seed, First`（int）、`MineDeck, TheirDeck`（string）、`Trace`（`(int Card, int Copies)[]`，没有是空数组）。`SampleSet` 加 `GamesUnfinished, GamesCrashed, Rollouts, RolloutCrashed, RolloutUnfinished`（int）、`GameMs, LabelMs`（long）。

`SampleSet.Read`: 魔数那一条改成——开头是 `"LSAMPLE3"` 时消息含 `"a solostone-samples/3 file; the roll-forward labels and the game facts were added in step 6, so format 3 is no longer read"`，否则 `"sample file magic (not solostone-samples/4)"`。一局里：8 个统计之后读 `Seed, First, MineDeck, TheirDeck`，`trace.Length` 个对（核对每个 `Copies >= 1`、`Card` 严格升序、`First` 是 1 或 2；不对抛 `InvalidDataException`，消息说哪一局哪一项）。决定里：头多读一个 `Rollouts`；访问次数之后 `Rollouts > 0` 时读四个数，核对 `Finish + Threat + Crash + Unfinished <= Rollouts`。一局读完：`stream.Position == stream.Length` 就抛 `InvalidDataException("…: the file has no trailer; it is cut after game N")`；否则读一个 int：是 `-1` 就读文件尾的 7 + 2 个数并核对 `stream.Position == stream.Length`（不是就抛，消息含 `"bytes after the trailer"`），然后停；不是 `-1` 就是下一局的序号，接着读。

- [ ] **Step 4: `Samples.cs`——`RecordingPolicy`**

构造器按新签名（`decks`、`rollout` 两个可选的委托）。新字段 `_player`（Controller，这一局这个座位）；属性 `Labelled`、`LabelsVoid`、`LabelMs`。

`Choose` 里，编码之后、里面那个策略选之前：

```csharp
RolloutLabel rollout = null;
// 换牌的决定和对方回合里让我做的选择不做往后模拟：这两个头在这些决定上没有标签（12-16 第 3 节）。
if (_rollout != null && !observation.Mulligan && game.CurrentPlayer.PlayerId == player.PlayerId)
{
    rollout = _rollout(game, player, _steps);
    if (rollout != null)
    {
        Labelled++;
        if (!rollout.Valid) LabelsVoid++;
        LabelMs += rollout.Ms;
    }
}
```

`_writer.Decision(_steps++, …)` 把 `rollout` 传在最后（先调 `_rollout` 再 `++`：标签和落盘的决定用同一个序号）。局换的时候记 `_player = player`。`Close()`:

```csharp
var decks = _decks?.Invoke(_game, _player) ?? ("", "");
_writer.End(_game.State == State.COMPLETE,
    _game.Player1.PlayState == PlayState.WON ? 1 : _game.Player2.PlayState == PlayState.WON ? 2 : 0, _game.Turn, _steps, _stats,
    _mineArch, _theirArch, (int)_game.Seed, _game.FirstPlayer.PlayerId, decks.Mine, decks.Theirs, Trace(_player));
```

`Trace(Controller player)` 把 `player.PlayHistory` 的 `SourceCard.Id` 经 `CardIndex.Of` 分组计数，按序号升序排成 `(int Card, int Copies)[]`。`Finish(int gamesCrashed, long gameMs)` 转给 `_writer?.Finish(new SampleRunSummary { GamesCrashed = gamesCrashed, GameMs = gameMs, LabelMs = LabelMs })`。

- [ ] **Step 5: `ReplaySamples.cs`**

头注释的 `solostone-samples/3`、`.ls3` 改成 4；文件名 `{baseName}-seat{seat + 1}.ls4`；`End(...)` 加 `seed: record.Source.Game, first: record.FirstPlayer`（重演转换不做往后模拟：`rollouts` 是 0；牌表号记录里没有、痕迹不算：空串和 0 个）。`End` 之后对两个 writer 各调一次 `Finish(new SampleRunSummary())`（在 `File.WriteAllBytes` 之前）。编译时核对 `ReplayRecord.FirstPlayer`、`Source.Game` 的确切名字（`ReplayPlayer.cs:126` 用了 `record.FirstPlayer`，`RecordedGame.cs:54` 写了 `Source.Game`）。

- [ ] **Step 6: 静态自检并在报告里写明**

报告里写：每个文件改了哪些成员；新签名原样列出；拿不准的引擎名字（`FirstPlayer`、`Source.Game`）标出来给主代理集成时核。

---

### Task 2: 组 B——命令行选项、接线、按占比抽版本牌表

**Files:**
- Modify: `sim/league/CommandLine.cs`
- Modify: `sim/league/Sampling.cs`
- Modify: `sim/league/Program.cs`（顶上的命令行说明、对局循环、进度行、汇总、收尾）
- Modify: `sim/league/Decks.cs`

**Interfaces:**
- Consumes: Task 1 的全部 Produces。
- Produces:

```csharp
// CommandLine.cs
public int Rollouts { get; private set; }            // --rollouts K：每个抽中的决定往后模拟几局；0 = 不做
public int RolloutEvery { get; private set; } = RolloutLabel.DefaultEvery;   // --rollout-every N：一个座位的合格决定里每 N 个抽 1 个
public int RolloutSteps { get; private set; } = RolloutLabel.DefaultSteps;   // --rollout-steps CAP：一局往后模拟的步数上限
public string RolloutPolicy { get; private set; }    // --rollout-policy NAME：往后模拟两边的策略，只能是线策略

// Decks.cs
public int Games { get; }                            // 统计文件里这副牌表的局数（versions 里的 games），没有记是 0
/// <summary>命令行点名的牌表：不以 @ 开头就是 deck_id 或牌表代码的键；"@原型名" 是这个原型的版本牌表按局数占比抽一副（种子定，每个座位各抽各的）。</summary>
public static DeckList Resolve(string path, string name, int seed, int seat);
public static IReadOnlyList<DeckList> OfArchetype(string path, string archetype);

// Sampling.cs（SeatPolicies）
public long LabelMs { get; }  public int Labelled { get; }  public int LabelsVoid { get; }
public (long Rollouts, long Crashed, long Unfinished, string FirstCrash) Summary();
public string RolloutDescription { get; }            // "; roll-forward labels by line-boarlock, K 16, one decision in 64, step cap 400"，不做是空串
/// <summary>收尾：把采集时抛了的局数和整轮墙钟毫秒交给两个 writer 写文件尾。Dispose 时没调过就按 0 调一次。</summary>
public void Finish(int gamesCrashed, long totalMs);
```

- [ ] **Step 1: `CommandLine.cs`**

四个属性加注释；`Parse` 加四个 `case`；校验：`--rollouts` 小于 0、`--rollout-every` 小于 1、`--rollout-steps` 小于 1 都抛 `ArgumentException`；`Rollouts > 0` 而没给 `--rollout-policy` 抛 `"--rollouts needs --rollout-policy (a line policy such as line-boarlock)"`；给了而名字不是以 `"line-"` 开头抛 `"the roll-forward labels are played by a line policy (--rollout-policy line-…); greedy, random, neural and mcts never play them"`。类头的说明加一行。

- [ ] **Step 2: `Decks.cs`**

`Games`：构造器里 `entry.TryGetProperty("games", out var row) && row.ValueKind == JsonValueKind.Number ? Math.Max(0, row.GetInt32()) : 0`。`OfArchetype`：`ReadMeta(path).Where(pair => pair.Archetype == archetype && pair.Entry.TryGetProperty("code", out _)).Select(pair => new DeckList(pair.Entry, pair.Archetype)).ToList()`——和 `AllFromMetaFile` 同一条构造路，只按原型名过滤。`Resolve`：`name.StartsWith('@')` 时 `DrawVersion(OfArchetype(path, name[1..]), seed, seat)`，否则 `FromMetaFile(path, name)`；`@` 后面的原型名在文件里没有牌表时抛 `ArgumentException`（消息列出这个职业有的原型名）。

`DrawVersion`（私有静态）：权重是 `Games`；全是 0 就均匀抽；`new System.Random(unchecked(seed * 7919 + seat))`，按累计权重走一遍，返回落点那一副（权重 0 的跳过）。

- [ ] **Step 3: `Sampling.cs`**

字段：`RolloutLabeler[] _labelers`、`int[] _eligible`（每个座位在这一局里是第几个合格决定）、`Game[] _labelGame`、`long _labelMs`、`bool _finished`。`Description` 之后加 `RolloutDescription`。`Open`：文件名改 `.ls4`；`new SampleWriter(stream, tag + "; " + Description + RolloutDescription)`；`Rollouts > 0` 时每个座位建一个 `new RolloutLabeler(options.RolloutPolicy, options.Rollouts, options.RolloutSteps, options.Settings)`；建 `RecordingPolicy` 时多传两个委托：

```csharp
decks: (game, player) => (DeckId(seats._decks[number - 1]), DeckId(seats._decks[3 - number])),
rollout: options.Rollouts > 0 ? (game, player, decision) => seats.Rollout(number, game, player, decision) : null
```

`DeckId(DeckList deck)`: null → `""`；`string.IsNullOrEmpty(deck.Id) ? deck.Key : deck.Id`。

```csharp
// 抽中哪一个：一个座位的合格决定（不是换牌、轮到它出牌）从 0 数起，第 ordinal 个在 (ordinal + 种子) mod every == 0 时标。
// 加种子是为了让抽中的位置在一局里散开：只按序号取模的话，每局都是最前面那几个决定被标（每局的合格决定不到 every 个时尤其如此）。
private RolloutLabel Rollout(int seat, Game game, Controller player, int decision)
{
    if (!ReferenceEquals(game, _labelGame[seat - 1])) { _labelGame[seat - 1] = game; _eligible[seat - 1] = 0; }
    int ordinal = _eligible[seat - 1]++;
    if ((ordinal + ((int)game.Seed & int.MaxValue)) % _options.RolloutEvery != 0) return null;
    RolloutLabel label = _labelers[seat - 1].Label(game, player, decision);
    _labelMs += label.Ms;
    return label;
}
```

`LabelMs`、`Labelled`、`LabelsVoid` 从两个 recorder 求和；`Summary()` 汇总两个 labeler 的 `Rollouts / Crashed / Unfinished` 和第一个非空的 `FirstCrash`。`Finish(int gamesCrashed, long totalMs)`：`_finished` 已是真就不做；对每个 recorder 调 `Finish(gamesCrashed, totalMs - _labelMs)`；`Dispose` 里先 `Finish(0, 0)`。

- [ ] **Step 4: `Program.cs`**

顶上的命令行说明加：

```
//       [--deck @原型名] [--opponent @原型名] [--rollouts K --rollout-policy NAME [--rollout-every N] [--rollout-steps CAP]]
// --deck / --opponent 点了 "@原型名"（如 @Boarlock）：每局每个座位从这个原型的版本牌表里按局数占比各抽一副，种子定。
// --rollouts：每个抽中的决定往后模拟 K 局（克隆当前局面，两边用 --rollout-policy 打到结束或 --rollout-steps），记终结 / 威胁 /
//     都不是 / 崩了 / 没打完五格进样本（sim/league/RolloutLabels.cs）；只标轮到这个座位出牌的普通决定，每 --rollout-every 个抽 1 个。
//     往后模拟的策略只能是线策略（贪心、随机、网络都不参与）；汇总行报标注耗时和打局耗时的比，并给出守住「不超过打局耗时」的 --rollout-every。
```

对局循环之前：`bool versions = options.Deck.StartsWith('@') || options.Opponent.StartsWith('@');`，不是按原型抽的时候照旧在循环外解出 `deck1`、`deck2`。循环里第一行（`int seed = …` 之后）：是按原型抽的时候 `deck1 = DeckList.Resolve(meta, options.Deck, seed, 1)`、`deck2 = DeckList.Resolve(meta, options.Opponent, seed, 2)`。`--describe` 用种子 `options.Seed` 解一次。汇总的 `decks:` 一行：按原型抽时打 `decks: versions of {原型名} drawn by games ({@名字}) vs …`，照旧打单副的。

进度行末尾（每 10 局那条）：`options.Rollouts > 0` 时加 `, labelled {seats.Labelled}`。

`clock.Stop()` 之后、所有读 `results` 的输出之后、任何 `return` 之前（`seats` 的 `using` 结束之前）调 `seats.Finish(results.Count(r => r.Crashed), clock.ElapsedMilliseconds)`。汇总里 mcts 那块之后加：

```csharp
if (options.Rollouts > 0)
{
    var labels = seats.Summary();
    double gameMs = Math.Max(1, clock.Elapsed.TotalMilliseconds - labels.LabelMs);
    Console.WriteLine($"rollout labels: {options.RolloutPolicy}, K {options.Rollouts}, one decision in {options.RolloutEvery}, step cap {options.RolloutSteps};"
        + $" {seats.Labelled} decisions labelled, {seats.LabelsVoid} void; rollouts {labels.Rollouts} (crashed {labels.Crashed}, unfinished {labels.Unfinished});"
        + $" labels {labels.LabelMs / 1000.0:F1} s, games {gameMs / 1000.0:F1} s ({labels.LabelMs / gameMs:F2}x);"
        + $" at this rate --rollout-every {Math.Max(1, (int)Math.Ceiling(options.RolloutEvery * labels.LabelMs / gameMs))} keeps labels at 1.0x the games");
    if (labels.FirstCrash != null) Console.WriteLine("rollout crash (first): " + labels.FirstCrash);
}
Console.WriteLine($"sampling: {results.Count(r => r.Crashed)} game(s) threw, {results.Count(r => !r.Finished && !r.Crashed)} stalled");
```

- [ ] **Step 5: 静态自检并在报告里写明**

报告里列出新的命令行选项、`SeatPolicies` 的新成员、`Program.cs` 改了哪几处（行号），拿不准的地方标给主代理。

---

### Task 3: 组 C——Python 读侧和工具测试

**Files:**
- Modify: `tools/league/train/samples.py`
- Modify: `tools/league/train/winloss.py`（第 53 行的扩展名）、`tools/league/train/__init__.py`（第 3 行的说明）
- Modify: `tests/league-tools/test_train.py`

**Interfaces:**
- Consumes: Task 0 的字节排法。
- Produces: `samples.MAGIC == b"LSAMPLE4"`、`HEAD` 13 个字段（末尾 `("rollouts", "<i4")`，`HEAD_BYTES == 52`）、`read()` 返回 `(vocab, tag, columns, run)`、`Samples` 的新数组（下表）、`Samples.label_valid() -> np.ndarray (bool [D])`、`Samples.run -> list[dict]`（每份文件一个）。

| 新数组 | 形状 / 类型 | 含义 |
|---|---|---|
| `roll_k, roll_finish, roll_threat, roll_crash, roll_unfinished` | int32 [D] | 每个决定的往后模拟结果；没标全 0 |
| `seed` | int32 [G] | 这局的种子 |
| `first` | int8 [G] | 先手是几号 |
| `my_deck, their_deck` | object [G]（str） | 牌表号；不知道是 `""` |
| `trace` | object [G] | 每局一个 `list[tuple[int, int]]`（卡牌序号、张数），升序 |
| `run[i]` | dict | 第 i 份文件的文件尾：`games_unfinished, games_crashed, games, decisions, rollouts, rollout_crashed, rollout_unfinished, game_ms, label_ms` |

- [ ] **Step 1: `test_train.py` 的 `write_samples` 和新测试先写**

`write_samples(path, vocab, tag, games, arch=None, run=None)`：魔数用 `S.MAGIC`；每一局在 8 个统计之后、决定数之前写 `struct.pack("<ii", game.get("seed", 0), game.get("first", 0))`、两个串（`.NET` 的 7 位编码长度前缀；牌表号不到 128 字节，就是一个字节的长度加 UTF-8）、`len(game.get("trace", []))` 和每一对 `<ii`；每个决定的头多一个 `d.get("roll_k", sum(d.get("roll", ())))`（K 没单独给就是四格之和）；动作块之后先写访问次数的尾巴（`label == -2`），再在 `roll_k > 0` 时写 `<4i` 的 `d["roll"]`（终结、威胁、崩了、没打完）。文件末尾写文件尾：`struct.pack("<8i", -1, unfinished, crashed, len(games), decisions, rollouts, rollout_crashed, rollout_unfinished) + struct.pack("<2q", game_ms, label_ms)`，数从 `run` 取（默认全 0；`unfinished` 默认数 `finished == 0` 的局，`decisions` 默认数全部局的决定数）。`decision(...)` 帮手加 `roll=None` 参数。

新的测试（加进 `SampleFiles`）：

```python
def test_the_run_summary_comes_from_the_trailer_and_a_cut_file_is_refused(self):
    games = two_games()
    write_samples(self.tmp_path / "a.ls4", VOCAB, "shard0", games,
                  run=dict(games_crashed=2, game_ms=5000, label_ms=4000))
    s = S.load([self.tmp_path / "a.ls4"])
    self.assertEqual(s.run, [dict(games_unfinished=0, games_crashed=2, games=len(games),
                                 decisions=sum(len(g["decisions"]) for g in games), rollouts=0, rollout_crashed=0,
                                 rollout_unfinished=0, game_ms=5000, label_ms=4000)])
    raw = bytearray((self.tmp_path / "a.ls4").read_bytes())
    (self.tmp_path / "cut.ls4").write_bytes(raw[:-4])
    with self.assertRaisesRegex(ValueError, "trailer"):
        S.load([self.tmp_path / "cut.ls4"])

def test_a_game_carries_its_seed_first_player_decks_and_trace(self):
    game = dict(two_games()[0], seed=4242, first=2, mine_deck="db69f7397791", their_deck="abc012345678", trace=[(3, 2), (17, 1)])
    write_samples(self.tmp_path / "a.ls4", VOCAB, "shard0", [game])
    s = S.load([self.tmp_path / "a.ls4"])
    self.assertEqual((int(s.seed[0]), int(s.first[0]), s.my_deck[0], s.their_deck[0])), (4242, 2, "db69f7397791", "abc012345678"))
    self.assertEqual([tuple(pair) for pair in s.trace[0]], [(3, 2), (17, 1)])

def test_rollout_labels_read_back_and_void_ones_are_marked(self):
    good = dict(decision(1, 5, 1, 0, 3, 1), roll=(11, 3, 1, 1))
    void = dict(decision(1, 6, 1, 1, 3, 2), roll=(0, 0, 3, 5))
    plain = decision(2, 7, 1, 0, 3, 3)
    write_samples(self.tmp_path / "a.ls4", VOCAB, "shard0", [dict(two_games()[0], decisions=[good, void, plain])])
    s = S.load([self.tmp_path / "a.ls4"])
    self.assertEqual(s.roll_k.tolist(), [16, 8, 0])
    self.assertEqual(s.roll_finish.tolist(), [11, 0, 0])
    self.assertEqual(s.label_valid().tolist(), [True, False, False])
    other = s.roll_k - s.roll_finish - s.roll_threat - s.roll_crash - s.roll_unfinished
    self.assertEqual(other.tolist(), [1, 0, 0])          # 「都不是」是减出来的

def test_a_format_3_file_is_refused(self):
    path = self.tmp_path / "old.ls4"
    path.write_bytes(b"LSAMPLE3" + struct.pack("<i", 16) + b"the rest does not matter")
    with self.assertRaisesRegex(ValueError, "solostone-samples/3"):
        S.read(path)
```

现有的 `.ls3` 文件名、`"LSAMPLE3"`、`"format 3"` 字样全改成 4（`test_a_format_2_file_is_refused` 留着；`test_only_format_3_files_are_taken` 改名 `…format_4…`，断言里的 `.ls3` 改成 `.ls4`）。现有测试里读 `S.read(...)` 返回值的地方按新的四元组改。

- [ ] **Step 2: `samples.py`**

模块说明改成格式 4 的排法（Task 0 那几段）。`MAGIC = b"LSAMPLE4"`。`HEAD` 末尾加 `("rollouts", "<i4")`。`_decisions`：访问次数之后 `int(head["rollouts"]) > 0` 时读 4 个 int，核对加起来不超过 `rollouts`，收进 `rolls` 列表（每决定一个 4 元数组或 `None`）。`read`：一局里 8 个统计之后读 `seed, first`、两个串、痕迹（核对张数 ≥ 1、序号严格升序，不对抛 `ValueError`）；循环改成先读序号：`-1` 就读文件尾并核对 `at == len(data)`，然后停；循环结束时没有读到文件尾就抛 `ValueError(f"{path}: the file has no trailer; it is cut after {game} game(s)")`。`columns` 多收 `roll, seed, first, my_deck, their_deck, trace`；返回 `(vocab, tag, columns, run)`。`load`：把每份文件的 `run` 收成 `samples.run`（list）；`Samples` 加上表的数组和：

```python
def label_valid(self) -> np.ndarray:
    """往后模拟的两个标签能不能用来训练（12-16 设计第 3 节）：标过的决定里，崩了的和没打完的合起来不超过一半的才算。"""
    return (self.roll_k > 0) & ((self.roll_crash + self.roll_unfinished) * 2 <= self.roll_k)
```

`files_in`：找 `*.ls4`、`*.ls3`、`*.ls2`；开头 8 个字节是 `MAGIC` 的才算，其余的报错，消息说它是不再读的格式（格式 3 是第 6 步加字段时升走的）。`winloss.py:53` 改 `.ls4`；`__init__.py` 第 3 行的说明改 `solostone-samples/4`。

- [ ] **Step 3: 静态自检并在报告里写明**

子代理不装包、不跑带 torch 的测试（主代理用 `private/venv-train` 跑）。报告里列出：改了哪些函数、新数组的名字和 dtype、`read()` 返回值的变化及所有调用处是否都跟上（`load`、`test_train.py`、别的读 `S.read` 的地方）。

---

### Task 4: 组 D——proof

**Files:**
- Create: `tests/league/RolloutLabelsProof.cs`（`[GroupProof("league-rollout-labels")]`）
- Modify: `tests/league/SamplesProof.cs`、`tests/league/ReplaySamplesProof.cs`

**Interfaces:**
- Consumes: Task 1 的全部 Produces；`Policies.Create`、`BoarlockLinePolicy` 的 `IJudging.Last`（答案）和 `Watch`（每局统计）；`Archetypes.Load(DeckList.FindFile("data/league/wild-meta-2026-12.json"))`、`DeckList.FromMetaFile(meta, CommandLine.Boarlock)`。
- Produces: 无（只有 proof）。

- [ ] **Step 1: 新建 `RolloutLabelsProof.cs`**

文件头的说明（中文）写钉住的七件事；检查信息用英文。搭法参照 `SamplesProof.Record()`（第 150–215 行）：每个座位一个

```csharp
var line = new BoarlockLinePolicy(new GreedyPolicy(seed));
var recorder = new RecordingPolicy(seat, line, new SampleWriter(stream, "rollout-proof"),
    label: (game, player, legal) => line.Last,                       // 自己会判的策略：它刚才那一步就是答案，不重判
    watch: (game, player, task, stats) => line.Watch(game, player, task, stats),
    archetypes: (game, player) => (Archetypes.IndexOf("Boarlock"), Archetypes.IndexOf("Boarlock")),
    decks: (game, player) => (CommandLine.Boarlock, CommandLine.Boarlock),
    rollout: labelled ? (game, player, decision) => labeler.Label(game, player, decision) : null);
```

局用 `Runner.Play(new GameSpec(deck, deck, seed, seed % 2 + 1), recorder1, recorder2)` 打（先手用 `seed % 2 + 1`，PITFALLS：种子不是先手）。

一个帮手造开局不久的局面：

```csharp
/// <summary>开一局内战，用贪心走 steps 步（前两步是两边的换牌），停在一个决定的边界上。</summary>
private static Game Early(int seed, int steps)
{
    Game game = Runner.NewGame(new GameSpec(Deck(), Deck(), seed, seed % 2 + 1));
    var greedy = new GreedyPolicy(seed);
    for (int i = 0; i < steps && game.State != State.COMPLETE; i++)
    {
        var legal = Runner.Legal(game);
        Runner.Act(game, greedy.Choose(game, legal[0].Controller, legal));
    }
    return game;
}
```

1. **四格的判定**：`RolloutLabel.Classify` 的表——`(1, 1, 1) → Finish`、`(2, 2, 1) → Threat`、`(2, 1, 1) → Other`（对方死在我的回合）、`(1, 2, 1) → Other`（我死在对方的回合）、`(0, 1, 1) → Other`；换成我坐 2 号：`(2, 2, 2) → Finish`、`(1, 1, 2) → Threat`、`(1, 2, 2) → Other`。
2. **标签可复现**：`Game early = Early(11, 6)`，`labeler.Label(early, early.CurrentPlayer, 7)` 调两次，两个标签的 `Finish / Threat / Crash / Unfinished` 逐一相等；再对决定号 8 调一次：五格加起来等于 K。
3. **标注不改动对局**：三局（种子 11、12、13）各记两次——A 带上面那个 `rollout`（K 4、步数上限 400），B 的 `rollout` 是 null。A 和 B：局数相同；每局 `Finished / Winner / Turns` 相同；每局的决定数相同、答案序列（`Label`）逐个相同。A 里至少有一个决定 `Labelled`，每个 `Labelled` 的决定 `Finish + Threat + Crash + Unfinished <= Rollouts`。A 原样再记一遍（A2），两个座位的字节逐字节相同。
4. **没打完过半作废**：`new RolloutLabeler("line-boarlock", k: 4, stepCap: 1)` 对 `Early(11, 6)` 调一次：`Unfinished == 4`、`Valid == false`；同一个局面换 `stepCap: 400` 的标签器：`Crash == 0`、`Unfinished <= 2`（内战平均 96 步，开局不久剩下的步数远不到 400——这是期望值的来源；不对就是哪里不对）。
5. **崩了的单独计数**：`new RolloutLabeler(seed => new ThrowingPolicy(), k: 3, stepCap: 50)` 对同一个局面：`Crash == 3`、其余四格 0、`Valid == false`、标签器的 `Crashed == 3`、`FirstCrash` 含 `"boom"`。`ThrowingPolicy : IPolicy`（`Name => "throwing"`，`Choose` 抛 `InvalidOperationException("boom")`）写在这个文件里。
6. **文件尾**：`SampleWriter` 写完一局就 `Dispose`（没调 `Finish`）→ `SampleSet.Read` 读得出，文件尾的数全 0、`Games == 1`；把字节去掉最后 4 个 → `Throws<InvalidDataException>` 且消息含 `"trailer"`；开头换成 `"LSAMPLE3"` → 消息含 `"format-3"`；在文件尾后面多接 4 个字节 → 消息含 `"after the trailer"`。`Throws<T>(Action)` 帮手是私有的一份（`SamplesProof.cs:278` 用过同名的东西，不在同一个类里就自己写）。
7. **每局的新字段**：第 3 条的 A：每局 `Seed == 11 + g`、`First == (11 + g) % 2 + 1`、`MineDeck == TheirDeck == CommandLine.Boarlock`；`Trace` 非空、每个 `Copies >= 1`、`Card` 严格升序，并且等于同一种子、同样两个线策略、不带录音重打一局后 `Player1.PlayHistory` / `Player2.PlayHistory` 经 `CardIndex.Of` 分组计数的次序表（1 号座位对 `Player1`，2 号对 `Player2`）。

- [ ] **Step 2: `SamplesProof.cs`**

`"LSAMPLE3"` 两处（第 8 行注释、第 46–47 行断言）改成 `"LSAMPLE4"`；头注释里「48 字节」改「52 字节（末尾是 rollouts）」。加断言：每个决定 `Rollouts == 0 && !Labelled`（直接建的录音策略没有标注器）；每局 `Seed`、`First` 等于这一局 `GameSpec` 的种子和先手（`Record()` 里建的 spec 记下来对着比）；每局 `Trace` 非空、`Copies >= 1`、`Card` 严格升序；`set.GamesCrashed == 0`（文件尾的数是 `SampleSet` 上的平铺字段）。第 247 行的 `writer.End(…)` 不改（新参数都有默认值），它的 `SampleSet.Read` 靠 `Dispose` 写的零文件尾读得回。

- [ ] **Step 3: `ReplaySamplesProof.cs`**

`.ls3` 两处改 `.ls4`（第 9 行注释、第 39–40 行断言）；读完的样本加断言：每局 `Seed == record.Source.Game`、`First == record.FirstPlayer`、`MineDeck == ""`、`Trace.Length == 0`、每个决定 `Rollouts == 0`、`GamesCrashed == 0`。

- [ ] **Step 4: 静态自检并在报告里写明**

报告里列出每条断言和它用的局面（种子、步数）、拿不准的 API 名字标给主代理。

---

### Task 5: 主代理——常驻容器脚本

**Files:**
- Create: `tools/league/resident.sh`
- Modify: `tools/league/container.sh`（只在 `acquire()` 里加一段）

- [ ] **Step 1: `container.sh` 的 `acquire` 认常驻容器**

`holder=$(cat …)` 之后，把原来的

```bash
    if [[ -n "$holder" ]] && ! kill -0 "$holder" 2>/dev/null; then
      rm -f "$lock/pid"; rmdir "$lock" 2>/dev/null || true
      continue
    fi
```

改成

```bash
    if [[ $holder == container:* ]]; then
      # 常驻容器（tools/league/resident.sh）占着锁时持有人记成 container:<名字>：它在不在看容器，不看进程（2026-12-18）。
      if [[ -z $(docker ps -q -f "name=^${holder#container:}$") ]]; then rm -f "$lock/pid"; rmdir "$lock" 2>/dev/null || true; continue; fi
    elif [[ -n "$holder" ]] && ! kill -0 "$holder" 2>/dev/null; then
      rm -f "$lock/pid"; rmdir "$lock" 2>/dev/null || true
      continue
    fi
```

- [ ] **Step 2: 新建 `resident.sh`**

头注释写用法和纪律：

```
# 常驻容器（价值网络修订稿「已定」第 10 条：训练轮次在常驻容器里跑）。起一个不退出的 solostone-dev，命令用 docker exec 进去跑：
#   bash tools/league/resident.sh start             起容器，占住单车道锁（持有人记成 container:<名字>）
#   bash tools/league/resident.sh exec '<命令>'      在容器里跑，输出直接流出来（调用方自己重定向到文件）；没有时长上限
#   bash tools/league/resident.sh detach '<命令>'    在容器里放到后台跑，立刻返回；命令自己把输出写进 /src 下的文件
#   bash tools/league/resident.sh status             在不在、起了多久、锁在谁手里
#   bash tools/league/resident.sh stop               删掉容器、放开锁
# 挂载和挂载盘模式相同：整棵仓库读写挂在 /src（看得到 private/，命令写的文件落回这棵树），卷在 /cache。
# 纪律照搬：它在的时候别的 container.sh 调用会等锁（container.sh 认 container: 开头的持有人）；它起的时候也等别人的锁。
# GPU：和 container.sh 一样，SOLOSTONE_GPU=1 时带 --gpus all，SOLOSTONE_ORT_DEVICE=cuda 时传进去。
```

要点：`IMAGE`、`CACHE`、`ROOT`、`GIT_DIR`、`ROOT_WIN`、`MSYS_NO_PATHCONV`、`ID`、`LOCK` 的算法和 `container.sh` 相同（`NAME=solostone-resident-$ID`）。`start`：容器在跑 → 报错退出；有退出的残留 → `docker rm`；等锁（抄 `container.sh` 的 `acquire`，25 分钟等不到退 124；只认进程持有人——常驻持有人用 `docker ps` 判活）；拿到锁先写 `$$`，再 `docker run -d --name "$NAME" -v "$ROOT_WIN:/src" -v "$CACHE:/cache" -w /src … "$IMAGE" sleep infinity`，成功后把持有人覆盖成 `container:$NAME`，起失败了放开锁退出。`exec` / `detach` 先核对容器在跑。`stop`：`docker rm -f`，再 `rm -f pid` + 多试几次 `rmdir`（同 `release`）。

- [ ] **Step 3: 跑一遍**

`bash tools/league/resident.sh start && bash tools/league/resident.sh status && bash tools/league/resident.sh exec 'echo resident-ok && pwd && ls private | head -3'`——期望 `resident-ok`、`/src`、`private` 下的目录名；趁它在，`timeout 20 bash tools/league/container.sh --fast 'true'` 期望打出 `waiting for another container call to finish` 后被 timeout 掐掉（锁挡住了）；`bash tools/league/resident.sh stop` 之后 `bash tools/league/container.sh --fast 'true'` 立刻跑完。

---

### Task 6: 主代理——集成、编译、proof、工具测试

- [ ] **Step 1: 收齐四组文件，一次构建**

`bash tools/league/container.sh --fast 'dotnet build engine/SabberStoneCore/SabberStoneCore.csproj -c Release && dotnet build sim/league/LeagueSim.csproj -c Release && dotnet build tests/league/LeagueProof.csproj -c Release'`。编译错误按文件归属发回对应子代理（带着它的上下文改，便宜），一两行的主代理直接改。

- [ ] **Step 2: 相关的 proof，然后全套**

`bash tools/league/container.sh --fast 'dotnet run -c Release --project tests/league/LeagueProof.csproj -- --league-rollout-labels-only --league-samples-only --league-replay-samples-only --league-boarlock-line-policy-only'`。四组全绿之后跑全套（后台，输出进文件不走管道）：

`CONTAINER_TIMEOUT=5400 bash tools/league/container.sh --fast 'dotnet run -c Release --project tests/league/LeagueProof.csproj' > private/train-run/step6/proofs-full.log 2>&1; echo "exit $?"`

- [ ] **Step 3: 工具测试（系统 Python 和带 torch 的虚拟环境各一遍）**

`python -I -B -m unittest discover -s tests/league-tools -p "test_*.py" > private/train-run/step6/tools-sys.log 2>&1; echo "exit $?"`
`private/venv-train/Scripts/python.exe -I -B -m unittest discover -s tests/league-tools -p "test_*.py" > private/train-run/step6/tools-venv.log 2>&1; echo "exit $?"`

两份日志的末尾是 `OK`（系统 Python 的有跳过）；虚拟环境那份里 `SampleFiles` 全跑。

- [ ] **Step 4: 量具**

`python -I -B tools/league/numbers.py --gauge`：proof 数 232 → 233，工具测试 138 → 142（+4），另外两项不变。

---

### Task 7: 主代理——量耗时，定抽样间隔

- [ ] **Step 1: 测量局**

`bash tools/league/container.sh --fast 'dotnet run -c Release --no-build --project sim/league/LeagueSim.csproj -- --games 60 --seed 5001 --deck @Boarlock --opponent @Boarlock --policy line-boarlock --opponent-policy line-boarlock --samples-dir /tmp/step6-measure --rollouts 16 --rollout-every 16 --rollout-policy line-boarlock' > private/train-run/step6/measure.log 2>&1`（卷上写、不带回树：只读汇总行）。

读三样：`ms per game`（不打标签时的打局耗时）、`labels … s (…x)` 那一行的比例和建议的 `--rollout-every`、`NOT FINISHED` / `sampling:` 两行（18 套版本牌表上内战有没有没打完的局、抛了的局——有就是发现，按实报，不藏）。

- [ ] **Step 2: 定采集用的间隔**

采集用汇总行建议的那个 `--rollout-every`（向上取到 8 的倍数）。再跑一次 60 局确认比例 ≤ 1.02；还高就乘 1.3 再确认一次。K 固定 16：同样多的往后模拟局数下，K 大一些，「标签纯是 0 或纯是 1」的决定多一些（验收线第 4 条在这类决定上量）。

---

### Task 8: 主代理——常驻容器里采第 0 轮

- [ ] **Step 1: 盘和内存**

`df -h /d` 的空余 ≥ 8 GB；`docker info` 正常。`mkdir -p private/train-run/round0 private/train-run/step6`。

- [ ] **Step 2: 起常驻容器，在里面编**

`bash tools/league/resident.sh start`，然后 `bash tools/league/resident.sh exec 'dotnet build sim/league/LeagueSim.csproj -c Release > private/train-run/step6/resident-build.log 2>&1; echo build exit $?'`（挂载盘上编一次，慢一点没关系）。

- [ ] **Step 3: 六个分片放到后台**

```
bash tools/league/resident.sh detach 'for i in 0 1 2 3 4 5; do dotnet sim/league/bin/Release/net10.0/LeagueSim.dll --games 1667 --seed $((i * 5000 + 1)) --deck @Boarlock --opponent @Boarlock --policy line-boarlock --opponent-policy line-boarlock --samples-dir private/train-run/round0 --rollouts 16 --rollout-every <n> --rollout-policy line-boarlock > private/train-run/round0/shard$i.log 2>&1 & done; wait; echo ALL-SHARDS-DONE > private/train-run/round0/done.txt'
```

`<n>` 是 Task 7 定的数。六个分片的种子各不重叠（第 i 个从 `i * 5000 + 1` 起 1,667 局，共 10,002 局）。文件名是模拟器照 `SeatPolicies.Open(options, "games-" + options.Seed)` 起的 `games-<起始种子>-seat<n>.ls4`（如 `games-1-seat1.ls4`、`games-5001-seat2.ls4`），共 12 份；文件头的说明串带着两边的策略和标注的做法。

- [ ] **Step 4: 盯进度，收尾**

每个分片的日志每 10 局一条 `progress:`（带 `labelled`），结束是汇总行。`done.txt` 出现后：六个日志的 `sampling: … threw` 都是 0（**采集时崩了的局数是 0**——这一步的完成标志）；`stalled` 的数照实报；`rollout labels:` 行的 crashed / unfinished 照实报。然后 `bash tools/league/resident.sh stop`。

- [ ] **Step 5: 读侧核对（虚拟环境的 Python）**

`private/venv-train/Scripts/python.exe -I -B -c "…"`：`samples.load` 一份分片文件，核对 `s.run` 和模拟器汇总行的数一致（局数、决定数、往后模拟的局数）、`s.label_valid()` 的个数、`(s.seed == 日志里的种子范围)`、标签里终结 / 威胁的非零率；结果记进 tracker。

---

### Task 9: 主代理——文档、量具、提交、推送

- [ ] **Step 1: 文档**

- `docs/WILD_LEAGUE_TRACKER.md`：2.1 头注换成本次（第 6 步做完）；新加一行「第 0 轮采样（V2 路径第 6 步做完）」：格式 4 多记的字段和为什么升魔数（2b 漏写、评估器稿「格式只升这一次」的更正）、标注器的做法、抽中规则、`@原型名`、常驻容器、耗时数字（每局、每个标签、比例、采用的间隔）、采集的结果（局数、决定数、标签数、有效数、终结 / 威胁率、崩 0、没打完数、未打完的局）、文件的位置和体量；「数字」行更新；第 9 节：2026-12-18 晚那四条改成已定（①②留到第 10 步；③重演库整库核对已跑、31/31 与基线一致；④池打开前单独一个单元），再留一条「亮牌类效果的设标记布点」给循环设计批了之后做；2.3 加重演库核对的记录（数字、检查文件名）。
- `README.md`：M4 行的进展（round-0 mirror samples with forward-simulated labels ✅）。
- `AGENTS.md`：Build and test 加常驻容器一行；模拟器选项一句话（`--deck @原型名`、`--rollouts`）；「What this is」现状段的下一步（第 7 步）；Trainer 一行的格式 4；样本格式说明。
- `docs/PITFALLS.md`：集成时踩到的新坑按原样加进对应的小节（没有就不加）。
- 本计划文件顶上加分派记录（哪些任务给了子代理、请求次数）——只在有数可记时。

- [ ] **Step 2: 全套的数字再跑一遍**（量具；全套 proof 若在 Task 6 之后又改过代码就重跑）。

- [ ] **Step 3: 提交、推送**

`git add` 这一步的文件（不含 `private/`），message：`feat: V2 step 6 - round-0 sampling with roll-forward labels (sample format 4 …); …`，一行说清改了什么；推送 `main`。
