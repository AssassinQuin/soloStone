# 样本格式 3（评估器编码，V2 路径第 2b 步）实施计划

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 编码、样本、重演转样本、推理打包和训练器一次升到格式 3：资源行、我的卡组行、卡组画像、候选 8 行、计数行带卡牌内容、计数上限 128、动作单独成张量（上限 512），模型自带词表并在装载时核对。

**Architecture:** 观察编码（C# `Observation`）只多不少地加公开信息；动作行从行块里拿出来单独写；Python 训练器读新布局、网络吃新的输入张量（结构不变，指针式重构是下一步）；ONNX 元数据带卡牌词表和原型名，C# 建会话时核对。文件格式只升这一次（负责人的规矩）。

**Tech Stack:** C# / .NET 10.0.402（`sim/league`，引擎不动）、Python 3.11 + numpy/torch/onnx（`tools/league/train`）、pytest 式的 unittest（`tests/league-tools`）、league proofs（`tests/league`）。

**Spec:** `docs/superpowers/specs/2026-12-17-value-network-evaluator-design.md`（本计划从它出发；执行者两份都要读）。

## Global Constraints

- 输入只给看得见的信息：`league-observation` 的「把对手的手牌、牌库次序、奥秘任意打乱，编码一字不差」照旧要过。
- 对不上就报错，不静默：词表、原型名核对失败时抛错并说出第一处不同。
- 引擎不动：所有 C# 改动在 `sim/league/` 和 `tests/league/`。
- 卡牌在注释里用官方中文名（`python tools/league/carddb.py show <ID>`），描述放括号里；卡牌数值从卡表读，不手填。
- 一组文件一个子代理，互不相交；子代理不碰容器、不提交、不动 tracker/AGENTS.md/PITFALLS.md；整文件一次写；报告前结束自己的后台等待；预算每个代理 ≤80 次请求。
- 编译、proof、工具测试、对拍、量具、提交全部由主代理做（owner 2026-12-17：「主agent建立任务，便宜子agent 执行，最后统一主agent 修复验证」）。
- 一单元一次提交，直接在 `main` 上；不推送（除非负责人要）。
- 另一会话的未提交文件 `docs/superpowers/specs/2026-12-17-network-model-survey.md` 不碰、不提交。

## 钉死的共享 API 与格式（所有任务按这个写，不另发明）

**`Observation`（sim/league/Observation.cs）新常量与字段**：

```csharp
public const int MaxCandidates = 8;              // 原 3；一个职业多于 8 个，Archetypes.Load 仍报错
public const int ResourceRows = 2;               // 我的资源、对方的资源（新，种类 14、15）
public const int OwnDeckRows = 1;                // 我的卡组（新，种类 16）
public const int FixedRows = HeadRows + ResourceRows + OwnDeckRows + MaxCandidates;   // = 18，原 10
public const int MaxCounts = 128;                // 原 64
public const int MaxActions = 512;               // 原 96；只截断动作并计数（诊断），不是门
public const int MaxRows = FixedRows + MaxHand + MaxBoard * 2 + ActivationRows + MaxCounts;  // = 171（状态行上限）
public const int KindMyResource = 14, KindTheirResource = 15, KindOwnDeck = 16;
public const int ProfileLen = 52;                // 卡组画像长度：49 个数 + 3 个 0
// 动作从行里拿出来：
public int ActionCount { get; private set; }     // 换牌是 0
public int[] ActionCard { get; private set; }    // [ActionCount]
public int[] ActionCard2 { get; private set; }   // [ActionCount]
public short[] ActionNum { get; private set; }   // [ActionCount * Width]，排法同现在的动作行（ActionRow）
public short[] MineProfile { get; private set; } // [ProfileLen] 我的牌表的画像（Build 算好存住，给 writer 用）
```

