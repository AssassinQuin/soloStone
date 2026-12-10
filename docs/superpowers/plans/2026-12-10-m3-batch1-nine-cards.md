# M3 第一批：九张有定义没行为的卡 实施计划

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:executing-plans to implement this plan task-by-task（负责人 2026-12-09 裁定：一人直接做，不走子代理实现者加评审）。Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 对手池里 9 张「有定义、没行为」的卡在引擎里有正确行为，覆盖量具复测「有定义没行为」从 9 降到 0，全套联赛 proof 0 失败。

**Architecture:** 行为写在 `CardSets/Client/Sets/<扩展包>/`（新式目录，照 `Sets/League/` 和 `Sets/ULDUM/ZephrysTheGreat.cs` 的样子，一卡一文件 `internal static void Configure(Card card)`），经两个新模块类（`Sets/DRG/DragonsCards`、`Sets/ULDUM/UldumCards`）在 `EffectModules.Apply` 里用现有本地函数 `Register(dbfId, id, Configure)` 登记（照 `Sets.Legacy.LegacyWildCards.Apply(Register)` 的接线）。这些是注册表里的基础卡，不是联赛校正卡，不走 `Sets/League/`。两张 token（`DRG_071t`、`ULD_286t`）定义都在，`DRG_071t` 是白板只需 `Implemented = true`，`ULD_286t` 的「抽到时施放」走 Power 的 `TopdeckTask` 槽位。

**Tech Stack:** C#（.NET SDK 10.0.402，警告当错误）、`tests/league/` 的 proof（`Proof.Check`）、覆盖量具（`tools/league/coverage/`）、`solostone-dev` 容器。

**Spec:** `docs/WILD_LEAGUE_TRACKER.md` 第 8 节 M3 第一条、第 5 节「引擎里写卡的做法」、`facts/league/source/cards.en.json` 的卡表（数值以此为准）。

## Global Constraints

- 注释用中文，报错和检查信息用英文。
- 新类型不放进 `SnapshotSchema.Namespaces` 列出的命名空间（会挪动类型编号，golden 状态哈希对不上）。新代码一律放 `SabberStoneCore.CardSets.Client.Sets`；任务体优先用现有积木（`DamageTask`、`SummonTask`、`Generic.ShuffleIntoDeck`、`Generic.DestroyCardsBlock` 等），不新建任务类型；必须新建 `CustomTask` 时照 Finley/Domino 的配方键做法进快照注册表。
- 每张卡开工前先对数：`Cards.FromId("<ID>")` 的费用/攻血/种族与 `facts/league/source/cards.en.json` 一致；不一致就停，写进 tracker 第 9 节等裁决，不静默用任何一边。
- proof 放 `tests/league/`，一卡一个文件照 `LeagueElwynnBoarProof.cs` 的写法：`[GroupProof("<短横线名>")] internal static void Run()`，断言用 `Proof.Check(条件, 说明)`。
- 宿主机不装 SDK：编译和 proof 都在容器里跑（tracker 第 7 节常用命令表）；下文命令在容器里原样执行。
- 不改 proof 的期望值让它通过；期望变了先查为什么。
- 提交在 `main` 上直接做，消息风格 `<type>: <change>; <change>`。
- 每张卡完成时：`card.Implemented = true;`（基础卡不设 `ExcludeFromLegacyRandomPools`，它们本来就该进随机池；`DRG_071t`、`ULD_286t` 两个 token 照 `ElwynnBoar` 的 token 登记写 `ExcludeFromLegacyRandomPools = true`）。

## Review Focus

1. Sky Raider 给的随机海盗必须是可收集卡，不能混进不可收集 token。→ 任务 1 的 `SkyRaider()`。
2. Parachute Brigand 不在手牌（在场、牌库、坟场）时不触发；打出它自己不触发。→ 任务 2 的 `ParachuteBrigand()`。
3. Stickyfinger 对面没武器：战吼空过不抛异常；偷走后是同一个实体、耐久保留。→ 任务 4 的 `Stickyfinger()`。
4. Dark Skies 结算时手牌 0 张打 0 次；Plague of Flames 己方空场时不杀任何敌方随从。→ 任务 7 的两个 proof。
5. Shadow of Death 被烧牌（抽牌时手牌满）时「抽到时施放」也要结算；目标在抽到前死亡/变形，召唤的是当时的冻结定义。→ 任务 8 的 `ShadowOfDeath()`。

---

### Task 1: Sky Raider（DRG_024，随机海盗入手）+ 建 Sets/DRG 模块接线

