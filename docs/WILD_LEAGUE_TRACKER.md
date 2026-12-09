# 狂野联赛 / 野猪术军师：任务跟踪与交接

> 这是整个工作的唯一进度记录。换机器、换会话都从这里接手，每次收工先更新第 2 节“现状”，再提交推送。
> 本文件只写换一台机器也成立的内容，不带任何本机路径。最后更新：2026-12-09。

## 0. 接手须知

**范围（负责人 2026-12-09 定）**

- 所有修改、脚本、数据、训练和执行都在本仓库里做。
- 不修改另一个 Python 机器人工程（卡表和抓取脚本最初来自它）。它的成熟脚本已经迁进来，以后只读参考。
- 负责人没有明确说“开始”之前，不要执行第 8 节的任务。可以读、核对、提问。

**新机器上手**

1. `git clone https://github.com/AssassinQuin/soloStone.git`，进入目录，确认 `git log` 里能看到本文件。
2. .NET SDK：`global.json` 锁定 10.0.402，并且不许换到别的版本，所以必须装同版本；`dotnet --version` 要报 10.0.402。
3. Python 3.11，再装 `pip install -r tools/league/requirements.txt`（只有 `hearthstone` 一个依赖）。
4. 自检：`python -I -B -m unittest discover -s tests/league-tools -p "test_*.py"`，应报 `Ran 23 tests ... OK`。
5. 读本文件，再读根目录 `AGENTS.md`。上游的规矩继续有效，只有分支例外：本仓库直接在 `main` 上做。

**远程与同步**

- `origin` 是本仓库（GitHub 上 `AssassinQuin/soloStone`，公开）；`upstream` 是上游 `KeyStarr/SoloStone`，只读，用来同步上游的修复。
- 多机器同步只有一个机制：提交并推送到 `origin main`。没推送的改动等于没有保存。
- 提交格式沿用上游的 `<type>: <change>; <change>`。不提交暴雪客户端文件、凭据、个人路径和机器名。真实对局日志里有玩家名，永远不入库。

**常用命令**（都在仓库根目录执行）

| 做什么 | 命令 |
|---|---|
| 引擎编译（Release，警告当错误） | `dotnet build engine/SabberStoneCore/SabberStoneCore.csproj -c Release` |
| 联赛工具的单测 | `python -I -B -m unittest discover -s tests/league-tools -p "test_*.py"` |
| 生成联赛卡牌定义 | `python tools/gen_league_facts.py` |
| 刷新卡表（联网） | `python tools/league/fetch_cards.py` |
| 重建对手池（联网，抓 HSMonk） | `python tools/league/fetch_pool.py` |
| 上游全量测试（约 45 分钟） | `python tests/run.py --ci` |
| 上游单个 proof | `dotnet run -c Release --project tests/engine-proof/EngineProof.csproj -- --<名字>-only` |
| 推送前的仓库扫描 | `python tools/release_scan.py --source . --skip-git --allow-no-private-config --strict --trust-public-rules --public-rules tools/release_scan.public.json` |

编译出来的 net10 程序如果直接运行报缺运行库，改用 `dotnet <路径>.dll` 运行。

## 1. 目标与已定方案

**目标**：给狂野「野猪术」做起手留牌建议和每回合出牌建议。训练数据来自模拟器里的多卡组对抗自对弈。先在对话或命令行里交付，再接悬浮窗。训练一次练到位，占机档位在开跑时由负责人选。

方案 v3 于 2026-12-08 批准。v1、v2 因为理解错了负责人的意图被否。

**负责人的硬规定**

1. 卡牌一律以卡牌 ID 为唯一标识（例如 `SW_075`、`LOOT_017`）。名字只用来显示，dbfId 只在解码卡组代码时当跳板。
2. 卡牌数值和身份以 HearthstoneJSON 卡表为准。2026-12-08 下载的那份已原样放在 `facts/league/source/`，以后用 `tools/league/fetch_cards.py` 刷新。
3. 自带的 `facts/violet-hold-2026-09.json` 冻结不改。不为让测试通过而重录 golden。
4. 不修改另一个工程。

**方案要点**（训练部分还没实现，以下是已定的设计）