- `Build` 的签名加一个可选参数：`Build(Game game, Controller me, IReadOnlyList<PlayerTask> legal, short[] mineProfile = null)`。传了就用传的（重演转样本从记录的内嵌牌表算）；没传就 `Archetypes.ProfileOf(me)` 现算。状态行块不再有动作行；`Actions`（行数属性）删掉，调用方改读 `ActionCount`。
- 资源行的 16 格：0 护甲，1 疲劳计数（`Hero.Fatigue`），2 欠的过载（`Controller.OverloadOwed`），3 已锁的过载，4 尸体（`CORPSES`），5 水晶数（`BaseMana`），6 剩余法力，7 临时法力，8 本局用掉的尸体（`CORPSES_SPENT_THIS_GAME`），9 本局锁过的法力合计（`OverloadThisGame`），10–15 为 0。**对方的尸体两格**：builder 读 `Actions/CorpseRules.cs` 和卡面核实对方是否看得见；看不见就写 0 并在行注释里写明近似。
- 我的卡组行：`Deck` = 我的原型序号（牌表不在统计文件里是 −1），`num[0]` 牌数，`num[1]` 单卡最多几张（1 即高地）。
- 计数行的 16 格：0 区域、1 张数照旧；新加 2 卡的类型（`CARDTYPE`），3 职业，4 费用，5 攻击，6 生命（武器是耐久），7 关键字位（和实体行第 6 格同一套位，抽成共享的 `KeywordBits(Card)`），8 种族，9 传说（`RARITY == LEGENDARY`），10 可收集，11 引擎有行为（`Implemented`），12–15 为 0。
- 候选行：8 行，不足补空（`Deck` 为 −1）；每行的五个数照 12-17 第 1 节。

**`Archetypes`（sim/league/Archetypes.cs）**：

```csharp
public static short[] Profile(IEnumerable<string> cardIds);      // 画像：见下
public static short[] ProfileOf(Controller player);              // 从玩家看得见的全部牌现算（引擎的 Controller 不带牌表）
```

`ProfileOf` 用和计数行同一段的来源：牌库、手牌、双方可见的墓地里的自己那张、弃掉的、打过的（`PlayHistory` 的来源卡）、奥秘——抽一个共享的 `ObservableIds(Controller)` 助手，计数行和画像都走它，两边不会漂。被移出对局的牌（`Generic.LeaveTheGame`）不在这些段里，画像会少几张——近似（计数行的总数同样少），12-16 第 1 节那条「几段合计等于牌表」的 proof 管它的口径。每个 Build 现算一遍的开销是几百个实体的遍历；第 3 步量耗时如果它热了，按局缓存。

画像 49 个数，次序固定：0 牌数，1 单卡最多几张；2–7 随从、法术、武器、场所、英雄牌、其他各几张；8–14 随从按费用 0–1/2/3/4/5/6/7+ 各几张；15–21 法术同样七档；22 传说几张；23–35 带亡语、战吼、发现、奥秘、嘲讽、圣盾、吸血、突袭、冲锋、风怒、剧毒、复生、冻结的牌各几张；36–46 野兽、恶魔、龙、海盗、鱼人、元素、机械、亡灵、纳迦、图腾、野猪人各几张；47 非中立，48 中立。全部数值取自引擎的卡表；未占的槽写 0（总数 49，`ProfileLen` 52 的尾部留 3 个 0）。

**样本文件 `solostone-samples/3`（写：Samples.cs；读：samples.py；C# 读回：SampleWriter.Reader）**：

- Magic `"LSAMPLE3"`（8 字节）；每行数个数照旧（int）；卡表词表照旧；**原型词表每条多 52 个 short 的画像**（名字串、职业串、占比 int、画像 52 × short）；说明串照旧。
- **每局**在格式 2 的块上多写：我的画像 52 × short（紧跟两个原型序号之后）。
- **每个决定**：48 字节头照旧（`actions` 字段现在写动作张量的行数）；然后状态行块（行数 int，行 = 卡 int + 第二卡 int + 原型 int + 16 short = 44 字节，同格式 2 的行）；**然后动作块**（动作数 int，行同样是 44 字节、排法同现在的动作行）；然后答案照旧（下标 / −1 / 换牌留掩码 / −2 加访问次数尾巴）。
- 状态行里不再有种类 11 的动作行；`KINDS` 17（0–16）。

**ONNX（2b 的接口，结构不变）**：