**Files:**
- Create: `engine/SabberStoneCore/src/CardSets/Client/Sets/DRG/DragonsCards.cs`（模块类）
- Create: `engine/SabberStoneCore/src/CardSets/Client/Sets/DRG/SkyRaider.cs`
- Modify: `engine/SabberStoneCore/src/CardSets/Client/EffectModules.cs`（加一行 `Sets.DRG.DragonsCards.Apply(Register);`，放在 `Sets.Legacy.LegacyWildCards.Apply(Register);` 旁边）
- Test: `tests/league/LeagueSkyRaiderProof.cs`

**Interfaces:**
- Produces: `internal static class DragonsCards { internal static void Apply(Action<int, string, Action<Card>> register) }`，后续 DRG 任务往它的 `Apply` 里加 `register` 行。`SkyRaider.DbfId = 55005`。

- [ ] **Step 1: 写失败的 proof**

`[GroupProof("sky-raider")]`：固定种子的对局里打出 Sky Raider，`Proof.Check(手牌里有一张打出前不存在的新牌 && 新牌.Race == Race.PIRATE && 新牌.CardType == MINION && 新牌可收集, "...")`（打出自己耗一张、入手一张，手牌张数不变）；再检查卡面数值 `Proof.Check(cost==1 && atk==1 && hp==2, ...)`。

- [ ] **Step 2: 确认失败**

Run: `dotnet run -c Release --project tests/league/LeagueProof.csproj -- --sky-raider-only`
Expected: FAIL（Sky Raider 没行为，打出后手牌不变）。

- [ ] **Step 3: 实现**

`Configure`：对数后 `card.Implemented = true; card.Power = new Power { PowerTask = new RandomCardTask(...) }`——构造参数看 `Tasks/SimpleTasks/RandomCardTask.cs` 现有的种族/类型过滤重载，选「随机一张海盗随从加入手牌」那个。

- [ ] **Step 4: 通过**

Run: 同 Step 2。Expected: PASS。

- [ ] **Step 5: 提交**

`git add` 上述文件；`git commit -m "feat: Sky Raider adds a random Pirate to hand; Sets/DRG module wiring"`

### Task 2: Parachute Brigand（DRG_056，打出海盗后从手牌召唤）

**Files:**
- Create: `engine/SabberStoneCore/src/CardSets/Client/Sets/DRG/ParachuteBrigand.cs`
- Modify: `Sets/DRG/DragonsCards.cs`（加 register 行，DbfId = 55401）
- Test: `tests/league/LeagueParachuteBrigandProof.cs`

**Interfaces:**
- Consumes: Task 1 的 `DragonsCards.Apply`。
- Produces: `ParachuteBrigand.DbfId = 55401`。

- [ ] **Step 1: 写失败的 proof**

`[GroupProof("parachute-brigand")]`：Brigand 在手，打出另一张海盗 → `Proof.Check(场上多一个 Brigand 实体 && 手牌里没有它, ...)`；Brigand 在手、打出非海盗 → 不触发；Brigand 不在手（先打掉）再打出海盗 → 不触发。

- [ ] **Step 2: 确认失败**

Run: `--parachute-brigand-only`。Expected: FAIL。

- [ ] **Step 3: 实现**

照 Patches（`GangsCardsGen.cs` 搜 `CFM_637`）的触发器形状：`new Trigger(TriggerType.PLAY_MINION) { TriggerActivation = TriggerActivation.HAND, TriggerSource = TriggerSource.FRIENDLY, Condition = SelfCondition.IsRace(Race.PIRATE), SingleTask = ... }`，SingleTask 把自己实体从手牌移上场（Patches 的 `SpecificTask.PatchesThePirate` 是从牌库的版本，看它的内部写法换成手牌区）。

- [ ] **Step 4: 通过** → Run 同上，PASS。
- [ ] **Step 5: 提交** → `feat: Parachute Brigand summons itself from hand after you play a Pirate`

### Task 3: Bad Luck Albatross（DRG_071 + 白板 token DRG_071t）

**Files:**
- Create: `engine/SabberStoneCore/src/CardSets/Client/Sets/DRG/BadLuckAlbatross.cs`
- Modify: `Sets/DRG/DragonsCards.cs`（两行：`register(55421, "DRG_071", BadLuckAlbatross.Configure)`、`register(55437, "DRG_071t", card => { card.Implemented = true; card.ExcludeFromLegacyRandomPools = true; })`）
- Test: `tests/league/LeagueAlbatrossProof.cs`

- [ ] **Step 1: 写失败的 proof**

`[GroupProof("albatross")]`：自己场上的 Albatross 死掉 → `Proof.Check(对面牌库张数 +2 && 两张都是 DRG_071t 且 1/1, ...)`；自己牌库张数不变。

- [ ] **Step 2: 确认失败** → Run: `--albatross-only`。FAIL。
- [ ] **Step 3: 实现**

