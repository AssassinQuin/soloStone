# HearthPilot 的教训和可借用的设计（2026-12-18）

> 对象：[AmazingAmbudance/HearthPilot](https://github.com/AmazingAmbudance/HearthPilot)，commit `f417243`（2026-12-16），标准模式 37.2.2，AGPL-3.0。只读，本仓库的代码没动。
> 标记：〔原文〕是我读了那一行，`路径:行号` 都指这个提交；〔代理〕是只读子代理读了并给了行号，我没有重读；〔自述〕是作者的说法，仓库里没有证据。
> 它的引擎 FasterStone 和本仓库同出 KeyStarr/SoloStone `8f58654`，它的引擎结论要对照我们这份看（第三节第 9 条、第二节 D1）。
> 写给路径第 4 步（抽世界的设计）、第 6 步（第 0 轮样本）、第 7 步（网络和训练）、第 10 步（循环的设计）当输入。都是输入，不是决定；要负责人定的列在第五节。
> 源码的本地镜像在 `references/ext-bots-2026-12-18/raw/HearthPilot/`（已忽略，不入库）。没了按第七节重取。

## 结论

1. **路线和我们 12-17 定的是同一条**：搜索自博弈，策略头学搜索的结果，PPO 弃了。它的三次 RL（v6rl PPO、v72 PPO、GRPO）都停在同一个平台，写明"不再加轮数"。
2. **对第 4 步（抽世界）最要紧的三条**：己方牌库的顺序我们的设计里没写；它"泄露和先验几乎没影响"的结论只在"线打到回合末为止"时成立；世界装不进引擎时要有去处。
3. **对第 6 步（往后模拟的标签）最要紧的一条**：从真实局面克隆、只换随机种子，K 局的未来抽牌完全相同。它量到这样得出的 +4.3 个点"主要是提前知道未来的价值"。我们的 `Game.CloneForSimulation` 就是这种克隆。
4. **评测**：它用同种子换先后手配对、至少 200 个种子、McNemar 的 p 值、留出的测试种子段、事先写好要评什么。我们已有配对和 55% 的门，缺后三样。
5. **强度来自搜索**（都对 v5）：0 搜索 18.2%，Best-of-8 30.6%，ISMCTS 256 次模拟 57%。网络 14M 参数、训练约 3 万局时是钻石 5〔自述〕。
6. **引擎**：它相对 `8f58654` 改了 120 个文件（91 个非卡牌），其中 35 个我们没动过。它 issue #2 报的三个疑似 bug，我们这份是同样的代码。

## 一、它是什么

- **定位**：标准模式的离线决策研究。模拟器里采自博弈轨迹，专家迭代（ExIt）训策略和估值，同种子换先后手的配对对局比较搜索方案（`README.md:5`）。
- **构成**（`README.md:13–22`）：.NET 10 的模拟与搜索进程（SabberStoneCore + HsSim），经二进制 TCP 连 Python 推理服务（PyTorch）；训练器 AutoStoneNet 是"实体与历史 Transformer"。另有一个只读客户端读官方 `Power.log`、显示建议浮窗，**不含点击执行层**（`README.md:7`）。
- **规模**：3 个提交（2026-12-14 一次性发布），分析时 105★ / 32 fork。Releases 的 V6 有三个检查点（各约 53 MB）和一份卡牌文本向量。
- **网络**（`exp/train_autostone.py:45–71`）：d_model 256、8 头、ffn 1024、历史 3 层 + 状态 3 层。B 站演示视频（BV1DnCiz2EYU，2026-12-09）自述 14M 参数、用天梯热度前 50 的卡组训练约 3 万局、当时钻石 5。README（12-14）称 v6 上了传说〔自述〕。
- **成绩**（`README.md:111–115`，都是打它自己的基线）：v5 对启发式 GoldenPilot 57.39%（1,000 局）；v6 对 v5 61.67%（1,258/2,040）；当前检查点对冻结的 v6：1,600 局 56.38%，400 局 60.25%。蛋战单牌组 v6 对 v5 81.25%（325/400）。

## 二、踩过的坑

### A. 评测

**A1. 弱打弱，量出来的提升是假的。**〔原文〕`docs/REPORT.md:91–159`（更新 3）。
早期的实验框架里，"规则搜索"是每回合 40 或 80 个节点的 `TurnBeam`，估值器在注释里自称 legacy；SoloStone 正式的 AI（`GoldenPilot`）是每回合 28,000 个节点、按打法书估值、带反手搜索和斩杀搜索。
回放统计：旧搜索一半的回合浪费法力（回合末未用法力 4.66，`GoldenPilot` 0.67），一半以上的回合留着能打的攻击。
防战对 19 套对手：旧搜索互打 77.4%；陪练换成 `GoldenPilot` 掉到 7.4%；在弱环境里训出来的 v2 价值模型是 4.8%，比不还低 2.5 个点（区间 [−4.2, −1.0]）。作者的原话：它学到的是一个"对手会浪费回合"的世界。
旧估值器把手里每张牌算作 `2 + 1.8 × 费用` 分，所以奥术飞弹、光环这类牌几乎永远留在手里（`docs/REPORT.md:101, 112`）。
对我们：贪心和随机只用来测模拟器（12-17 已定第 3 条），对局和标签走线策略或搜索；每一轮的比较对象是上一轮模型的搜索。

**A2. 局数不够就看趋势，看到的是均值回归。**〔原文〕`docs/IMPROVEMENT-PLAN.md:19–28, 66–74`；`docs/REPORT.md:308`。
100 局的 95% 区间约 ±9 个点，64 局约 ±11 个点。一次 Best-of-8 评测中途报"64 局时 35.5%"，最终是 30.6%。50 个种子里 26 个先后手都输、7 个先后手都赢：卡组对位决定了大部分结果。
它的规矩：做决定至少 200 个种子（400 局），同种子先后手配对，报 McNemar 的 p 值；6800000 段做开发集，7000000 以上是测试集，只在里程碑时用一次；要评哪些 checkpoint 提前写下来，不报中途数字。
对我们：配对和 55% 的门已有。McNemar、测试种子段、事先写 checkpoint 名单见第五节。

**A3. 排除掉的局会带来偏差。**〔原文〕`docs/IMPROVEMENT-PLAN.md:73`；`docs/REPORT.md:210, 331`。
SabberStoneCore 的 `OverflowException` 一次弄坏 2 局，都是先手。被排除的局不是随机的。它的配对统计只用两边都打完的种子，出错的局单独数。
对我们：第 3 步"没打完的局数单独报"、第 6 步"采集时崩了的局数是 0"是这个方向。配对比较时还要看崩局是否偏向某个座位。

**A4. 对位少、陪练弱，数据里学不到东西。**〔原文〕`docs/REPORT.md:163–212, 272–347`。
打脸法、法术萨等几套的陪练对防战只有 1%–8% 的胜率，训练数据几乎全是输局。只有 4 副对手时，"对手是萨满"这个特征的权重很高，换环境要重新采数据。
对我们：12-17 第 6 节已经要求"按原型列出局数、打完的比例、对上一轮的胜率"，并写了组合技原型头几轮赢不了的风险。

### B. 训练

**B1. RL 的信号太稀。**〔原文〕`docs/IMPROVEMENT-PLAN.md:43–47, 142–145`。
GRPO 每四局一组，只有 53% 的组胜负不一致（对 v6fast 只有 38%）；一轮约 3,000 局，等于每轮只有两三个组有有效梯度。全知的 critic（看得到所有手牌）价值损失 0.47–0.52，只比普通 critic（0.51–0.57）好一点：胜负里很大一部分是抽牌的随机性。一个组合技要连续几个低概率动作同时被采到，这种局数学不到。三次 RL 停在同一个平台，停做。
对我们：PPO 推迟（12-17 路线表）有了旁证。

**B2. 行为克隆会把老师的毛病学进去。**〔原文〕`docs/IMPROVEMENT-PLAN.md:38–41`。
老师是束搜索：每一层给中间局面打分、只留前几条线，"先亏场再打组合技"的起手在中途就被剪掉，学生学到的先验里这类起手概率很低。它的斩杀检查只按攻击力从高到低打脸，不会算法术和组合技斩杀。
对我们：第 0 轮的老师是野猪术的线策略，学生也会学进它的盲区。从第 1 轮起策略头的答案换成搜索，正是它最后走的方向。12-16 第 3 节已经写明"贪心找不到要多张牌连起来的终结，所以终结标签是实际可行终结的下界"。

**B3. 只学赢局、只学被选的那一步、锚在 BC 上，都会丢信息。**〔原文〕`docs/IMPROVEMENT-PLAN.md:49–58, 106–113`。
旧的 ExIt 模式只用赢了的局的步骤，用 AWR 加权模仿被选中的一个动作，KL 锚在 BC 上：丢掉了输局，也丢掉了搜索对其余候选的评价，BC 锚还把策略往束搜索的味道上拉。
改法：用全部对局；锚换成上一轮的自己，或者让对 BC 的 KL 在几轮内衰到 0（默认 0.01→0.003，第 3 轮起为 0，`exp/train_autostone.py:3326–3330`）。
对我们：我们的策略头学根访问次数的分布（天然带全部候选），价值头学全部对局的真实输赢。这一条已经避开。

**B4. 输赢标签的信息量有上限。**〔原文〕`docs/DEV-PLAN-SIMLABEL.md:11–23`；`docs/DEV-PLAN-DELTAV.md:22–26`。
只用终局输赢做 BCE 的价值网络，AUC 卡在约 0.80，和 AAIA'17 炉石胜率预测赛的冠军一样。只训 V 的离线诊断最多 +0.002；用旧 V 自举的 λ 回报"没有带进任何新信息"；截断展开（往后 2 个半回合再用 V 打分）"99% 的世界最终还是落到 V 上"，另一个基准掉 7–13 个点。
同一决策下，候选之间的胜率差中位数只有约 0.09；V 判断整局谁占优还行，区分"多换掉一个 2/1"这种局面，误差可能大于 0.09。
对我们：12-16 的反目标"不拿模型自己的预测当正确答案"同向。价值头不要指望靠自举目标涨；候选之间差得细的地方靠搜索，不靠 V。

**B5. 加大 K、在更强对手的数据上做 BC 或微调 V，都不显著。**〔原文〕`docs/DEV-PLAN-DELTAV.md:7–20`。
K32 / K64、v63 数据上的策略 BC 和价值微调、各种反手回应、离线联合重训，"结果都不显著或为零"。此前十几个变体对 v5 都在 49%–52%（`docs/DEV-PLAN-SIMLABEL.md:9`）。
对我们：第 10 步定"每个决定多少次模拟"时，别默认越多越好，要量。

**B6. 特征里的实现痕迹会给价值带来"幻影税"。**〔原文〕`docs/REPORT.md:360–375`。
回合末的视图里有已经失效的特征；全局法术计数器实体生成时价值有一个不连续；无序区域（Zone 3、6、7）的槽位号被读了进去。mask v3 把这些抹掉后，对存档臂 +8.00 个点（λ=0，p=0.0035）；mild 检查点 +10.00 个点（λ=.002，p=0.00042）。
对我们：不写手工局面特征（评估器设计的反目标）是对的。要查的是计数行、资源行里有没有引擎自己的记账实体被当成可见信息编码进去。

### C. 搜索和抽世界

**C1. 采样世界里用了对手的真实牌表。**〔原文〕`docs/REPORT.md:56–87, 317`。
实验框架的 `World()` 用对手的真实牌表填看不见的手牌和牌库，真实对局里拿不到。修掉以后三个先验的差值全在噪声内（点估计 −0.39 到 +0.13，区间都跨零）；每个路线采样 8 个世界（默认 3 个）也没有收益。
原因写得很清楚：价值模型的特征只读对手手牌的张数，不读具体是哪些牌；采样世界只影响己方回合里的随机效果和回合结束时对手抽的那张牌。
对我们的限度（我的推断）：我们的模型输入同样不带暗牌（评估器设计第 98 行的反目标），"输入这一侧不敏感"大概率也成立。但它的线打到回合末为止，对手的暗牌只经"回合末抽一张"起作用；我们的树没有深度上限，会走进对手的回合，抽出来的手牌直接决定对手能怎么回应。这个结论不能原样搬。

**C2. 环境里只有一套牌的职业，`meta` 先验等于知道对手的牌表。**〔原文〕`docs/REPORT.md:84`。所以它先默认 `class`，后来改成 `pool`。
对我们：职业只有一个原型时候信念是平凡的，评估表"锁定"一项要单独看这些职业。

**C3. 世界装不进引擎要有去处。**〔原文〕`docs/REPORT.md:83`；`exp/TurnValueExperiment.cs:347–363, 542`。
按先验抽的牌表有一小部分装不进引擎（`InvalidOperationException` 或 `ArgumentException` 算 `UnusableWorld`）：7,600 局里合计 126 次。它的世界是几条路线共用的，所以"一个世界要么留给所有路线，要么对所有路线都丢掉"；某条路线的 3 个世界全失败，退回规则搜索的首选路线；一个都不剩就跳过这个根。
对我们（我的推断）：我们每次模拟各抽一个世界，装不进去时这一次模拟作废，不偏向任何动作。要补的是把作废率按原型列进每一轮的表。

**C4. 往后模拟偷看未来的抽牌。**〔原文〕`docs/DEV-PLAN-SIMLABEL.md:32–39`。
真值展开是克隆真实对局再重设随机种子；引擎默认从牌库顶抽牌（`DrawWithRandom = false`），64 次展开里双方未来抽到的牌和真实对局完全一样，变的只有卡牌的随机效果。284 个局面里有 53 个，所有候选的真值胜率完全相同。所以 +4.3 个点（±1.5，280 个局面）"主要是提前知道未来的价值，不能当作公平条件下的收益上限"。
对我们（读了代码）：`Game.CloneForSimulation` 是"独立、显式种子的随机数，实体照原样克隆"（`engine/SabberStoneCore/src/Model/Game.cs:1968–1970`）。往后模拟的副本用它（`sim/league/ReplayPlayer.cs:1042, 1093`），第 3 步的搜索也用它（`sim/league/Search.cs:139`，`db95c13`）。我们的引擎同样从牌库顶取（`Model/Zones/DeckZone.cs:96–99`），`sim/league` 从没设过 `DrawWithRandom`。所以往后模拟的 K 局未来抽牌相同，搜索的副本里两边的真实牌序都在。终结、威胁两个标签只看一两回合，受影响小；路线标签按终局痕迹聚类，受影响大。

**C5. 己方牌库的顺序，玩家自己也看不见。**〔原文〕`exp/FairWorld.cs:15`；`exp/TurnValueExperiment.cs:375–376`；`exp/AdvisorEngine.cs:2043–2067`。
它每个世界把己方牌库里未知的槽从自己的牌表里重抽（"你知道自己有哪些牌"）；实时建议里己方剩余牌按张数记（`TrackOwnDeck`、`ExplicitOwnDeck`），不按顺序。
对我们：12-17 第 8 节"抽世界"的四条都是对手的暗牌，己方牌库的顺序没写。自博弈里两边的搜索都知道自己的下一张，交付的顾问在真实对局里没有这个顺序。

**C6. 回合中途打分会继承束搜索的剪枝习惯；回合末的状态上 V 才准。**〔原文〕`docs/IMPROVEMENT-PLAN.md:12, 97`；`docs/REPORT.md:373`。
它保留"只在回合末打分"。外部蛋战的回合末状态 4,965 个，AUC 0.767。代价：一回合平均 4.4 个决策，每个决策和老师首选一致的比例只有 54%，逐步选会累积误差。
对我们：我们的树每展开一个节点问一次网络，没有"只在回合末"的限制。这是一个可以 A/B 的维度，不是谁对谁错。

**C7. 每步一次 GPU 往返，一回合重复搜 4.4 次。**〔原文〕`docs/IMPROVEMENT-PLAN.md:100–101`；`exp/AutoStoneAdvisor.cs:44`。
改法：K 条线同步推进、每步批量求值；执行完一个动作后，实际局面和模拟的一致（没有抽牌、发现、随机效果）就沿用上次找到的整回合线。实时默认开着计划复用。
对我们：网络调研已经量过"CPU 上攒批反而更慢"。计划复用对交付的顾问有用（少搜），对自博弈采样是可选项。

### D. 引擎

**D1. 三个疑似的基础引擎 bug，我们这份是同样的代码。**〔原文〕它的 issue #2（2026-12-17）报的，我读了我们这几行，没对照规则来源，没改：
- 过载锁定没有上限：`engine/SabberStoneCore/src/Actions/Generic.cs:851` 累加 `OverloadOwed`，`Model/Game.cs:1302` 回合开始照搬成 `OverloadLocked`，`Model/Entities/Controller.cs:147` 的剩余法力可为负。
- 武器的延迟销毁按英雄记：`Model/Entities/Weapon.cs:127` 往 `Game.ClearWeapons` 里加的是英雄的实体号，换刀后可能误删新刀。
- `Weapon.HasDeathrattle` 的 getter 只读卡牌定义（`Weapon.cs:140`），`Minion` 的会读实体标签（`Minion.cs:543`）。
是否属实、按哪条规矩修，由负责人定。

**D2. 未实现的卡让整套牌载不进来，或者被静默近似。**〔原文〕`docs/REPORT.md:220`（`BE_EVENT_103` 没实现，拉法姆术载入不了）；`exp/AdvisorEngine.cs:736–759`（实时建议里未实现的卡换成白板随从或幸运币，记一条警告）；冒烟测试里有 5 张这样的卡（`exp/AdvisorLiveSmoke.cs:649–656`〔代理〕）。
另：引擎的组牌校验不查是否满 30 张，一套 20 张的牌被接受（`docs/REPORT.md:221`）。我们的载入查不查张数，我没查。

**D3. 长时间跑下来有偶发崩溃。**〔原文〕`docs/REPORT.md:331`。
约 13 万局里 4 次进程级的 CLR 致命错误（`0x80131506`，崩在 `FairBotState.Mask` → `Enumerable.OfType`），同一个种子重跑不崩；另有 7 局抛 `NullReferenceException` 或 `IndexOutOfRangeException`。驱动跳过出错的种子继续跑，配对统计只用两边都完成的局。
对我们：第 11 步"可中断续跑"要有这个准备；崩局按种子记下来，看是否集中在某些卡上。

### E. 工程纪律

它每份计划开头都有一段"全局规则"（〔原文〕`docs/DEV-PLAN-SIMLABEL.md:52–64`、`docs/DEV-PLAN-DECKFOCUS-CLOCK.md:12–26`）：

- **种子分段**：训练、留出、开发、筛选、确认各用一段，开工前核对这段没被用过；7000000 以上永远不碰。
- **判定标准事先写好**：不在筛选种子上调参；看过筛选结果之后改的任何东西，换到确认种子重测。
- **新功能一律加开关、默认关闭**：关着时决策逐字节一致；改动后基线重跑 200 局，和原结果的一致率不低于 95%。
- **组合技护栏**：先测出基准（lethal116 89.66%、setup70 41.43%），之后每个版本不得比基准低 3 个点以上。
- **每个过线检查点先汇报**，再决定是否继续投算力。

对我们：我们已有"同种子重跑逐字节一致"的游戏日志 proof。开关默认关闭且逐字节一致、组合技护栏这两条可以用到第 5、11 步；野猪术的线策略老师就是现成的护栏尺子。

## 三、可借用的设计

### 1. 评测协议

〔原文〕`exp/eval_autostone.py:169–250`。

- **对局**：同一种子打两局、先后手互换；文件里出现重复的（种子, 座位）直接报错。
- **一次汇总**：有效局、出错局数、平局；总体和分座位的胜率，各带 Wilson 95% 区间；配对种子数和 both_win / split / both_lose；种子级平均胜率及其区间；平均每决策毫秒、每回合毫秒。
- **和基线比**：gained / lost、差值、McNemar 精确 p 值，只在两边都打完的种子上算。
- **报告**：每个比较写局数、分座位、p 值，并写明"不是天梯胜率"（`docs/REPORT.md:390`）。

### 2. 抽世界

〔原文〕`exp/FairWorld.cs`；`exp/TurnValueExperiment.cs:347–380, 596`。

- **先验表三种**（`exp/FairWorld.cs:10–21`）：`class` 是内置的该职业牌池加上该职业所有可用的标准牌（极小权重）；`meta` 是导入牌池里该职业的牌频；`pool` 是按对手公开打出的牌重加权后的牌池（默认，`inferenceFloor` 取 .02，排除新手借牌）。
- **抽一份 30 张**（`SampleList`，`:63–78`）：每张牌提供第一份副本（权重 min(w, 1)），不是传说的再加第二份（权重 w − 1）；按 Efraimidis–Spirakis 加权不放回抽 30 份。张数上限自动满足。
- **填**（`:80–100`）：从牌表里去掉已经见过的牌（已亮的手牌、场面、墓场、奥秘），填进牌库和手牌里的 `Unknown` 槽；表空了再抽一份。
- **己方**：己方牌库里未知的槽从自己的牌表里抽。
- **种子**：`worldSeed = Salt(种子, 回合, 第几个世界 + 1)`，`Salt = 种子·7919 + 回合·104729 + 世界·196613`；每个世界 `game.SetRandomSeed`。重跑可复现。
- **共同随机数**：EV 重排时前几名在同样 12 个世界里评（`exp/AutoStoneSearch.cs:1630–1635`）。
- **往副本里装牌走的是 `FairBotState.ReplaceUnknown`**，实验代码用 `UnsafeAccessor` 够到这个私有静态方法（`exp/TurnValueExperiment.cs:638–639`）。这一条不该照搬：我们搬牌走引擎自己的路径（AGENTS.md）。

### 3. 对手牌池的贝叶斯推断

〔原文〕`fasterstone/plugin/Npc/DeckInference.cs:15–21`；`docs/REPORT.md:28–52`。

- **式子**：`P(d | plays) ∝ Π_card [(1 − e)·copies_d(card)/30 + e/30]`，d 是池里同职业的一套牌，e 是牌不在表里的机会。乘积取遍对手已经公开打出的牌（墓场、场面、武器里 `CREATOR == 0` 的可收集卡，`exp/FairWorld.cs:32–37`）。
- **回应先验表** = (1 − floor)·Σ_d P(d)·copies_d + floor·职业牌池表。输入只有对手职业、公开打出的牌和公开牌池，注释写明"Never its hand or list"。
- **量到的**：对手公开打出 7 到 13 张后，后验就以 100% 锁定到池子里某一套（`docs/REPORT.md:39`）。在实验框架里换它没有实质影响；正式 AI 互打、双方都认得出牌表以后，被研究的那套牌 −3.16（区间 [−6.45, +0.26]，不显著）。

### 4. 搜索

〔原文〕`exp/AutoStoneSearch.cs`，行号见各条。

- **候选是整回合的线**，最多 16 步（`:1088`）。
- **根动作**：策略的对数概率加 Gumbel 噪声，取前 m 个（`:1020–1024, 1036`）。m = min(合法动作数, min(K, `gumbel_m`))；可能斩杀时 K 取 `lethal_k`，m 至少 12（`:1012, 1024`）。低先验的起手有机会被探到。
- **序贯减半**：阶段数 = ⌈log2(m)⌉（`:1038`）。每个阶段每个活着的根分到的访问数是 min(剩余 ÷ 活根数, max(1, K ÷ (阶段数 × 活根数)))，最后一个阶段花完（`:1059–1067`）；每阶段结束后按 `Rank` 留一半（向上取整，`:1228–1231`）。
- **终选**（`:1699–1709`）：`scale = (c_visit + 最大访问数) × c_scale`；排名分 = 先验 + scale × 该根最好一条线的胜率（或 minmax 归一后的胜率）。
- **默认值**（`exp/train_autostone.py:3311–3315`；`exp/AutoStoneAdvisor.cs:38–46`）：`gumbel_m` 8、`c_visit` 10、`c_scale` 0.5、`rollout_k` 16、`lethal_k` 64；实时另设 `q_agg` world2max、`rollout_temp` 0.7、`plan_reuse` 1、`eot_eval` delta。
- **打分只在回合末**：`eot_eval` 默认 `neural`（`exp/AutoStoneWorker.cs:2350`〔代理〕）。
- **EV 重排**（`:1620–1635`）：完成的线按路径分组，取前 `ev_rerank_top` 条，在共同随机数的 12 个世界里重评。
- **有界策略先验**（`:1793–1796`；`docs/REPORT.md:377–390`）：`score = 胜率 + λ·clamp(log π − max log π, −5, 0)`。λ=.002 时最大的调整是 0.010；1,600 局配对 +5.88 个点（95% 区间 [+3.21, +8.54]，p = 3.04e-5）。动作被它改选的那些决定上，提升 +6.93 个点。
- **可能斩杀时加大预算**：K 提到 64 并升温，只要有一条模拟打出终局胜利就直接采用（`docs/IMPROVEMENT-PLAN.md:102`）。
- **对手反打（回应搜索）的三个毛病和改法**（`docs/IMPROVEMENT-PLAN.md:121–134`，计划里排在 P1 之后）：替对手出牌时没用斩杀求解；用 2 个采样世界的平均值直接替换回合末的价值；每个决策都跑，让每步时间翻倍。改法是先跑对手视角的斩杀求解、和 V 混合、只在危险时触发。

### 5. 策略目标 completed-Q 和训练配方

〔原文〕`exp/train_autostone.py`。

- **目标**（`completed_q_target`，`:1423–1447`）：访问过的根动作用它自己的 Q；没访问过的用 `(v_root + Σ访问 × Q̄) ÷ (1 + Σ访问)` 补上；`σ = (c_visit + 最大访问数) × c_scale × Q`（或 minmax 归一后的 Q）；目标分布 = softmax(logits + σ)。这是 Gumbel MuZero 的一步策略改进。
- **损失**（`:2136–2142`）：对目标的交叉熵 + 价值项（BCE；回合末样本的权重 `eot_vf_weight` 默认 2.5）+ 全知 critic 的 BCE（权重 `priv_vf_weight`）+ 对锚点的 KL + 0.02 × 对自己的 KL + BC 项 − 0.01 × 熵。
- **默认值**（`:3298–3334`）：lr 3e-5、20 轮、每轮 2 个 epoch、`rollout_k` 16、搜索 gumbel、`lam_turn` 0.8、`td_weight` 0.5、`clip` 0.2；锚点用 decay（对 BC 的 KL 从 0.01 降到 0.003，第 3 轮起为 0）。
- **行为克隆**（`:1460–1470`）：标签平滑的负对数似然；有老师软分布时按 `soft_kl_weight` 混 KL。
- **量**：每轮至少 2,000 局，约 1 局/秒，一轮约 35 分钟（`docs/IMPROVEMENT-PLAN.md:111`）。
- **卡牌文本向量**：256 维，`text-embedding-v4`（`exp/build_v82_embeddings.py`〔代理〕）；发布的检查点已含自己的嵌入权重，文本向量是可选的（`README.md:77`）。

### 6. 留牌

〔原文〕`exp/MetaSearchNet.cs:905–943`。
强制留的除外，枚举全部 2^n 种留法；每种用种子 `seed ^ (mask·7919 + 17)` 抽若干次换牌后的手牌，用价值网打分取平均，分最高的留下；可以加一张牌一个的加分。没有模型时退回启发式（`exp/AdvisorEngine.cs:2091–2096`〔代理〕）。
它的校验（`exp/tests/MulliganSamplingVerify.cs:5–67`〔代理〕）：手牌加牌库对每张原始副本守恒；后手恰好留 1 张幸运币；换出的实体从牌库重抽，不复制已在牌库里的副本。这几条可以直接当我们留牌采样的 proof。

### 7. 实时状态还原：不回放，直接注入

〔原文〕`exp/AdvisorEngine.cs`。

- **请求**是一个快照（`:183–252`）：双方英雄、己方手牌、双方场面、己方附魔、己方奥秘、对方任务、对方隐藏奥秘的张数、己方剩余牌、双方死亡随从、对方手牌张数和牌库张数（默认 20）、对方公开打出的牌、上一回合双方打了什么，以及按机制手写的字段（克苏恩的技能和折扣、先驱进度、灌注、尸体、法术学派、青玉魔像等）。
- **建局**（`:352–413`）：双方各 10 张占位牌、不洗牌，开局后双方全部换掉，再清空五个区。先让 `game.Turn = Turn − 1` 写英雄状态，再进到 `Turn`：否则上一回合就有的护甲会被记成"本回合获得"，误触 `BE_559`。
- **未知区**（`:523–559`）：对方手牌放占位；对方隐藏的奥秘只按张数放一个通用占位；己方剩余牌按真实卡入牌库，未实现的换占位；对方牌库放占位。
- **已观察的动作不回放**，只回填上一回合的出牌（`:566–567`）。
- **代价**（我的判断）：每个新机制要加一个字段和一段注入代码；标签和附魔只覆盖写到的那些。我们的日志记录走逐步重放（完整还原 3/31，记忆里 12-16 的数字），两条路的取舍由负责人定。

### 8. 只读客户端

〔原文〕`client/README.md`；`client/power_log_parser.py:1–30`。

- 自己写的正则解析器：`GameState.DebugPrintPower()` 是权威状态，`PowerTaskList` 只用来对齐动画时机；`LoadingScreen.log`、`Decks.log`、`GameNetLogger.log` 跟踪菜单和对局状态。客户端会设置游戏需要的 `log.config`。
- **协议**：标准输入输出，每行一个 JSON；请求类型 `advise` / `choose` / `mulligan` / `winrate`。
- **回退**：没有模型时 `source = "fallback"`（`exp/AdvisorEngine.cs:2335`）；没有重排器时纯走启发式（`:2414, 2470`〔代理〕）。

### 9. 引擎里可对照的改动

做法见第七节。数字是我量的（2026-12-18）：

- FasterStone 的 `engine/SabberStoneCore` 有 1,888 个文件：1,751 个和 `8f58654` 逐字相同，9 个新增，120 个被它改过（91 个非卡牌、29 张卡）。
- 91 个非卡牌文件里，**56 个我们这边在 `8f58654` 之后也改过**，合并会有冲突：`Model/Game.cs`（+785/−96）、`Model/HistoryFacts.cs`（+680/−90）、`Model/Entities/Controller.cs`（+232/−165）、`Model/Zones/Zone.cs`（+172/−34）、`Actions/CostRules.cs`（+136/−55）等。
- **35 个我们没动过**，可以直接对照：`Model/Entities/EntityData.cs`（+194/−17）、`Model/Entities/EntityList.cs`（+104/−20）、`Model/HistoryFacts.ResolutionIndex.cs`（+80/−20）、`Enchants/AuraEffects.cs`（+76/−44）、`Actions/AssembleRules.cs`（+62/−14）、`Actions/CthunRules.cs`（+55/−7）、`Tasks/SimpleTasks/RandomTask.cs`（+29/−0，带牌库谓词的随机选择）等。清单在 `references/ext-bots-2026-12-18/engine-fasterstone-changes.txt`。
- **它的入口**（`fasterstone/engine/SabberStoneCore/src/Model/Game.cs`）：`SetRandomSeed` / `Reseed`（`:167–168`）、带 `suppressPowerHistory` 的克隆构造（`:451`）、`BeginLiveSnapshotHistory`（`:1116`）、`Game.Clone(logging, resetRandomSeed, history)`（`:2369–2371`）。我们这份有没有同名入口，我没逐个查。
- **证明**：`fasterstone/tests/engine-proof/` 1,567 个文件；带 sha256 的 golden 牌池（`exp/tests/goldens/pools/`）；协议冒烟测试（`exp/tests/autostone-protocol-smoke.cjs`）；依赖外部资源的用例在资源缺失时跳过（`README.md:54`）。
- **提速**〔自述〕：写时复制克隆、惰性状态借用、搜索分支缓存，Beam EV 和 Gumbel 搜索各快约 6.65 倍和 6.8 倍（`README.md:32`）。我没有复测。

## 四、和我们的对照

| | HearthPilot | 我们（12-16、12-17 的设计） |
|---|---|---|
| 模式 | 标准 37.2.2，52 套 | 狂野，野猪术先行 |
| 搜索 | 策略提整回合的线，根上 Gumbel 序贯减半，K=16 | MCTS + PUCT，抽一个世界、克隆、下行，每次模拟各抽一个世界 |
| 何时评估 | 只在回合末 | 每展开一个节点问一次 |
| 叶子的值 | 回合末的神经价值，可能斩杀时找一条打赢的线 | 终局用真实结果，否则网络给叶子行动方的胜率 |
| 对手的暗牌 | 先验表抽 30 张，填手牌和牌库 | 候选卡组行 + 信念头（3 个原型），按信念分布抽原型 |
| 己方牌库顺序 | 每个世界重抽 | 设计里没写（C5） |
| 策略头目标 | completed-Q 改进策略 | 根访问次数 |
| 价值头 | 回合末价值，自己的对局的真实结果 | 每个决定的真实输赢 |
| 网络 | 14M 参数，d_model 256，3 + 3 层 | Transformer，指针式策略头，S / M / L |
| 评测 | 同种子换先后手，至少 200 种子，McNemar，测试种子段 | 同种子各坐一次先手，55% 的门 |
| 留牌 | 枚举全部留法 × 抽样换牌 × 价值网 | 网络的换牌头，拒答时全留 |
| 实时 | 直接注入快照 | 逐步重放 |

## 五、给各步的输入（待负责人定）

| 步 | 输入 | 来自 |
|---|---|---|
| 4 抽世界的设计 | 己方牌库的顺序怎么处理 | C5 |
| | 树走进对手的回合以后，抽出来的手牌就是对手回应的来源；C1"没影响"的结论不适用 | C1 |
| | 世界装不进引擎时的去处；作废率按原型报 | C3 |
| | 牌表的抽法可以照 `SampleList`；贝叶斯牌池推断可以当信念头的对照或先验 | 三.2、三.3 |
| | 搬牌走引擎自己的路径，不照搬它的 `UnsafeAccessor` | 三.2 |
| 6 第 0 轮的样本 | 往后模拟的 K 局未来抽牌相同。引擎里有两条现成的路径：`DeckZone.Shuffle()`（`Model/Zones/DeckZone.cs:169`）和 `DrawWithRandom`（`:72`，抽牌时 `:99` 读它） | C4 |
| | 留牌采样的四条校验 | 三.6 |
| | 种子分段写进样本文件的说明 | E |
| 7 网络和训练 | 策略头除了访问次数，还可以记根上各动作的 Q，拿 completed-Q 当目标；游戏日志已经记每个候选的访问和均值（e7e4fe5） | 三.5 |
| | 编码里查实现痕迹（计数器的附魔、隐藏的标记实体） | B6 |
| | 价值头不靠自举目标涨；0.09 这个量级的排序靠搜索 | B4 |
| 10 循环的设计 | 评测的输出加 McNemar、分座位、both_win / split / both_lose、出错局数、平均每决策毫秒 | 三.1 |
| | 留一段测试种子，只在里程碑用；要评的 checkpoint 提前写 | A2 |
| | 加大模拟次数的收益不显著，要量 | B5 |
| | 每个新开关默认关闭，关着时逐局日志逐字节一致；组合技护栏拿线策略老师当尺子 | E |
| 以后 | 实时建议要不要从逐步重放换成直接注入 | 三.7 |
| | issue #2 的三处，对照规则来源定是否修 | D1 |

## 六、HearthStoneHelm

[xingbofeng/HearthStoneHelm](https://github.com/xingbofeng/HearthStoneHelm)（炉石星舵）是把 HearthPilot 当大脑的全自动挂机客户端：Electron + React 的壳，操作层来自 Gitee 的 HSLegendArriver 和 GitHub 的 HSArriver-Moyu（GPL-3.0），读 `Power.log`，或读网易炉石盒子的推荐面板（CEF 调试端口 9222 / OCR），用 pynput、keyboard、Quartz 注入输入。AGPL-3.0，2026-12-16 建，11 个提交。

对我们的用处只有一条：它把 HearthPilot 按提交号钉住（README 的参考版本表写 `f417243`），`hearthpilot/` 目录和上游逐字一致，升级就是整体替换再比 diff。我们读它也照这个办法：钉 `f417243`，它更新后重做第七节的对比。

其余和我们无关：全自动操作违反游戏条款（它的 README 自己写了封号风险），带按卡组秒投和"名次比目标靠前就开局投降"的控分（`arriver/fsm_runtime/rank_stop.py:181`），Windows 包要求管理员权限，首次运行自动下载并执行安装脚本。我们的硬规则里没有服务器、不做自动操作。

## 七、怎么复核

- **取源码**：`GET https://api.github.com/repos/AmazingAmbudance/HearthPilot/git/trees/f417243?recursive=1` 拿文件表，再从 `https://raw.githubusercontent.com/AmazingAmbudance/HearthPilot/f417243/<路径>` 取文件。这台机器上 `github.com` 的 git 传输不通的时候，这两个地址能通。
- **引擎对比**：
  1. `git ls-tree -r 8f58654 -- engine/SabberStoneCore` 拿基线每个文件的 blob 号。
  2. FasterStone 的 `engine/SabberStoneCore` 下每个文件按 LF 归一，算 git blob 号。
  3. 和基线相同的是没改；和本仓库现在相同的是两边都有；其余是它改的。
  4. `git diff --no-index --numstat <基线文件> <它的文件>` 得到增删的行数。
- **本地的清单**（`references/ext-bots-2026-12-18/`，不入库）：`engine-fasterstone-changes.txt`（它改的 120 个文件和增删行数）、`engine-onlyhp.txt`、`tree-HearthPilot.txt`。

## 出处

HearthPilot `f417243`：`README.md`、`NOTICE`、`fasterstone/README.md`；`docs/REPORT.md`、`docs/IMPROVEMENT-PLAN.md`、`docs/DEV-PLAN-DELTAV.md`、`docs/DEV-PLAN-SIMLABEL.md`、`docs/DEV-PLAN-DECKFOCUS-CLOCK.md`；`exp/FairWorld.cs`、`exp/TurnValueExperiment.cs`、`exp/AutoStoneSearch.cs`、`exp/AutoStoneAdvisor.cs`、`exp/AdvisorEngine.cs`、`exp/MetaSearchNet.cs`、`exp/train_autostone.py`、`exp/eval_autostone.py`；`exp/AutoStoneWorker.cs`、`exp/AdvisorLiveSmoke.cs`、`exp/build_v82_embeddings.py`、`exp/tests/MulliganSamplingVerify.cs`（〔代理〕）；`fasterstone/plugin/Npc/DeckInference.cs`；`fasterstone/engine/SabberStoneCore/src/Model/Game.cs`；`client/README.md`、`client/power_log_parser.py`。
它的 issue #2（2026-12-17）；B 站视频 BV1DnCiz2EYU（2026-12-09）的标题和简介〔自述〕。
本仓库：`docs/superpowers/specs/2026-12-16-value-network-v2-design.md`、`2026-12-17-value-network-v2-revision-design.md`、`2026-12-17-value-network-evaluator-design.md`、`2026-12-17-network-model-survey.md`；`engine/SabberStoneCore/src/Model/Game.cs`、`Model/Zones/DeckZone.cs`、`Model/Entities/Weapon.cs`、`Model/Entities/Minion.cs`、`Model/Entities/Controller.cs`、`Actions/Generic.cs`；`sim/league/Search.cs`、`sim/league/ReplayPlayer.cs`、`sim/league/Runner.cs`。