- 输入：`card`、`card2`、`deck`、`kind` int64 `[批, 171]`；`num`、`valid` float `[批, 171]` / `[批, 171]`；`a_card`、`a_card2` int64 `[批, 512]`；`a_num` float `[批, 512, 16]`；`a_valid` float `[批, 512]`；`is_action` float `[批, 512]`；`deck_num` float `[批, 9, 52]`；`deck_valid` float `[批, 9]`（0 我的牌表，1–8 候选行次序）。
- C# 把动作行嵌进主干的最简做法：`a_card/a_card2/a_num` 经同一套嵌入后拼在状态行序列后面（683 行），`logits` 从动作位置读——这是现状（价值读全部行）在新区间上的平移，指针式重构在路径第 3 步。
- 输出照旧四个：`logits`、`value`、`keep`、`unseen`。
- **ONNX 元数据**（`torch.onnx.export` 的 `metadata_props`... 实际用 `model.SetMetadataProps` 或导出后用 onnx 库补）：键 `card_vocab`（`\n` 连接的卡牌 ID，次序同词表）、`arch_vocab`（`\n` 连接的原型名）、`deck_profile_len` = 52。`NeuralPolicy.Session(path)` 建会话前逐一核对 `CardIndex.Ids` 和 `Archetypes.Table` 的名字，对不上抛 `InvalidOperationException`，消息说出第一处不同（第几个、两边各是什么）。
- `RefuseUnseenCards` 开关（`NeuralPolicy` 静态属性，默认 true）：开着时 `unseen > 0` 的叶子照 12-17 拒答；关掉照常评估。计数照旧。

**模型（tools/league/train/model.py，2b 只换接口不换结构）**：`Net.__init__` 加 `profiles: int = 52`；`deck_num` 经 `nn.Linear(52, dim)` 投影加到候选行和我的卡组行、我的卡组行那份加到第 18 行（`FixedRows - 1`）的行向量上；动作张量经同一套嵌入拼进序列。`INPUTS`/`OUTPUTS` 按上面改。

## 任务（1–5 可并发派给便宜子代理，文件互不相交；6 是主代理的收口）

### Task 1: 观察编码格式 3（C#）

**Files:**
- Modify: `sim/league/Observation.cs`（行布局、资源行、卡组行、计数行内容、动作张量、`KeywordBits`）
- Modify: `sim/league/Archetypes.cs`（`MaxCandidates` 8 的装载检查、`Profile`/`ProfileOf`）
- Test: `tests/league/ObservationProof.cs`（`league-observation` 加段）

**Interfaces:**
- Produces: 上面「钉死的共享 API」里 `Observation` 的全部新字段和 `Archetypes.Profile/ProfileOf`；Task 2、3、4 都吃它。
- Consumes: 引擎的 `Character.Armor`、`Hero.Fatigue`、`Controller.OverloadOwed/OverloadLocked/OverloadThisGame`、控制者身上的 `CORPSES`、`CORPSES_SPENT_THIS_GAME`（先在 `Actions/CorpseRules.cs` 核对读法）。

- [ ] **Step 1: 写 proof 的新段**（先写测试）：在 `ObservationProof.cs` 加场景，每个断言自己的注释写卡号：
  - 资源行：手搭局面给英雄 10 点甲（`Character.GainArmor` 或 `ArmorTask`）、英雄疲劳过一次、这回合打一张过载（2）牌、死骑死一个己方随从 → 两行资源各自的数；
  - 资源行只用公开信息：现有的「暗牌打乱编码不变」场景自动覆盖新行（跑一遍确认）；
  - 候选 8 行：统计文件里牧师 3 个原型 → 3 行有效 5 行补空；手工构造 9 个原型的元数据 → `Archetypes.Load` 抛错；
  - 我的卡组行：`Deck` 是自己的序号；一副没登记的牌表是 −1、`num[0]` 是牌数；
  - 卡组画像：一副手搭的 5 张牌的牌表，`Profile` 的每个数和手算的一致（卡号写注释）；
  - 计数行带内容：墓地里放 鬼灵爬行者 `FP1_002`（亡语：召唤两只 1/1 的鬼灵蜘蛛）→ 第 2–11 格和卡表一致（费用 2、亡语位、野兽）；
  - 计数上限 128：手搭 129 组 → `CountLimit` 位置起（诊断，不是门）；
  - 动作张量：一个有 5 个合法动作的决定 → `ActionCount == 5`，`ActionCard/ActionCard2/ActionNum` 和旧的行排法逐格一致；状态行数 = 18 + 手牌 + 场面 + 1 + 计数。
- [ ] **Step 2: 实现**（整文件一次写）：按「钉死的共享 API」改 `Observation.cs` 和 `Archetypes.cs`；`MaxCandidates` 的装载检查从 3 改 8；对方尸体两格按核实的结论写（看不见就 0 + `// 近似：` 注释）。
- [ ] **Step 3: 静态自检**并写进报告：usings 全；`Num` 的 16 格每格写了什么在行注释里；没动 `tests/league` 以外的文件；引擎没动。
- [ ] **Step 4: 报告**：改动清单、对方尸体的核实结论、 proof 新段的断言数。

