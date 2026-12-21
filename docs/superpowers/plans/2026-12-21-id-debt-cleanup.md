# 规则层卡牌 ID 债务清理 + CardsGen 迁移 实施计划

> **进度（2026-12-21 收盘，详见 tracker 2.1「当日战果」）**：A0/A0b ✓；构建归一 ✓（独立于本计划，负责人插队第一优先）；A1 ✓（1402→1373）；**目录机制落地**（`facts/league/catalogs/` + `Loader.Catalogs` + `CatalogsProof`，声明写到哪的惯例入 AGENTS.md）；A3 的 AssembleCatalog 部分与 B2' 首批（Fabled/Assemble/Payload/Zilliax/Companion 五表）✓（1373→**958**，五代理并发 + 主 agent 验收）；**A3 批完成**（`9888ad75`：ClassicMatchCatalog 两表 + DarkGifts 注册表迁 facts，958→**925**；ClassicCardRules 按惯例保留不拆；PinnedClassicCatalog 核查无内嵌载荷，前提修正）。B1' 普查补「未实现面」：4,355 张未实现狂野可收集卡、2,404 词表命中，三条生成道已报负责人（道 0 白板零代码 / 道 1 cardgen 模板生成 / 道 2 发现配方），权重补偿定界为训练侧样本权重。待办：Cards.cs 英雄/技能映射（-31）、A2/A4/A5/A6/A7 各类、B2' 余量（ZephrysPool 154 为最大单笔）、C1 fp 拆分、P2 池缺口；P3 提议与生成道排期待负责人拍板。

> **北极星（负责人 2026-12-21）**：所有卡牌实现维护在**一个地方**（Sets/League 一卡一文件），按官方卡池规则维护、只区分狂野/标准环境；**责任划分清楚、少耦合**：facts=数值与池归属（单源 sets.json）、卡文件=声明自己的行为、规则层=通用机制不认卡、池=一条派生链。减少代码靠**机器转换**不靠手抄：B1' 实测 1,728 张机械定义可自动迁移，词表（运行时 DSL）33% 不达标不立项——「更多自动生成」指骨架/转换器/proof 模板，不是运行时解释器。本计划 B-γ 的「能不生成都不生成」指**不手写样板**，与收敛目标不冲突：收敛 = 转换器搬，不是人搬。

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:executing-plans (recommended, see Handoff) to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 把 tracker G 节登记的 1,402 处规则层卡牌 ID 硬编码逐步清到只剩 facts 数据；不搞 CardsGen 全量迁移（负责人 2026-12-21：「能不生成都不生成」——B-γ 路线），先普查定义形态再决定是否值得建声明式词表（db text→任务词表的快速生成路线）；补丁日闭环强化（行为/数值指纹拆分、复核清单→代理批次，Task C1）；每一批都以净代码量下降为验收条件之一。

**Architecture:** 滚动批次制，不是一次性大爆炸。工作流 A（规则层 id → facts 数据目录/状态标签/卡侧声明，受 `engine-ids` 闸管）为主；工作流 B 缩成两件事：定义形态普查（B1'，用数字回答「多少卡可以快速生成/声明化」）与类1 策展表统一搬 facts（同 A3 模式）。每批一个标准配方（Task R），批次清单只记规模与顺序。

**Tech Stack:** C#/.NET 10.0.402（容器内构建）、Roslyn（`tools/league/cardgen/LegacyConvert` 扩展）、league proofs（279 个，确定性闸）、`numbers.py --gauge`。

**Spec:** `docs/WILD_LEAGUE_TRACKER.md` G 节（L1017 起的分类表与正解列）+ AGENTS.md「Cards」节的声明约定 + `docs/PITFALLS.md` LegacyConvert 条目。每个批次的逐处判定以 G 表「判定/正解」列为准，本计划不复述。

## Global Constraints