`Power.DeathrattleTask`：两次把新建的 `DRG_071t` 实体洗进**对面**牌库——`Generic.ShuffleIntoDeck(opponent, source, 实体)`（签名看 `Actions/Copy.cs:256` 附近的调用）；token 实体的创建照引擎现有「洗牌进牌库」卡的写法。token 类里写死 1/1 白板，无行为。
- [ ] **Step 4: 通过** → PASS。
- [ ] **Step 5: 提交** → `feat: Bad Luck Albatross shuffles two Albatross into the opponent's deck`

### Task 4: Kobold Stickyfinger（DRG_082，偷武器）

**Files:**
- Create: `engine/SabberStoneCore/src/CardSets/Client/Sets/DRG/KoboldStickyfinger.cs`
- Modify: `Sets/DRG/DragonsCards.cs`（DbfId = 55432）
- Test: `tests/league/LeagueStickyfingerProof.cs`

- [ ] **Step 1: 写失败的 proof**

`[GroupProof("stickyfinger")]`：对面英雄装着耐久 N 的武器，打出 Stickyfinger → `Proof.Check(自己英雄武器 == 原来那个实体 && 耐久还是 N && 对面英雄武器位空, ...)`；对面没武器时打出 → 空过，不抛异常，随从照常上场。
- [ ] **Step 2: 确认失败** → `--stickyfinger-only`。FAIL。
- [ ] **Step 3: 实现**

战吼：`opponent.Hero.Weapon` 非空时把该武器实体移装给自己英雄（先读 `Model/Entities/Hero.cs` 的武器槽位赋值路径；保持同一实体和耐久，不新建）。没有现成积木就写最小 `CustomTask`（进快照注册表，配方键 `league/drg-082-stickyfinger/v1` 风格——这是基础卡，键前缀照 Finley/Domino 已有的键名惯例起）。
- [ ] **Step 4: 通过** → PASS。
- [ ] **Step 5: 提交** → `feat: Kobold Stickyfinger steals the opponent's weapon`

### Task 5: Dinotamer Brann（ULD_156，高地召唤 King Krush）+ 建 Sets/ULDUM 模块接线

**Files:**
- Create: `engine/SabberStoneCore/src/CardSets/Client/Sets/ULDUM/UldumCards.cs`（模块类，形状照 Task 1 的 `DragonsCards`）
- Create: `engine/SabberStoneCore/src/CardSets/Client/Sets/ULDUM/DinotamerBrann.cs`
- Modify: `EffectModules.cs`（加 `Sets.ULDUM.UldumCards.Apply(Register);`）
- Test: `tests/league/LeagueDinotamerBrannProof.cs`

- [ ] **Step 1: 写失败的 proof**

`[GroupProof("dinotamer-brann")]`：牌库无重复时打出 → `Proof.Check(场上多一个 EX1_543 King Krush 8/8 冲锋, ...)`；牌库有重复时打出 → 不召唤。
- [ ] **Step 2: 确认失败** → `--dinotamer-brann-only`。FAIL。
- [ ] **Step 3: 实现**

战吼条件「牌库无重复」复用 LoeCardsGen 里 Reno 一族现成的判断（搜 `HasNoDuplicates` / `LOE_011`）；满足时 `SummonTask` 召唤 `EX1_543`（经典卡，已实现）。
- [ ] **Step 4: 通过** → PASS。
- [ ] **Step 5: 提交** → `feat: Dinotamer Brann summons King Krush in no-duplicate decks; Sets/ULDUM module wiring`

### Task 6: Ancient Mysteries（ULD_726，抽奥秘并置 0 费）

**Files:**
- Create: `engine/SabberStoneCore/src/CardSets/Client/Sets/ULDUM/AncientMysteries.cs`
- Modify: `Sets/ULDUM/UldumCards.cs`（DbfId = 54772）
- Test: `tests/league/LeagueAncientMysteriesProof.cs`

- [ ] **Step 1: 写失败的 proof**

`[GroupProof("ancient-mysteries")]`：牌库里放一张奥秘（非牌库顶）打出 → `Proof.Check(手牌多那张奥秘 && 它当前费用 == 0, ...)`；牌库里没奥秘时打出 → 手牌不变，不抛异常。
- [ ] **Step 2: 确认失败** → `--ancient-mysteries-only`。FAIL。
- [ ] **Step 3: 实现**

`PowerTask`：从牌库找第一张 `CardType.SECRET`（引擎里奥秘的判定看现有奥秘卡的判定方式），`Generic.Draw(controller, 那张实体)`（Fracking 同款），再给它挂「费用变 0」的附魔——减费写法照 Far Sight（`Expert1CardsGen.cs` 搜 `EX1_050`），数值是「置 0」不是「减固定值」，看引擎现有 `costs (0)` 类附魔怎么表达。
- [ ] **Step 4: 通过** → PASS。
- [ ] **Step 5: 提交** → `feat: Ancient Mysteries draws a Secret and sets its cost to zero`

