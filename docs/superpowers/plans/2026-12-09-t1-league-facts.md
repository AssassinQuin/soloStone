# T1 引擎加载联赛卡 Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [x]`) syntax for tracking.

**Goal:** 引擎的卡表里有联赛的 413 张新卡，41 张校正卡只在开了开关的对局里生效；没开开关时，上游每一张卡的每个字段都不变。

**Architecture:** 新卡直接进全局卡表并排除出随机池（和 Classic 的 `VAN_` 卡一个做法）；校正版是按对局解析出来的独立副本，走 `ClassicMatchCatalog.Resolve` 已有的四个调用点。`GameConfig.WildLeague` 是开关，随 `GameConfig.Clone()` 带进所有克隆。

**Tech Stack:** C# / .NET SDK 10.0.402，引擎内的 `LeagueFacts`，`tests/engine-proof` 的 proof 机制；全部在 `solostone-dev` 容器里编译和运行。

**Spec:** `docs/WILD_LEAGUE_TRACKER.md` 第 8 节 M1、第 10 节 T1。

## Global Constraints

- 仓库自带的卡牌文件 `facts/violet-hold-2026-09.json` 冻结，不改、不重录。
- 校正永远按对局生效，不做全局覆盖（会破坏 goldens、安装器的逐语言文本哈希、卡牌 proof）。
- 联赛卡只按卡牌 ID 识别；联赛卡不走 `[StandardCard]`，走 `WildModules` 那样的路径。
- 新加的收藏卡要 `ExcludeFromLegacyRandomPools = true`。
- 引擎里比较“是不是同一张牌”要用 `Card.Identity` / `Card.IsSameCardAs`；必须精确到某个版本的比较要登记进 `ReprintIdentitySourceCheck.Allow` 并写原因。
- 不提交、不改 goldens、不在宿主机装 SDK。

## Review Focus

1. 校正卡的新数值和原卡行为对不上时（比如费数变了但脚本里写死了旧数值）：T1 只换数值不换行为，行为按对局生效留给 T2。
2. 校正卡的 `CARD_SET`（标签 183）：卡表给的扩展包和引擎自带的不一致（实测 5 张不同，其中 4 张卡表给的是引擎没有的编号），所以保留原卡自己的。
3. 被校正的卡如果还有别的版本（重印）：T1 按精确 ID 解析，别的版本不校正。野猪术用到的卡有没有重印版本，T2 第一张卡时核实。
4. 联赛里的恶魔猎手、死亡骑士职业卡一旦有了行为，会进 `Cards.Wild[DH]`、`Cards.Wild[DK]` 这两个现算的池（Task 1 的 proof 守着这一点）。
5. 上游的 proof 遍历整张卡表：多出 413 张卡后哪些会失败，只有跑了才知道（Task 3）。

## 和 M1 清单的出入（要告知负责人）

- **M1 第 4 项（`EffectModules.RegisterId` 和 `Sets/League/LeagueCards.cs`）挪到 T2 的第一张卡一起做。** T1 里没有任何联赛行为可登记，做了也没有办法测。它的设计已经定了：新卡用 `RegisterId` 登记进注册表；校正卡的行为登记到 `LeagueFacts`，只作用在校正副本上。
- **基线就有一个失败，不是 T1 造成的。** `engine-proof` 套件在改动前就失败：`ReprintIdentitySourceCheck`（上游 #225 加的源码检查）指到 `Loader/LeagueFacts.cs:57` 的 `shipped.AssetId != patch.DbfId`，之后整个套件中止。T1 顺手修掉（Task 3），否则 T1 自己的验证也跑不完。

---

### Task 1: 新卡进卡表

**Files:**
- Modify: `engine/SabberStoneCore/src/Loader/LeagueFacts.cs`
- Modify: `engine/SabberStoneCore/src/Loader/CardLoader.cs:33-41`
- Modify: `engine/SabberStoneCore/src/Loader/CardContainer.cs:78`
- Create: `tests/engine-proof/LeagueFactsProof.cs`
- Modify: `tests/engine-proof/Program.cs`（`--league-facts-only` 开关和默认运行里的一行）

**Interfaces:**
- Produces: `LeagueFacts.AddTo(Card[] known) -> Card[]`（替换原来的 `Apply`）；`LeagueFacts.IsLeagueCard(string id) -> bool`。

- [x] **Step 1: 写失败的 proof**

