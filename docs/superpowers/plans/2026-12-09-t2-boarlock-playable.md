# T2 野猪术可玩 实施计划

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 野猪术牌表 `db69f7397791` 里的 9 张新卡和 2 个衍生能在狂野联赛对局里按当前文本生效，牌表能加载，固定种子的镜像自对弈跑完不抛异常。

**Architecture:** 行为写在 `CardSets/Client/Sets/League/`，一个卡一个文件，按现有 `register(dbfId, id, Configure)` 登记（T1 把这项从 M1 挪过来）。数值变了的旧卡不改注册表里那张，改 `LeagueFacts` 的校正卡，所以开关关着的对局逐字节不变。新卡一有行为就自动进狂野池（T1b 的规则），不需要登记池。不新建放在快照自动发现命名空间里的类型（见全局约束）。

**Tech Stack:** C# (.NET SDK 10.0.402)、Python 3.11、`tests/engine-proof` 的 proof、`solostone-dev` 容器。

**Spec:** `docs/WILD_LEAGUE_TRACKER.md` 第 8 节 M2 前两项、第 10 节 T2、第 3 节的卡表。

> **2026-12-09 调整（仓库删减后）**：上游套件和 `tests/engine-proof` 已删除。下文凡是让跑 `tests/run.py --suite ...`、`--goldens`、`--ai`、`--classic-cards`、`engine-proof` 整套、完整套件、仓库扫描的步骤一律不跑；proof 放 `tests/league/`，断言用 `Proof.Check`，容器里用 `dotnet run -c Release --project tests/league/LeagueProof.csproj -- --<名字>-only`。任务 1、2 已完成。任务 3 起不再走“实现者加评审”的子代理流程，由一个人直接做。任务 6 第 4 步里“补进池的从 1913 张变成 1922 张”仍然要核对。

## Global Constraints

- 不提交任何暴雪文件；卡牌定义只从 `facts/league/source/` 的卡表生成，不手写行。
- `facts/violet-hold-2026-09.json` 和它的 golden 不动。每张卡的校正只按对局生效（`MatchDefinitions.Resolve` 链），不做全局覆盖。
- 新类型不放进 `SnapshotSchema.Namespaces` 列出的命名空间（`Model`、`Config`、`Enums`、`Tasks`、`Tasks.SimpleTasks`、`Enchants`、`Auras`、`Triggers`、`Conditions`、`Kettle`、`Model.*`）：会挪动类型编号，golden 的状态哈希就对不上。新代码一律放 `SabberStoneCore.CardSets.Client.Sets` 或 `SabberStoneCore.Loader`。任务体优先用 `EffectContext.Task(...)`，不新建任务类型。
- 注释用中文，报错和检查信息用英文。
- 每张新卡：`card.Implemented = true; card.ExcludeFromLegacyRandomPools = true;`（和 `DisposableAcolytes.cs` 相同）。
- 宿主机不装 SDK：编译和 proof 都在容器里跑（tracker 第 7 节常用命令）。`engine-proof` 整套约 12 分钟，完整套件约 29 分钟。
- 没有负责人点头不开工（tracker 第 10 节）。

## Review Focus

1. 目标左右两边都没有随从（场上只有它一个）时，多米诺效应只打 2 点伤害，不留下没人回答的选择。→ 任务 5 的 `DominoEffect()`。
2. 手牌比牌库剩的多（疲劳期），芬利只换牌库里有的那几张，不抛异常，牌库和手牌张数守恒。→ 任务 5 的 `Finley()`。
3. 牌库或手牌不足 3 张：看牌只给现有的张数；一张都没有时跳过选择，后续效果照做。→ 任务 4 的 `TooFewCards()`。
4. 弃牌触发的抽牌（炉底燃料、古尔丹之手）在连锁效果里被触发：机翼焊接弃掉炉底燃料时，先抽 2 再结算伤害。→ 任务 3 的 `WingWelding()`。
5. 选择挂起时存快照再读回：读回的对局还挂着同一个选择，回答后照常结算。→ 任务 4 的 `Snapshots()`。

---

### Task 1: 两个衍生进联赛卡牌定义