- **对手池**：HSMonk 狂野环境里每个职业对局数前 3 的原型，共 32 个，带真实牌表。只打野猪术镜像学不到怎么对付别的卡组。
- **两个网络**：野猪术专用网络，加一个共享的对手网络（输入里带职业和原型标记）。结构是实体 Transformer，约 200 万到 400 万参数，场面上的每张牌各算一个实体。
- **输入只给玩家看得见的信息**：自己的手牌和牌库、公开场面、对手已经打出的牌。不看对手的手牌和牌库顶，否则练出来的打法在实战里不成立。
- **输出**：策略头给每个合法动作打分（也管起手留牌），价值头估计胜率。
- **训练分两步**：先用引擎自带的搜索机器人当老师做行为克隆，再用 PPO 加 V-trace 做联赛自对弈。奖励只看胜负，不加“血多就加分”这类中间奖励，野猪术本来就要卖血过牌。
- **防止练废**：历史快照池，定期放一个专门找当前版本毛病的剥削者，新版本要在换边配对赛里胜率超过 55%，并在没训练过的随机种子上复测通过，才能进快照池。
- **接回引擎**：Python 导出 ONNX，C# 用 ONNX Runtime 推理，接在 `plugin/Npc/BrainOptions.cs` 的 `Value` 槽（现在是 33 维的线性打分 `LearnedValue`）。
- 不起服务器，模拟和训练之间用文件交换。

## 2. 现状（2026-12-09）

**基线**：本仓库从上游 `61b2a42`（SoloStone 0.6.0）开始。改动之前跑过上游测试，23 个核心套件全部通过（从 `classic-cards` 到 `fuzz`），`launcher` 及其后的套件没有跑完。上游 `main` 在 2026-12-09 已经前进到 `369ea43`，还没合并。

**已经保存进仓库的**

| 内容 | 位置 | 状态 |
|---|---|---|
| 联赛卡牌定义：413 张新卡、41 张校正卡 | `facts/league/wild.json`、`wild-patch.json` | 用仓库里的卡表重新生成，逐字节一致 |
| 生成器 | `tools/gen_league_facts.py` | 全部路径有默认值，直接运行即可 |
| 卡表（中文取数值，英文取名字和文本） | `facts/league/source/` | 2026-12-08 下载的那一份 |
| 对手池（32 个原型、205 套牌表） | `data/league/wild-meta-2026-12.json` | schema 2，0 个未映射的 dbfId |
| 卡表加载与下载、卡组代码解码、HSMonk 抓取 | `tools/league/`（`cards.py`、`deckcode.py`、`metapool.py`、`fetch_cards.py`、`fetch_pool.py`） | 从另一个工程迁入并改成独立运行 |
| 上面这些的单测 | `tests/league-tools/` | 23 个用例通过 |
| 引擎读取联赛定义的草稿 | `engine/SabberStoneCore/src/Loader/LeagueFacts.cs`，两个文件已在 `.csproj` 里嵌入 | 编译通过，但 `CardLoader` 还没有合并它（见 M1） |
| 覆盖量具（查对手池每张卡引擎有没有实现） | `tools/league/coverage/` | 原样迁入，还不能用：读的还是对手池旧字段，见 M0 |

**这次提交验证过的**：引擎 Release 编译通过；联赛工具 23 个单测通过；`python tools/gen_league_facts.py` 用仓库里的卡表生成出的两份文件与仓库里的逐字节相同；仓库扫描通过。

**没有验证的**：上游的全量测试没有在这次提交的状态下重跑。引擎只多了一个没人调用的类和两个嵌入资源，按理不影响行为。GitHub Actions 会在每次推送到 `main` 后自动跑上游的全量测试和扫描，结果看仓库的 Actions 页面。`fetch_cards.py` 和 `fetch_pool.py` 这两个命令行入口没有联网跑过，它们调用的函数有单测。

**还没做的**：M1 到 M5 全部没开始，见第 8 节。

## 3. 实测数据（2026-12-08，用引擎的卡牌注册表实测）