### Task 2: 样本写出格式 3（C#）

**Files:**
- Modify: `sim/league/Samples.cs`（Magic、原型词表带画像、每局带我的画像、决定带动作块）
- Test: `tests/league/SamplesProof.cs`（`league-samples`）

**Interfaces:**
- Consumes: Task 1 的 `Observation` 新字段（`ActionCard/ActionCard2/ActionNum/ActionCount/MineProfile`）、`Archetypes.Table[i].Profile`。
- Produces: 格式 3 的字节排法（上面钉死的一节）；Task 3 复用同一个 writer。

- [ ] **Step 1: 改 proof**：`league-samples` 的读回断言加：Magic 是 LSAMPLE3；原型词表每条带 52 个 short；每局块多 52 个 short；一个决定的动作块行数等于 `ActionCount` 且逐格等于观察的动作张量；状态行里没有种类 11。
- [ ] **Step 2: 实现**：`SampleWriter` 按钉死的排法写；`Reader` 同步读（它是 proof 用的读回器）；访问次数尾巴、换牌掩码、头字段全部照旧。
- [ ] **Step 3: 静态自检**：头 48 字节没动；`ROW_BYTES` 44 没动；新旧字段对照表写进报告。
- [ ] **Step 4: 报告**。

### Task 3: 重演记录转样本（C#）

**Files:**
- Modify: `sim/league/ReplaySamples.cs`
- Test: `tests/league/ReplaySamplesProof.cs`（`league-replay-samples`）

**Interfaces:**
- Consumes: Task 1 的观察新字段、Task 2 的 writer；重演记录的内嵌牌表（`ReplayRecord.DeckInfo`）算两边的画像（`Archetypes.Profile`）。

- [ ] **Step 1: 改 proof**：现有「转换器的样本和直记的逐决定一致」场景在格式 3 上照旧成立（状态行、动作块、原型对、我的画像都一致）；原型对不上时我的画像仍按记录的牌表算。
- [ ] **Step 2: 实现**：采样钩子取观察的新字段写进 writer；记录没有牌表时我的画像全 0 并在报告里说明。
- [ ] **Step 3: 静态自检 + 报告**。

### Task 4: 神经策略打包与词表核对（C#）

**Files:**
- Modify: `sim/league/NeuralPolicy.cs`（输入张量、`Session` 的核对、`RefuseUnseenCards`）
- Test: `tests/league/` 里 `league-neural-policy` 所在的 proof 文件（先 `grep -rn "league-neural-policy" tests/league --include=*.cs` 找到它）

**Interfaces:**
- Consumes: Task 1 的观察新字段；ONNX 输入名字和形状按「钉死的共享 API」的 ONNX 一节。
- Produces: 词表核对的异常类型和消息格式（Task 5 的测试依赖它出错的样子：`InvalidOperationException`，消息含 `card vocab differs at` 或 `arch vocab differs at`）。

- [ ] **Step 1: 改 proof**：同种子确定性照旧；`unseen` 拒答/开关两个场景；词表对不上的模型（proof 里造一份改了一个 ID 的元数据的最小 ONNX 不现实——改为：`Session` 的核对逻辑抽成内部静态方法 `CheckVocabulary(string[] cardVocab, string[] archVocab)`，proof 直接调它：差一张抛错且消息含位置，全对不抛）。
- [ ] **Step 2: 实现**：打包按新张量（状态 171 行、动作 512 行，都补空）；`Inputs()` 的 DenseTensor 形状照 ONNX 一节；`deck_num`/`deck_valid`（`[1, 9, 52]`、`[1, 9]`）：第 0 份 `MineProfile`，第 1–8 份按候选行的 `Deck` 序号取 `Archetypes.Table[i].Profile`，不是候选的行全 0 且 `deck_valid` 为 0。
- [ ] **Step 3: 静态自检 + 报告**（报告里写明：MctsPolicy 这一单元不动，第 3 步接评估器时改）。

### Task 5: Python 训练器读格式 3、网络换接口、ONNX 元数据

