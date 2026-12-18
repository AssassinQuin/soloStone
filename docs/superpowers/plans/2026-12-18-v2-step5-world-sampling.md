# V2 路径第 5 步：抽世界的实现计划

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 搜索的每次模拟先抽一个对手的世界（更真实总则：能知道的留着、不知道的按真实来路抽）装进副本，树跨世界认同一个动作。

**Architecture:** 引擎加一个 `HiddenZoneRules` 入口（持久标记、来路标记、原地换装 `Install`、静默重排）；生成任务在 `Entity.FromCard` 的调用点带来路；模拟器加纯函数 `WorldSampler`（局面 → 每槽一张牌）；`Search` 构造时评根拿信念分布、每次模拟抽世界并安装、身份按卡牌 ID＋路径对应。训练器、样本文件、ONNX 接口不动。

**Tech Stack:** C#/.NET 10（引擎 + 模拟器，warnings-as-errors）、现有的 proof 框架（`tests/league/`，`[GroupProof]`）、容器构建（`bash tools/league/container.sh '<command>' --fast`）。

**Spec:** `docs/superpowers/specs/2026-12-18-search-world-sampling-design.md`（负责人已批）。计划从 spec 论证，执行者两份都读。

## Global Constraints

- 没有 SDK 在宿主机上：构建、proof、模拟器全部走 `bash tools/league/container.sh '<command>'`（`--fast` 树模式；锁，一次一个；25 分钟上限，长跑 `CONTAINER_TIMEOUT` 可盖）。
- 引擎改动一条 proof 钉一条；proof 的期望值不许改成就（AGENTS.md）。
- 引擎代码不点卡牌 ID（`engine-ids` proof 钉着 1452，新点位会响）：规则写成 `Actions/<Mechanic>Rules.cs`，卡牌在自己文件里声明。
- warnings are errors；检查信息用英文（有的 Windows 终端中文乱码——SearchProof 文件头的既有约定）；注释里卡牌用官方中文名（`cards.zh.json`），说明写在后面。
- 卡牌事实不猜：统计文件的版本牌表、卡表（`carddb.py show`）、wiki 页面；对不上的记进 tracker 第 9 节。
- 子代理预算：每组 ≤80 请求；整个文件一次 Write；grep 后读范围，报告说过的不再读；报告前结束自己的后台等待。
- 共享文件纪律：本计划的文件组互不重叠（下面每组的 Modify/Create 清单就是边界）；`AGENTS.md`、`docs/`、别人持有的文件在子代理跑的时候字节不动。
- 提交：一次提交（主代理集成后），message 风格 `<type>: <change>; <change>`；push 等负责人说（本次会话负责人已说"可以全部一起提交推送"适用于这批工作）。

## 已核的引擎事实（本会话读过源码，子代理不要重复侦查）