- **对手池**：HSMonk 狂野，钻石到传说，近 7 天，原型总表更新于 2026-12-08，共 314,892 局。32 个原型占全场 74.6%（猎人只有 2 个原型）。205 套带卡组代码的牌表。4 个原型没有成型牌表，用详情页的卡牌清单近似：Cta Paladin、XL HL Leoroxx Hunter、Ohn'ahra Big Shaman、Big Shaman。
- **卡牌缺口**：205 套牌表共 579 张不同的卡。引擎已实现 223 张，有定义没有行为的 7 张（`ULD_726`、`DRG_056`、`DRG_024`、`DRG_204`、`ULD_286`、`ULD_717`、`DRG_071`），连定义都没有的 349 张。所以现在没有一套牌表能直接开打。连副牌组和近似卡池一起算，共 690 个不同的 ID，引擎缺 413 个。
- **引擎的覆盖范围**：2019 年及以前的扩展包全部实现了，2025 到 2026 年的扩展包也实现了，缺的是 2020 到 2024 年。
- **数值过期的已实现卡**：41 张，其中 32 张的效果文本也有实质变化，脚本要人工复核。数值变化的例子（引擎的旧值到卡表的现行值）：`EX1_007` Acolyte of Pain 3 到 4 血；`FP1_025` Reincarnate 2 到 1 费；`AT_053` Ancestral Knowledge 超载 2 到 1；`AT_063` Acidmaw 7 到 3 费；`KAR_061` The Curator 7 到 5 费；`LOOT_417` Cataclysm 4 到 5 费，并且只弃 2 张牌；`CS2_103` Charge 1 到 3 费，并且加 2 攻；`EX1_606` Shield Block 3 到 2 费；`CS2_013` Wild Growth 3 到 2 费；`LOOT_017` Dark Pact 回血 4 到 8。
- **负责人用的野猪术**：对手池里 `boarlock` 原型下 deck_id 为 `db69f7397791` 的版本（Boarlock with Chronoclaws and Chamber of Viscidus，占该原型 13.1%）。它缺 9 张：
  - `Story_09_RitualofDoom` 末日仪式（衍生 `CS3_002t`）
  - `SW_075` 艾尔文野猪（衍生 `SW_075t`，本局死够 10 只野猪才给武器）
  - `TSC_908` 海中向导芬利爵士
  - `WW_092` 液力压裂
  - `WON_103` 维希度斯的窟穴（地标）
  - `WW_441` 锅炉燃料
  - `MIS_027` 多米诺效应
  - `TTN_463` 飞翼焊装
  - `BT_300` 古尔丹之手
- **引擎的机制支持**：已有规则类的有可交易、潜探、基尔丹、流放、注能、任务线、地标、秘密、巨型、转生、死骑符文和尸体、40 张牌组。还没有的有灌注、锻造、挖掘、法术迸发、狂乱、终场、快枪、荣誉击杀、星舰、迷你化、法力饥渴、通用泰坦技能（只有 `BE_784` 一张专用实现）、通用副牌组（只有 `JAIL_397` 一格和 `JAIL_831` 三格）。

## 4. 为什么这样设计

- **联赛卡牌定义另放 `facts/league/`**：自带定义文件的生成工具不公开，上游的测试按字节和条数校验它，所以不动它。新定义从卡表生成，放在子目录里，免得被按 `facts/<meta>*.json` 列举文件的代码（多语言加载、插件资源、安装器打包）读到。
- **英文名字和文本也要**：引擎的 AI（`plugin/Npc/World/AutoDeckPlan.cs`）按英文卡牌文本识别卡牌角色，所以新卡必须有英文文本。
- **41 张校正卡要按对局生效，不能全局覆盖**：全局覆盖会改掉 golden 的回放结果、安装器里 13 种语言的文本哈希校验，以及一批卡牌 proof。引擎的经典模式已经有同样的做法可以照抄：`ClassicMatchCatalog.Resolve(game, card)`，调用点在 `Entity.FromCard`、`Actions/Generic.cs` 两处、`Auras/Aura.cs`。这就是 M1 的核心。
- **413 张新卡先全部排除在旧随机池之外**：引擎里有不少 proof 会遍历全部卡，新增的收藏级中立卡如果不设 `ExcludeFromLegacyRandomPools = true`，这些 proof 会失败。
- **标签 183（扩展包）不校正**：经典卡现在归“怀旧”，引擎把它们记在经典或核心系列，改了会牵动随机池和模式规则。
- **被否掉的做法，不要再提**：从别的 SabberStone 分支移植旧卡（不需要，上游的旧卡实现是全的）；用 hsdata 当卡牌数据来源；用另一个工程的模拟通道训练（那是只看自己手牌的单边模型）；把 HSMonk 的数字说成多来源核实过的。

