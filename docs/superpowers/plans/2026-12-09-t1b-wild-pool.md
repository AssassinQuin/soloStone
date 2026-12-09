# T1b 狂野随机池和发现池 Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [x]`) syntax for tracking.

**Goal:** 联赛对局（`GameConfig.WildLeague = true`）里，随机、发现、生成类效果的候选池是整个狂野池；不开开关的对局逐张不变。

**Architecture:** 引擎的池只有两个入口，都读对局的 `OfflinePoolManifest`：老式 `DiscoverType` 和随机任务走 `MatchRandomPool`，新式脚本走 `OfflineCardPools.Candidates`。所以不新造机制，只多一份清单 `OfflinePoolManifest.League`：已安装清单的 `Standard` 原样保留（41 张校正卡换成校正后的数值），`Past` 加上按规则从引擎卡表生成的狂野卡。`WildLeague` 对局用这份清单，并且池格式自动是 `Wild`（引擎原有的 `WildExtra` 钩子和 `PoolScope` 分支就此生效）。

**Tech Stack:** C# / .NET SDK 10.0.402；`tests/engine-proof` 的 proof；全部在 `solostone-dev` 容器里。

**Spec:** `docs/WILD_LEAGUE_TRACKER.md` 第 9 节、第 10 节 T1b 行。负责人 2026-12-09 定的池范围：标准池之外，2014–2019 的旧狂野卡和 2020–2024 的联赛新卡，只要可收集且已有行为就进池。

## 量出来的数（2026-12-09，容器里）

- 已安装清单：`Standard` 1139 张，`Past` 108 张（上游给“过去的扩展包”这类效果留的口子，里面有少量旧卡）。
- 引擎卡表里可收集的卡 4086 张，有行为的 3356 张，其中不在清单里的 2109 张。
- 这 2109 张里不该进池的：英雄牌 23 张（`HERO_01` 这些默认英雄和 `ICC_828` 这些英雄卡）；任务 21 张（标签 676，上游的清单里也没有任务）；清单里已经有另一个版本的 152 张（`CS2_029` 对 `CORE_CS2_029`）。剩下 1913 张进池，联赛清单的 `Past` 一共 2021 张。
- `ExcludeFromLegacyRandomPools` 不当条件。写计划时以为它的意思是“不进池”，实测不是：它的意思是“不在冻结的老列表里”（后来才实现的卡、用了离线池的卡都带着它），上游的清单里就有带这个标记的成员。所以 `Zephrys`、`Grafted Knight` 这些卡照常进池，符合负责人“有行为就进池”的定法。
- 41 张校正卡里 24 张有行为并在联赛清单里（8 张来自已安装清单，16 张是补进来的），都用校正后的数值。
- 413 张联赛新卡现在都没有行为，所以一张都不进池；补一张行为就自动进一张。

## Global Constraints

- 自带的 `facts/violet-hold-2026-09.json` 冻结；上游 10713 张卡逐字段不变（T1 的字段级对比再做一次）。
- 不开 `WildLeague` 的对局，任何池、任何过滤器的候选逐张不变（goldens 不能动）。
- 已安装的清单（`OfflinePoolManifest.Installed`）一个成员都不改，上游钉着它的 proof 全部照常通过。
- 衍生牌、英雄牌、任务不进池；同一张卡的两个版本只算一张（#225）。
- 新写的注释用中文，检查信息和报错用英文。
- 不在宿主机装 SDK；不推送。

## 进池规则（只有这一条，代码和 proof 各写一遍互相印证）

一张卡进联赛池，当且仅当它在引擎卡表里并且：

1. 可收集（`Collectible`），并且
2. 有行为（`Implemented`），并且
3. 不是英雄牌（`Type != HERO`），不是任务（没有标签 676），并且
4. 已安装清单里没有同一个版本（按 `Card.Identity` 比较），并且
5. 它本身不在已安装清单里（在的话已经在池中）。

按资产的编号升序接在已安装清单的 `Past` 后面。联赛卡的 `ExcludeFromLegacyRandomPools` 照 T1 那样一直是真，和进不进池无关。

## Review Focus