- 容器内构建：`COPYFILE_DISABLE=1 bash tools/league/container.sh --fast '<命令>'`；一次一个构建（锁）；resident 长任务用完即停。
- 数字由确定性闸决定：全套 proofs、`python -I -B tools/league/numbers.py --gauge`；**禁止改 proof 期望值凑绿**。
- **净代码量**（负责人 2026-12-21：「尽可能减少我们代码，精简维护成本」）：每批 commit 记录净增删行数；删表/删分支优先于加声明管道；能用 facts 标签解决的不新建 `Rules` 抽象；不为单次使用做抽象（R2）。
- 基线递减仪式：每批降 `EngineIdsProof.cs:20` 的 `Baseline`，tracker G 节数字同步，commit 说明降幅。
- 新声明机制：`Actions/<Mechanic>Rules.cs` + 自己的 proof + AGENTS.md 加 check 行 + tracker 2.2 挂钩点索引同步。
- 一个会话一批；子代理只在自己不相交的文件集内产文件，不碰容器、不提交、不动共享文档；构建/测试/修复由主代理做；同一事物 2–3 轮修不好就停下报告。
- 子代理运行期间 AGENTS.md、docs/、它已持有的文件字节不动。
- 重放收敛（F 类）是第一优先级：本计划批次与重放批次**串行**，不并行共抢 `Actions/` 文件。
- 工作直接在 `main`；提交信息一行 `<type>: <change>; <change>`，末尾带降幅（如 `ids 1402→1371`）。
- 注释用中文；检查/报错消息用英文。

## Review Focus

最可能咬人的五类输入（每行配了钉住它的测试）：

1. **声明化后行为漂移**——状态标签在 History 关闭时不生成附魔实体，读点若仍按实体走就漏：钉在改动卡自己的 `card-<ID>` proof + 新机制 proof（Task A 内）。
2. **类2 改动波及共享读点**——同一状态被多处读：每子批跑全套 league proofs（`--fast` 约 28 秒，后台）。
3. **CardsGen 迁移丢卡/丢 token**——字典转文件漏行：Task B0 的 registry-parity dump 逐字节 diff 必须为空，外加迁移前后卡数计数行。
4. **迁移后 Version 基础行错误**——无定义行的卡误写 `Version`：`league-versions` proof。
5. **迁移新文件越权点名 id**——新文件引用了自己的 id 之外的 id：`engine-ids` 闸本来就不豁免 `Sets/League/` 之外的越权；B1 工具对引用集做声明内自检，越界即拒绝。

---

## 标准批次配方（Task R——A、B 共用，各批次引用它，不再重复步骤）

**Files:** 由该批次清单给出（Modify 的引擎文件 + 该批新 proof）。

- [ ] **R1 分类**：按 `private/audit/<date>-engine-ids.tsv` 台账取本批行，逐处对 G 表分类并选正解；拿不准的列出等负责人，不擅自折中（R7）。
- [ ] **R2 改**：每处删除 id 分支，补缺失维度（上游卡→facts 标签；联赛卡→卡文件属性）或声明机制；每个新机制独立文件 + proof。**先写证明失败再改**（改行为处）。
- [ ] **R3 验**：单 proof → 全套 proofs → `--gauge` 三项；registry-parity diff 为空（B 批次）。
- [ ] **R4 收**：降 `Baseline` 与 tracker G 节数字；commit 带降幅与净行数；新坑当晚写进 PITFALLS + AGENTS.md。

## Workstream A：规则层 1,402（受闸债务）

现状（proof 实测 1402/1152 行）：Actions 618、**Loader 442（其中 AssembleCatalog.cs 374）**、Model 146、Presentation 72、Tasks 60、Kettle 34、Config 22、Effects 5、Conditions 3。原审计目录 `private/audit/` 已不存在，台账需重建。

### Task A0: 重建台账（audit ledger）

**Files:**
- Modify: `tests/league/EngineIdsProof.cs`（加 dump 参数，约 +15 行）
- Create: `private/audit/<date>-engine-ids.tsv`（不入库）

**Interfaces:** Produces: `-- --engine-ids-only --dump-engine-ids <path>`（LeagueProof 入口新参数），TSV 列：`file<TAB>line<TAB>count<TAB>literal`。后续所有 A 批次的输入。