- `Generic.ChangeEntity(Controller, IPlayable, Card newCard, bool removeEnchantments, …)` 是 **internal**（`InternalsVisibleTo` 只有 LeagueProof）——模拟器必须走引擎入口。同类型（奥秘永远是法术、牌表发的牌类型对得上）走通用路径改 `p.Card`，不进各区的 `ChangeEntity`（`SecretZone.ChangeEntity` 抛 `NotImplementedException`，但同类型不会走到）；跨类型进 `hand.ChangeEntity` / `deck.ChangeEntity`（都存在）。
- 每一个生成实体的任务都经 `Entity.FromCard(controller, card, tags, zone, id, zonePos, creator, rebornFrom)`：`RandomCardTask.cs:120`、`AddCardTo.cs:58/69/80`、`DiscoverTask.cs:227`、`CopyTask.cs:97/112`、`Copy.cs:71/179`、`DiscoverRealRules.cs:256`（代理）、`Game.cs:939/951`（开局牌库）、`Game.cs:1052`（硬币）。开局两处不带来路。
- `Card.AssetId`（int，dbf）和 `Card.Identity`（int，`CardIdentity.Of(AssetId)`，引擎已有的"同一张卡"原语，规则里比卡牌用它）都在。
- 各实体的 Clone 走各子类拷贝构造（`Minion.Clone` → `new Minion(in controller, this)`），NativeTags 照抄——所以标记不放在 tag 里（`GameTag.REVEALED` 是协议显示标记，亮出即收回，不能当"对方知道"；历史里的 `ShowEntity` 是全知的，对方私下抽牌也写，都不能当判据）。
- `Search`（`sim/league/Search.cs`）：构造器收 (game, player, legal, evaluator, seed, simulations)；`Step()` 每次模拟派生种子克隆（`_seedBase * A + simIndex * B`）；`ExpandRoot` 在第一次模拟里评根建子；`MatchTask`/`TaskKey` 按实体号（回退同类型同源同目标）；`Voided` 计作废；`CloneMs/TreeMs/EvalMs` 分相。
- `MctsPolicy` 是驱动壳；`SeatPolicies.LoggedPolicy`（`Sampling.cs:146`）拼决定块的行（LastMeanValues 等）；`Program.cs:152-163` 汇总 mcts 读数；`Program.cs` 用 `DeckList.FromMetaFile/AllFromMetaFile` 建两副牌。
- `Archetypes`：`Entry`（Name/Class/Share/CardIds 去重/Profile）；`_versions` 是 private 的版本牌表多重集（含每张的张数、局数、`VersionList`）；`ForClass(heroClass)` 给候选。
- proof 的注册法：`[GroupProof("league-xxx")]` 的 static 类 + `Proof.Check`，参照 `tests/league/SearchProof.cs`、`EvaluatorProof.cs`。

## 文件组（互不重叠；接口契约在下面"任务 1"里钉死）

| 组 | 文件 | 预算 |
|---|---|---|
| A 引擎-隐藏区 | Create `engine/.../Actions/HiddenZoneRules.cs`；Modify `engine/.../Model/Game.cs`（只加 HiddenInfo 字段 + 拷贝构造里一行）；Modify `engine/.../Model/Zones/DeckZone.cs`、`HandZone.cs`、`SecretZone.cs`（各加一个 internal 的静默重排/换定义帮手）；Create `tests/league/HiddenZonesProof.cs`（`league-hidden-zones`） | ≤80 req |
| B 引擎-来路 | Modify `RandomCardTask.cs`、`AddCardTo.cs`、`DiscoverTask.cs`、`CopyTask.cs`、`Actions/Copy.cs`、`Actions/DiscoverRealRules.cs`、`Actions/Generic.cs`（`ChangeEntity` 里一处回调 + 不动别的）；Create `engine/.../Actions/ProvenancePools.cs`；Create `tests/league/ProvenanceProof.cs`（`league-provenance`） | ≤80 req |
| C 模拟器-采样 | Modify `sim/league/Archetypes.cs`（版本牌表的公开访问器）；Create `sim/league/WorldSampler.cs` | ≤60 req |
| D 模拟器-搜索 | Modify `sim/league/Search.cs`、`sim/league/MctsPolicy.cs`、`sim/league/Sampling.cs`（LoggedPolicy 一行）、`sim/league/GameLog.cs`（注释里的行格式说明）、`sim/league/Program.cs`（接对手真牌表 + 汇总一行）；Modify `tests/league/SearchProof.cs` | ≤80 req |
| 主代理 | 集成、容器构建、全套 proof、工具测试、量具、50 局镜像的耗时重跑（报 `WorldMs`）、tracker 2.1/第 9 节、README M4、提交推送 | — |

---

### Task 0: 七条零售事实逐条查 wiki（主代理自己做，先于一切子代理）

**Files:**
- Modify: `docs/superpowers/specs/2026-12-18-search-world-sampling-design.md`（「待核的事实」一节逐条写出裁决和出处）

**Interfaces:**
- Produces: 每条事实的裁决（可见/不可见/页面没写），直接决定任务 1 的三条设标记规则的例子清单和任务 4 的 proof 期望。**页面没写的不猜**：按不可见处理并在 spec 里记"页面没写，按不可见"。