## 5. 引擎里写卡的做法（已查明，照这个来）

- **定义和行为分开**：费用、攻血、种族、关键字来自 `facts/`，行为写在 `engine/SabberStoneCore/src/CardSets/Client/Sets/<扩展包>/<卡名>.cs`，一卡一个文件，类里写 `internal static void Configure(Card card)`。
- **登记**：`EffectModules.Apply`（`CardSets/Client/EffectModules.cs`）里用本地函数 `Register(int dbfId, string id, Action<Card> configure = null)` 登记，它会核对 `card.AssetId == dbfId`。狂野专用的卡走 `WildModules`，不要用 `[StandardCard]`。
- **按 ID 登记**：M1 要加一个 `RegisterId(string id, Action<Card> configure = null)`，内部取 `cards[id].AssetId`，再建一个 `Sets.LeagueCards` 登记表，这样不用手写 dbfId。
- **`Power` 的槽位**：`PowerTask`（打出时）、`DeathrattleTask`、`Trigger`、`Aura`、`Enchant`、`ComboTask`、`TopdeckTask`、`HandEntryTask`、`OverkillTask`、`LocationActivation`（地标）。
- **常用的积木**：`DamageTask`、`DrawTask`、`SummonTask`、`DiscardTask`、`DestroyTask`、`WeaponTask`、`AddEnchantmentTask`、`HealTask`、`SilenceTask`、`TransformTask`、`ArmorTask`、`CustomTask`、`ConditionTask`、`ComplexTask.Create`、`AddCardTo`、`DiscoverThenContinueTask`。需要目标的卡用 `card.SetPlayRequirements(...)`。
- **弃牌触发**：`new Trigger(TriggerType.DISCARD) { TriggerActivation = TriggerActivation.HAND, TriggerSource = TriggerSource.SELF, SingleTask = ... }`。
- **“本局死了几只”**：`card.ConsumesHistory = true;` 之后查 `source.Game.HistoryFacts.Query.Deaths()`。
- **看牌库底几张选一张**：照 `Actions/DredgeRules.cs` 的写法（`DeckZone.Take(3)`、`DiscoverThenContinueTask`、`DeckZone.PutOnTop`）。
- **英雄牌**：定义里的标签 380 是英雄技能的编号，用 `Cards.GetHeroPower(assetId)` 取；英雄技能（类型 10）要单独登记。
- **哪些随从算数**：用引擎的共用方法 `BoardZone.Interactable` 及其 `Any`、`Count`、`First`、`LastInteractable`，不要每张卡自己写循环。
- **测试**：放 `tests/engine-proof/`，写 `[GroupProof("<短横线名字>", ProofKind.Facility)] internal static void Run()`，断言用 `Core2026Proof.Check(条件, 说明)`。

## 6. 模拟器接口（已查明）

- **AI 入口**：`BotDriver.Decide(...)` 配 `GoldenPilot`，任意牌表用 `AutoDeckPlan.Derive(deck)` 生成计划。搜索是确定性的束搜索加斩杀解算，不是 MCTS。
- **一局怎么跑**：填 `GameConfig`（英雄、双方牌表 `List<Card>`、`FormatType`、`RandomSeed`、副牌组），`new Game(config)` 后 `StartGame()`。留牌用 `ChooseTask.Mulligan(controller, keepEntityIds)`，双方定完调用 `game.MainBegin()`。之后每步先看 `game.GetPendingDecisions()`（有就 `game.TryAnswer(answer, out error)`），没有就取 `controller.Options()`，选一个动作交给 `game.Process(task)`。
- **并行**：每局由随机种子决定，关掉 `History` 就能多线程同时跑很多局。`game.CloneForSimulation()` 复制局面用于搜索。
- **牌表准入**：`Game` 构造时什么卡都能装进去，狂野格式不检查扩展包；`Cards.IsFormatLegal` 要求 `Collectible && Implemented`。
- **还没有的**：联赛跑法和胜率汇总（现在只有 `tests/npc-world/ClassicBench.cs` 能连跑多局）、神经网络推理、通用副牌组。