`CS3_002t`（恶魔暴君 5/5）和 `SW_075t`（锯齿符文剑 15/3）不可收集，不在对手池的牌表里，生成器现在看不到它们。

**Files:**
- Create: `facts/league/tokens.txt`
- Modify: `tools/gen_league_facts.py`（`--ids` 的默认值）
- Generated: `facts/league/wild.json`
- Test: `tests/league-tools/test_gen_league_facts.py`

**Interfaces:**
- Produces: `--ids` 默认读 `facts/league/tokens.txt`（`#` 开头是注释），其余参数不变。

- [ ] **Step 1: 写失败的测试**

```python
class GenLeagueFactsTest(unittest.TestCase):
    def test_default_run_reproduces_committed_files_and_holds_tokens(self):
        out = Path(tempfile.mkdtemp())
        run = subprocess.run([sys.executable, str(ROOT / "tools" / "gen_league_facts.py"),
                              "--out", str(out / "wild.json"), "--patch-out", str(out / "wild-patch.json")],
                             capture_output=True, text=True, check=True)
        for name in ("wild.json", "wild-patch.json"):
            self.assertEqual((out / name).read_bytes(), (ROOT / "facts" / "league" / name).read_bytes(), name)
        ids = {r["id"] for r in json.loads((out / "wild.json").read_text())["overlay"]["cards"]}
        self.assertTrue({"CS3_002t", "SW_075t"} <= ids)
```

`ROOT` 是仓库根（`Path(__file__).resolve().parents[2]`），`sys.executable` 用 `-I` 运行子进程。

- [ ] **Step 2: 确认失败**

Run: `python -I -B -m unittest discover -s tests/league-tools -p "test_gen_league_facts.py"`
Expected: FAIL，断言信息 `{'CS3_002t', 'SW_075t'} <= ids` 不成立。

- [ ] **Step 3: 实现**

`tokens.txt` 两行：`CS3_002t`、`SW_075t`，上面一行注释说明这是有行为的卡用到的衍生。`gen_league_facts.py` 里 `--ids` 的默认值改成 `[source / "tokens.txt"]`。然后运行 `python tools/gen_league_facts.py`：预期 `wild.json` 新增 415 张（原来 413），`wild-patch.json` 仍是 41 张，和原来逐字节相同。

武器的耐久不用管：卡表把耐久放在生命值上，`CardLoader` 在没有 187 时用生命值补（`Loader/CardLoader.cs:104`）。

- [ ] **Step 4: 通过测试**

Run: 同 Step 2，再加 `python -I -B -m unittest discover -s tests/league-tools -p "test_*.py"`
Expected: 全部 PASS。

- [ ] **Step 5: 提交**

```bash
git add facts/league/tokens.txt facts/league/wild.json tools/gen_league_facts.py tests/league-tools/test_gen_league_facts.py
git commit -m "feat: the league card definitions hold the two tokens T2 gives a behaviour; the generator reads them from facts/league/tokens.txt"
```

---

### Task 2: 行为登记的入口，第一张校正卡（黑暗契约）

**Files:**
- Create: `engine/SabberStoneCore/src/CardSets/Client/Sets/League/LeagueCards.cs`
- Create: `engine/SabberStoneCore/src/CardSets/Client/Sets/League/DarkPact.cs`
- Modify: `engine/SabberStoneCore/src/CardSets/Client/EffectModules.cs`（`WildModules.Apply(Register)` 之后一行）
- Create: `tests/engine-proof/LeagueCardsProof.cs`，在 `tests/engine-proof/Program.cs` 的 `LeaguePoolProof.Run();` 后登记
- Modify: `tests/engine-proof/LeagueFactsProof.cs`（第 83 行 `corrected.Power == shipped.Power` 对 `LOOT_017` 不再成立）