- [ ] 逐条 fetch（hearthstone.fandom.com）：`/wiki/Hand`（回手的随从、武器对方看不看得见）、`/wiki/Bomb`（洗进牌库的炸弹两边是否可见）、`/wiki/Discover`（对方随机发现，我看得见什么）、`/wiki/Joust`（决斗亮出的牌亮完算不算公开）、`/wiki/Mind_Vision` 及"偷手牌"类页面（被偷方看得见是哪张吗）、`/wiki/Tracking` 类（看牌库顶选弃，弃的牌对方看得见吗）、`CAP_404`（强力裁决：塞的卧底小鬼我方看得见吗）、`WW_092`（液力压裂：检视牌库底、摧毁的两张对方看得见吗）。
- [ ] 把每条的裁决、引文、URL 写进 spec 的「待核的事实」一节（改为「已核的事实」），保留"页面没写按不可见"的记录。
- [ ] 提交（docs）。

### Task 1（组 A）: 引擎的隐藏区机制

**Files:**
- Create: `engine/SabberStoneCore/src/Actions/HiddenZoneRules.cs`
- Modify: `engine/SabberStoneCore/src/Model/Game.cs`（字段 + 拷贝构造一行，别的不动）
- Modify: `engine/SabberStoneCore/src/Model/Zones/DeckZone.cs`、`HandZone.cs`、`SecretZone.cs`（各加 internal 帮手）
- Create: `tests/league/HiddenZonesProof.cs`

**Interfaces:**
- Produces（组 B、C、D 照签名用，不许改）:

```csharp
// engine/SabberStoneCore/src/Actions/HiddenZoneRules.cs —— 引擎的公开入口；模拟器只走这里，不碰区域内部
public enum ProvenanceKind : byte { Opening = 0, Fixed = 1, Discover = 2, RandomCard = 3, FromHand = 4, FromDeck = 5, Summon = 6 }
public readonly struct Provenance
{
    public ProvenanceKind Kind { get; }
    public int P1 { get; }   // Fixed/Discover/RandomCard：来源卡的 AssetId；FromHand/FromDeck：0
    public int P2 { get; }   // RandomCard：过滤器（类型和职业位）；其余 0
    public int P3 { get; }   // 备用
    public bool IsOpening => Kind == ProvenanceKind.Opening;
}
public sealed class WorldSample
{
    public Card?[] HandSlots;      // 对方手牌，按实体在区里的次序；null = 这个槽不换
    public Card?[] DeckSlots;      // 对方牌库，按实体次序；null = 不换
    public Card?[] SecretSlots;    // 对方奥秘，按实体次序；null = 不换
    public int[] DeckOrder;        // 换完后的牌库次序（实体下标的排列）；null = 不重排
    public int[] SecretOrder;      // 换完后的奥秘次序；null = 不重排
    public int ArchetypeIndex, VersionIndex;
    public int Redrawn, ProvenanceRedrawn, Residual, KeepShort;
    public IReadOnlyList<int> ResidualEntityIds;
}
public static class HiddenZoneRules
{
    // 持久标记，存 Game 级的 HiddenInfo（见下），键是实体号，拷贝构造整表带走
    public static void SetKnownToOpponent(IPlayable card, bool value = true);
    public static bool KnownToOpponent(IPlayable card);
    public static void SetPositionKnownToOpponent(IPlayable card, bool value = true);
    public static bool PositionKnownToOpponent(IPlayable card);
    public static void ClearPositionKnown(IPlayable card);
    public static void SetProvenance(IPlayable card, in Provenance provenance);
    public static Provenance ProvenanceOf(IPlayable card);
    // Generic.ChangeEntity 在定义换掉之后调（Install 自己的换装除外——Install 先置 _installing）
    public static void OnTransformed(IPlayable card);
    // 模拟器的唯一入口：装一个抽好的世界。核对失败抛 InvalidOperationException（Search 作废这一次模拟）
    public static void Install(Game worldClone, Controller them, in WorldSample sample);
}
// Game.cs：internal sealed class HiddenInfo { 标记与来路的表（实体号 → 项）+ Clone()；Game 加 internal 字段 HiddenInfo，拷贝构造里 HiddenInfo = game.HiddenInfo.Clone(); }
```