### Task 7: Dark Skies（DRG_204）和 Plague of Flames（ULD_717）

**Files:**
- Create: `Sets/DRG/DarkSkies.cs`、`Sets/ULDUM/PlagueOfFlames.cs`
- Modify: 两个模块类各加一行（54891、54429）
- Test: `tests/league/LeagueDarkSkiesProof.cs`、`tests/league/LeaguePlagueOfFlamesProof.cs`

- [ ] **Step 1: 写失败的 proof**

`[GroupProof("dark-skies")]`：手牌 3 张（打出后）+ 双方场上有随从 → `Proof.Check(随机伤害总共打了 3 次、每次 1 点、目标都是随从, ...)`；手牌打空后打出 → 打 0 次。
`[GroupProof("plague-of-flames")]`：己方 2 个、敌方 3 个随从 → `Proof.Check(己方全灭 && 敌方恰好死 2 个, ...)`；己方空场 → 敌方一个都不死。
- [ ] **Step 2: 确认失败** → 两个 `--only` 都 FAIL。
- [ ] **Step 3: 实现**

Dark Skies：结算时数手牌（此牌已离手）N 次「对随机随从打 1」，随机重复伤害照 Avenging Wrath（`Expert1CardsGen.cs` 搜 `EX1_387`）的写法。Plague of Flames：先记 `K = 己方随从数`，`Generic.DestroyCardsBlock` 一次销毁己方全部，再随机选 K 个敌方随从一次销毁。
- [ ] **Step 4: 通过** → 两个都 PASS。
- [ ] **Step 5: 提交** → `feat: Dark Skies and Plague of Flames`

### Task 8: Shadow of Death（ULD_286 + token ULD_286t）——本批风险最高，最后做

**Files:**
- Create: `Sets/ULDUM/ShadowOfDeath.cs`（含 token 行为）
- Modify: `Sets/ULDUM/UldumCards.cs`（两行：54016、54017）
- Test: `tests/league/LeagueShadowOfDeathProof.cs`

**Interfaces:**
- Produces: 洗进牌库的每个 `ULD_286t` 实体带 `GameTag.TAG_SCRIPT_DATA_NUM_1 = 被选随从的实体 Id`；token 的 `TopdeckTask` 是进快照注册表的 `CustomTask`（配方键 `league/uld-286-shadow/v1` 风格，照 DominoEffect 的键注册做法）。

- [ ] **Step 1: 写失败的 proof**

`[GroupProof("shadow-of-death")]`：打出 Shadow of Death 选场上随从 X → `Proof.Check(牌库 +3 张 ULD_286t, ...)`；抽到一张 Shadow → `Proof.Check(场上召唤出 X 的一份副本 && 那张 Shadow 离开牌库消耗掉, ...)`；X 在抽到前已死 → 召唤的是 X 死亡时的冻结定义（`HistoryDefinition`，照 `ElwynnBoar.BoarDeaths` 里 `Definition.ReadDefinition()` 的用法）；手牌满时抽到（烧牌路径）→ 照样施放（先查明引擎烧牌路径走不走 `TopdeckTask`，结果写进 proof 注释；不走就停，记 tracker 第 9 节等裁决）。
- [ ] **Step 2: 确认失败** → `--shadow-of-death-only`。FAIL。
- [ ] **Step 3: 实现**

`PowerTask`（目标 = 被选随从）：建 3 个 `ULD_286t` 实体，每个写上 tag，`Generic.ShuffleIntoDeck` 洗进自己牌库。token 的 `TopdeckTask`：读自己的 tag 拿实体 Id → 从 `HistoryFacts` 取冻结定义 → 召唤副本。卡死在快照注册或 per-instance tag 上就停，把具体障碍写进 tracker 第 9 节，不擅自换方案。
- [ ] **Step 4: 通过** → PASS。
- [ ] **Step 5: 提交** → `feat: Shadow of Death shuffles Shadows that summon a copy when drawn`

### Task 9: 全量验证与收尾

- [ ] **Step 1: 全部 proof**

Run: `dotnet run -c Release --project tests/league/LeagueProof.csproj`
Expected: 全部 PASS（含旧的），0 异常退出。
- [ ] **Step 2: 覆盖量具复测**

Run: tracker 第 7 节的 cardcov + analyze 两步（对 `data/league/wild-meta-2026-12.json`）。
Expected: 「有定义没行为」从 9 变 0（副牌组里的 `DRG_082`、`ULD_156` 一起消掉）。
- [ ] **Step 3: tracker 更新**

第 2 节记本批结果；第 8 节 M3 第一条勾掉、状态注记「第一批完成（2026-12-10）」。
- [ ] **Step 4: 提交** → `chore: M3 batch one done, coverage tool re-run; tracker updated`