**Interfaces:**
- Consumes: `LeagueFacts.TryGetCorrected(string id, out Card card)`（T1）。
- Produces:
  - `internal static class LeagueCards { internal static void Apply(Action<int, string, Action<Card>> register); }`
  - `EffectModules` 里的局部函数 `RegisterId(string id, Action<Card> configure)`：取 id 的校正卡，没有就抛 `InvalidOperationException("League behaviour needs a corrected definition: " + id)`；跑 `configure`；把 id 记进 `EffectModules.LeagueByCardId`（`IReadOnlyCollection<string>`，名字同 `ByDbfId` 的写法）。
  - `LeagueCardsProof` 的帮助函数：`NewGame(bool league, params string[] hand)`（`StartPlayer = 1`、`RandomSeed = 1`、`Shuffle = false`、`Logging = false`、`FormatType = FT_WILD`，两张 30 张的牌表用 `hand` 里的第一张凑，`hand` 放进一号玩家手里，然后 `StartGame()` 和 `MainBegin()` 到一号玩家回合）、`Play(Game, string id, int target = -1)`、`Summon(Game, string id)`（在 `StartGame()` 前放进一号玩家的牌表，开局后用 `game.Process(PlayCardTask…)` 或直接放进战场，写法抄 `Core2026Proof` 的卡牌场景）、`Check(bool, string)`（私有包装，写法同 `LeaguePoolProof`）。

- [ ] **Step 1: 写失败的 proof**

```csharp
[GroupProof("league-cards")]
private static void DarkPact()
{
    foreach (bool league in new[] { true, false })
    {
        var game = NewGame(league, "LOOT_017", "CS2_168");
        var minion = game.Player1.BoardZone[0];           // CS2_168 Murloc Raider, 生命 1
        int health = league ? 24 : 20;                    // 英雄受过 10 点伤，起始 30
        Play(game, "LOOT_017", minion.Id);
        Check(minion.Zone == Zone.GRAVEYARD, "target destroyed");
        Check(game.Player1.Hero.Health == health, league ? "league Dark Pact heals 8" : "ordinary Dark Pact heals 4");
    }
}
```

`LeagueFactsProof` 第 83 行改成：`LOOT_017` 以外的校正卡 `Power` 与注册表那张相同；`LOOT_017` 的 `Power` 不同、`Implemented` 相同。

- [ ] **Step 2: 确认失败**

Run（容器里）：`dotnet run -c Release --project tests/engine-proof/EngineProof.csproj -- --league-cards-only`
Expected: 编译失败（`LeagueCardsProof` 的帮助函数还不存在时先放空类，再看到 FAIL "league Dark Pact heals 8"：实际 20）。

- [ ] **Step 3: 实现**

`DarkPact.Configure(Card)`：`PowerTask = ComplexTask.Create(new DestroyTask(EntityType.TARGET), new HealTask(8, EntityType.HERO))`，`PlayReq` 抄 `LootapaloozaCardsGen.cs:2255` 的三项。`LeagueCards.Apply` 里 `registerId("LOOT_017", DarkPact.Configure)`（`EffectModules.Apply` 把 `Register` 和 `RegisterId` 一起传给 `LeagueCards.Apply`）。`EffectModules.Apply` 里 `Sets.League.LeagueCards.Apply(Register, RegisterId);`。

- [ ] **Step 4: 通过，并确认旧 proof 不变**

Run: `--league-cards-only`、`--league-facts-only`、`--classic-cards` 套件（`python3 tests/run.py --suite classic-cards`）。
Expected: 三个都 PASS，输出里有 `ordinary Dark Pact heals 4`。

- [ ] **Step 5: 提交**

```bash
git add engine/SabberStoneCore/src/CardSets/Client/Sets/League engine/SabberStoneCore/src/CardSets/Client/EffectModules.cs tests/engine-proof/LeagueCardsProof.cs tests/engine-proof/LeagueFactsProof.cs tests/engine-proof/Program.cs
git commit -m "feat: league card behaviours register from Sets/League; a corrected card's behaviour applies only to league games (Dark Pact heals 8)"
```

---

### Task 3: 用现成零件的五张法术

**Files:**
- Create: `Sets/League/RitualOfDoom.cs`、`HandOfGuldan.cs`、`WingWelding.cs`、`FurnaceFuel.cs`、`Cataclysm.cs`
- Modify: `Sets/League/LeagueCards.cs`、`engine/SabberStoneCore/src/Actions/Generic.cs`（抽牌烧牌的分支，约第 136 行）、`TriggerType`、`Triggers/Trigger.cs`、`Model/TriggerManager.cs`（各加一个 case）
- Modify: `tests/engine-proof/LeagueCardsProof.cs`