- 区域帮手（internal，只给 HiddenZoneRules 用）：`DeckZone.ReorderSilently(IReadOnlyList<int> entityOrder)`、`SecretZone.ReorderSilently(...)`、`HandZone` 不需要（手牌不重排）。静默 = 不发 ZONE/POSITION 事件、不重开触发器、不改 `OrderOfPlay`。

- [ ] **Step 1** 写 `HiddenZonesProof.cs` 骨架，钉这些断言（先全红）：两种标记和来路 `CloneForSimulation` 之后都在；三条设标记规则各一例（场上随从回手 → 身份标记在；对方效果塞进我牌库的牌 → 身份标记在；抽进手牌的 → 没有）；`Install` 后实体号、区域、张数不变，手牌位置不变，身份标记的牌还在（手牌按重排后的位置？手牌不重排——身份标记的手牌留在真槽）；残差槽是真牌；位置标记的牌库牌还在那一张；根方三个区逐张没动；根方观察编码装前装后一字不差；静默重排不改 `OrderOfPlay`、不重开 DECK 触发器（拿一张带 DECK 触发器的手牌进度卡核对它不重触发）；`ChangeEntity` 效果变形把来路换成变形的（`OnTransformed`）而 `Install` 的换装不换（`_installing` 留着）；减过费的手牌换定义后费用修饰还在（R3 走 `removeEnchantments: false`）、牌库换的不带（`true`）。
- [ ] **Step 2** 容器跑 `--league-hidden-zones-only`，确认全红、没有编译错之外的新错。
- [ ] **Step 3** 实现 `HiddenZoneRules` + `Game.HiddenInfo` + 区域帮手。要点：`Install` 对每个槽 `null` 就跳过；换定义调 `Generic.ChangeEntity(controller, entity, newCard, removeEnchantments: hand ? false : true, intercept: false)`（手牌保留附着，牌库/奥秘丢——spec §5）；换之前 `Game._installing`-等价（`HiddenZoneRules` 自己的内部状态）置位，`OnTransformed` 看它跳过；然后按 `DeckOrder/SecretOrder` 静默重排；最后逐项核对（张数、实体号、手牌位置、根方三区、观察编码 `Observation.Build` 前后一致），不对就抛。观察编码在 `Install` 里不能引 `LeagueSim`——核对编码由 **Search** 做（任务 4），`Install` 只核引擎侧的（张数、实体号、位置、标记的牌）。
- [ ] **Step 4** 容器跑 `--league-hidden-zones-only` 全绿。
- [ ] **Step 5** 报告：文件清单、proof 输出、和计划偏了的地方。（**不提交**——主代理集成后一次提交。）

### Task 2（组 B）: 来路标记和真实池

**Files:**
- Modify: `engine/SabberStoneCore/src/Tasks/SimpleTasks/RandomCardTask.cs`、`AddCardTo.cs`、`DiscoverTask.cs`、`CopyTask.cs`；`engine/SabberStoneCore/src/Actions/Copy.cs`、`DiscoverRealRules.cs`、`Generic.cs`（只在 `ChangeEntity` 的定义换掉处加一行回调）
- Create: `engine/SabberStoneCore/src/Actions/ProvenancePools.cs`
- Create: `tests/league/ProvenanceProof.cs`

**Interfaces:**
- Consumes: 任务 1 的 `HiddenZoneRules.SetProvenance/ProvenanceOf/OnTransformed`、`Provenance`/`ProvenanceKind`（照钉死的签名用）。
- Produces:

```csharp
// engine/SabberStoneCore/src/Actions/ProvenancePools.cs —— 世界里重建"这个来路的真实池"
public static class ProvenancePools
{
    // 返回这个来路在 worldClone 里会列出的池（发现 = 引擎真实发现池；RandomCard = 同样的过滤器；
    // FromHand/FromDeck = 那个区域当时的牌；Fixed = 那一张）。空池时返回空表，调用方退回留真牌。
    public static IReadOnlyList<Card> PoolFor(Game worldClone, Controller owner, in Provenance provenance);
    // league-provenance 的静态扫描用：已布点的生成任务的类型表
    public static IReadOnlyList<Type> InstrumentedTaskTypes { get; }
}
```