1. **不开开关的对局变了**：`Candidates` 对默认对局和 `PoolFormat = Wild` 的对局，结果与直接用已安装清单逐张相同；`WildExtra(已安装清单)` 仍是空的。
2. **校正卡的数值**：池里的过滤数值和发出来的卡都该是联赛数值。`FP1_025` 转生在联赛里是 1 费，“发现 1 费法术”要能出它，发到手里也是 1 费；不开开关时是 2 费。
3. **不该进池的漏进来**：英雄牌、任务、遭遇战专用卡、同一张卡的第二个版本。
4. **联赛对局的快照和克隆**：存取往返后清单不变；拿一份不带开关的配置去读联赛快照要报错，反过来也要报错。
5. **补进池的校正卡没用校正数值**：已安装清单里的校正卡换了数值，补进来的那些（`FP1_025` 等 16 张）第一版忘了换，池按 2 费筛选、发出来的却是 1 费。现在两处走同一个函数。
6. **只要求狂野格式的配置读走了联赛快照**：两种对局的池格式都是 `Wild`，原来的配置比对放行。读快照时连 `WildLeague` 一起比。
7. **中立牌进了所有职业的池**：按“能不能放进这个职业的牌组”数职业时，中立牌对每个职业都是真，列出了 11 个职业。中立牌只记 `NEUTRAL`。

---

### Task 1: 联赛清单

**Files:**
- Create: `engine/SabberStoneCore/src/Loader/LeaguePools.cs`
- Modify: `engine/SabberStoneCore/src/Model/OfflinePoolManifest.cs`
- Modify: `engine/SabberStoneCore/src/Model/OfflinePoolPolicy.cs`（`Member` 两个新的构造）
- Modify: `engine/SabberStoneCore/src/Model/OfflineCardPools.cs:13`（`PlayableClasses` 改成 internal）
- Modify: `engine/SabberStoneCore/src/Loader/LeagueFacts.cs`（`TryGetCorrected`）
- Create: `tests/engine-proof/LeaguePoolProof.cs`
- Modify: `tests/engine-proof/Program.cs`（默认流程里加一行 `LeaguePoolProof.Run();`，放在 `LeagueFactsProof.Run();` 后面）

**Interfaces:**
- Produces: `internal static OfflinePoolManifest OfflinePoolManifest.League`（懒加载，`PolicyVersion` 是 `"wild-league/1"`）；`internal bool OfflinePoolManifest.Wild { get; }`；`internal const string OfflinePoolManifest.LeaguePolicyVersion`。
- Produces: `internal static OfflinePoolManifest LeaguePools.Build(OfflinePoolManifest installed)`；`internal static IEnumerable<Card> LeaguePools.Extras(OfflinePoolManifest installed)`（规则本身，按资产编号排序）。
- Produces: `internal OfflinePoolPolicy.Member(Card card, string scope)`；`internal OfflinePoolPolicy.Member(Card corrected, Member pinned)`；`[field: NonSerialized] internal Card Member.PoolCard { get; }`；`OfflinePoolManifest.Definition(member)` 先用它，没有再查卡表。
- Produces: `internal static bool LeagueFacts.TryGetCorrected(string id, out Card card)`。

- [x] **Step 1: 写失败的 proof（第一段 `Manifest()`）**

```csharp
var installed = OfflinePoolPolicy.Load().BuildManifest();
var league = OfflinePoolManifest.League;
Check(league.PolicyVersion == "wild-league/1" && league != installed && league.Wild && !installed.Wild, "the league manifest is its own manifest");
Check(league.Standard.Select(m => m.CardId).SequenceEqual(installed.Standard.Select(m => m.CardId)), "the league keeps the installed Standard members in order");
Check(league.Past.Take(installed.Past.Count).Select(m => m.CardId).SequenceEqual(installed.Past.Select(m => m.CardId)), "the league keeps the installed Past members first");
// 规则在 proof 里独立再写一遍
var pinned = installed.Standard.Concat(installed.Past).ToArray();
var identities = pinned.Select(m => CardIdentity.OfDbf(m.DbfId)).ToHashSet();
var expected = Cards.All.Where(c => c.Collectible && c.Implemented && !c.ExcludeFromLegacyRandomPools && c.Type != CardType.HERO
        && !c.Tags.ContainsKey(GameTag.QUEST) && !identities.Contains(c.Identity) && pinned.All(m => m.CardId != c.Id))
    .OrderBy(c => c.AssetId).Select(c => c.Id).ToArray();
var extras = league.Past.Skip(installed.Past.Count).Select(m => m.CardId).ToArray();
Check(extras.SequenceEqual(expected), $"the league adds exactly the implemented Wild cards: {extras.Length}");
Check(ReferenceEquals(OfflinePoolManifest.League, league), "the league manifest is built once");
```

- [x] **Step 2: 跑 `dotnet run -c Release --project tests/engine-proof/EngineProof.csproj -- --league-pool-only`，确认编不过（`League`、`Wild` 还不存在）**

- [x] **Step 3: 实现**