**Files:**
- Modify: `tools/league/train/samples.py`（MAGIC、原型词表带画像、每局我的画像、动作块、KINDS 17）
- Modify: `tools/league/train/model.py`（新输入、`deck_num` 投影、元数据写出）
- Modify: `tools/league/train/train.py`（检查点按卡牌 ID 和原型名存、装载时按 ID 对齐、新卡是小初值行）
- Modify: `tools/league/train/fixture.py`（最小模型按新接口重生成 `tests/league-tools/data/tiny-policy.onnx`）
- Modify: `tests/league-tools/test_train.py`（读回、对齐、元数据的测试）

**Interfaces:**
- Consumes: Task 2 钉死的字节排法（两边的字段一一对应，名字对不上就是 bug）。
- Produces: `Samples` 数据类的新字段（`mine_profile: np.ndarray  # int16 [G, 52]`、`deck_num/deck_valid` 由 `Batch` 现算）、`Net` 的新签名（`Net(vocab, width=16, dim=64, heads=4, layers=2, kinds=17, decks=1, profiles=52)`）。

- [ ] **Step 1: 写测试**（先写）：读一局手写的格式 3 文件，一局在最后一个字节结束；画像和原型词表读回一致；动作块行数和头里的 `actions` 一致；`Batch` 里 `deck_num[0]` 是那局的我的画像、`deck_num[1+i]` 是候选 i 的画像、无效行是 0 且 `deck_valid` 为 0；旧词表的元数据读进长了三张卡的词表按 ID 对齐、新卡嵌入是小初值（方差 < 0.001）、老卡逐个相同；`CheckVocabulary` 的镜像测试（Python 侧不实现，只测 C# 的约定串在元数据里）。
- [ ] **Step 2: 实现**：`samples.py` 读格式 3；`model.py` 按新接口；导出用 onnx 库把词表写进 `metadata_props`（键 `card_vocab`、`arch_vocab`、`deck_profile_len`）。
- [ ] **Step 3: 静态自检 + 报告**（torch 环境在 `private/venv-train`，子代理不跑训练，只写文件；fixture 重生成由主代理做：入口用 `grep -n "__main__\|def main" tools/league/train/fixture.py` 找，在容器里跑）。

### Task 6: 主代理收口（编译、跑、修、对拍、量具、提交）

**Files:** 全部上面的产物 + `docs/WILD_LEAGUE_TRACKER.md` 2.1。

- [ ] **Step 1: 一次编译**：`bash tools/league/container.sh --fast 'dotnet build sim/league/LeagueSim.csproj -c Release 2>&1 | tail -n 30'`；按错误清单用 SendMessage 发回原代理修（它带着上下文，便宜）；最多两轮，还不行就主代理自己修。
- [ ] **Step 2: 全套 proof**：`bash tools/league/container.sh --fast 'dotnet run -c Release --project tests/league/LeagueProof.csproj -- --league-observation-only --league-samples-only --league-replay-samples-only --league-neural-policy-only'`，红了按 PITFALLS 的规矩修，不改期望值。
- [ ] **Step 3: 重生成 fixture 与对拍**：容器里跑 fixture 重生成 `tests/league-tools/data/tiny-policy.onnx`（`python -I -B -m tools.league.train.fixture`，在 `tools/league/train` 的包路径下）；`--league-neural-parity-only` 过；工具测试 `python -I -B -m unittest discover -s tests/league-tools -p "test_*.py"` 过。
- [ ] **Step 4: 真样本链路**：容器里用 `line-boarlock` 采一小批格式 3 样本（`--sample-seats both`，落 `private/`），`fit` 三轮 → `dump` → `parity` ok；`evaluate` 出表。
- [ ] **Step 5: 量具 + tracker**：`python -I -B tools/league/numbers.py --gauge`；tracker 2.1 的行更新（proof 数、工具测试数、格式 3 落地、ONNX 元数据、词表核对）；PITFALLS 有新坑就写。
- [ ] **Step 6: 提交**（一次，不推送）：`git add` 本单元的文件（不含另一会话的 survey 文件），消息 `feat: sample format 3 ...`。

## 派工与验证次序

1. Task 1–5 五个便宜子代理并发（文件互不相交；每个 brief 带：spec 和本计划的路徑、「钉死的共享 API」一节全文、对应 PITFALLS 小节、预算 ≤80 请求、「报告前结束自己的后台等待」）。
2. 报告齐了 → Task 6 主代理收口。
3. 全绿提交后，第 3 步（评估器 + 搜索 + 指针头 + 量耗时）另写计划。