- 布点规则（每类一处，`Entity.FromCard` 的调用点后面紧跟 `HiddenZoneRules.SetProvenance`）：`AddCardTo`（固定卡 → `Fixed`，P1=AssetId）；`RandomCardTask`（→ `RandomCard`，P1=过滤器要的 AssetId 或 0，P2=类型/职业位）；`DiscoverTask`（三张候选 → `Discover`，P1=发现的来源卡 AssetId）；`CopyTask`/`Copy`（→ `FromHand`/`FromDeck`，按被复制实体当时所在区；同时给**被复制方看得见**的情形设 `SetKnownToOpponent`——哪类复制双方可见以任务 0 的裁决为准）；`DiscoverRealRules` 的代理实体按它包装的发现算；`Game.cs` 开局两处不布（`Opening` 是默认值，不用写）。
- `Generic.ChangeEntity`：定义换掉后调 `HiddenZoneRules.OnTransformed(entity)`——它按新定义把来路换成 `Fixed`（变形写死的）或按 `TransformRandomTask`/`TransformCopyTask` 布的点换成对应池。`TransformTask` 一族归进 `InstrumentedTaskTypes`。
- **known 标记的布点也在组 B**（生成时就知道双方可见的：卧底小鬼这类"对方效果塞进我暗区、牌面写死"的，`AddCardTo` 的对方目标分支顺手 `SetKnownToOpponent`）；亮牌类（看过手牌、决斗、看牌库顶）的布点等任务 0 的裁决列进布点表，布在那些效果的引擎代码处。

- [ ] **Step 1** 写 `ProvenanceProof.cs`（`league-provenance`），先红：(a) 运行时——一组脚本局面（发现、随机卡、复制手牌、复制牌库、随机变形、对方往我牌库洗牌），断言每个 resulting 的暗区实体 `ProvenanceOf` 不是 `Opening`，可见性该有的有；(b) `PoolFor` 对固定种子重抽 1,000 次每张出现的次数，和均匀期望对上（正负 5% 以内的区间断言，不是精确值）；(c) 重抽的牌都在引擎那个效果自己的池里；(d) 静态扫描——照 `league-discover-event` 的反射走法遍历野猪池全部卡牌的任务树，出现 `InstrumentedTaskTypes` 之外的"会生成实体的任务类型"就列出（fail loud）；(e) `ChangeEntity` 效果变形换来路、`Install` 不换。
- [ ] **Step 2** 容器 `--league-provenance-only` 全红确认。
- [ ] **Step 3** 实现：布点 + `ProvenancePools`。发现池的重建走引擎已有的发现池构建（`DiscoverRealRules` 按来源卡列候选的现成路径，泰坦、`NeverGenerated` 的排除引擎自己会做——不另加条件）；`RandomCardTask` 的过滤器抽成 `ProvenancePools` 里的静态帮手，任务和重建共用（DRY）。
- [ ] **Step 4** 容器 `--league-provenance-only` 全绿；**再跑 `--league-discover-event-only`** 确认没碰坏它。
- [ ] **Step 5** 报告同组 A。（不提交。）

### Task 3（组 C）: 版本牌表访问器 + WorldSampler

**Files:**
- Modify: `sim/league/Archetypes.cs`（只加公开访问器，不动装载）
- Create: `sim/league/WorldSampler.cs`

**Interfaces:**
- Consumes: 任务 1 的 `WorldSample`/`Provenance`/`HiddenZoneRules` 的读接口（`KnownToOpponent` 等）、`ProvenancePools.PoolFor`；`Archetypes.Entry`。
- Produces:

```csharp
// sim/league/Archetypes.cs 新增
public static IReadOnlyList<VersionListInfo> VersionLists(int archetypeIndex);   // 空 = 该原型没有版本牌表
public sealed class VersionListInfo { public IReadOnlyList<(string Id, int Count)> Cards; public int Games; }

// sim/league/WorldSampler.cs —— 纯函数：真局面 → 每槽一张牌；不克隆、不装（装是 Install 的事）
public static class WorldSampler
{
    /// belief：候选行上的分布（和评估器 belief 输出同序，长 MaxCandidates）；null = 退占比。
    /// theirTrueList：对手真实主牌表（模拟器里两副牌都从 DeckList 来，都有）；null = 没有候选也没有真表 → 全残差。
    public static WorldSample Sample(Game real, Controller them, float[] belief,
        IReadOnlyList<string> theirTrueList, ulong seed);
}
```