**Interfaces:**
- Produces: `TriggerType.CARD_DESTROYED`：卡在手牌或牌库里被销毁时触发，目前唯一的来源是抽牌时手牌满烧掉（`Generic.cs` 的 `CardBurned` 旁边）。`DiscardCount(int n)`：弃随机 n 张，走 `DiscardTask` 同一条路（弃牌触发照常触发），放进 `Actions/DiscardRules`（已有就复用，不建第二个）。

- [ ] **Step 1: 写失败的 proof（每张卡一节）**

| 节 | 布置 | 断言 |
|---|---|---|
| `RitualOfDoom()` | 友方 5 个随从，手里 `Story_09_RitualofDoom` | 打出指定目标后：目标进墓地，场上 5 个随从，其中一个是 `CS3_002t`，攻击 5 生命 5；友方 4 个时打出后场上 3 个，没有 `CS3_002t` |
| `HandOfGuldan()` | 手牌 1 张以外的 `BT_300` 加 3 张别的，牌库 5 张 | 打出后手牌 3 张（抽 3）；另一局用 `DiscardCount(1)` 弃掉它，手牌 3 张 |
| `WingWelding()` | 手牌 `TTN_463`、`WW_441`（3 费）、`CS2_029`（1 费），双方各一个 2/3 随从 | 打出后：炉底燃料进墓地，手牌 2 张（抽 2），双方随从都受 3 点伤（剩 0 血）；手里只有自己时打出，随从不掉血 |
| `FurnaceFuel()` | 牌库顶是 `WW_441` | 打出（牌库 4 张）：手牌 2 张；弃掉：手牌 2 张；手牌 8 张时抽到它：它进墓地，触发的抽 2 让手牌变成 10 张 |
| `Cataclysm()` | 联赛对局，手牌 4 张，双方各 2 个随从 | 场上 0 个随从，手牌 2 张（`LOOT_417`）；`BOT_568` 打出后手牌 3 张，回合结束时 0 张 |

- [ ] **Step 2: 确认失败**

Run: `--league-cards-only`
Expected: FAIL（卡没有行为，`Play` 抛异常或断言不成立）。

- [ ] **Step 3: 实现**

- 末日仪式：`DestroyTask(TARGET)`，之后 `EffectContext.Task` 里数友方随从（被消灭的那个已经离场，所以条件是“打出前 ≥ 5”：在任务开头先记下 `ctx.Controller.BoardZone.Count`），满足就 `ctx.Summon("CS3_002t")`。`CS3_002t` 用 `register(AssetId, "CS3_002t", card => card.Implemented = true)`。
- 古尔丹之手：`PowerTask = new DrawTask(3)`；`Trigger = new Trigger(TriggerType.DISCARD) { TriggerActivation = HAND, TriggerSource = SELF, SingleTask = new DrawTask(3) }`。
- 机翼焊接：`DiscardCount` 的变体，只弃费用最高的随机一张（当前费用），记下费用 n，再对全体随从造成 n 点伤害；手里没有别的牌时 n = 0。
- 炉底燃料：`PowerTask` 抽 2；`DISCARD` 触发（手牌区激活）抽 2；`CARD_DESTROYED` 触发（手牌区激活）抽 2。
- 灾祸（校正卡）：`DestroyTask(ALLMINIONS)`，`DiscardCount(2)`。`RegisterId("LOOT_417", …)`。
- 灵魂档案：上游脚本已经是临时的（`BoomsdayCardsGen.cs:2198`），只补 proof，不改行为。

- [ ] **Step 4: 通过**

Run: `--league-cards-only`、`--goldens` 套件（`python3 tests/run.py --suite goldens`；动了抽牌路径，必须跑）。
Expected: 两个 PASS。

- [ ] **Step 5: 提交**

```bash
git add engine/SabberStoneCore/src tests/engine-proof/LeagueCardsProof.cs
git commit -m "feat: Ritual of Doom, Hand of Gul'dan, Wing Welding, Furnace Fuel and league Cataclysm; cards burnt while drawing fire a destroyed trigger"
```

---

### Task 4: 在指定的几张牌里选一张（Fracking、粘液虚空之室）