`LeagueFactsProof.Run()`（`[GroupProof("league-facts")]`）的第一段：

```csharp
Check(LeagueFacts.Cards.Overlay.Cards.Length == 413, "413 league cards in the file");
Check(LeagueFacts.Patch.Overlay.Cards.Length == 41, "41 league patches in the file");
Check(Cards.Count == 10713 + 413, "registry count: upstream cards plus the league cards");
foreach (var d in LeagueFacts.Cards.Overlay.Cards) {
    var card = Cards.FromId(d.CardId);
    Check(card != null && card.AssetId == d.DbfId && card.Name == d.Name, "league card in the registry: " + d.CardId);
    Check(card.ExcludeFromLegacyRandomPools, "league card stays out of the random pools: " + d.CardId);
    Check(!card.Implemented, "league card without a registered behaviour is not implemented: " + d.CardId);
}
Check(Cards.All.Where(c => !LeagueFacts.IsLeagueCard(c.Id)).Count() == 10713, "upstream cards are all still there");
Check(!Cards.AllStandard.Concat(Cards.AllWild).Concat(Cards.Standard.Values.SelectMany(x => x)).Concat(Cards.Wild.Values.SelectMany(x => x))
    .Concat(Cards.WildCostMinionCards.Values.SelectMany(x => x)).Concat(Cards.StandardCostMinionCards.Values.SelectMany(x => x))
    .Any(c => LeagueFacts.IsLeagueCard(c.Id)), "no league card is in any pool");
```

- [x] **Step 2: 跑 `dotnet run -c Release --project tests/engine-proof/EngineProof.csproj -- --league-facts-only`，确认失败在 `413 league cards`（注册表里还没有）**

- [x] **Step 3: 实现**

`LeagueFacts.AddTo(Card[] known)`：原 `Apply` 里新卡那一段（查类型、扩展包、可收集三个标签，查 ID 和 dbfId 撞车），每张建好后设 `ExcludeFromLegacyRandomPools = true`，返回 `known` 加上新卡；同时把 ID 记进 `Added`，`IsLeagueCard` 查它。`CardLoader.Load` 把返回值接到现有结果后面，并改掉“还没合并”的注释。

- [x] **Step 4: 重跑，确认通过**

### Task 2: 校正版按对局生效

**Files:**
- Modify: `engine/SabberStoneCore/src/Config/GameConfig.cs:204` 附近
- Modify: `engine/SabberStoneCore/src/Model/Game.cs:203`
- Modify: `engine/SabberStoneCore/src/Loader/LeagueFacts.cs`
- Modify: 四个调用点：`Model/Entities/Entity.cs:344`、`Actions/Generic.cs:387`、`Actions/Generic.cs:451`、`Auras/Aura.cs:117`

**Interfaces:**
- Consumes: `GameConfig.Clone()` 是 `MemberwiseClone`，新属性自动带上，不用改。
- Produces: `GameConfig.WildLeague`（`bool`，默认 `false`）；`Game.WildLeague`（只读）；`LeagueFacts.Bind(IReadOnlyDictionary<string, Card> cards) -> void`；`LeagueFacts.Resolve(Game game, Card card) -> Card`。

- [x] **Step 1: 写失败的 proof（第二段）**

```csharp
foreach (var p in LeagueFacts.Patch.Overlay.Cards) {
    var shipped = Cards.FromId(p.CardId);
    var corrected = LeagueFacts.Resolve(LeagueGame(on: true), shipped);
    Check(LeagueFacts.Resolve(LeagueGame(on: false), shipped) == shipped, "switch off leaves the card alone: " + p.CardId);
    Check(LeagueFacts.Resolve(null, shipped) == shipped, "no game leaves the card alone: " + p.CardId);
    Check(!ReferenceEquals(corrected, shipped) && corrected.Id == shipped.Id && corrected.AssetId == shipped.AssetId, "correction keeps the identity: " + p.CardId);
    Check(corrected[GameTag.CARD_SET] == shipped[GameTag.CARD_SET], "correction keeps the shipped card set: " + p.CardId);
    Check(corrected.Power == shipped.Power && corrected.Implemented == shipped.Implemented, "correction keeps the behaviour: " + p.CardId);
    Check(Cards.FromId(p.CardId) == shipped && !ReferenceEquals(shipped, corrected), "the registry card is never corrected in place: " + p.CardId);
}
```