- [ ] **Step 1**: 先跑现状记录基线输出（1402、按目录计数）。
- [ ] **Step 2**: 给 proof 加 dump 参数（复用它已收集的 `lines` 列表，单一路径计数，不建第二套扫描器——R8）。
- [ ] **Step 3**: 验证：同一 HEAD 跑两次 dump，两文件逐字节相等；行数合计 = 1152 行、次数合计 = 1402。
- [ ] **Step 4**: tracker G 节补「批次分配」小节（本计划的批次表 + 决策点 4 条）；commit（净增行数只允许 proof 的 ~15 行）。

### Task A0b: LeagueFacts 派生集合精简（净删 ~10 行，顺路批）

**Files:** Modify: `Loader/LeagueFacts.cs`。

`LeagueAddedIds`（可变全局、依赖 CardLoader 先跑的时序耦合）恒等于 `Cards.Overlay.Cards` 的 id 集（AddTo 逐行塞入，`LeagueFacts.cs:64`）——改为静态初始化派生只读 `HashSet`：`WildRowIds`（供 `IsLeagueAdded`）与 `AllRowIds`（wild+patch 合并，供 `HasCardTableRow`，替换两个手写 for 循环）；`AddTo` 里的 `LeagueAddedIds.Add` 删掉。行为等价由 `league-facts` proof 现有断言把关。

- [ ] 改派生、删可变集与 Add 行；`league-facts` proof 绿；commit（净删行数记录）。

### Task A1: 批次①——联赛热路径（~40 处）

**Files（Modify）:** `Actions/CastSpell.cs:34,63,80`（TLC_241 三处）、`Actions/CastSpell.cs:238-239`（六张法术排除表 EX1_165/BRM_010/AT_042/UNG_101/ICC_051/ICC_047）、`Actions/CostRules.Memory.cs`（11）、`Actions/BonusEffects.cs`（14，与类2 状态标签同型，顺带按 A2 模式做）、`Tasks/DiscoverThenContinueTask.cs`（TLC_464 + 写死刷新反伤）。

按 Task R 配方执行。此批建立全计划的范型，做完在 tracker G 节记一行「模式已验证」。

### Task A2: 批次②——类2 状态标签（~45 行，最机械）

**Files:** 台账中类2 全部行（`AppliedEnchantments.FirstOrDefault(e => e.Card.Id == "XXXe")` 形态）。模式固定：附魔侧写带名字数值的状态标签，读点问状态（`BonusEffects.HasState` 已有标签式一半）。按文件拆子批，每子批独立跑 R3。预期净删行（删 FirstOrDefault 链）。

### Task A3: 批次③——AssembleCatalog 374 → facts（最大单笔净删）

**Files:** Modify: `Loader/AssembleCatalog.cs`（374 个 id，清空或删除）、facts 侧新增拼装目录数据（跟 `facts/league/` 生成链走，`gen_league_facts.py` 或新 facts 文件）、`Loader/StandardSets.cs` 同型只读加载。

**Interfaces:** Consumes: facts 闭式读取模式（`StandardSets.ReadStandardSetIds` 同款，配坏即炸）。Produces: 引擎侧只剩「问目录」的接口，无 id 字面量。

- [ ] 先写失败 proof：目录内容来自 facts、与现行 Catalog 逐项相等（用现有 proof 的拼装场景对照）。
- [ ] 迁数据、删 C# 表、跑 R3。预计净删 ~370 行。
- [ ] 同型处理 `ClassicCardRules.cs`（39）、`ClassicMatchCatalog.cs`（25）、`PinnedClassicCatalog.cs`（4）。

### Task A4: 批次④——类3 扫全场→光环（12 行）

台账类3 全部行（`BoardZone.AnyInteractable(m => m.Card.Id == …)` 形态）→ 光环/效果总量。R 配方。

### Task A5: 批次⑤——类4 通用步骤单卡例外（69 行，逐条）

台账类4 全部行，按 G 表「逐条看」：缺维度补维度，独特规则做声明机制。拆 5–6 个子批，每子批 ≤15 处，每子批独立 R3。两三轮修不好的条目记进 tracker 第 9 节等负责人。

### Task A6: 批次⑥——类5 快照/重放/表现层（8 行）

**Files:** `Model/Rewind/RewindRules.cs`、`Kettle/PowerHistory.cs` → 按声明的续接种类。R 配方。