## 7. 踩过的坑

- **SDK**：`global.json` 不许换 SDK 版本，机器上有别的 .NET 版本时很容易跑错，先看 `dotnet --version`。
- **量具读引擎内部字段**：`Card.ExcludeFromLegacyRandomPools` 是 internal，工程外读标签 `(GameTag)2936` 或 `4445`。`GameTag` 枚举在 `engine/SabberStoneCore/src/Enums/Native.cs`。
- **卡表字段**：武器的耐久和地标的冷却都在 `health` 里。`race` 是主种族，`races` 是全部种族且顺序不保证。多职业卡用 `classes`（标签 476 是 `1 << (职业编号 - 1)` 的和）。死骑符文在 `runeCost`（标签 2196、2197、2198）。
- **`hearthstone` 包**：它的 `CardSet` 里没有 `BE`，编号取引擎自带定义里的 1994。其余枚举编号与官方数据一致（2026-12-08 用带名字的 337 个标签核对过）。
- **卡组代码格式**：保留字节 0、版本 1、格式、英雄、单张、双张、多张，然后 1 字节标记有没有副牌组；有的话依次是单张、双张、多张三段，每段里是（卡、拥有者）。解码结果是 `(卡 dbfId, 张数, 拥有者 dbfId)`。
- **HSMonk**：牌表编号固定 12 位十六进制。页面数据块里一副牌的代码后面直接跟着下一行的行号，正则不能把它吃进去。同一副牌会出现在多档榜单里，按卡组代码去重。行标题比代码里的名字多“with 某某牌”的后缀，按名字配对。匿名最多看 5 页，按职业筛选要登录。请求时要带上 gzip（一页 1.6 MB，不压缩 14 到 21 秒，压缩后 3 到 4 秒）。
- **遍历全部卡的 proof**：加卡之后要跑 `CardPowerWiringProof`、`CrossClassPlayabilityProof`、`ChooseOneElusiveProof`、`HistoryMaterializationProof`、`AzalinaDeckSizeProof`（带标签 997 的收藏卡必须与 `plugin/LocalDecks.cs` 的 `VendorDeckSizes` 一致）、`ClassHeroesProof`、`tests/progression/ArenaChecks.cs`。
- **中文输出**：Windows 上有些终端会把工具的中文输出显示成乱码，需要时把输出写进文件再看。

## 8. 任务清单

状态只有三种：没开始、进行中、完成。没有负责人点头不要开工。

### M0 迁移脚本和数据（进行中，剩三项）

- [x] 卡表的下载和精简、卡牌字典（`tools/league/cards.py`）
- [x] 卡组代码按 ID 解码（`tools/league/deckcode.py`）
- [x] HSMonk 抓取和对手池构建（`tools/league/metapool.py`、`fetch_pool.py`）
- [x] 对手池落库（`data/league/wild-meta-2026-12.json`）
- [x] 卡牌定义生成器（`tools/gen_league_facts.py`）和生成的两份定义
- [x] 单测（`tests/league-tools/`，23 个）
- [ ] 把 `tools/league/coverage/` 改到能用的状态：`Program.cs`、`analyze.py`、`batches.py` 还在读对手池的旧字段（`heroes`、`cards`），缺卡清单还按中文名做键；要改成读 `hero_ids`、`sideboard`、`card_ids`，输出按卡牌 ID。
- [ ] 决定要不要把 `league-tools` 接进 `tests/run.py` 和 CI（接进去就要给 CI 装 `hearthstone` 包）。
- [ ] 决定要不要合并上游的新提交（`369ea43` 起）。

### M1 引擎加载联赛卡（没开始）

- [ ] 把 `LeagueFacts.cs` 的 `Apply` 拆开：413 张新卡进卡表并设 `ExcludeFromLegacyRandomPools = true`；41 张校正卡放进按对局生效的查找表。
- [ ] `GameConfig` 加一个开关（比如 `WildLeague`），并让 `Game` 和 `CloneForSimulation` 带上它。
- [ ] 在 `ClassicMatchCatalog.Resolve` 的四个调用点旁边接上 `LeagueFacts.Resolve(game, card)`，保留原卡自己的标签 183。
- [ ] `EffectModules.Apply` 加 `RegisterId`，新建 `Sets/League/LeagueCards.cs`。校正卡如果效果也变了，行为脚本同样要按对局生效。
- [ ] 写 `tests/engine-proof/LeagueFactsProof.cs`：每个 ID 都能查到且编号、名字对得上；没登记行为的新卡 `Implemented == false`；开关关着时引擎的卡表和上游完全一样。
- [ ] 验证：Release 编译、第 7 节列的遍历类 proof、`cards`、`goldens`、`launcher` 套件、仓库扫描。