两张卡都要求“看现有的几张牌，选一张”，选中的必须是**原来那个实体**（炉底燃料被选中弃掉要触发它的效果），不能是新实体。

**Files:**
- Create: `Sets/League/Fracking.cs`、`ChamberOfViscidus.cs`、`Sets/League/LeagueChoices.cs`
- Modify: `Sets/League/LeagueCards.cs`、`tests/engine-proof/LeagueCardsProof.cs`

**Interfaces:**
- Produces: `internal static class LeagueChoices { internal static bool PickExisting(EffectContext ctx, IReadOnlyList<IPlayable> offers, Action<IPlayable> chosen); }`：用 `Generic.CreateChoiceCards` 的现有实体那条路（`DiscoverTask` 里 `DECK_MINION` 的做法），不足 3 张就给现有的张数，`offers` 为空就返回 `false` 什么都不做。

- [ ] **Step 1: 写失败的 proof**

| 节 | 布置 | 断言 |
|---|---|---|
| `Fracking()` | 牌库底 3 张是 `CS2_168`、`CS2_120`、`CS2_121`，手牌 0 张 | 选择出现，3 个选项就是这 3 张；回答选 `CS2_120` 后手牌 1 张且是 `CS2_120`，牌库少 3 张，另外两张进墓地 |
| `ChamberOfViscidus()` | 手牌 4 张，其中一张是 `WW_441` | 选择出现，选项 3 张、都来自手牌；回答选 `WW_441` 后它进墓地、手牌 4 张（弃 1 抽 2）；地标冷却 1 回合；手牌 0 张时激活：没有选择，手牌 2 张 |
| `TooFewCards()` | 牌库 1 张时 Fracking；手牌 2 张时地标 | 选项分别是 1 张和 2 张，其余效果照做 |
| `Snapshots()` | Fracking 的选择挂起时存快照、读回 | 读回后 `GetPendingDecisions()` 还有同一个控制者的选择，回答后手牌是选中的那张 |

- [ ] **Step 2: 确认失败**

Run: `--league-cards-only`。Expected: FAIL。

- [ ] **Step 3: 实现**

Fracking：`offers` 是牌库下标 0 到 2（下标 0 是最底下），选中后 `DeckZone.Draw(选中实体)`，其余 `MoveToGraveYard`。粘液虚空之室：`ctx.SampleDistinct(hand, 3)`，选中后按 `DiscardTask` 的路弃掉，再 `ctx.Draw(2)`；`LocationActivation { Target = LocationTargetKind.None, Task = … }`，冷却标签照 `facts/league/wild.json` 里这张卡的标签。

- [ ] **Step 4: 通过**

Run: `--league-cards-only`、`--ai` 套件（对手 AI 不能看见隐藏信息：`python3 tests/run.py --suite ai`）。
Expected: PASS。

- [ ] **Step 5: 提交**

```bash
git add engine/SabberStoneCore/src/CardSets/Client/Sets/League tests/engine-proof/LeagueCardsProof.cs
git commit -m "feat: Fracking and Chamber of Viscidus choose among existing cards through LeagueChoices.PickExisting"
```

---

### Task 5: 芬利和 Domino

**Files:**
- Create: `Sets/League/SirFinleySeaGuide.cs`、`DominoEffect.cs`
- Modify: `Sets/League/LeagueCards.cs`、`LeagueChoices.cs`、`tests/engine-proof/LeagueCardsProof.cs`

**Interfaces:**
- Produces: `LeagueChoices.PickDirection(EffectContext ctx, IPlayable first, IPlayable second, Action<IPlayable> chosen)`：`second` 可为空，只有一个方向时直接选它、不弹选择。

- [ ] **Step 1: 写失败的 proof**

| 节 | 布置 | 断言 |
|---|---|---|
| `Finley()` | 手牌 `CS2_168`、`CS2_120`（从左到右），牌库底两张 `CS2_121`（最底）、`CS2_122`，牌库共 5 张 | 手牌是 `CS2_122`、`CS2_121`（从左到右）；牌库 5 张，最底是 `CS2_120`，它上面是 `CS2_168`；手牌 4 张、牌库 2 张时：换 2 张，手牌 2 张、牌库 4 张；战吼前后两张牌库张数之和等于 6 |
| `DominoEffect()` | 友方从左到右 5 个 8 血随从，打中间那个，选右 | 伤害从左到右是 0、0、2、3、4；选左是 4、3、2、0、0；场上只有 1 个随从时它受 2 点伤，`GetPendingDecisions()` 为空 |