### Task A7: 批次⑦——残余目录按台账类别分配（Model 146、Presentation 72、Tasks 余量、Kettle 余量、Config 22、Effects 5、Conditions 3）

A0 台账给类别后按 A2/A4/A5 同型子批消化；Loader 已在 A3 清完大头像。**类1 查表分派项不在这里做**——统一走 B2' 的 facts 目录化。

## Workstream B：定义形态普查 + facts 目录化（B-γ 路线，已锁定）

负责人 2026-12-21 拍板：「能不生成都不生成」。**不做** CardsGen→一卡一文件迁移（原 B0 parity 安全网、B1 工具模式、B2–B23 逐文件批次、B-end Client 属性注入全部撤销——YAGNI，减少代码）。B 缩成两件事：

### Task B1': 定义形态普查（回答「多少卡能快速生成/声明化」）

**Files:**
- Create: `tools/league/defshape.py`（扫 22 个 CardsGen + Client 非 League 文件，按 Power 形态分类）
- Create: `private/audit/<date>-defshape.tsv`（不入库）；tracker G 节加一节普查数字

**Interfaces:** Produces: 每张定义一行的形态分类——`单任务型`（一个 Power 一个 SimpleTask/常见组合，可用小词表描述）、`组合型`（ComplexTask 标准套路）、`独特型`（自由逻辑，永远手写）。另出**文本模式覆盖率**：db（`facts/league/source/cards.en.json`）的 text 字段能被候选词表模式（Deal $n damage / Draw n / Summon / +n/+n / Discover…）解析的占比，CardsGen 与 Client 分别计。输出三类计数、占比与文本覆盖率，按资料片分组——这组数字直接回答「多少卡能根据 db 快速生成」。

- [ ] **Step 1**: 写分类脚本（AST 级，走 LegacyConvert 既有解析骨架；分不了的响亮标 `unknown`，不猜——R12）。
- [ ] **Step 2**: 跑全量，三个数字进 tracker：单任务型 N1、组合型 N2、独特型 N3（合计必须 = 3,710 + Client 定义数）。
- [ ] **Step 3**: 依据数字给结论：若 `单任务+组合 ≥ 2/3`，在 tracker 第 9 节立「声明式定义词表」提案（小解释器 + facts 行格式，回放收敛后再建）；否则记「不值得建，维持现状」。commit。

### Task B2': 类1 策展表 → facts 目录（同 A3 模式，替代原「卡侧声明」路线）

B-γ 下上游卡没有自己的文件、也不给它们生成文件，所以 G 表类1 的正解统一改为 **facts 数据目录**（引擎闭式读取，问目录不认 id）：

**Files（按 A3 配方逐个消化）:** `Actions/Zephrys/ZephrysPool.cs`（154）、`Actions/PayloadRules.cs`（52）、`Actions/AssembleRules.cs`（48）、`Actions/FabledRules.cs`（42）、`Actions/OldGodRules.cs`（29）、`Actions/CthunRules.cs`（19）、`Actions/DeckbuildingRules.cs` 构筑表（20）、`Loader/ChooseOneOptions.cs`（17）、`Model/DarkGifts.cs`（16）、`Actions/BasicHeroPowerRules.cs`（16）、`Actions/HeraldRules.cs`（11）、`Actions/ImbueRules.cs`（11）、`Actions/BonusEffects.cs` 余量。联赛卡（有自己的文件）仍走卡侧声明；facts 目录负责没有文件的卡。每表一批，配方式 R1–R4，净删行数进 commit。

## Workstream P：卡池子系统收拢（合并 + 砍半杠杆，时序受回放收敛约束）

普查确认池域已有一条统一链（`Cards.RandomPool` → `MatchRandomPool.For(game)` → manifest/policy），但有双源和可派生的钉死数据。目标形态：**`PoolCatalog`（成员资格+元数据，全派生自 注册表+sets.json+facts）+ 一个池建造器（format→pool，过滤链自然成 Strategy）+ `Cards.RandomPool` 入口不变**；Model 的 6 个 Offline* 类与 Client 的 10 个声明文件（~300 处 id）向 2–3 个类收拢。