`LeaguePools.Extras` 就是上面规则的那一条 LINQ。`LeaguePools.Build`：
- `Standard`：已安装的 `Standard` 逐个照搬；ID 在校正表里的换成 `new Member(corrected, pinned)`。
- `Past`：已安装的 `Past` 同样处理后，接上 `Extras` 的 `new Member(card, "Past")`。
- 清单的 `Sets`、`NewestSetId` 照抄已安装清单；`PolicyVersion` 用 `"wild-league/1"`；`CatalogDigest` 由成员元数据加一行已安装清单的摘要算出；`Hash` 照现有算法。
- `Member(Card card, string scope)`：从卡上取类型、费用、攻、血、稀有度、标签；职业用 `OfflineCardPools.PlayableClasses` 里 `CardClassRules.IsAllowedInDeck` 为真的那些（多职业卡才对）；法术学派取标签 1635，没有或是 0 就是 `NONE`，超出 0 到 7 抛 `InvalidDataException`。
- `Member(Card corrected, Member pinned)`：范围、扩展包、`ProofKey`、`RegistrationKind`、`DependencyIds` 照抄 `pinned`，其余取校正后的卡，`PoolCard` 指向它。
- `OfflinePoolManifest.Definition(member)` 第一句改成 `member.PoolCard ?? Cards.FromId(member.CardId)`。
- 非联赛清单的 `Wild` 是 `false`；成员一律不带 `PoolCard`。

- [x] **Step 4: 重跑。此时第一段里“有行为才进池”之外的断言都该通过；记录 `extras.Length`（预计 1900 上下）**

### Task 2: 对局接上这份清单

**Files:**
- Modify: `engine/SabberStoneCore/src/Config/GameConfig.cs:221-222`
- Modify: `engine/SabberStoneCore/src/Model/Game.cs:298-310`、`:818`
- Modify: `engine/SabberStoneCore/src/Model/MatchRandomPools.cs:28-31`
- Modify: `engine/SabberStoneCore/src/Model/OfflineCardPools.cs:42`
- Modify: `engine/SabberStoneCore/src/Model/OfflinePoolManifest.cs`（`ValidateInstalled`）
- Test: `tests/engine-proof/LeaguePoolProof.cs`（第二到第四段）

**Interfaces:**
- Produces: `GameConfig.EffectivePoolFormat` 在 `WildLeague` 时返回 `GenerationFormat.Wild`。
- Produces: `Game` 构造函数在 `WildLeague && FormatType != FT_WILD` 时抛 `ArgumentException`。
- Consumes: Task 1 的全部接口。

- [x] **Step 1: 写失败的 proof**

第二段 `LeagueGame()`（`NewGame(league: true)`：`FormatType = FT_WILD`、`WildLeague = true`、`Player1HeroClass = SHAMAN`，其余照 `MatchRandomSamplerProof.NewGame`）：