- 采样算法照 spec §2–§6：原型按 belief 抽（分布无效退 `Share` 占比，再退均匀）；版本按局数占比抽、按公开的牌排除（公开 = 打牌历史 ∪ 墓地 ∪ 身份标记在的暗牌，和 `Observation.Build` 算 `publicIds` 同一段逻辑的复刻，按实体去重）；`RNG` 用拆成 ulong 的种子（自带的小型 splitmix64，不引引擎的 Random）；发牌次序奥秘→手牌→牌库，不带放回；衍生牌经 `PoolFor` 重抽；残差 = 没有来路、真牌不在候选牌表并集的槽；池发不满随机留真牌并计 `KeepShort`；牌库/奥秘给重排。
- 手牌里身份标记的牌：位置标记在的留原槽，只有身份的换到随机槽（任务 0 的裁决若说"偷手牌的槽位对方不知道"，这条就是它的落点）。

- [ ] **Step 1** 实现访问器和 `WorldSampler`（这个组没有独立 proof；它的行为由任务 4 的 `league-search` 新场景钉）。
- [ ] **Step 2** 报告接口和实现要点。（不提交。）

### Task 4（组 D）: Search 接线 + 读数 + proof

**Files:**
- Modify: `sim/league/Search.cs`、`sim/league/MctsPolicy.cs`、`sim/league/Sampling.cs`、`sim/league/GameLog.cs`、`sim/league/Program.cs`
- Modify: `tests/league/SearchProof.cs`

**Interfaces:**
- Consumes: 任务 1 `HiddenZoneRules.Install`、任务 2 `ProvenancePools`、任务 3 `WorldSampler.Sample`。
- Produces:

```csharp
// Search 构造器加一个可选参数（默认 null = 不抽世界，行为和第 3 步逐字节一致——老场景全靠它）
public Search(Game game, Controller player, IReadOnlyList<PlayerTask> legal, IEvaluator evaluator,
    int seed, int simulations, IReadOnlyList<string> theirTrueList = null);
// 新读数
public long WorldMs { get; }                 // 抽 + 列池 + 装 的分相
public int WorldsSampled { get; }            // 成功安装的世界数
public int ProvenanceRedrawn { get; }        // 按来路重抽的实体数（累计）
public int ResidualKept { get; }             // 残差留真牌的槽数（累计）
public int KeepShort { get; }                // 池发不满留下的槽数（累计）
public int InstallFailures { get; }          // Install 抛了的次数（计进 Voided 的原因）
public IReadOnlyList<WorldRecord> WorldLog { get; }   // 每次完成的模拟一条：SimIndex/ArchetypeIndex/VersionIndex/ResidualEntityIds
// MctsPolicy：构造器加 theirTrueList（Program 按座位传）；同名的 Last* 读数和 WorldMs/… 聚合
// LoggedPolicy 决定块加一行：world: arch=<idx> ver=<idx> redraw=<n> resid=<n> short=<n>
```

- 实现要点：**根评估挪到构造器**（`ExpandRoot` 用的那一次），belief 分布从这次的结果取，先验照旧从它出——每次模拟不再评根（每模拟省一次评估）；每次模拟 `CloneForSimulation` 之后：`WorldSampler.Sample(real, them, belief, theirTrueList, 派生种子的高 64 位)` → `HiddenZoneRules.Install(clone, them, sample)`（抛了 `Voided++`、原因 "world install"，占号照旧）→ 树内下行；`MatchTask`/`TaskKey` 换成实例方法：根方/公开区/身份标记的实体按实体号，根局面对手暗区的未知实体按 `Card.Id` 字符串，树里产生的实体走一张一次一表的路径映射（原型实体号 → 本世界实体号，下行经过节点时登记）；世界记录进 `WorldLog`。
- 抽世界自己的随机流：从 `simIndex` 派生，和副本对局的派生种子分开（`unchecked(_seedBase * C + simIndex * D)`，C/D 是新常数）——proof 钉"同一个种子搜两次，`WorldLog` 逐条相同"。