**硬约束**：成员枚举序 = 抽取序（`Extras` 按 AssetId 升序是刻意的）；等价闸 = game-log 逐字节相同 + `LeaguePoolProof` + 全套 proofs。tracker 已钉「砍一半代码库排在重放收敛之后」——本工作流默认排在那之后，负责人明确点头可提前（闸不变）。

### Task P1: 杀双份轮换表（立即可做，行为等价）

`OfflinePoolPolicy.cs:18` 的 `StandardSets` 字符串数组 → 改读 `StandardSets.StandardSetIds`（facts/league/sets.json 单源）。今天两处恰好同步，纯去重。

- [ ] 改读单源；全套 proofs + LeaguePoolProof 绿；commit。

### Task P2: 成员资格派生化评估（读清再删）

pinned XML 目录（`OfflinePoolCatalog.xml`：Members/Metas/ExtraCards/Hash）+ 每 set Pools.cs 声明 → 评估推广 `LeaguePools.Extras` 的派生模式到 Standard 侧（注册表 collectible+implemented+PoolMode+类型过滤+身份去重）。产出：可删文件清单 + 快照兼容风险表（SnapshotSchema 编号、manifest Hash 的消费者），负责人过目后再动手；动手时按 Task R 配方逐源删。

评估输入含 2026-12-21 wiki 对照出的两个缺口：①官方狂野禁卡现仅 1 张（JAIL_509 Godfrey the Betrayer，patch 37.2.2）——我们无狂野禁卡机制，核对是否要进排除账本；②官方按卡生成排除清单（wiki Generate 页 ~25 张 + 条件排除）——对照我们的 tag 2936/4445 只读数据与账本是否已覆盖。

### Task C1: 补丁日闭环强化——行为/数值指纹拆分（tracker 第 9 节已决未建）

现状：`carddb.py update/diff/bump` 已是补丁日闭环（差量台账 → 字段级 diff → 复核清单 → bump）；缺的是 fp 只有一个——数值变化也把卡推进复核清单。拆分后：facts 行出**行为 fp**（name/text）与**数值 fp**（其余字段）两个指纹；卡文件 `Version` 记行为 fp；`carddb update` 对数值-only 变化自动重生成 facts 并 bump 数值指纹、**不进复核清单**，text 变化才进。

**Files:** Modify: `tools/gen_league_facts.py`（指纹计算拆两列）、facts 行格式（meta 版本 bump 一次，byte-for-byte 契约随之重签）、533 个卡文件 attribute 机械 bump（走 LegacyConvert/cardgen 脚本，不做文本手术）、`tools/league/carddb.py`（review/bump 逻辑分流）、`league-versions` proof 同步。

- [ ] 复核清单从「fp 不同」收窄为「行为 fp 不同」；数值-only 的更新演示一次全自动通过。行为零影响（纯元数据）；闸 = 工具测试 + league-versions/league-facts proofs + gauge。范围中等，排 B1' 之后、词表之前。



1. ~~**B 迁移 vs 减代码的冲突**~~ **已决（2026-12-21）**：B-γ——能不生成都不生成，CardsGen 维持现状，只普查形态 + 搬 facts 目录。
2. ~~策展表豁免~~ **改判**：统一走 facts 目录（B2'），不做「机制数据表豁免」注记——闸的数字随批次下降，不需要豁免口径。
3. **Sets/League 更名**：默认不更名，成本大于收益；若日后「联赛」概念溶解，在无子代理运行的窗口一次做完。
4. ~~迁移卡不补单卡 proof~~ **失效**（无迁移）。

## Self-Review 记录

- 覆盖：G 节六类 + 全部 9 个目录 → A1–A7；类1 查表 → B2' facts 目录化；形态普查 → B1'；台账 → A0。缺口：无（B-γ 已锁，无迁移依赖）。
- 步骤：重复批次只写一次（Task R），批次表只记 Files 与规模；A0/B0/B1 有完整 Step。
- 类型一致性：dump 参数名 `--dump-engine-ids`、`--registry-dump` 两处接口名已对齐；TSV 列格式两处一致。
- Review Focus：5 行各有归属测试（proof 全套 / parity diff / league-versions / B1 自检）。
- 比例：配方化后约 180 行，短于它将删的代码（14xx 处），无代码转写。