```csharp
var game = NewGame(league: true);
var extraIds = LeaguePools.Extras(installed).Select(c => c.Id).ToHashSet(StringComparer.Ordinal);
Check(game.PoolFormat == GenerationFormat.Wild && ReferenceEquals(game.OfflinePools, OfflinePoolManifest.League), "a league game plays the league pool in the Wild format");
var pool = Cards.RandomPool(game, PoolDestination.Hand);
Check(pool.All.Any(c => c.Id == "FP1_002") && pool.All.Any(c => c.Id == "LOOT_017") && pool.All.Any(c => c.Id == "ULD_003"), "the league pool holds old Wild cards");
Check(pool.All.All(c => c.Implemented && c.Collectible), "the league pool holds only collectible cards with a behaviour");
Check(!pool.All.Any(c => c.Id == "HERO_01" || c.Id == "UNG_028" || c.Id == "TIME_005" || c.Id == "SW_075" || c.Id == "CS2_029"), "heroes, quests, encounter-only cards, a league card without behaviour and a second printing stay out");
Check(pool.All.Single(c => c.Id == "FP1_025").Cost == 1, "the league pool uses the corrected Reincarnate");
Check(game.CloneForSimulation(1).PoolFormat == GenerationFormat.Wild && game.Clone().OfflinePools.Hash == OfflinePoolManifest.League.Hash, "clones keep the league pool");

// 老式发现：发现亡语要能出旧狂野卡
var offered = new HashSet<string>(StringComparer.Ordinal);
for (int seed = 1; seed <= 40; seed++) { var g = NewGame(league: true, seed: seed); g.Player1.Choice = null; new DiscoverTask(DiscoverType.DEATHRATTLE_MINIONS).Process(g, g.Player1, g.Player1.Hero, null, new TaskStack());
    foreach (int id in g.Player1.Choice.Choices) offered.Add(g.IdEntityDic[id].Card.Id); }
Check(offered.Any(extraIds.Contains), "a league game discovers old Wild deathrattle minions: " + string.Join(", ", offered.OrderBy(x => x, StringComparer.Ordinal).Take(6)));
Check(offered.All(id => Cards.FromId(id)[GameTag.DEATHRATTLE] == 1 && Cards.FromId(id).Type == CardType.MINION), "discovered deathrattle minions are deathrattle minions");

// 新式脚本：不写范围、写 Standard、写 Wild 三种都是整个狂野池；写 Past 只有标准池以外的
var minion = OfflinePoolFilter.Discover(type: CardType.MINION);
var whole = OfflineCardPools.Candidates(game, CardClass.SHAMAN, minion, 0).Select(c => c.Id).ToArray();
var past = OfflineCardPools.Candidates(game, CardClass.SHAMAN, OfflinePoolFilter.Discover(type: CardType.MINION, scope: PoolScope.Past), 0).Select(c => c.Id).ToArray();
var standardIds = installed.Standard.Select(m => m.CardId).ToHashSet(StringComparer.Ordinal);
Check(whole.Length > 500 && whole.Any(extraIds.Contains) && past.All(id => !standardIds.Contains(id)) && past.Length > 300, $"scripted pools draw from the whole Wild pool: {whole.Length}/{past.Length}");
Check(OfflineCardPools.Candidates(game, CardClass.SHAMAN, OfflinePoolFilter.Discover(type: CardType.MINION, scope: PoolScope.Standard), 0).Select(c => c.Id).SequenceEqual(whole)
    && OfflineCardPools.Candidates(game, CardClass.SHAMAN, OfflinePoolFilter.Discover(type: CardType.MINION, scope: PoolScope.Wild), 0).Select(c => c.Id).SequenceEqual(whole), "a Standard-scoped recipe in a league game is the Wild scope");
var oneCost = OfflineCardPools.Candidates(game, CardClass.SHAMAN, OfflinePoolFilter.Discover(type: CardType.SPELL, maxCost: 1), 0);
Check(oneCost.Any(c => c.Id == "FP1_025" && c.Cost == 1), "a league game discovers the 1-cost corrected Reincarnate");
Check(!OfflineCardPools.Candidates(NewGame(league: false), CardClass.SHAMAN, OfflinePoolFilter.Discover(type: CardType.SPELL, maxCost: 1), 0).Any(c => c.Id == "FP1_025"), "an ordinary game does not offer the 2-cost shipped Reincarnate as a 1-cost spell");
```

第三段 `OrdinaryGamesUnchanged()`：

```csharp
Check(OfflinePoolManifest.WildExtra(installed).Count == 0 && Cards.RandomPool(NewGame(format: GenerationFormat.Wild)).All.Select(c => c.Id).SequenceEqual(installed.Standard.Where(m => m.Type != "HERO" && m.Type != "LOCATION").Select(m => m.CardId)) , "without the switch the Wild format is still the Standard pool");   // 第二个条件按 MatchRandomPool 的其余排除规则调整，或只留 SequenceEqual 于 Cards.RandomPool(NewGame()).All
foreach (var filter in new[] { minion, OfflinePoolFilter.Random(type: CardType.SPELL, race: ...), ... })   // 4 个过滤器
    foreach (bool wild in new[] { false, true })
        Check(Candidates(NewGame(league: false, format: wild ? Wild : Standard), hero, filter, 0).Select(c => c.Id).SequenceEqual(Candidates(installed, hero, filter, 0).Select(c => c.Id)), "ordinary games keep the installed pool: " + filter);
```

第四段 `SnapshotsAndGuard()`：

```csharp
var bytes = game.SaveSnapshot(); var loaded = Game.LoadSnapshot(bytes);
Check(loaded.WildLeague && loaded.PoolFormat == GenerationFormat.Wild && loaded.OfflinePools.Hash == OfflinePoolManifest.League.Hash && bytes.SequenceEqual(loaded.SaveSnapshot()), "a league snapshot round-trips on the league manifest");
// 带配置读：池格式不同的配置报错
Rejects<SerializationException>(() => Game.LoadSnapshot(bytes, new GameConfig { FormatType = FormatType.FT_WILD, History = true, Logging = false }));
Rejects<SerializationException>(() => Game.LoadSnapshot(NewGame(league: false).SaveSnapshot(), new GameConfig { FormatType = FormatType.FT_WILD, History = true, Logging = false, PoolFormat = GenerationFormat.Wild }));
Rejects<ArgumentException>(() => NewGame(league: true, format: FormatType.FT_STANDARD));
Rejects<ArgumentException>(() => NewGame(league: true, format: FormatType.FT_CLASSIC));
```