再加两局真实的对局，牌表是 30 张同一张费数变了的校正卡：

```csharp
Check(AllCards(LeagueGame(deck: id, on: true)).All(c => c.Card.Cost == patchedCost), "a league game deals the corrected card");
Check(AllCards(LeagueGame(deck: id, on: false)).All(c => c.Card.Cost == shippedCost), "an ordinary game deals the shipped card");
Check(LeagueGame(on: true).CloneForSimulation(1).WildLeague, "clones carry the switch");
```

- [x] **Step 2: 跑，确认失败在 `switch off leaves the card alone`（`Resolve` 还不存在，编不过就是对的失败）**

- [x] **Step 3: 实现**

`GameConfig` 加带注释的 `WildLeague`；`Game` 加 `public bool WildLeague => _gameConfig.WildLeague;`。`LeagueFacts.Bind` 给 41 张各建一个校正副本（原 `Corrected`，但不覆盖标签 183），行为从原卡复制，存进按 ID 的字典。四个调用点改成 `LeagueFacts.Resolve(game, ClassicMatchCatalog.Resolve(game, card))`。`CardContainer.Load` 在 `ClassicMatchCatalog.Bind(Cards)` 后面调 `LeagueFacts.Bind(Cards)`。

- [x] **Step 4: 重跑，确认通过**

### Task 3: 上游的 proof 和套件

**Files:**
- Modify: `tests/engine-proof/ReprintIdentitySourceCheck.cs`（`Allow` 加一行）
- Modify: 视运行结果而定，只改“主题是自带卡牌范围”的遍历类 proof

- [x] **Step 1: 修基线就有的失败**：`Allow` 加 `("Loader/LeagueFacts.cs", "shipped.AssetId != patch.DbfId", "a league patch row must name the exact printing it corrects")`。
- [x] **Step 2: 跑整套**：`python3 tests/run.py --suite classic-cards --suite cards --suite engine-proof --suite goldens --suite launcher --suite progression --suite parallel-groups --suite npc-world --suite facts-drift`，逐条和基线比。基线是：`classic-cards`、`cards`、`goldens` 通过，`engine-proof` 失败在 `ReprintIdentitySourceCheck`。
- [x] **Step 3: 字段级对比**：用改动前后各跑一次的卡表转储工具比上游 10713 张卡，要求逐字节相同。
- [x] **Step 4: 仓库扫描**

### Task 4: 文档

- [x] tracker 第 2 节（T1 验证过的、没验证的）、第 3 节（引擎里已有通用灌注机制 `Actions/ImbueRules.cs`，完整度没核实）、第 8 节 M1 勾选和第 4 项的说明、第 9 节；`facts/league/README.md` 的状态；`SabberStoneCore.csproj:52-53` 的注释；`CLAUDE.md` 里“还没并进 `CardLoader`”那句。

---

## 做完后的记录（2026-12-09）

**与计划的出入**

- 没有做 `LeagueFacts.IsLeagueCard`。proof 直接从定义文件取联赛卡的 ID，检查“文件里的每一张”，不依赖引擎里另存的一份集合。
- 四个调用点没有各写一遍 `LeagueFacts.Resolve(game, ClassicMatchCatalog.Resolve(game, card))`，而是加了 `Loader/MatchDefinitions.Resolve(game, card)` 作为唯一入口（仓库规矩：同一个检查写在多处时要并成一个）。
- `Cards.Count == 10713 + 413` 换成了按来源数集合的检查：套件会提供经典卡目录的缓存（多 3 张），跑在后面的 proof 还会往注册表里装合成卡（dbfId 为负数），写死总数在这两种情况下都会错。
- Review Focus 第 5 条（遍历整张卡表的 proof 会失败）：实际一个都没失败。失败的是两个源码检查：`ReprintIdentitySourceCheck`（登记进 `Allow`）和 `CoreCouplingSourceCheck`（`CardIdLimit` 1391 到 1394，原因是 `Loader/AssembleCatalog.cs` 里原有的三个字符串成了真的卡牌 ID）。
- 证明“发下来的是哪一版”时第一次挑错了卡：把标签 45 当成费用（其实是 48），挑到的 `EX1_620` 费用没变。改成按标签 48 挑出 `FP1_025` 后通过。引擎的行为一直是对的。

**验证结果**：见 `docs/WILD_LEAGUE_TRACKER.md` 第 2 节。