- [ ] **Step 1** 写 `SearchProof.cs` 的新场景（先红）：同一个种子搜两次 `WorldLog` 逐条相同；把对手暗区里候选牌表有的牌任意换位、换成并集里别的牌，`WorldLog` 的重抽槽不变（隔离）；残差槽每个世界都是真牌；身份标记的牌不动；belief 桩给 [0.1, 0.9] 两候选，跑 1,000 次模拟原型下标 1 的次数钉住确切数；版本牌表发不满 → `KeepShort` 计数；对手打过只在第 2 套版本牌表里的牌 → 第 1 套权重 0（`WorldLog` 的 `VersionIndex` 分布）；世界 1 展开对手"打出 X"、世界 2 里 X 在别的槽：选得中、打得出，它上场后的"攻击"对得上（路径映射）；`theirTrueList = null` 的退路；**老场景不改期望**、构造调用不加参数时行为不变。
- [ ] **Step 2** 容器 `--league-search-only`：老场景绿（配置没传时）、新场景红确认。
- [ ] **Step 3** 实现接线（Search、MctsPolicy、Sampling、GameLog、Program）。
- [ ] **Step 4** 容器 `--league-search-only --league-evaluator-only --league-neural-policy-only --league-game-log-only` 全绿。
- [ ] **Step 5** 报告读数和偏了的地方。（不提交。）

### Task 5（主代理）: 集成、验证、量耗时、收尾

- [ ] 四组的文件都在树上后：容器全量构建 + `dotnet run ... LeagueProof` 全套（预期 230 + 2 新 = 232 条全绿）；`python -I -B -m unittest discover -s tests/league-tools -p "test_*.py"` 138 条（不动）。
- [ ] `python -I -B tools/league/numbers.py --gauge` 看量具有没有因为 proof 数变化要动表（跟着工具的输出走，不手抄）。
- [ ] 50 局野猪术镜像、mcts 两个座位、先手各半、种子 1..50（和第 3 步同一条线）：报每决定的 `WorldMs`、`WorldsSampled`、`ProvenanceRedrawn`、`ResidualKept`、`KeepShort`、`InstallFailures`，和新的"每 1,000 局要多久"（S/M/L 不重跑——网络没换；只报抽世界的增量和总量）。残差读数在这里当探测器：内战里 `ResidualKept` 应为 0，不是 0 就去查漏了哪个布点。
- [ ] 按结果更新 `docs/WILD_LEAGUE_TRACKER.md`（2.1 加一行、头注、第 9 节）、`README.md` 的 M4、`docs/PITFALLS.md`（踩到新的才加）。
- [ ] 一次提交（四组文件 + 文档），push（本会话负责人已说这批一起提交推送）。

## Self-Review

- **Spec coverage**：spec §2 原型/版本→任务 3+4；§3 R1→任务 1 标记 + 任务 2 布点（亮牌类等任务 0）；§4 R2→任务 2；§5 R3→任务 1（`removeEnchantments` 手/库分岔）；§6 发牌→任务 3；§7 装进副本→任务 1；§8 随机数/隔离→任务 3+4；§9 身份→任务 4；§10 读数/兜底→任务 4；测试表 16 行→任务 1/2/4 的 proof + 任务 5 的镜像残差探测器。"世界不表达状态"→`WorldSample` 只有卡牌 ID，Install 不收状态。全覆盖。
- **占位符**：无 TBD/TODO；每步有实际内容或精确文件/行为。
- **类型一致性**：`Provenance`/`WorldSample`/`Install`/`Sample`/`VersionLists`/`Search` 构造器的签名在 Consumes/Produces 里逐字对过（组 A 定义、B/C/D 消费同一份）。发现一处要小心的：`WorldSample` 放引擎（组 A 的文件），组 C 的 `WorldSampler` 生产它——计划里已钉。