- [x] **Step 2: 跑，确认失败在 `a league game plays the league pool in the Wild format`**

- [x] **Step 3: 实现**

- `GameConfig.EffectivePoolFormat`：`FormatType == FT_CLASSIC ? Classic : WildLeague || PoolFormat == Wild ? Wild : PoolFormat`。注释改成中文并说明 `WildLeague` 隐含狂野池。
- `Game` 构造函数开头：`if (gameConfig.WildLeague && gameConfig.FormatType != FormatType.FT_WILD) throw new ArgumentException("A Wild league game must be FT_WILD.", nameof(gameConfig));`
- `Game.StartGame`：`FT_CLASSIC ? Classic : _gameConfig.WildLeague ? League : Installed`。
- `MatchRandomPool.WildExtra`：`manifest.Wild ? manifest.Past : Array.Empty<...>()`；改掉“空着”的注释。
- `OfflineCardPools.Candidates`：范围取成员的那一句改成 `filter.Scope == PoolScope.Wild || filter.Scope == PoolScope.Standard && manifest.Wild ? Standard.Concat(Past) : …`。
- `OfflinePoolManifest.ValidateInstalled`：`policyVersion == LeaguePolicyVersion ? League : policyVersion == "classic-v2" ? Classic : Installed`。

- [x] **Step 4: 重跑，确认通过**

### Task 3: 套件、字段级对比、扫描

- [x] `python3 tests/run.py --suite classic-cards --suite cards --suite engine-proof --suite goldens --suite native-match-logic --suite launcher`，与 T1 的结果逐项比（全过）。
- [x] 字段级对比：T1 的转储工具再跑一次，上游 10713 张卡的哈希与 T1 之后的那份（`t1.tsv`）逐张相同。
- [x] 反向验证：把 `Candidates` 里 `manifest.Wild` 那一项去掉，proof 报 `a Standard-scoped recipe in a league game is the Wild scope`；加回去通过。
- [ ] 完整套件 `python3 tests/run.py`（约 29 分钟）：0 失败。
- [x] 仓库扫描（在没编译过的副本里）：0 条。

### Task 4: 文档

- [x] tracker 第 2 节（T1b 验证过的、池的规模）、第 8 节（加一节“狂野池”并勾选；M1 第 4 项补“登记行为后按 `!Implemented` 重设 `ExcludeFromLegacyRandomPools`”）、第 10 节（T1b 标完成，风险里的“狂野池是空的”改成已知局限）。
- [x] `CLAUDE.md`：加一条池的接缝（两个入口、联赛清单、进池规则在哪）。
- [x] `facts/league/README.md`：状态里补一句联赛对局的池。

---

## 做完后的记录（2026-12-09）

**与计划的出入**

- 进池规则去掉了 `ExcludeFromLegacyRandomPools` 这一条，原因见上面“量出来的数”。
- 校正卡：已安装成员的校正版照抄钉住的职业、种族和学派（导出数据说了算，校正只改数值）；补进来的卡先按卡表建成员，再换成校正版，和已安装成员走同一个函数。
- 多了一条改动：`Game.Snapshots.cs` 读快档时比对 `WildLeague`（Review Focus 第 6 条）。
- proof 里“随机池一张都不少”的检查，前三次失败都不是引擎的错：两次是举例的卡牌 ID 没查就写（`ULD_003`、`CATA_432`），一次是没按校正后的符文数算（`BE_285` 校正后是 3 颗血符文，按规则不进随机池）。教训同 T1：举例之前先查数据。
- `LeaguePools` 第一版放在 `Model` 命名空间，`goldens` 和 `engine-proof` 里各有 2 局对局的状态哈希对不上：快照的编号表按类型名自动发现那个命名空间，新类型挤动了后面的编号。挪到 `Loader`（和 `LeagueFacts` 一起）之后通过。中间多绕了两轮，是因为容器里的仓库副本不会删除宿主机上已删的文件，旧文件还在参与编译。
- 反向验证：把 `OfflineCardPools.Candidates` 里 `manifest.Wild` 那一项去掉，proof 报 `scripted pools draw from the whole Wild pool: 296/782`；加回去通过。

**验证结果**：见 `docs/WILD_LEAGUE_TRACKER.md` 第 2 节。