### M2 野猪术本体与全链路（没开始）

- [ ] 实现第 3 节列的 9 张卡和 2 个衍生（`Story_09_RitualofDoom`、`SW_075`、`TSC_908`、`WW_092`、`WON_103`、`WW_441`、`MIS_027`、`TTN_463`、`BT_300`、`CS3_002t`、`SW_075t`），每张配 proof。
- [ ] 这套牌里效果也变了的旧卡要在联赛对局里用新行为：`LOOT_017` Dark Pact（回血 8）、`LOOT_417` Cataclysm（5 费，只弃 2 张）、`BOT_568` The Soularium（抽到的牌是临时的）。
- [ ] 新建联赛跑法（建议 `sim/League`）：野猪术镜像自对弈，把每步的局面、合法动作、选的动作和胜负写成轨迹文件。
- [ ] 训练管线（建议放仓库内的 `trainer/league/`）：行为克隆、PPO 加 V-trace、导出 ONNX。
- [ ] C# 推理接进 `plugin/Npc/BrainOptions.cs` 的 `Value` 槽。
- [ ] 在野猪术镜像上把“自对弈、轨迹、训练、ONNX、推理”整条链路跑通。

### M3 补齐 32 个对手原型（没开始）

- [ ] 给 7 张有定义没行为的卡补行为：`ULD_726`、`DRG_056`、`DRG_024`、`DRG_204`、`ULD_286`、`ULD_717`、`DRG_071`。
- [ ] 每个原型最常见版本的缺卡（约 300 张）。
- [ ] 其余版本、副牌组和近似卡池里的卡（累计 356 张牌表缺卡，最多到 413 张）。
- [ ] 牌表用到的引擎级机制：通用副牌组（`TOY_330` 奇利亚斯、`ETC_080` 乐队经理）、雷纳索尔王子（`REV_018`，40 张牌组和 40 血）、灌注、锻造、挖掘、法术迸发、狂乱、终场、快枪、荣誉击杀、星舰、迷你化、法力饥渴、通用泰坦技能。
- [ ] 复核剩下 29 张效果文本变了的校正卡的脚本。
- [ ] 高方差的橙卡可以先写近似版，登记在 `docs/CARD_FIDELITY.md`，之后补精确版。
- [ ] 出口条件：所有牌表都能加载；AI 互打的循环赛跑完没有崩溃；各原型胜率与 HSMonk 相差超过 5 个百分点的要查原因。

### M4 多卡组对抗联赛训练（没开始）

- [ ] 野猪术专用网络和共享对手网络。
- [ ] 行为克隆冷启动。
- [ ] 按环境占比抽对手的联赛自对弈，历史快照按优先级采样，定期放剥削者，对第一个可靠版本加 KL 约束。
- [ ] 晋升门：换边配对胜率超过 55%，并在留出的种子上复测。
- [ ] 可中断续跑：权重、配置、种子、对局数全部落盘。

### M5 交付（没开始）

- [ ] 军师读取最新一局的状态，输出留牌建议和本回合前三候选（卡牌 ID 加中文名、目标、一句话理由、预计胜率差），每回合 1.5 秒内出结果。原先计划的 `python -m hsbot advise` 属于另一个工程，现在要在本仓库里做，形态待定。
- [ ] 用负责人的真实对局日志回放对账。日志在本机，不入库。
- [ ] 命令行版本验证之后再接悬浮窗。

## 9. 等负责人决定

- M0 剩下的三项（见第 8 节）。
- M5 的交付形态。
- 仓库现在是公开的，里面有暴雪卡牌数据（和上游的做法一样），从另一个工程迁来的脚本也随本仓库按 AGPL 发布。想改成私有，在 GitHub 的仓库设置里改。