- [ ] **Step 2: 确认失败**

Run: `--league-cards-only`。Expected: FAIL。

- [ ] **Step 3: 实现**

芬利：n = 手牌和牌库张数较小的那个；牌库从底往上 n 张进手牌，保持实体不变，牌库最底那张进手牌最右边；原来的手牌放进牌库底部，手牌最右边那张（最后抽到的）在最底。多米诺效应：目标受 2 点，`PickDirection` 选左邻或右邻，受 3 点，沿该方向每个随从各加 1 点，直到场边。随从死亡在整条链结束后统一结算（用引擎现有的延迟死亡结算，不逐个 `Destroy`）。

- [ ] **Step 4: 通过**

Run: `--league-cards-only`、`--ai` 套件。Expected: PASS。

- [ ] **Step 5: 提交**

```bash
git add engine/SabberStoneCore/src/CardSets/Client/Sets/League tests/engine-proof/LeagueCardsProof.cs
git commit -m "feat: Sir Finley, Sea Guide and Domino Effect"
```

---

### Task 6: 埃尔文野猪和锯齿符文剑

**口径（负责人 2026-12-09）：** 野猪的计数只算自己一方的，对面死掉的不算。

**Files:**
- Create: `Sets/League/ElwynnBoar.cs`、`SwordOfAThousandTruths.cs`
- Modify: `Sets/League/LeagueCards.cs`、`tests/engine-proof/LeagueCardsProof.cs`

**Interfaces:**
- Produces: 计数用 `QuestRules.AddPlayerEffect(controller, source, "SW_075e")` / `ctx.PlayerEffectStacks("SW_075e")`，按控制者各记各的，不加共用的计数。

- [ ] **Step 1: 写失败的 proof**

| 节 | 布置 | 断言 |
|---|---|---|
| `ElwynnBoar()` | 友方场上 10 个 `SW_075` | 前 9 个死掉后没有武器；第 10 个死掉后一号玩家装备 `SW_075t`，攻击 15、耐久 3 |
| `Sword()` | 装备 `SW_075t`，对面 7 个法力水晶 | 英雄攻击一次后对面 `BaseMana` 是 0、`RemainingMana` 是 0；没有攻击时不触发 |
| `BoarClone()` | 9 个野猪已死，`CloneForSimulation` 后在克隆里再死一个 | 克隆里有武器，原对局里没有 |
| `BoarOpponent()` | 对面场上 10 个 `SW_075` 全部死掉，自己一个没死 | 自己没有武器；对面也没有（它的亡语看它自己的计数，它有 10 个，所以对面有武器，自己没有） |

- [ ] **Step 2: 确认失败**

Run: `--league-cards-only`。Expected: FAIL。

- [ ] **Step 3: 实现**

野猪：`TriggerType.DEATH`、来源自己，任务给计数加 1；亡语里计数 ≥ 10 就 `ctx.RunLegacy(new WeaponTask("SW_075t"))`（引擎里装备武器用的是别的任务就用那个，不新建）。剑：`TriggerType.AFTER_ATTACK`、来源装备者，任务 `new ManaCrystalEmptyTask(对面.BaseMana, opponent: true)`。`register(AssetId, "SW_075t", SwordOfAThousandTruths.Configure)`。

- [ ] **Step 4: 通过**

Run: `--league-cards-only`、`--engine-proof` 整套（新卡进池了，遍历每张卡的 proof 都在里面）、`--cards`、`--parallel-groups` 套件。
Expected: 全部 PASS；`league-pool` 那行仍是 `1139 standard members`，补进池的从 1913 张变成 1922 张（9 张新卡有了行为；两个衍生不可收集，不进池）。数字对不上就停下来查原因，不改断言去凑。

- [ ] **Step 5: 提交**

```bash
git add engine/SabberStoneCore/src/CardSets/Client/Sets/League tests/engine-proof/LeagueCardsProof.cs
git commit -m "feat: Elwynn Boar and Sword of a Thousand Truths"
```

---

### Task 7: 牌表加载、镜像自对弈、整体验证、文档

**Files:**
- Modify: `tests/engine-proof/LeagueCardsProof.cs`
- Modify: `docs/WILD_LEAGUE_TRACKER.md`（第 2 节、第 8 节 M1 第 4 项和 M2 前两项、第 9 节、第 10 节）、`facts/league/README.md`（状态：哪几张有行为）、`CLAUDE.md`（行为登记那句）

**Interfaces:**
- Consumes: `plugin/BotDriver.cs` 的 `BotDriver.Decide(game, botId, DeckStyle.Value, …)`、`plugin/Npc/World/AutoDeckPlan.cs` 的 `AutoDeckPlan.Derive(NpcDeckEntry)`，循环的写法抄 `tests/engine-proof/DungeonRunBossAiProof.cs:135–205`（挂起的选择用 `GetPendingDecisions` / `TryAnswer` 回答）。

- [ ] **Step 1: 写失败的 proof**

- `DeckLoads()`：读 `data/league/wild-meta-2026-12.json` 里 `deck_id` 为 `db69f7397791` 的牌表（定位仓库根的写法同 `LeagueFactsProof`），对 30 张里的每一个 ID：`Cards.FromId` 不为空、`Implemented`、费用等于牌表的 `cost`；用这份牌表开一局联赛对局，`StartGame()` 后两边各 30 张牌表记录一致、`game.WildLeague` 为真。
- `MirrorSelfPlay()`：种子 1 到 100，双方都用这份牌表，`BotDriver.Decide` 走完每一局；断言每局都结束（`game.State == State.COMPLETE`）、没有异常、没有一局超过 200 个回合。先用种子 1 到 10 量时间：超过 10 分钟就把这一节挪成单独的 `--league-selfplay-only`，不进默认流程。

- [ ] **Step 2: 确认失败**

Run: `--league-cards-only`。Expected: FAIL（现在有 9 张 `Implemented == false`）。

- [ ] **Step 3: 实现**

proof 本身就是交付物；跑出来的卡牌错误回到对应的任务修，不在这一节里绕开。

- [ ] **Step 4: 整体验证（一次做完）**

Run: 容器里 `python3 tests/run.py`（约 29 分钟，后台跑，不阻塞），另在干净副本里跑仓库扫描（tracker 第 7 节）。
Expected: 48 个套件里 39 个通过、9 个需要客户端而跳过、0 个失败；扫描 0 命中。

- [ ] **Step 5: 文档、提交**

tracker 第 2 节写验证结果和已知局限（“被销毁”只接了抽牌烧牌这一种；`BOT_568` 上游已是对的，只补了 proof；野猪计数的口径）。提交：

```bash
git add tests/engine-proof/LeagueCardsProof.cs docs/WILD_LEAGUE_TRACKER.md facts/league/README.md CLAUDE.md docs/superpowers/plans/2026-12-09-t2-boarlock-playable.md
git commit -m "test: the Boarlock deck list loads and plays 100 fixed-seed mirror games; tracker records T2"
```

---

## 预算

- 每个任务：编译加 `--league-cards-only` 的循环最多 10 轮；超了停下来报告，不硬凑。
- 整套 `engine-proof` 只在任务 6 和任务 7 各跑一次；完整套件只在任务 7 跑一次。
- 自对弈先用 10 局量时间，总量超过 10 分钟就拆出去（任务 7 的写法）。

## 已定的口径（负责人 2026-12-09）

1. 野猪计数只算自己一方的（任务 6）。
2. 芬利换牌：手牌最后抽到的那张（最右边）放到牌库最底。牌库进手牌的方向是我的推论，没有问过：牌库最底那张进手牌最右边。
3. 多米诺效应沿选定方向每个随从各吃一次，伤害逐个加 1，整条链结束后统一结算死亡（任务 5）。
4. 炉底燃料的“被销毁”只包括抽牌时烧掉；被别的卡牌效果销毁的情况引擎没有统一入口，先不接（任务 3，记进已知局限）。
