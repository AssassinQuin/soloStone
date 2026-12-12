# 狂野联赛 / 野猪术军师：任务跟踪与交接

> 这是整个工作的唯一进度记录。换机器、换会话都从这里接手，每次收工先更新第 2 节“现状”，再提交推送。
> 本文件只写换一台机器也成立的内容，不带任何本机路径。最后更新：2026-12-10。

## 0. 接手须知

**范围（负责人 2026-12-09 定）**

- 仓库在 `main` 上直接删减：只留引擎、卡牌数据、联赛数据和工具、联赛测试。插件、安装器、上游的 48 个套件、golden、CI、发布扫描和上游文档都删了，一个提交，内容都在历史里。本仓库和上游切割，只借用了它的引擎。
- 训练和指导重新设计，不用上游插件里的搜索 AI（它随插件一起删了）。第 1 节“方案要点”里训练的几条不再作为约束，新设计等负责人给出。
- 所有修改、脚本、数据和执行都在本仓库里做。
- 另一个 Python 工程 `hs_game_bot` 目前只读。负责人问过把引擎重写进去：不重写（规则核心 6.3 万行、卡牌脚本 11 万行都已在跑），负责人 2026-12-09 定：先不合并，引擎在这个仓库里单独先做好。
- 负责人 2026-12-09 把本轮的任务改成三条：① 把项目精简到只剩模拟和引擎，让 AI 能快速打完对局，并保证对局正确；② 用本机的真实对局日志（Power.log，不入库）校验引擎；③ 野猪术内战对抗模拟。之后又定：本轮的最终目标是多卡组模拟对抗，野猪术和其他主流狂野卡组的模拟对战都要能正确打完。全文见第 9 节，进度见第 2 节。
- 负责人没有明确说“开始”之前，不要执行第 8 节的任务。可以读、核对、提问。

**新机器上手**

1. `git clone https://github.com/AssassinQuin/soloStone.git`，进入目录，确认 `git log` 里能看到本文件。
2. .NET SDK：`global.json` 锁定 10.0.402，并且不许换到别的版本，所以要用同版本；`dotnet --version` 要报 10.0.402。宿主机不装也行，用下面容器。
3. Python 3.11，再装 `pip install -r tools/league/requirements.txt`（`hearthstone` 和 `hslog` 两个依赖）。
4. 自检：`python -I -B -m unittest discover -s tests/league-tools -p "test_*.py"`，应报 `Ran 42 tests ... OK`；`dotnet run -c Release --project tests/league/LeagueProof.csproj`，应报 `PASS 8 league proofs`（几秒钟）；`dotnet run -c Release --project sim/league/LeagueSim.csproj` 不带参数打 20 局野猪术内战，应报 `finished 20 of 20`，退出码 0。
5. 读本文件，再读根目录 `AGENTS.md`。本仓库直接在 `main` 上做。

**远程与同步**

- `origin` 是本仓库（GitHub 上 `AssassinQuin/soloStone`，公开）。`upstream` 是上游 `KeyStarr/SoloStone`，2026-12-09 起不再同步，只留着查历史。
- 多机器同步只有一个机制：提交并推送到 `origin main`。没推送的改动等于没有保存。
- 负责人 2026-12-09 定：每完成一个任务推送一次 `main`；可以几个子代理并行做。
- 提交格式沿用上游的 `<type>: <change>; <change>`。不提交暴雪客户端文件、凭据、个人路径和机器名。真实对局日志里有玩家名，永远不入库。

**常用命令**（都在仓库根目录执行）

| 做什么 | 命令 |
|---|---|
| 引擎编译（Release，警告当错误） | `dotnet build engine/SabberStoneCore/SabberStoneCore.csproj -c Release` |
| 联赛工具的单测 | `python -I -B -m unittest discover -s tests/league-tools -p "test_*.py"` |
| 覆盖量具（先编译引擎，输出目录自己建，别放进仓库） | `dotnet run -c Release --project tools/league/coverage/cardcov.csproj -- data/league/wild-meta-2026-12.json <目录>/cards.tsv <目录>/decks.tsv`，然后 `python -I -B tools/league/coverage/analyze.py <目录>`、`python -I -B tools/league/coverage/batches.py <目录>` |
| 宿主机不装 SDK：在容器里编译（镜像 `solostone-dev` 自带 SDK 10.0.402、Python、mono） | 建一次：`docker build -t solostone-dev .`（官方源慢的时候，把构建参数 `REGISTRY` 换成一个当时可用的镜像代理；2026-12-09 试过哪两个记在第 2 节）。跑：仓库只读挂到 `/src`，拷进容器再编译，宿主机上不留任何产物<br>`docker run --rm -i -v "$PWD":/src:ro solostone-dev bash -c 'cd /work && tar -C /src -cf - engine tools data facts global.json | tar -xf - && dotnet build engine/SabberStoneCore/SabberStoneCore.csproj -c Release'`。要留输出（量具的表格）再挂一个可写目录，比如 `-v "$OUT":/out`，把输出路径写成 `/out/...` |
| 生成联赛卡牌定义 | `python tools/gen_league_facts.py` |
| 宿主机不装 SDK：在容器里跑联赛 proof | `docker run --rm -v "$PWD":/src:ro -v <卷名>:/work solostone-dev bash -c 'cd /work && git -c safe.directory=* -C /src ls-files -co --exclude-standard -z | tar -C /src --null -T - -cf - | tar -xf - && dotnet run -c Release --project tests/league/LeagueProof.csproj'`。跑模拟器就把末尾的 `dotnet run -c Release --project tests/league/LeagueProof.csproj` 换成 `dotnet run -c Release --project sim/league/LeagueSim.csproj -- <参数>`。`<卷名>` 换成自己起的一个命名卷的名字；它留着编译产物，下次是增量编译 |
| 跑联赛模拟器 | `dotnet run -c Release --project sim/league/LeagueSim.csproj`。不带参数：贪心策略打 20 局野猪术内战。参数写在 `--` 后面，例如 `-- --games 30 --seed 1 --policy greedy --opponent-policy random --check --verbose`；`--list` 列出对手池里的牌表，`--describe` 列出一副牌表里的每一张牌。全部参数和默认值见 `sim/league/Program.cs` 开头和 `sim/league/CommandLine.cs`。先手逐局交替；全部打完退出码 0，有一局没打完是 1。接口见第 6 节 |
| 从对局日志生成重放记录（只在负责人本机跑；日志和记录都不入库） | `python -I -B tools/league/replay_from_log.py --out <目录> [--dump [--states]] [--game N ...] <Power.log> ...`。每局一个 JSON 文件（`game-<会话名>-<第几局>.json`），格式 `solostone-replay/1` 写在文件开头。读日志的规矩见第 7 节 |
| 刷新卡表（联网） | `python tools/league/fetch_cards.py` |
| 重建对手池（联网，抓 HSMonk） | `python tools/league/fetch_pool.py` |

编译出来的 net10 程序如果直接运行报缺运行库，改用 `dotnet <路径>.dll` 运行。

## 1. 目标与已定方案

**目标**：给狂野「野猪术」做起手留牌建议和每回合出牌建议。训练数据来自模拟器里的多卡组对抗自对弈。先在对话或命令行里交付，再接悬浮窗。训练一次练到位，占机档位在开跑时由负责人选。

方案 v3 于 2026-12-08 批准。v1、v2 因为理解错了负责人的意图被否。

**2026-12-09 修订**：负责人定训练和模型重新设计，下面“方案要点”里从“两个网络”到“训练分两步”的几条不再作为约束；行为克隆要用的搜索机器人在上游插件里，已随插件删除。其余几条（对手池、输入只给看得见的信息、奖励只看胜负、不起服务器）没有被推翻，新设计出来时一起复核。

**2026-12-09 本轮的任务**：负责人把眼前的工作改成三条——① 把项目精简到只剩模拟和引擎，让 AI 能快速打完对局，并保证对局正确；② 用本机的真实对局日志校验引擎（日志不入库）；③ 野猪术内战对抗模拟——之后又定，本轮的最终目标是多卡组模拟对抗，野猪术和其他主流狂野卡组的模拟对战都要能正确打完。①③ 的交付物都在仓库里了（精简后的仓库、模拟器、内战自对弈），② 在做，见第 2 节。训练和军师怎么设计没有新的说法，仍然等负责人。全文见第 9 节。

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

## 2. 现状（2026-12-10）

**现在在哪**：野猪术整套牌在引擎里能打了（T2 完成），模拟器能自动打完野猪术内战。M3 补卡按批次进行中：2026-12-10 战士第 1 批的 16 张、2026-12-11 战士第 2 批的 14 张（铁匠锤跳过，见下面“战士第 2 批”）和同日恶魔猎手第 16 批的 26 张（公诉人梅尔特拉尼克斯跳过，见下面“恶魔猎手第 16 批”）有了行为。引擎对不对，现在靠两件事把关：11 个联赛 proof 全过（多了照重放记录逐步比对的 `league-replay`、`league-warrior-1`、`league-warrior-2` 和 `league-demonhunter`）；负责人的真实对局日志已经能整理成匿名的重放记录，引擎照着重放的程序在做。下一步是 T6，野猪术和其他主流狂野卡组的模拟对抗，也就是负责人 2026-12-09 定的本轮最终目标。

**战士第 1 批（2026-12-10，M3 补卡批次 07-warrior-1）**

16 张战士卡的行为照文本写进 `Sets/League/`（16 个新文件，登记在 `LeagueCards.cs`）：火成熔岩吞食者（`TID_714`，探底选中的牌按费用给护甲）、余震（`DEEP_010`，1 点×3 次，上个回合施放过法术减 2 费）、裂盾一击（`AV_108`，每 1 点护甲减 1 费）、深海来客（`TSC_940`，牌库底五张减 3 费再探底）、自助大餐（`VAC_528`，抽三张不同类型的随从）、质量保证（`TOY_605`，抽两张嘲讽随从）、深岩矿工布莱恩（`DEEP_020`，开局无重复牌则战吼触发两次）、饥饿食客哈姆（`VAC_340`，回合结束吃对方牌库里的随从得 +2/+2）、岩肤护甲商（`TTN_469`，本回合护甲变过则抽 2）、冰血要塞（`AV_660`，自己的回合结束对所有随从 1 点，共三次）、剑刃风暴（`BT_117`，1 点直到有随从死）、埃辛诺斯壁垒（`BT_781`，英雄受伤改掉 1 点耐久）、安全护目镜（`TOY_907`，没护甲时 0 费得 6 点护甲）、加尔鲁什的礼物（`GIFT_07`，发现一张临时的斩杀、盾牌格挡或绝命乱斗）、冒进的艇长（`YOD_022`，打出随从后全场 1 点）、爆破工头索格伦（`WW_372`，3 张 TNT 洗进对方牌库，抽到时炸手牌、牌库、场上各一张）。衍生四个进 `facts/league/tokens.txt`（TNT 炸药 `WW_372t` 和三个附魔），联赛定义从 415 张到 419 张。都没有另做引擎级机制。当理由记下来的假设：哈姆吃的牌进墓地（卡牌维基只归在“从牌库里移走”，没说算不算销毁）；双种族随从在自助大餐里两个种族都算“抽过的类型”（文本没说双种族怎么算）；TNT 炸药不炸手牌和牌库里的别的炸药（卡牌维基的说明）。proof 是 `LeagueWarrior1Proof.cs`（`league-warrior-1`）：每张卡按文本钉数值、目标、触发时机，外加两副冒烟牌表各 40 局贪心对贪心（一副有重名牌，要求每张至少打出一次；一副无重名牌，要求布莱恩的双战吼真的发生），每步查不变量。
**现在在哪**：野猪术整套牌在引擎里能打了（T2 完成），模拟器能自动打完野猪术内战。M3 补卡按批次进行中：2026-12-10 法师批（批次 15-mage，泳道 6）的 27 张有了行为（见下面“法师批”）。引擎对不对，现在靠两件事把关：9 个联赛 proof 全过（多了圣骑士批和这一批法师的 `league-paladin`、`league-mage`）；负责人的真实对局日志已经能整理成匿名的重放记录，引擎照着重放的程序在做。下一步是 T6，野猪术和其他主流狂野卡组的模拟对抗，也就是负责人 2026-12-09 定的本轮最终目标。

**法师批（2026-12-10，M3 补卡批次 15-mage，泳道 6）**

清单 30 张：27 张的行为照文本写进 `Sets/League/`（26 个新文件，登记在 `LeagueCards.cs`；初始之火 `SW_108` 复用上游 CORE 已有脚本），两个跳过，`ULD_726` 已在别的批次做完。写的 27 张：瓦尔登·晨拥（`BAR_748`，已冻结的敌方随从改吃 4 点）、寻物解谜（`TOY_037`，奥秘发现置 1 费）、倒带（`ETC_532`，发现本局施放过的法术）、吉安娜的礼物（`GIFT_02`，发现一张临时的寒冰箭/奥术智慧/火球术）、买一冻一（`MIS_302`，冻结并召唤被冻结的复制）、广阔智慧（`RLK_546`，两次发现费用 (3) 以下的法术并互换费用）、棱光元素（`RLK_547`，发现任意职业法术减 1 费）、诺甘农的智慧（`TTN_085`，按施放过的派系种数减费）、求知造物（`TTN_478`，1 加派系种数的全体伤害）、顺水漂流（`VAC_428`，敌冻友加法强）、潮汐之池（`VAC_522`，地标发现 (3) 费以下法术、己方施放后重开）、灰贤鹦鹉（`DED_515`，重放上一个 (6) 费以上法术）、野火（`BAR_546`，英雄技能伤害可叠）、唤醒（`BT_006`，填满临时法师法术）、能量之泉（`BT_021`，牌库无随从留全部三张）、盛装歌手（`JAM_001`，回合结束抽奥秘）、火热促销（`SW_107`）、益智大师卡德加（`TOY_373`，0/6 智慧之球回合结束施放）、星空投影球（`TOY_378`，按费用各重放一个）、指挥官西瓦拉（`TSC_087`，置回在手时施放的三个法术）、银樽海韵（`VAC_520`，2 点分两下、酒杯链）、海潮之王泰德（`VAC_524`，双方法术 5 费到下个回合结束）、浪潮涌起（`VAC_953`，没死随从再打一次）、传送门操控师斯奇拉（`WORK_063`，互换手牌最贵最便宜法术费用）、泰瑟兰·血望者（`WW_430`，套牌之外的牌减 4 费）、点燃（`SW_110`，洗入一张更强点燃）。衍生 7 个进 `facts/league/tokens.txt`（`BAR_546e`、`TOY_373t`、`VAC_520t`、`VAC_520t2`、`VAC_524e`、`VAC_524e2`、`VAC_428e`），联赛定义从 419 张到 426 张。跳过的两张：异议（`MAW_006`）缺「反制随从打出」的引擎机制（`CANT_PLAY` 只在法术结算里检查，随从打出没有反制口）；脱罪力证（`REV_504`）缺「英雄每次只受 1 点伤害」的上限挂钩（`CombatRules.CapHeroDamage` 是写死单卡的特例）。近似的假设（都写成注释）：泰瑟兰的费用下限引擎没有挂钩，只对牌面费用不小于 5 的生成牌减费（不然 0 费回响牌让贪心自对弈死循环）；火热促销的可交易在引擎里没有换牌动作，只有伤害部分生效；智慧之球「有用的法师法术」用固定清单（奥术智慧、奥术爆炸、火球、寒冰箭）；灰贤鹦鹉和投影球重放时按文本「尽可能以敌人为目标」给敌方候选，原目标记录里没有；投影球重放出去的球不再继续重放（真实对局由服务器在循环过深时终止）。proof 是 `LeagueMageProof.cs`（`league-mage`）：每张卡按文本钉数值、目标、触发时机，外加这一批加填充牌的冒烟牌表 40 局贪心对贪心，每步查不变量、每张至少打出一次。

**战士第 2 批（2026-12-11，M3 补卡批次 08-warrior-2）**

14 张战士卡的行为照文本写进 `Sets/League/`（14 个新文件，登记在 `LeagueCards.cs`）：血帆桨手（`CS3_008`，下一张武器减 1 费，打出武器即用掉）、掌声雷动（`ETC_372`，抽一张，每控制一种不同类型的随从多抽一张，照卡牌维基改过的文本按“类型数”算）、海盗藏品（`BT_124`，抽一张武器给它 +1/+1）、传唤出庭（`MAW_027`，对手从手牌随机召唤一个随从）、冰雪围困（`AV_322`，消灭受伤随从并冻结全场其他随从）、心能提取者（`REV_332`，友方随从每次受伤给一张手牌随从 +1/+1）、挑衅（`SW_023`，能攻击的敌方随从逐个强制攻击选中的友方随从）、凝冰护盾（`AV_109`，得 10 点护甲，下个回合开始掉 5 点）、港口匪徒（`SW_029`，抽一张海盗）、首席管理官奥丁（`TTN_811`，本局对战的剩余时间内英雄每次得护甲当回合得等量攻击力）、后台保镖（`JAM_014`，把一个友方随从变形成 4/5 嘲讽的本随从复制）、即兴演奏（`JAM_013`，目标 +3/+3，其余随从吃 1 点（吃法强），过载 1）、洛卡拉（`BAR_847`，友方随从攻击并存活后攻击者 +1/+1）、黑石摇滚（`ETC_417`，牌库里的随从牌获得等同费用的攻击力和生命值）。衍生七个附魔进 `facts/league/tokens.txt`（CS3_008e、BT_124e、REV_332e、TTN_811e、JAM_013e、BAR_847e、ETC_417e；卡表里的 TTN_811e1 只是展示附魔，没有用），联赛定义从 419 张到 426 张。跳过一张：铁匠锤（`DED_527`，“在你交易此牌后，获得+2耐久度”——引擎的交易动作不发任何触发也不进卡牌行为，没有挂点，需要引擎级的交易触发才能写）。近似一处：挑衅用的是引擎的强制攻击块，块本身不打掉攻击者的攻击次数（IsForced 惯例），伤害和反击都照常。奥丁的当回合攻击力直接走 Character.AttackDamage 属性并在回合结束清零（引擎对英雄的 AuraEffects.ATK 索引器恒读 0，附魔的 Enchant 通道对英雄不可见）；获得和清掉时都把武器那份从基础攻击里摘出去（回合结束触发发出时结束方还是 CurrentPlayer，读数含武器，不摘会把武器攻击永久写进基础值——评审 2026-12-11 指出后修正，proof 加了带奥金斧的用例）。proof 是 `LeagueWarrior2Proof.cs`（`league-warrior-2`）：每张卡按文本钉数值、目标、触发时机，外加 40 局冒烟牌表贪心对贪心（这一批每张至少打出一次），每步查不变量。

**恶魔猎手第 16 批（2026-12-11，M3 补卡批次 16-demonhunter）**

26 张恶魔猎手卡的行为照文本写进 `Sets/League/`（24 个新文件，登记在 `LeagueCards.cs`；伊利达雷研习 `YOP_001` 与核心版 `CORE_YOP_001` 同文本，另写一份联赛版、挂起发现的配方键各用各的——配方键全局只登记一次，共用键整张卡表起不来；邪能响尾蛇 `WC_701` 直接登记核心版 Felrattler 的行为）：法力燃烧（`BT_753`，对手下个回合少 2 个水晶、那个回合结束加回来）、处理证据（`REV_507`，英雄本回合 +3 攻击、手里看 3 张选一张洗回牌库）、灵魂盛宴（`BT_427`，本回合每死一个友方随从抽一张）、怒缚蛮兵（`SW_037`，本回合每抽一张牌便宜 1 块，下回合回原价）、一决胜负（`SW_039`，任务线三阶段全程：进手的抽牌推进度、任一回合结束清零，完成一阶段把下一阶段洗进牌库，前两阶段各挂一张「抽到的牌便宜 1 块」的玩家光环，最后阶段把屠魔者库尔特鲁斯 `SW_039t3_t` 送进手牌，其战吼再挂一张「便宜 2 块」的光环）、极限追逐者阿兰娜（`VAC_501`，她的回合里英雄受到的伤害转嫁给随机敌人，对手回合不转）、飞行员帕奇斯（`VAC_933`，六张降落伞洗进牌库，抽到当场施放）、时间咒符（`YOG_401`，下个回合开始额外抽三张）、滑翔（`SCH_356`，整手牌洗回、抽四张，流放时对手照做）、团队之灵（`TOY_028`，潜行一回合、英雄 +2 攻击，离场光环散）、惊险悬崖（`VAC_929`，地标激活召唤两个海盗，英雄攻击后重新开启）、枪手库尔特鲁斯（`WW_401`，开局无重复牌则对敌方手牌随从开六枪每枪 2 点）、机器调酒师（`WW_408`，抽一张流放牌挪到手牌最左）、案卷书虫（`REV_511`，选一张手牌洗回牌库）、敏捷咒符（`SW_041`，下个回合开始抽一张给它减 1 费）、哈维利亚·墨鸦（`ETC_399`，友方突袭随从攻击后全场友方随从 +1 攻击）、憎恨之翼（`ONY_016`，按当时的法力水晶数定档两只/三只/四只邪翼蝠）、球霸野猪人（`TOY_642`，战吼和亡语都打生命值最低的敌人 3 点、吸血回 3）、獠牙锥刃（`BAR_330`，武器碎掉抽一张亡语随从）、沉默咒符（`BAR_705`，下个回合开始沉默敌方全场）、贪婪需求（`DED_506`，本回合被抽到只要 3 费、留到以后回合回 5 费）、化石狂热者（`TID_704`，英雄攻击后抽一张邪能法术）、小型法术欧珀石（`TOY_645`，按累计英雄攻击次数抽 1/2/3 张）、无底海渊（`TSC_608`，抽费用最低的两张随从）。衍生十二个进 `facts/league/tokens.txt`（BT_753e、REV_507e、SW_039t、SW_039t3、SW_039te、SW_039t3_t、SW_039t3_te、VAC_933t、SW_041e2、ETC_399e，加卡表里本来就有的 CAP_105t、BT_922t 两个代币），联赛定义从 426 张到 438 张。两处小改动跟着这批走：生成器给文本带“任务线”的卡补 QUEST（362）、QUESTLINE（1725）和任务线家族标记（1192）三个标签——任务卡的识别在卡表加载时做（`Card.IsQuest` 只算一次），卡表里任务线不带 mechanics，不补标签任务就装不进秘闻区；引擎 `Model/Cards.cs` 的恶魔猎手活池少了 `ExcludeFromLegacyRandomPools` 豁免（中立和死骑分支都有），这批 26 张一 Implemented 就漏进旧池、被 league-facts 的“联赛卡不进池”不变量抓住，照分支里现成的写法补了一行。

跳过一张：公诉人梅尔特拉尼克斯（`MAW_014`，「你的对手在其下回合中只能使用最左边和最右边的牌」——引擎的出牌资格是逐张卡的静态要求（`IsPlayableByCardReq`），没有玩家级的出牌限制挂点，需要引擎级机制才能写）。

近似五处（都写在卡面注释里）：帕奇斯和惊险悬崖召唤的「1/1 并具有冲锋的海盗」在卡表里没有这张代币，用 1/1 突袭海盗 `CAP_105t` 顶替（冲锋退化为突袭：当回合只能打随从）；憎恨之翼和欧珀石的等级在施放那一刻按条件定档、牌本身不变形（线上是手牌里的牌升级）；任务线的抽牌减费光环凡进手的牌都算（线上只便宜「抽到的」牌，写法同伊利达研习的减费光环）；库尔特鲁斯的六枪直写手牌随从的 DAMAGE 标记（引擎的伤害管线不结算战场外的角色），不触发受击类触发器，打到 0 血的随从照常留在手牌里、打出来就当场倒下。

proof 是 `LeagueDemonhunterProof.cs`（`league-demonhunter`）：每张卡按文本钉数值、目标、触发时机，外加 40 局冒烟牌表贪心对贪心（这一批每张至少打出一次），每步查不变量。

**2026-12-09 删减仓库**：入库文件从 5032 个减到 1964 个。留下 `engine/`、`facts/violet-hold-2026-09.json`、`facts/league/`、`data/league/`、`tools/league/` 和 `tools/gen_league_facts.py`、`tests/league-tools/`、本文件和三份计划。三个联赛 proof 搬进只引用引擎的 `tests/league/`（`LeagueProof` 工程）。没有上游套件、golden、CI 和发布扫描了：改引擎只有联赛 proof 把关，仓库的硬规则靠人守。下面的记录里凡是提到 `tests/run.py`、`engine-proof` 整套、仓库扫描的，都是删减之前的做法。删减之后新加的是 `sim/league/`（联赛模拟器）和 `tools/league/replay_from_log.py`（重放记录生成器）。

**T2 野猪术可玩：完成（任务 1 到 6 和模拟器在 2026-12-09，液压压裂改结算、补 proof 在 2026-12-10）**

细计划在 `docs/superpowers/plans/2026-12-09-t2-boarlock-playable.md`。任务 3 起是一个人直接做的，不再每个任务派两个评审。对着计划和 `tests/league/` 下的 proof，七个任务的状态：

| 任务 | 状态 | 做成了什么 | 证据（`tests/league/` 下的 proof） |
|---|---|---|---|
| 1 两个衍生进定义 | 完成 | `CS3_002t`、`SW_075t` 列在 `facts/league/tokens.txt`，联赛卡牌定义从 413 张变成 415 张 | `LeagueFactsProof.cs` |
| 2 行为登记的入口、黑暗契约 | 完成 | 联赛行为在 `LeagueFacts.Bind` 之后登记（`Sets/League/LeagueCards.cs`）；`LOOT_017` 联赛对局回 8、普通对局回 4 | `LeagueCardsProof.cs`、`LeagueFactsProof.cs` |
| 3 五张法术 | 完成 | 末日仪式（`Story_09_RitualofDoom`）、古尔丹之手（`BT_300`）、飞翼焊装（`TTN_463`）、炉底燃料（`WW_441`）、联赛版灾祸（`LOOT_417`）；抽牌时手牌满烧掉的牌触发“被销毁” | `LeagueCardsProof.cs` |
| 4 液压压裂、粘液虚空之室 | 完成 | 两张卡经 `LeagueChoices.PickExisting` 在现有的实体里选一张，选项是原实体；液压压裂（`WW_092`）的结算 2026-12-10 按真实对局日志改了，见下面“液压压裂的结算” | `LeagueViscidusProof.cs` |
| 5 芬利、多米诺效应 | 完成 | 海中向导芬利爵士（`TSC_908`）、多米诺效应（`MIS_027`），2026-12-09 提交 | `LeagueFinleyDominoProof.cs` |
| 6 埃尔文野猪、锯齿符文剑 | 完成 | `SW_075`、`SW_075t`，2026-12-09 提交 | `LeagueElwynnBoarProof.cs` |
| 7 牌表加载、镜像自对弈、文档 | 完成，和计划有四处不同（见下） | 牌表整套进联赛对局；野猪术内战自对弈；本文档 | `LeagueSelfPlayProof.cs`；`sim/league/` |

卡的行为都在 `engine/SabberStoneCore/src/CardSets/Client/Sets/League/`（34 个文件，`LeagueCards.cs` 是登记表）。

**04 中立（第 1 批）补卡（2026-12-10）**

清单 `.superpowers/survey/batch-04-neutral-1.tsv` 的 22 张里 19 张写了行为（一卡一个文件，衍生物配在母卡的类里）：

- REV_238 癫狂公爵西塔尔：两步发现（先自己手牌、再对手手牌，各随机三张）都开在原实体上（LeagueChoices），选中的两张原位互换（`SwapRules.ExchangeHandCards`）。任一只手为空不发动。先自己后对手是假设（卡面没说先后，规则上无分别）。
- BG31_BOB 调酒师鲍勃：四选一绝技（DecisionBattlecryTask 的固定选项，照 CORE 西亚马特），选中的当场施放——BG31_BOBt 冻结敌方随从、t2 复制一个敌方随从进手＋对手得三枚幸运币、t3 发现 3 费随从＋回 3 费、t4 抽一张随从再给两个复制。当场施放是假设（四张都是瞬发效果，进手牌再打结果一样）。
- VAC_702 经理马林：选中的宝藏进手牌、其余三张洗进牌库（照 CORE 黑暗贩子的收尾）。VAC_702t 扎罗格的王冠、t2 托林的酒杯照上游同名宝藏（LOOT_998j/h）的脚本；t3 奇妙的魔杖按卡表现行文本「费用设为 (1)」；t4 黄金小鬼是把随从，战吼换掉手牌换成传说随从、每张少 1 费。选中的进手牌是假设（卡赞库斯药水的走向）。
- WW_331 奇迹推销员：亡语给一张蛇油 WW_331t（0 费可交易，「造成 $0 伤害」吃法术伤害加成）。
- YOD_032 狂暴邪翼蝠：AdaptiveCostEffect，对手英雄本回合每受 1 点伤害减 1 费（计数只在回合结束随当前玩家清零：自己回合读数是准的，对手回合的读数带着余量，卡那时打不出，无碍）。
- BAR_074 前沿哨所：对手每抽一张牌，抽到的那张税 1 费、至多 10（BAR_074e「被盯上了」；多张哨所叠加）。
- SCH_428 博学者普克尔特：牌库按当前费用从高到低重排（先整库洗一遍再稳定排序，同费用随机）。
- JAM_034 音箱践踏者（可交易）与 SCH_713 异教低阶牧师：下回合敌方法术 +2/+1 费，共用 `Sets/League/EnemySpellTax.cs`（SCH_713 用的税附魔就是 CORE 配好的 SCH_713e，JAM_034 用 JAM_034e）。
- DRG_056 空降歹徒：自带卡牌文件里的卡（上游脚本是空的），登记后全套对局都生效：打出海盗牌后从手里召唤自己。
- TOY_518 宝藏经销商：召唤海盗（打出的也算）+1 攻（TOY_518e）。SCH_311 活化扫帚：其他随从获得突袭。VAC_938 粗暴的猢狲：其他友方海盗攻击时 +1/+1（VAC_938e）。
- YOP_006 狂乱：选中的敌方随从随机攻击其他随从直至死亡（照幕后写生人的强制攻击写法，上限 30 轮）。
- MAW_004 搜魂者：和对手牌库一张随机随从互换（`SwapRules.ExchangeBoardAndDeck`：自己洗回对面牌库随机位置，对面的随从占自己原来的格子）。洗回的位置是假设（卡面没说）。
- REV_015 假面狂欢者：亡语召唤牌库随机随从的 2/2 复制（REV_015t），落位在自己原来的格子。「另一个随从」按官方补丁说明只排除死亡的那张实体。
- VAC_406 困倦的岛民：亡语让当前玩家的其他随从入睡＝召唤失调（官方说明 Falling asleep refers to summoning sickness）：突袭的保留打随从的窗口，冲锋的不睡；另一边的随从本来就睡着。
- WC_030 吞噬者穆坦努斯：吃对手手里一张随机随从牌、按当前攻血给自己 +X/+X（WC_030e），那张牌移出对局（进搁置区 ZONE=REMOVEDFROMGAME，不是死亡也不是弃牌——「吃掉」的去向官方没有说明，这是假设）。
- NX2_050 错误产物：全部随从类型，定义里 race=ALL，引擎原生支持，标上已实现即可。

跳过三张（缺引擎级机制，本轮只补卡）：SCH_259 感知宝珠（回合开始的检视选择要发生在普通抽牌之前；引擎的回合开始不等地挂着的选择，也没有通用的换/推迟抽牌的钩子）、TSC_032 剑圣奥卡尼（反制随从牌没有机制，引擎只能反制法术）、TTN_924 锋鳞（「费用不能低于 2」要费用下限，费用层只有上限 CAP）。

定义：15 张衍生物进了 `facts/league/tokens.txt`，`facts/league/wild.json` 重新生成（415 → 430 张）；wild-patch.json 没变（41 张）。`LeagueFactsProof` 的张数期望值随之从 415 改成 430（依据写在注释里）。proof 是 `tests/league/LeagueNeutral1Proof.cs`（`league-neutral-1`）：逐卡检查加 12 局冒烟（双方牌表 = 这 19 张各一张 + 11 张 CS2_168 填充，贪心对贪心，种子 1..12，每局打完、不变量成立、本批每张至少打出一次，最少 2 次）。


**术士（第 12 批）补卡（2026-12-11）**

清单 `.superpowers/survey/batch-12-warlock.tsv` 的 28 张里 26 张写了行为（一卡一个文件，衍生物配在母卡的类里）。DRG_204 暗黑天穹、ULD_717 火焰瘟疫本分支不登记、也没有断言：M3 第一批在 main 的 Sets/DRG/DragonsCards.cs、Sets/ULDUM/UldumCards.cs 里各有一份登记（DarkSkies.cs、PlagueOfFlames.cs 是真行为，`dark-skies`、`plague-of-flames` 两个 proof 在那边钉；上游 Gen 文件里那两处只是空 TODO 桩）。同一个 dbfId 只能登记一次，这条泳道再登记会在合并后把整张卡表炸掉（DRG_056 的坑），所以在那次合并落地之前，本分支单独跑对局时这两张卡还没有行为：

- VAC_951 「健康」饮料：吸血，对一个随从打 3（吃法强）。打出去一杯就在手里补上下一杯（VAC_951t「还剩2杯」、VAC_951t2「最后一杯」），最后一杯打完不再补；手牌满了补不进去，那一杯就没了。补杯进手牌是文本推导：卡表里三张就是同一张牌的三个杯数，没有独立的机制字段。
- ETC_071 厄运指挥家林：亡语双方各抽 2、各随机弃 2、各毁牌库顶 2，先主方后对方（毁牌库顶走共用小块 LeagueDeckTop，进墓地并当场触发「被销毁」的效果）。
- ETC_085 罪恶交响曲：七段乐章发现一段当场施放（DecisionSpellTask + DiscoverThenContinueTask，被间接施放时引擎随机选完），其余六段各洗一张进牌库。乐章各有行为：嫉妒毁对手牌库顶 6、傲慢抽最高费随从减 6 费（ETC_085e）、暴怒全体 6、暴食随机一个手牌/牌库/战场的随从 +6/+6（ETC_085e2）、欲望吸血打敌方英雄 6、贪婪抽 6、怠惰召唤 6/6 嘲讽复生恶魔（ETC_t8t）。
- WW_091 腐臭的波普加：手牌光环给邪能法术（学派 7）减 2 费；吸血不能走同一只光环——引擎的光环效果结构对法术实体没有关键字槽位（AuraEffects._data[7] 越界），改走施放触发：波普加在场时施放的邪能法术在正文结算前被打上 LIFESTEAL 标签。战吼拿两张淤泥桶 WW_044t（打出/弃掉/销毁时对生命值最低的敌人——随从和英雄一起比——打 4，吃法强）。
- BAR_910 献祭魔典：灭一个友方随从，对所有敌方随从打 2。BAR_913 烈焰祭坛：毁双方牌库顶各 3。
- TTN_932 混乱吞噬：打出指定敌方随从，挂起选择挑友方祭品，先毁祭品再毁敌方。近似：零售是一次瞄准选两个目标，引擎一次只瞄准一个，这里近似成「先指定敌方、再选友方」两步。回答的续段经 LeagueChoices.AnswerBySpell 拿回「祭品、源法术」一对——那时 Choice 已被收走。
- ETC_084 邪弦琴（0/3 武器）：挂在英雄的 PreDamage 触发，自己的回合把英雄受到的生命值伤害拦下改成恢复 2 点，武器失 1 耐久。近似：护甲不足以吃完全部伤害时护甲照扣，改向的是护甲之后的生命值伤害（文本没写护甲的算法）。
- SCH_158 恶魔研习：发现一张恶魔（离线池按种族过滤，登记在新加的 LeagueWarlockPools——离线池要先登记才发现得到）；下一张恶魔 -1 费（SCH_158e 手牌光环把减费附魔 SCH_158e2 带到恶魔牌上，打出恶魔时撤）。
- AV_285 十恶不赦：5 点各成 1 发随机打到敌方随从（SplitHits，卡表带 ImmuneToSpellpower），结算完把一张 GHOSTLY 复制放进手牌，本回合可重复。TTN_460 凡人根除：同分摊，按击杀数给英雄回 2 点/只。
- CS3_003 灵魂监狱长：战吼随机弃对手一张随从牌（实体号记私有标签 33100），亡语时它还在对手墓地就移回对手手牌。
- JAM_031 回声余震：召唤目标随从的复制（SummonCopyTask），本体和复制都挂回声附魔 JAM_031e（TAKE_DAMAGE 触发、ENCHANTMENT_TARGET 过滤），被打一下就死。SCH_702 恶魔哲学：复制手牌最低费的恶魔牌（并列随机），流放时两张各挂 SCH_702e +1/+1。
- GIFT_11 古尔丹的礼物：照加尔鲁什的礼物/玛法里奥的礼物的写法，发现一张临时的死亡缠绕、灵魂虹吸或扭曲虚空（EX1_302/309/312 的狂野印刷版，联赛对局取校正定义）。
- DEEP_030 元素晶簇：战吼和亡语都是抽一张、对自己英雄打 2。DEEP_032 灵魂冰封：冻结目标随从和两邻（Cone of Cold 的写法），按冻结数对自己英雄打 1 点/只。MIS_707 大规模生产：抽 2、对自己英雄打 3（吃法强）、洗两张复制进牌库。RLK_539 达克汗·德拉希尔：回合结束对敌方英雄打 6（吸血是卡表标签）。YOP_033 反噬：抽 3、对自己英雄打 3。RLK_533 天灾补给：抽 3 后挂起选择弃掉一张。SW_089 理直气壮的顾客：战吼对所有其他随从（双方，不含英雄）打手牌数。TOY_883 掀桌：对所有敌方随从打 3，费用是可变费用光环（每张其他手牌 -1）。WORK_009 本月优秀雇员：战吼给友方随从直接打上 LIFESTEAL 标签（卡表没给这批导出附魔牌）。
- SW_091 恶魔之种任务线：三段（SW_091/t「建立链接」/t3「完成仪式」），每段数「你的英雄在你的回合受到的伤害」凑 12 点；进度和「下一段进手牌」用 QuestDefinition 注册，前两段的即时奖励（吸血、对敌方英雄 3 点，任务牌自带 LIFESTEAL 标签）经 QuestRules.RegisterDamageListener 在伤害记账里补发；t3 的奖励是荒诞塔姆辛（SW_091t4）进手牌。塔姆辛战吼把改向附魔（SW_091t5）挂到玩家身上：自己回合英雄将受到的生命值伤害改成等量伤害对手。近似：改向的护甲口径同邪弦琴；任务进度只记本方来源的伤害（引擎 QuestRules 的记账口径——HasDamageListener(source.Controller)），疲劳和对方来源的间接伤害不记进度；卡表没给这三段 QUEST 机制标签，生成器按文本补上（见下面「定义」）。
- TTN_462 被囚禁的恐怖：可变费用光环，每次读费用都从对局历史事实现算——自己英雄在自己回合受到的伤害总数（含护甲吃掉的）；文本的「受到伤害」按英雄计。

跳过：无。近似：TTN_932 双目标两步、ETC_084 与 SW_091t5 的护甲口径、任务线只记本方来源伤害、VAC_951 的补杯读法——都有「近似：」注释。

定义：21 张衍生物进 `facts/league/tokens.txt`（饮料两张、乐章七段加两个附魔加恶魔、淤泥桶、恶魔研习两个附魔、回声附魔、恶魔哲学附魔、任务线两段加塔姆辛和改向附魔），`facts/league/wild.json` 重新生成（430 → 451 张）；wild-patch.json 没变（41 张）。生成器补了一条：任务线三段（SW_091/SW_091t/SW_091t3）的卡表 mechanics 不带 QUEST 标签（HSJSON 对任务线走单独的 questline 字段，这份导出没带，文本里的"Questline:"才是标记），按文本补上 QUEST（QUESTLINE_QUESTS）。`LeagueFactsProof` 的张数期望值随之 430 → 451（依据写在注释里）。proof 是 `tests/league/LeagueWarlockProof.cs`（`league-warlock`）：逐卡检查 + 40 局冒烟（双方牌表 = 这 26 张各一张 + 2×YOP_033 + 2×DEEP_032，贪心对贪心，种子 1..40，先手逐局交替，每局打完、不变量成立、本批每张至少打出一次，最少 26 次——BAR_910 和 TTN_932）。
**06 中立（第 3 批）补卡（2026-12-11）**

清单 `.superpowers/survey/batch-06-neutral-3.tsv` 的 21 张里 17 张写了行为（一卡一个文件，衍生物配在母卡的类里）。没做的四张：DRG_082 黏指狗头人不登记（M3 第一批在 main 的 Sets/DRG/DragonsCards.cs 里有一份登记，同一个 dbfId 只能登记一次）；MAW_032 无语的证人（「奥秘不会被揭示」）需要引擎在秘密触发的验证路径里加一道全局闸门，属于引擎级机制；CORE_FP1_030 洛欧塞布和 CORE_LOE_011 雷诺·杰克逊是 FP1_030/LOE_011 的 2026 核心版印刷，老印刷在自带卡表里已有行为且不在冻结清单里（已在补进池的名单里），再实现一份会让 league-pool 的「补进池名单里同一张卡只有一个印刷」检查过不去——那个去重要改 LeaguePools.Extras（引擎），这一轮不做。

- SW_072 锈烂蝰蛇：可交易（定义标签，交易是引擎自己的通道）+ 战吼毁掉对手的武器（OP_WEAPON）。
- VAC_461 饮品侍者：亡语从四款三杯装饮品（VAC_323/VAC_520/VAC_916/VAC_951，都在联赛卡表里）随机给一杯，手牌满就没了。
- VAC_959 诚信商家格里伏塔：七款护符挂起发现（LeagueChoices），答完真品进我手、伪劣版进对手手。卡表里一对两号：**真品是 t 后缀那张**（牌面无机关），伪劣版是去掉 t 的那号（斜体机关在它身上，附魔 VAC_959t01e2「虚假情意」、t06e「伪造」记的就是那号的效果）。护符都是 1 费法术：迷情夺随从到回合结束（t01e 回还）、追踪给三张随机传说（伪劣版变形成同费普通）、生灵召唤随机 4 费嘲讽（伪劣版挂伪造无法攻击）、守卫 $6 伤（伪劣版只能随从）、能量回 12（伪劣版再挨 6）、灵动抽三（伪劣版再随机弃二）、挺进手牌全体 -1 费（伪劣版法术除外，逐张挂恶魔研习的减费附魔 SCH_158e2）。
- WW_901 贪婪的伴侣：手里有另一张当前费用为 2 的牌才给硬币（GAME_005）。
- YOP_012 死亡守望者：用卡表自带的附魔 YOP_012e「静逝无声」把实体的 DEATHRATTLE 标签盖成 0（死亡结算的 HasDeathrattle 读到就不发亡语；光环的 AuraEffects 没有这个槽位，只有附魔的 Effect 走 NativeTags）。扫挂走低频触发：自己被打出、别的随从被召唤、自己的回合开始各扫一遍全战场（幂等）。近似：进场时已在场的老随从要等下一次自己的回合开始才被压住；离场后附魔要等下一次自己的回合开始才摘；被沉默时本体还在场，附魔照旧。**第一版用 ZONE 触发每次区域变动都扫，实战里把冒烟局卡死在 300 动作上限（死亡结算的路径上跑不动这种量级），改成低频触发才过**。
- YOP_030 邪火神射手：HEROPOWER 光环，英雄技能 -1 费（照 CORE 焊炬破坏狂）。
- GDB_145 基尔加丹：战吼把牌库里不是恶魔的牌逐张经 ChangeEntity 换成随机恶魔；近似：「无尽的传送门」没有无限牌库的机制，牌库保持原张数；自己的回合开始给牌库里每张恶魔挂一张 GDB_145e2（+2/+2 逐层累加，卡牌实体身上的攻血附魔进场时原样带走）。GDB_145e（传送门标记）是纯展示附魔，不登记。
- LEG_CS3_031 生命的缚誓者阿莱克丝塔萨：目标友方回 8、敌方打 8（都不吃法强，按目标归属分流）。
- NX2_033 巨怪塔迪乌斯：极性是本体自己的状态（私有标签 31501 记在随从上，评审前按全局回合奇偶算是错的）：打出即奇数极性（无论全局第几回合），在自己的每个回合开始翻转一次，对手的回合不翻。手牌 Restless 光环在回合开始的引擎光环更新里按新极性重算（触发器先翻极性、随后才跑光环更新），「奇数」按印制费用。近似：场上多只塔迪乌斯共享第一只的极性。
- WW_440 奔雷骏马：亡语按种族从牌库随机召唤一个元素和一只野兽（原实体经 SummonBlock 入场，缺一族就只叫另一族）。**这卡自己是元素/野兽双种族（卡表 200=18、2542=1），随机可能抽到自己。**
- AV_137 深铁穴居人：对手每施放一个法术召唤另一个穴居人。召唤用条件挡住场满——SummonTask 场满返回 STOP，触发任务停在队列头上会把整条队列堵死，死亡结算就再也不跑了（见下面冒烟局那条坑）。
- BT_155 废料场巨像：亡语召唤邪爆巨像 BT_155t（7/7 嘲讽在定义里），同样用条件挡住场满。
- GDB_331 分裂星岩：亡语链 4/4 → 两个 2/2 → 两个 1/1（GDB_331t1/t2/t3），自定义小块场满就停、能放几个放几个。
- SW_319 农夫 / WW_391 淘金客：自己的回合开始/结束抽一张（TURN_START/TURN_END + FRIENDLY）。
- YOP_009 开赛集结：按费用 1/2/3 从墓地里各随机挑一个本方死过的随从，**用 Generic.Copy 复制入场（照假面狂欢者的写法）**。近似：复活的是新的一具身体，墓地里的原体不动——引擎的死亡批次还押着墓地里的实体，第一版直接把原体拽出墓地召唤，实战里把死亡结算弄丢了（一只死了没下场的淘金客一直在场、每次攻击都被「攻击取消」吞掉，冒烟局卡死在 300 动作上限），换成复制才过。
- YOP_031 螃蟹骑士：突袭+风怒都在定义标签里（RUSH、WINDFURY），白板进场；YOP_031e（本回合风怒）是纯附魔，不登记。

定义：23 张衍生物进 `facts/league/tokens.txt`（格里伏塔的七对护符 VAC_959t01/t01t..t10/t10t 和三张附魔 VAC_959t01e/t01e2/t06e、邪爆巨像 BT_155t、分裂星岩三段 GDB_331t1..t3、军团之力 GDB_145e2、静逝无声 YOP_012e），`facts/league/wild.json` 重新生成（451 → 474 张）；wild-patch.json 没变（41 张）。`LeagueFactsProof` 的张数期望值 451 → 474（依据写在注释里）。proof 是 `tests/league/LeagueNeutral3Proof.cs`（`league-neutral-3`）：逐卡检查加 40 局冒烟（双方牌表 = 这 17 张各一张 + 13 张经典白板填充，贪心对贪心，种子 1..40，先手逐局交替，每局打完、不变量成立、本批每张至少打出一次）。

任务 7 和计划不一样的地方：

- 计划让用 `plugin/BotDriver.cs` 的 `BotDriver.Decide` 走局。插件已经删了，改用模拟器的两种策略（贪心、随机）。
- 计划是种子 1 到 100 打 100 局。实际是贪心对贪心、随机对随机、贪心对随机各 30 个种子，一共 90 局（见下面“模拟器”）。第 10 节 T2 的达成条件写的是 100 局，实际是 90 局，照实记在这里。
- 计划里的整套验证（`python3 tests/run.py`、仓库扫描）随上游套件一起删了，不跑。现在的验证是联赛 proof（见下面“联赛 proof”）和 42 个工具单测。
- 计划让一起改的 `facts/league/README.md` 和 `CLAUDE.md` 还没有改，见下面“还没做的”。

计划任务 6 第 4 步要核对“补进池的从 1913 张变成 1922 张”，现在是 1921 张。差的一张是 `Story_09_RitualofDoom`：它在卡表里不是可收集的（`facts/league/wild.json` 里标签 321 是 0），进池规则要求可收集（`engine/SabberStoneCore/src/Loader/LeaguePools.cs`），所以九张有了行为的新卡里它不进池。这是对着规则和卡牌定义读出来的，没有另外写程序验证。

**联赛 proof（恶魔猎手第 16 批做完时 11 个）**

`dotnet run -c Release --project tests/league/LeagueProof.csproj` 的最后一行是 `PASS 9 league proofs`（原来是 7 个，2026-12-10 多了下面前两条）。各组报的内容：
**8 个联赛 proof（2026-12-10 全过）**
`dotnet run -c Release --project tests/league/LeagueProof.csproj` 的最后一行是 `PASS 9 league proofs`（原来是 7 个，2026-12-10 多了圣骑士批和法师批的 `league-paladin`、`league-mage`）。各组报的内容：
**9 个联赛 proof（2026-12-11 全过）**
**10 个联赛 proof（2026-12-12 全过）**

`dotnet run -c Release --project tests/league/LeagueProof.csproj` 的最后一行是 `PASS 8 league proofs`。各组报的内容：
`dotnet run -c Release --project tests/league/LeagueProof.csproj` 的最后一行是 `PASS 10 league proofs`（泳道分支上；原来 7 个，2026-12-10 多了前两条，2026-12-11 多了 `league-warrior-2`）。各组报的内容：
`dotnet run -c Release --project tests/league/LeagueProof.csproj` 的最后一行是 `PASS 11 league proofs`（泳道分支上；原来 7 个，2026-12-10 多了前两条，2026-12-11 多了 `league-warrior-2` 和 `league-demonhunter`）。各组报的内容：

- `league-replay`（照重放记录回放的任务加的）：引擎对局写成的记录逐动作重放，每一步可见状态都对上、赢家对上；损坏的记录在正确的步上报错不抛异常。
- `league-warrior-1`：见上面“战士第 1 批”。
- `league-warrior-2`：见上面“战士第 2 批”。
- `league-demonhunter`：见上面“恶魔猎手第 16 批”。
- `league-cards`：黑暗契约联赛回 8、普通回 4；末日仪式、古尔丹之手、飞翼焊装、炉底燃料、灾祸、灵魂档案（`BOT_568`，抽到的牌回合结束时弃掉）。
- `league-elwynn-boar`：己方死够 10 只野猪装上 15/3 的锯齿符文剑；英雄攻击一次清空对面的法力；计数过一次模拟克隆还在，也不串到对面。
- `league-facts`：419 张联赛卡在注册表里、不进任何池；41 张校正只在联赛对局里生效。
- `league-facts`：430 张联赛卡在注册表里、不进任何池；41 张校正只在联赛对局里生效。
- `league-facts`：426 张联赛卡在注册表里、不进任何池；41 张校正只在联赛对局里生效。
- `league-facts`：451 张联赛卡在注册表里、不进任何池；41 张校正只在联赛对局里生效。
- `league-facts`：474 张联赛卡在注册表里、不进任何池；41 张校正只在联赛对局里生效。
- `league-finley-domino`：芬利用手牌换牌库底；多米诺效应 2、3、4 连下去，方向由玩家选。
- `league-fracking-viscidus`：见下面“液压压裂的结算”。
- `league-pool`：1139 个标准成员、2088 个过去成员，其中 1980 张是补进来的有行为的狂野卡（本批加了 17 张）；不开开关的普通对局不变。
- `league-neutral-1`：04 中立第 1 批 19 张的行为，见上面那一段；12 局冒烟全打完、不变量成立、本批每张都打出过。
- `league-paladin`：圣骑士批的 21 张（另一条泳道做的）。
- `league-mage`：法师批的 27 张按文本钉数值、目标、触发时机，40 局冒烟每张至少打出一次。
- `league-neutral-3`：06 中立第 3 批 17 张的行为，见上面那一段；40 局冒烟全打完、不变量成立、本批每张都打出过。
- `league-warlock`：术士第 12 批 26 张的行为，见上面那一段；40 局冒烟全打完、不变量成立、本批每张都打出过（贪心对贪心，player 1 胜 17、player 2 胜 23）。
- `league-selfplay`：见下面“模拟器”。

**batch-11 潜行者补卡（2026-12-10）**

清单 `.superpowers/survey/batch-11-rogue.tsv` 的 26 张卡里 25 张写了行为（`Sets/League/` 下 25 个新文件，`LeagueCards.cs` 登记）；`ULD_286` 死亡之影已有自带行为，不在这批做，这批也不对它断言。`facts/league/tokens.txt` 补了 6 个衍生和附魔定义（`ETC_076t`、`WC_016e`、`WC_016e2`、`REV_939e`、`TID_078e`、`TTN_726e`），联赛卡牌定义从 415 张变成 421 张。近似版两张：`DED_004` 黑水弯刀只做了可交易（引擎没有交易触发，交易后的减费做不了），`TTN_726` 焦油飞溅只管结算时已经在战场上的随从。新 proof 是 `tests/league/LeagueRogueProof.cs`（`league-rogue`）：每张卡按文本钉数值、目标和触发时机，末尾 40 局冒烟局。这批还查明两条引擎的规矩，记在这里：出牌的派发里 PowerTask 是 `DecisionSpellTask` 时不看 `ComboTask`（TSC_916 垂钓时光的连击因此走 `LeagueChoices` 的现有实体选择）；`Zone.Add` 不把实体从上一个区域挪走（SCH_305 秘密通道的换回要先 `RemoveFromZone` 再洗回牌库）。

**batch-18 死亡骑士补卡（2026-12-11）**

清单 `.superpowers/survey/batch-18-deathknight.tsv` 的 21 张卡都写了行为（`Sets/League/Deathknight.cs` 一个文件，一卡一个类，`LeagueCards.cs` 登记）。`facts/league/tokens.txt` 补了 14 个衍生和附魔定义（JAM_006e、DEEP_017e、TOY_826e、RLK_051e、NX2_036t、RLK_018t、RLK_730e、TTN_850e1、TTN_450t、TTN_450t2、TTN_450t3、TTN_450e、VAC_514t、YOG_511e），联赛卡牌定义从 421 张变成 435 张；HERO_11、HERO_11bp、HERO_11bpt、ICC_900t 引擎自带的 overlay 里已有，不再补。残骸走引擎现成的 CorpseRules，残骸类检查在对局里开 EnableCorpses（模拟器的 Runner 没开，死骑卡组进模拟器时花残骸的那段会照「没有残骸」走，后续要开再说）。近似/口径记录：NX2_036t 构造区的召唤物数值跟卡表定义是 5/5，卡面文本写 4/5（以定义为准）；TTN_450t2 邪恶疫病召唤的 2/2 亡灵在卡表里没有对应的衍生牌，用同数值的 ICC_900t 食尸鬼顶替；TOY_823 彩虹裁缝的「开局的套牌」按战吼结算时自己掌握的牌（牌库、手牌、战场、墓地、暂离区）判断符文；RLK_730 血液沸腾的吸血按感染时实际打掉的伤害结算（致命伤只算到死）。HERO_11bp 食尸鬼冲锋、HERO_11bpt 食尸鬼是引擎里已有的登记（ClassHeroes、TowerofGhouls），这批不重复登记。新 proof 是 `tests/league/LeagueDeathknightProof.cs`（`league-deathknight`）：每张卡按文本钉数值、目标和触发时机，末尾 40 局冒烟局。

**batch-19 猎人补卡（2026-12-12）**

清单 `.superpowers/survey/batch-19-hunter.tsv` 的 26 张里 24 张写了行为（`Sets/League/Hunter.cs` 一个文件，一卡一个类，`LeagueCards.cs` 登记；CS3_015/LEG_CS3_015、REV_360/CORE_REV_360、REV_361/CORE_REV_361 是三个证件对，各共用一份 Configure，冒烟局把 25 个证件都打出）。`ULD_156` 另一路已做，不在这批做。`GDB_841`（拉达里侦察兵，dbf 110869）跳过：「在你发现一张牌后」需要引擎在发现完成时发一个触发事件，现在只有 TLC_483 被硬接进 `DiscoverRealRules.Completed`，没有通用的发现触发，补它属于引擎级机制。`facts/league/tokens.txt` 补了 16 个衍生和附魔定义（VAC_408e、VAC_409e、WC_007e、RLK_828e、TTN_078e、TTN_081t、WW_806t、WW_815e、REV_360t、REV_360t1、REV_360t2、REV_360t4、TOY_353e、NX2_013t、NX2_013t2、NX2_013t3），联赛卡牌定义从 435 张变成 451 张；BAR_035t（迅捷土狼）、NEW1_032/033/034（动物伙伴）引擎自带定义里已有，不再补；灵种的三张休眠显示附魔（REV_360te/t1e/t2e）引擎用自己的休眠计时标签显示，NX2_014e 本批行为用不上，都没补定义。灵种休眠走引擎现成的 DormantRules（Card.Dormant 定义；REV_361 的「提前1回合唤醒」用现成的 `DormantRules.Accelerate`，减到 0 当场唤醒）。近似/口径记录：VAC_408 观鸟和 RLK_828 太阳之望的「无论它们在哪」按结算那一刻牌库、手牌、战场上的实体挂附魔，之后才新产生的复制不挂；WW_815 瑟尔杜林的「套牌里没有相同的牌」按战吼结算时的牌库判断（英文文本是「开局的套牌」）；CORE_DED_009 狗狗饼干只做了可交易 +2/+3，「在你交易此牌后」给突袭缺交易触发没做（同 DED_527）；BAR_801 伤袭的行为与引擎自带 CORE 扩展里的同名卡一致（土狼 BAR_035t）。新 proof 是 `tests/league/LeagueHunterProof.cs`（`league-hunter`）：每张卡按文本钉数值、目标和触发时机，末尾 40 局冒烟局。

**模拟器 `sim/league`（2026-12-09 提交）**

- 工程只引用引擎、只走引擎公开的接口（`sim/league/LeagueSim.csproj`）：`DeckList`（一副牌表）、`IPolicy`（做决定的策略，有 `GreedyPolicy` 和 `RandomPolicy`，`Policies.Create` 按名字建）、`Runner`（`NewGame`、`Legal`、`Act`、`Play`，和每一步之后查的 `Invariants`）、`CommandLine`。接口和命令行见第 6 节。
- 野猪术内战自对弈在 `tests/league/LeagueSelfPlayProof.cs`（`league-selfplay`）。2026-12-10 的输出：

  ```
  greedy vs greedy, 30 games: player 1 won 14, player 2 won 16, tied 0
  random vs random, 30 games: player 1 won 16, player 2 won 14, tied 0
  greedy vs random, 30 games: player 1 won 19, player 2 won 11, tied 0
  90 games in 3.2 s (36 ms per game)
  every card of the deck was played; the least played one was played 8 times
  ```

  三种对阵各 30 个种子（1 到 30），先手逐局交替，一共 90 局。1 号、2 号是两个座位，策略跟着座位走（贪心对随机那 30 局，贪心一直是 1 号）。30 局只是一个样本，胜负差说明不了太多。同一天另跑了一遍，胜负和局数一样，用时是 3.3 秒、每局 37 毫秒。
- 每一局都打完、有一边赢、每一步之后不变量都成立（手牌不超上限、场面不超格、法力水晶在 0 到上限之间、剩下的法力不为负、对局没结束时英雄血量大于 0），牌表里的每一种牌至少被打出过一次，最少 8 次。牌表 `db69f7397791` 的 30 张牌整副进了联赛对局，每张都有行为，费用和环境统计文件里的一样。
- 同一个种子重放是同一局：种子 4242、2 号先手、贪心对随机打两遍，回合数、动作数、赢家、双方血量这五样相同（proof 的 `Replay`）。
- 命令行不带参数打 20 局野猪术内战（贪心对贪心，种子 1 到 20）。2026-12-10 在容器里跑的一次：`finished 20 of 20; player 1 won 12, player 2 won 8, tied 0`，回合数平均 20.3，退出码 0。

**日志校验（负责人的任务 2，2026-12-10）**

- **工具**：`tools/league/replay_from_log.py` 用 hslog 读 Power.log，每一局整理成一份匿名的重放记录，给引擎照着重放、下一步之前比状态用。格式 `solostone-replay/1`，说明在文件开头的 RECORD FORMAT。依赖钉在 `tools/league/requirements.txt`：`hslog==1.20.0`、`hearthstone==9.20.12`。单测 `tests/league-tools/test_replay_from_log.py` 有 15 条，喂的是测试里拼出来的合成日志（假名，写进临时目录）。命令见第 0 节“常用命令”，读日志的规矩见第 7 节。
- **进度**：负责人本机上已经用 11 局真实对局生成了记录，记录不入库（这个数字是做日志校验的那一轮报的，写文档的这一轮没有复核）。引擎那边的重放器 2026-12-10 进了仓库（`sim/league --replay`），和 RECORD FORMAT 的最终说明对齐过；用其中 8 份匿名记录试跑（`.superpowers/replay/records/`，不入库；`replay-trial.sh` 跑，记录临时拷进 `replay-tmp/`，跑完就删）：1 份整局对上（对局在记录之外结束，投降不留步），7 份停在各自的第一处引擎侧差异，共对上 28+6+17+8+9+31+2+10 步。重放器自己没再挡路；挡路的都是引擎的（见下面“试跑查出来的引擎差异”）。
- **试跑查出来的引擎差异**（2026-12-10；重放器照单全收，没有改引擎）：`BOT_404` 多汁灵瓜引擎只抽 7、8、9 费各一张，真实对局还抽 10 费（`Sets/Standard/BoomsdayCardsGen.cs`）；`CAP_106` 克劳利舰长战吼召的两门 1/1 炮手引擎都排在自己右边，真实对局一左一右（`Sets/ESCAPEFROM_VIOLET_HOLD/CaptainCrowley.cs`）；`SW_433` 任务线在联赛卡定义里没有任务标签也没有行为，打出后不进奥秘区；没行为的还有 `DMF_515`、`VAC_528`、`LEG_RLK_715`（打出等于白板，该抽的牌没抽）；引擎注册表里没有的卡：`YOP_019`、`DEEP_016`。另外 `BOT_404` 那一步有一张抽牌日志没揭晓（记录里没有牌表），就算引擎补上 10 费也差那一张。
- **读真实对局日志定下来的规则**（2026-12-10；日志只有负责人本机能读，下面是读日志那一轮报的，括号里是工具里对应的位置）：
  1. 先手在第 1 回合开始时抽 1 张。这一张记在换牌的 `draws` 里，不单独成步（RECORD FORMAT 的 `mulligan`；单测 `test_mulligan_lists_opening_keep_and_redraws`）。
  2. 换牌是先抽替换牌、再把换掉的牌放回牌库。换几张补几张，硬币不算补抽（工具只用到张数：换牌时从牌库进了手牌、又不是开局发到的那几张，就是补抽的）。
  3. 日志行开头方括号里的区域会滞后一步，不能拿来定状态；状态只认数据包自带的标签（`SHOW_ENTITY`、`TAG_CHANGE`、`HIDE_ENTITY`）。
  4. 牌库里的位置日志不记（全是 0），牌库底那几张只能按卡牌 ID 认（`mark_deck_bottom`）。
  5. 对手的结束回合没有动作块，在回合收尾处替他补一步（`turn_ending`）。
  6. 一般选择的选项是替身，`COPIED_FROM_ENTITY_ID`、`LINKED_ENTITY` 指回原实体（`_Game.original`）。
  7. 液压压裂按选项顺序逐张处理（见下面“液压压裂的结算”）。
  8. 海中向导芬利爵士（`TSC_908`）是整手牌和牌库底交换，日志里见过换 3、5、6、7、8、9 张。
  9. “被诅咒的墓穴”是从牌库中间挑一张，挑中的那张在 `draws` 里带 `deck`（`_Game.record`；单测 `test_picking_from_the_middle_of_the_deck_marks_the_draw_as_deck`）。读日志那一轮的记录里没有给卡牌 ID；按卡表应该是 `TLC_451`（Cursed Catacombs，咒怨之墓），单测也是用它演这个场景的，没有从日志核对。
- **照 `hs_game_bot` 学来、已经落实的做法**：只在 `CREATE_GAME` 处拆局，它之前的内容不属于任何一局；逐行跳过解析不了的行并计数（`skipped_lines`）；钉住枚举库的版本；每局一个新的解析器（同一个账号这局是 1 号、下局可能是 2 号）；`HIDE_ENTITY` 要记区域；方括号里的字段不用；换牌“换几张补几张”，硬币不算。`hs_game_bot` 的模拟器里“先手第 1 回合不抽牌”和日志不符，没有照搬。
- **还没解决的**：
  - 带随机性的效果（随机目标、随机弃牌、从牌库里随机发现）重放时会对不上，要等“换一条随机数流重试”。
  - 日志里的 `selectedPosition` 和引擎 `ZonePosition` 的对应还在确认。
  - “被销毁”的触发目前只接了两处：抽牌时烧牌（`Actions/Generic.cs` 的 `AddHandPhase`）和销毁块（`Generic.DestroyCardBlock`）。
  - 锯齿符文剑让对手法力清空的细节、牌库比手牌少时芬利换牌后牌库底的落点，都还没有用日志验证。

**液压压裂的结算（`WW_092`，2026-12-10 按真实对局日志改）**

卡表里这张卡写作液力压裂，`WW_441` 写作锅炉燃料；这里跟着引擎的注释叫液压压裂、炉底燃料。

- **规则**：回答后按选项的顺序逐张处理那三张原实体（`Sets/League/Fracking.cs` 的 `Resolve`）：轮到选中的、它还在牌库，就抽上来（`Generic.Draw`）；轮到没选中的、还在牌库，就销毁这一张（`Generic.DestroyCardBlock`：进墓地，当场触发它“被销毁”的效果，`WW_441` 立刻抽 2）；轮到时已经不在牌库的（被 `WW_441` 抽走，或抽到时手牌满烧掉了）不再动。原来“没选中的先一次销毁、再抽选中的”那一套（`Generic.DestroyCardsBlock`）已经删掉。
- **所以**：手牌里“`WW_441` 抽的两张”和“选中的那张”谁在前，取决于 `WW_441` 在选项里排在选中的之前还是之后。
- **依据**：负责人真实对局两局的 Power.log，只看实体和顺序（读日志那一轮报的）。第一局选项是 [选中的, 另一张, `WW_441`]：选中的先进手牌，另一张进墓地，`WW_441` 抽 2 之后进墓地。第二局选项是 [`WW_441`, 另一张, 选中的]：`WW_441` 先抽 2 并进墓地，另一张进墓地，选中的最后进手牌。
- **仍是假设**：选项相对牌库底的方向。引擎取 `DeckZone.Take(3)`，牌库底那一段最底下的排在最前。日志不记牌库里的位置，两局只能确定“结算顺序等于选项顺序”。客户端要是按相反的方向列选项，同一个牌库摆法下“`WW_441` 抽的两张”和“选中的那张”在手牌里的先后会对调。
- **proof**（`tests/league/LeagueViscidusProof.cs`，`league-fracking-viscidus`）盖住的边角：
  - 选项 [选中的, 另一张, `WW_441`]，对应第一局：手牌是 [选中的, 抽到的, 抽到的]（`FrackingChosenBeforeFuel`、`FrackingFuelLast`）。
  - 选项 [`WW_441`, 选中的, 另一张]，对应第二局：手牌是 [抽到的, 抽到的, 选中的]（`FrackingFuel`、`FrackingSmallDeck`）。
  - 牌库只剩三张、`WW_441` 排最前：它的抽 2 把另两张选项都抽进手，手牌是 [`CS2_168`, `CS2_120`]，没有疲劳。
  - 牌库只剩三张、`WW_441` 排最后：它的抽 2 吃两次疲劳，英雄从 30 掉到 27，疲劳计数 2。
  - 手牌满（`FrackingFullHand`）：手牌 10 张时打出，手里剩 9 张；牌库只剩 [`WW_441`, 选中的 `CS2_120`, `CS2_121`]。`WW_441` 先销毁并抽 2：`CS2_121` 进手（手牌满 10），抽到选中的 `CS2_120` 时手牌满、被烧掉；轮到它时它已经不在牌库，不再动它，选中的没拿到，也不补抽。手牌是原来的 9 张加 `CS2_121`，牌库空，没有疲劳，墓地是 [`WW_441`, `CS2_120`, `WW_092`]。
  - 两张 `WW_441`（`FrackingTwoFuels`，三个场景）：选项 [`WW_441`, 选中的, `WW_441`] 时，手牌是 [前一张抽的 2 张, 选中的, 后一张抽的 2 张]，牌库少 7 张。手里 9 张、牌库只剩 [`WW_441`, `WW_441`, 选中的 `CS2_168`] 时，前一张抽到选中的（手牌满），抽到第二张时把它烧掉；烧掉也算被销毁，它当场从空牌库抽 2（疲劳 1 加 2，英雄掉 3 点血），轮到它时不再动它，疲劳计数正好是 2。牌库只剩 [`WW_441`, `WW_441`, 选中的 `CS2_120`] 时，第二张被前一张抽进手，留在手里，不销毁也不触发；手牌是 [`CS2_120`, `WW_441`]，没有疲劳。
  - 疲劳致死（`FrackingFuelLethal`）：英雄只剩 1 点血，摆法和“`WW_441` 排最后”一样。第一次疲劳就把英雄打死；结算照常走完、不抛异常，对局正常结束（一号玩家输、二号玩家赢，挂着的选择清掉），手里是选中的那张，墓地是 [`CS2_168`, `WW_441`, `WW_092`]。英雄最后多少血没有钉，只断言不大于 0。
  - 墓地的断言都是整个墓地的精确清单。打出的 `WW_092` 自己在回答结算完之后才进墓地，排在最后。
- **日志里没有对应观测的三条**：“烧掉的选项轮到时不再动”“被 `WW_441` 抽进手的第二张 `WW_441` 不销毁也不触发”（那两局 `WW_441` 抽到的都是三张以外的牌），它们是上一轮定的规则“轮到时不在牌库就不动”加上引擎原有的烧牌逻辑推出来的；英雄被疲劳打死后，同一次“抽 2”里剩下的那次抽牌照常结算，这是读代码得出的（`DrawTask` 只在对局已经 `COMPLETE` 时才停，`Tasks/SimpleTasks/DrawTask.cs`；对局要到这一步处理完才变成 `COMPLETE`，`Model/Game.cs` 的 `CheckDeadHeroes`）。
- **给重放器的约定**（重放器还在做，先记在这里）：引擎的选项顺序是 `DeckZone.Take(3)`，最底下的在前，结算顺序等于选项顺序。记录里，打出 `WW_092` 那一步的 `deck_bottom` 存的是日志里选择提供的次序（`replay_from_log.py` 的 `sent_choices`、`mark_deck_bottom`）；打出 `TSC_908` 那一步的 `deck_bottom` 是从这一段的上面往下面排，最后一张在最底下。两处的方向不一样：照记录摆牌时，交换那一步照“最后一张在最底下”摆，挑选那一步照“第一张在最底下”摆（按上面的假设），引擎开出来的选项才和记录里的次序一样。三个选项不管最后去了哪（销毁进墓地、被 `WW_441` 抽进手、烧掉），都要在打出那一步之前摆在这段牌库底；挑选那一步里选中的那张和被 `WW_441` 抽走的选项，在 `draws` 里带 `bottom`，不摆到牌库顶。

**已经保存进仓库的**

| 内容 | 位置 | 状态 |
|---|---|---|
| 联赛卡牌定义：419 张新卡（含 6 个衍生）、41 张校正卡 | `facts/league/wild.json`、`wild-patch.json`、`tokens.txt` | 用仓库里的卡表生成，和入库的文件逐字节相同（生成器的单测钉着）。2026-12-08 生成的是 413 张加 41 张，2026-12-09 任务 1 加了两个衍生（`CS3_002t`、`SW_075t`），2026-12-10 战士第 1 批又加了四个（`WW_372t` 和三个附魔） |
| 生成器 | `tools/gen_league_facts.py` | 全部路径有默认值，直接运行即可；`--ids` 默认读 `facts/league/tokens.txt` |
| 卡表（中文取数值，英文取名字和文本） | `facts/league/source/` | 2026-12-08 下载的那一份 |
| 对手池（32 个原型、205 套牌表） | `data/league/wild-meta-2026-12.json` | schema 2，0 个未映射的 dbfId |
| 卡表加载与下载、卡组代码解码、HSMonk 抓取 | `tools/league/`（`cards.py`、`deckcode.py`、`metapool.py`、`fetch_cards.py`、`fetch_pool.py`） | 从另一个工程迁入并改成独立运行 |
| 上面这些的单测，加量具汇总脚本的回归用例 | `tests/league-tools/` | 42 个用例通过（2026-12-10 重跑）：原有的 27 个，加重放记录生成器的 15 个 |
| 引擎加载联赛卡 | `engine/SabberStoneCore/src/Loader/LeagueFacts.cs`、`Loader/MatchDefinitions.cs`、`GameConfig.WildLeague`、`tests/league/LeagueFactsProof.cs` | 完成（T1，2026-12-09）：415 张新卡在注册表里，不进任何池；41 张校正卡只在 `WildLeague = true` 的对局里生效。行为登记在 T2 做完（第 8 节 M2） |
| 狂野随机池和发现池 | `engine/SabberStoneCore/src/Loader/LeaguePools.cs`、`OfflinePoolManifest.League`、`tests/league/LeaguePoolProof.cs` | 完成（T1b，2026-12-09）：联赛对局里随机和发现出整个狂野池；T1b 时补了 1913 张有行为的狂野卡，现在补 1921 张；不开开关的对局不变 |
| 野猪术的 9 张卡、2 个衍生和 3 张效果变了的旧卡的行为 | `engine/SabberStoneCore/src/CardSets/Client/Sets/League/`（14 个文件）；`tests/league/LeagueCardsProof.cs`、`LeagueViscidusProof.cs`、`LeagueFinleyDominoProof.cs`、`LeagueElwynnBoarProof.cs` | 完成（T2，2026-12-09 到 12-10） |
| 战士第 1 批 16 张卡的行为（M3 补卡批次 07-warrior-1） | `engine/SabberStoneCore/src/CardSets/Client/Sets/League/`（16 个新文件，登记在 `LeagueCards.cs`）；`tests/league/LeagueWarrior1Proof.cs` | 完成（2026-12-10，见上面“战士第 1 批”） |
| 战士第 2 批 14 张卡的行为（M3 补卡批次 08-warrior-2；DED_527 跳过） | `engine/SabberStoneCore/src/CardSets/Client/Sets/League/`（14 个新文件，登记在 `LeagueCards.cs`）；`tests/league/LeagueWarrior2Proof.cs` | 完成（2026-12-11，见上面“战士第 2 批”；其他批次的卡还在补） |
| 联赛模拟器 | `sim/league/`（`LeagueSim.csproj`、`Decks.cs`、`Policies.cs`、`Runner.cs`、`CommandLine.cs`、`Program.cs`） | 能用（2026-12-09）：野猪术内战，贪心和随机两种策略，每步之后可以查不变量；`league-selfplay` proof 钉着底线 |
| 覆盖量具（查对手池每张卡引擎有没有实现） | `tools/league/coverage/` | 能用了（T0，2026-12-09）：读 schema 2 的 `hero_ids`、`sideboard` 和近似原型的 `card_ids`，缺卡清单按卡牌 ID。在本仓库的对手池上复测，数字与第 3 节一致。第 3 节的缺卡数字是补卡之前量的，之后没有重跑 |
| 重放记录生成器：读 Power.log，出匿名的重放记录，给引擎照着重放、逐步比对 | `tools/league/replay_from_log.py`、`tests/league-tools/test_replay_from_log.py` | 能用（2026-12-10）：合成日志上 15 个用例通过；负责人本机的真实对局已经生成了记录（上面“日志校验”）。引擎那边的重放器还没有进仓库 |

**还没做的**

- T6：野猪术对其他主流狂野卡组的模拟对抗（第 8 节 M3），本轮的最终目标。野猪术这副牌表的卡都有行为了；别的牌表还缺多少卡没有重新量（第 3 节的数字是补卡之前量的）。
- 重放器往深了推：8 份匿名记录里 7 份停在引擎侧差异上（上面“试跑查出来的引擎差异”补齐那些卡后能再往前走）；带随机性的效果靠“换随机数流重试”，随机池里的发现抽不中时照记录把结果换进来，这两条都只能到记录看得到的地方。
- 训练、轨迹文件、推理接回：等训练的新设计（第 10 节 T3、T4、T5）。
- 军师的交付（第 8 节 M5）。
- `facts/league/README.md` 和 `CLAUDE.md` 里过期的句子。前者还写着 413 张新卡没有行为、proof 在 `tests/engine-proof`、新卡都不在池里；后者写着只依赖 `hearthstone`，也没有模拟器和读日志的规矩。T2 计划的任务 7 列了要改，还没改。

**2026-12-10 验证过的（更新文档的这一轮）**

- 容器里 `dotnet run -c Release --project tests/league/LeagueProof.csproj`：`PASS 7 league proofs`，数字和上面一样；自对弈那一段这一次是 `90 games in 3.3 s (37 ms per game)`。
- 容器里 `dotnet build -c Release --no-incremental tests/league/LeagueProof.csproj`：0 个错误，1 条警告，是原有的那条（`tests/league/LeaguePoolProof.cs:135` 用了已经标成过时的 `Game.Clone(bool, bool, bool)`，CS0618），不影响结果。
- 本机 Python 3.11：`python -I -B -m unittest discover -s tests/league-tools -p "test_*.py"`，`Ran 42 tests ... OK`。
- 模拟器（容器里）：不带参数（20 局）、`--describe`、`--games 4 --seed 1 --policy greedy --opponent-policy random --check --verbose`，还有第 0 节表里那行容器命令末尾换成模拟器、加 `-- --games 2 --seed 1 --check`，都跑通，退出码 0。
- 没有跑：量具 `tools/league/coverage/`、`fetch_cards.py`、`fetch_pool.py`。

**没有验证的、仍是假设的（2026-12-10）**

- 写文档的这一轮自己跑过的只有上面那几条命令。下面这些是别的轮次报告的，没有复核：
  - 负责人本机生成了 11 局的记录；
  - 上面“读真实对局日志定下来的规则”，包括芬利换 3、5、6、7、8、9 张；
  - 液压压裂的两局证据，和按选项顺序逐张结算之后的反向验证：临时换回旧顺序，`FrackingFullHand`、`FrackingTwoFuels` 失败，`FrackingFuelLethal` 在旧顺序下也通过（它的最终状态和顺序无关）。三个新场景的期望值是先按规则推出来再跑的，第一次就通过。
- 仍是假设：液压压裂的选项相对牌库底的方向（最底下的在前）；英雄被疲劳打死后同一次“抽 2”里剩下那次抽牌怎么结算；上面两条在真实对局里没有观测的规则。
- `History = true` 时引擎自己写的 Power History，包的顺序没有和日志对过。带 `TriggerKeyword` 的触发块有好几条来路（2026-12-10 更正：原来照着 `Triggers/Trigger.cs` 一处写成“只有 INSPIRE 和希利亚”）。触发器那条路只给 INSPIRE 和希利亚（Sigil）带（`Triggers/Trigger.cs`）。亡语任务入队时带 DEATHRATTLE（任务队列开触发块时把它写进去，`Model/TaskProcessor.cs`；传它的地方是 `Model/Entities/Playable.cs`、`Model/Entities/Enchantment.cs`、`Tasks/SimpleTasks/ActivateDeathrattleTask.cs`，还有两张卡的脚本 `Sets/CATACLYSM/RagnarosTheGreatFire.cs`、`Sets/ESCAPEFROM_VIOLET_HOLD/SewerSwimmer.cs`）。另有四处自己开带关键字的触发块：抽到即施放的 TOPDECK（`Actions/Draw.cs`）、任务完成的 QUEST 或任务线标签（`Actions/QuestRules.cs`）、吸血的 LIFESTEAL（`Actions/HealingRules.cs`）、剧毒的 POISONOUS（`Kettle/PowerHistory.cs`）。`CARD_DESTROYED` 的触发块不带（`Triggers/Trigger.cs` 的 `RunCardDestroyed` 走触发器那条路，关键字是空的）；真实日志里那个触发块带不带，没有读日志，不能确认。
- “被诅咒的墓穴”对应哪张卡牌 ID（见上面“日志校验”第 9 条）。

**历次验证记录（原样保留，数字是当时的）**

**2026-12-09 T2 任务 5 验证过的（单元 t5，都在 `solostone-dev` 容器里）**：海中向导芬利爵士（`TSC_908`，战吼用手牌换牌库底：n = 手牌和牌库张数取小，牌库最底那张落到手牌最右边、手牌最右那张落到牌库最底下，实体原样搬，手多于牌库只换牌库里有的那些）和多米诺效应（`MIS_027`，目标先吃 2 点吃法强，两侧都有可选邻居时经引擎的挂起选择问玩家方向——`DecisionSpellTask` + `SelectEntityThenContinueTask`，配方键 `league/mis-027-domino/v1`，对局外面用 `Game.GetPendingDecisions`/`Game.TryAnswer` 回答；单侧邻居不弹选择直接连，孤零零只吃 2 点，死亡等整条链后统一结算）已实现并登记（`Sets/League/SirFinleySeaGuide.cs`、`DominoEffect.cs`、`LeagueCards.cs` 各加两行 register）。`--league-finley-domino-only` 通过：换 2 张前后牌库都是 5 张、实体号不变；手 4 牌库 2 时只换 2 张、手牌加牌库守恒 6；链伤 0,0,2,3,4 和 4,3,2,0,0；单随从只吃 2 且无挂起，双随从无提示直接连。`league-cards`、`league-facts`、`league-pool`（2023 past members、1915 implemented，加的是这两张）全部通过。写 proof 时踩到的：开局第一回合引擎必发 5 张抽牌（开场 3 + 回合开始 2，GameConfig 关不掉），proof 先把抽牌打出去再摆出战吼那一刻的盘面；`tests/league/GroupProofs.cs` 的 `--<名字>-only` 解析少减一个字符留了尾横线（2026-12-09 主干已修，proof 不带名字跑全量）。

**2026-12-10 重放记录生成器验证过的**：`tools/league/replay_from_log.py` 用 hslog 1.20.0 读 Power.log，每局出一份匿名记录（`solostone-replay/1`，格式写在文件头）：一局按决定点切成步，每步记动作、这一步进手牌的牌、动作之前双方看得见的状态，给引擎照着重放、下一步之前比状态用。15 个单测在 `tests/league-tools/test_replay_from_log.py`，喂的是测试里拼出来的合成 Power.log（假名，写进临时目录）：记录的字段和匿名、按 CREATE_GAME 分局、换牌、不成记录的对局、枚举表外的标签行、步骤、HIDE_ENTITY、牌库底（`TSC_908` 交换、`WW_092` 挑选）、从牌库中间挑、手牌次序、`--game` 和 `--out`、受伤后的血量和耐久、解析不了的 BLOCK_START、一次动作带出的第二个顶层块。联赛工具 42 个单测通过。另拿 HearthSim 公开的两局样例读过：176014 那局出 88 步、0 行跳过，受伤和武器掉耐久都只改 DAMAGE（81 行，没有一行改 HEALTH），先手第一回合开局抽的那张记在换牌的 draws 里；88998 那局不成记录（换牌清单里 `Player=` 写的是 UNKNOWN HUMAN PLAYER，hslog 认不出是谁的清单）。**当时没有验证的**（这一段是早些时候记的；当天负责人的真实对局已经生成了记录，引擎那边的重放器在做，见上面“日志校验”）：真实对局日志一局都没读（带玩家名，只有负责人自己能跑）；现在的客户端在换牌清单里写名字还是写 UNKNOWN 不清楚，写 UNKNOWN 的整局不出记录；挑选时牌库底那几张哪一头朝着牌库底日志不记，记录里存的是选择提供的次序；引擎那边的重放、比对还没有代码。

**基线**：本仓库从上游 `61b2a42`（SoloStone 0.6.0）开始。改动之前跑过上游测试，23 个核心套件全部通过（从 `classic-cards` 到 `fuzz`），`launcher` 及其后的套件没有跑完。上游 `main` 在 2026-12-09 已经前进到 `369ea43`，没有合并；负责人当天定了以后不合（见第 9 节）。

**这次提交验证过的**：引擎 Release 编译通过；联赛工具 23 个单测通过；`python tools/gen_league_facts.py` 用仓库里的卡表生成出的两份文件与仓库里的逐字节相同；仓库扫描通过。

**2026-12-09 T0 验证过的**：引擎 Release 编译通过（0 错误）；联赛工具 26 个单测通过，其中 3 个是新加的量具回归用例（`tests/league-tools/test_coverage.py`，用两张同名的卡证明缺卡按 ID 不按名字）；量具在对手池上跑通，`analyze.py` 报 `cards=690 decklist=579 impl=223 unimpl=7 absent=349`、`decks=209 playable=0 blocked=205 approx=4`，与第 3 节一致；仓库扫描通过。`batches.py` 在真实池上跑通了，但它的“覆盖够了就停”没有生效，见第 10 节。`drift.py`、`mechanics.py` 没动也没跑：它们要另一份 hsdata 的定义文件，而卡牌数据来源已定为卡表。

**2026-12-09 在 Docker 里复现的**：仓库根目录的 `Dockerfile` 建出 `solostone-dev`（Ubuntu 24.04，SDK 10.0.402，Python 3.12.3，mono 6.8），宿主机上不装 SDK、不留编译产物。容器里引擎 Release 编译通过（0 警告 0 错误，25–33 秒）；量具输出的 `cards.tsv`、`decks.tsv`、`meta.tsv`、`report.txt`、`batches.txt` 五个文件与宿主机那次的逐字节相同；26 个单测通过（依赖从官方 PyPI 装，清华源在容器里返回 403）；仓库扫描通过。拉基础镜像只有 `mcr.dockerproxy.net`（2026-12-09 实测 0.4–3 MB/s，波动很大，那次实际用了 442 秒）和 `mcr.m.daocloud.io`（0.3 MB/s）两个代理可用；Docker 的 `registry-mirrors` 和 VPN 对微软的镜像仓库都不起作用（VPN 下也是 0.1 MB/s）。`Dockerfile` 改动后，基础镜像和已通过的那几步走缓存，不用重拉。**容器里没验证的**：挂载目录的读写速度（影响以后自对弈的吞吐，T3 开工前要测）；`tests/run.py` 整套没在容器里跑过；`fx-harmony` 套件只装了 mono，没跑。

**2026-12-09 T1 验证过的（都在 `solostone-dev` 容器里）**：

- 引擎 Release 编译通过。新 proof `--league-facts-only` 通过，在 `engine-proof` 套件的默认流程里也跑到并通过（日志里 `PASS league facts: 413 league cards in the registry and in no pool, 41 corrections only in league games`）。反向验证：把 `Entity.FromCard` 里的解析去掉后，proof 报 `a league game deals the corrected FP1_025`，加回去后通过。
- 套件（改动前后各跑一遍）：`engine-proof`、`classic-cards`、`cards`、`goldens`、`launcher`、`progression`、`parallel-groups`、`npc-world`、`facts-drift` 共 9 个全部通过。改动前 `engine-proof` 是失败的（见下），其余 8 个改动前就通过。
- 改动前 `engine-proof` 就失败：`ReprintIdentitySourceCheck` 指到 `Loader/LeagueFacts.cs` 的 `shipped.AssetId != patch.DbfId`，整个套件在那里中止。这是提交 `4dbf406` 留下的，不是 T1 造成的。T1 把这一处登记进 `Allow`（校正行必须点名它校正的那个版本），套件才第一次在这个分支上跑到底。
- 上游 10713 张卡逐字段对比：改动前后各导出一次注册表（每张卡的全部字段，含行为委托和标签，用反射导出后取 SHA-256），10713 张一张不少、哈希全部相同；多出来的正好是 `wild.json` 里的 413 张（注册表共 11126 张，不含经典卡目录的缓存）。
- 仓库扫描：通过。
- 完整套件（`python3 tests/run.py`，不带 `--client`，在容器里共 29 分钟）：48 个套件里 39 个通过、0 个失败、9 个跳过。上游的 23 个核心套件（`classic-cards` 到 `fuzz`）全部通过，`launcher` 及其后的套件也全部通过（含 `fx-harmony`）。跳过的 9 个见下面“没有验证的”。

**2026-12-09 T1b 验证过的（都在 `solostone-dev` 容器里）**：

- 新 proof `--league-pool-only` 通过：`PASS league pool: 1139 standard members, 2021 past members (1913 implemented Wild cards added), ordinary games unchanged`。在套件里是 2022 和 1914：套件提供了经典卡目录的缓存，多一张有行为的卡。proof 也在 `engine-proof` 套件的默认流程里跑到并通过。
- 反向验证：把 `OfflineCardPools.Candidates` 里的范围改写去掉，proof 报 `scripted pools draw from the whole Wild pool: 296/782`；加回去通过。
- 套件：`classic-cards`、`cards`、`engine-proof`、`goldens`、`native-match-logic`、`launcher` 共 6 个全部通过。其中 `goldens` 是必须跑的：第一次跑时它和 `engine-proof` 各有 2 局对局的状态哈希对不上，原因是 `LeaguePools` 放进了快照自动发现的命名空间（见第 7 节），挪到 `Loader` 之后全过。
- 上游 10713 张加联赛 413 张共 11126 张卡逐字段对比，和 T1 之后的那份逐张相同（这个任务不改注册表）。
- 仓库扫描：0 条。

**2026-12-09 T1b 之后的完整套件**：`python3 tests/run.py`（不带 `--client`，容器里共 29 分钟）48 个套件里 39 个通过、0 个失败、9 个跳过，和 T1 之后那次逐项相同。

**2026-12-09 当时没有验证的**：上游那 9 个要客户端文件或本机数据的套件（`native-match`、`transport-invariants`、`native-bindings`、`engine-proof-client`、`standard-native-client`、`classic-cards-client`、`classic-legacy-client`、`classic-profile-client`、`progression-standard-batches`）在容器里跳过并计数。它们和 CI（当时每次推送后自动跑上游的全量测试和扫描）现在都随上游套件删掉了，仓库里没有 `.github/`。`fetch_cards.py` 和 `fetch_pool.py` 这两个命令行入口没有联网跑过，它们调用的函数有单测。

**T2 开工前查代码时查明的（2026-12-09）**：`BOT_568` The Soularium 的上游脚本已经是临时的（`CardSets/Standard/BoomsdayCardsGen.cs`），只补 proof；`LOOT_417`、`BOT_568` 不在牌表 `db69f7397791` 里，效果变了的旧卡只有 `LOOT_017`，另外两张照 M2 的条目一起做；两个衍生（`CS3_002t`、`SW_075t`）不可收集，不在对手池的牌表里，要给生成器一份补充清单；抽牌时手牌满烧牌的那条路（`Actions/Generic.cs`）不触发任何效果，炉底燃料的“被销毁”要在这里加一个触发；引擎里没有“牌库底”和“选方向”的先例，芬利、Fracking、多米诺效应是计划里风险最大的三张。

**还没做的**：T3 到 T5（轨迹采集、训练管线、ONNX 接回）；M3 第一批已完成（2026-12-10），下一批是 28 个原型主版本的 315 张缺卡，见第 8 节；M4、M5 没开始，见第 8 节。联赛对局已经能开：`sim/league` 的模拟器和 `tests/league` 的自对弈 proof。

**2026-12-10 M3 第一批完成**：9 张有定义没行为的卡全部有了行为——DRG_024 天空劫掠者（随机海盗入手）、DRG_056 降落伞步兵（打出海盗后从手牌召唤，照 Patches）、DRG_071 倒霉信天翁（亡语洗两只 1/1 进对面牌库，照 Iron Juggernaut）、DRG_082 狗头人黏指（偷武器：同实体换主、耐久保留、附魔跟着走）、DRG_204 暗天（按手牌张数随机打 1，法强有效）、ULD_156 恐龙驯师布莱恩（高地召唤 King Krush，照 Reno 的判断）、ULD_717 烈焰瘟疫（己方全灭换随机敌方）、ULD_726 远古之谜（抽奥秘置 0 费，照 Far Sight）、ULD_286 死亡之影（三张暗影抽到时召唤副本，目标实体号挂 tag、死了从冻结定义召唤）。新建 `Sets/DRG/DragonsCards` 和 `Sets/ULDUM/UldumCards` 两个模块入口接进 `EffectModules.Apply`。验证：16 个联赛 proof 全过；覆盖量具复测「有定义没行为」9 → 0（missing 413 → 404），可打牌表 0 → 5 套。查明的引擎边界两条：烧牌路径不结算 TopdeckTask（见第 9 节待裁决）；裸 CustomTask 的 stack 可能为 null（Chain 包装才有）。

**2026-12-11 修好全套 proof 起不来的问题**：2026-12-10 晚合并 neutral-1、rogue-11、neutral-2、priest-2 四个批次之后，全套联赛 proof 每一张都报 `FAIL …: The type initializer for 'SabberStoneCore.Model.Cards' threw an exception.`。原因：neutral-1 批把 DRG_056 在 `Sets/League/ParachuteBrigand.cs` 写了一份并在 `LeagueCards.cs` 登记一次，而当天下午 `bce21f8`（M3 第一批）已经在 `Sets/DRG/DragonsCards.cs` 登记过同一个 dbfId 55401——`EffectModules` 所有模块共用一个 `Modules` 字典，同键加第二次让 `Cards` 的类型初始化器抛 `ArgumentException`，整张卡表加载失败；`GroupProofs` 只打印 `Message`，内层异常看不见（用临时探针工程打印 `ex.ToString()` 才看到「duplicate key 55401」）。neutral-1 的 lane 从 `2e5a07b`（13:25）分出来，比 M3 第一批上 main（14:07）早，所以没看见那张已做过的卡（PITFALLS 对应条目）。修法：删掉 `Sets/DRG/ParachuteBrigand.cs` 和 `DragonsCards.cs` 里那行登记，保留 `Sets/League/` 的实现。反方向（「保留 main 的版本」）试过并否掉：只留旧实现时全套在 league-neutral-1 失败（「playing a Pirate summons the Brigand from the hand」）——旧实现的 `PLAY_MINION` 触发在同一回合打出过一张牌之后就不再召（探针矩阵 league 开/关 × DRG_024/TOY_518，有过先打出时 0/4；同样的探针在合并前的 `765ff61` 上 4/4 都召，回归来自这一窗口合并的内容；没有先打牌时它的单次打出 proof 仍过）。`Sets/League/` 的实现 25 个 proof 全过（含 `parachute-brigand` 和 league-neutral-1 两处 DRG_056 的检查）。验证（容器里）：引擎 Release 编译 0 警告 0 错误，全套联赛 proof `PASS 25 league proofs`，联赛工具 42 个单测 OK。坑记入 `docs/PITFALLS.md`。

**2026-12-12 十二副已合入牌表的种子扫描，修掉四处让对局打不完的地方**：用一次性的探针程序（不入库）把 12 个已合入批次的牌表（各批 proof 的 Batch 数组拼成 30 张）各打 600 个种子，共 7200 局贪心对贪心，打出没打完的局和最里层异常的调用栈。四处都补了直接场景，并确认不带修复时新场景以同一个异常失败、带上后通过：(1) 法师的投影球在敌方场上没有随从时，空手重放只能打随从的法术（`fb5e825`）；(2) 唤醒、吉安娜的礼物在手牌满时先烧了牌再标临时（`fb5e825`）；(3) 采矿事故在战场满时硬召唤第二个新兵（`c74cc60`）；(4) JAM_036 在手牌满时把已经烧掉的法术从手牌里移出（本次提交，被烧掉的牌不交给对手）。另有一局卡住不是引擎的问题：贪心策略对 0 费的「本回合可重复」法术（AV_285，场上又没有它能打的目标）无限重复出牌，撞上单回合 300 个动作的上限；贪心策略现在记下每次出牌后看得见的状态，什么都没变的牌这一回合不再出，`league-selfplay` 加了 `IdleSpellEndsTheTurn`（本次提交）。验证（容器里）：全套联赛 proof `PASS 29 league proofs`；修完后同样的 7200 局全部打完（190 秒）。第一次扫描每副牌表 200 个种子只找到 (3)，每副 600 个才找到 (4) 和卡住的那一局。野猪术对环境里另外 27 副最常见牌表的扫描接着做，结果另记。

**2026-12-12 萨满批合入后主仓库的检查没过，原因和修法**：工作流当天早上恢复运行，09:21 把萨满批（28 张，`b909ebf`）合进 main，主仓库的全套检查在 `league-neutral-2` 失败：「戈贡佐姆：奶酪升过一级后场上三个 2 费随从」数出来是五个。查明的原因：随机池跟着登记表变，合入这一批之后同一个种子抽到的第一个是卡德加（CORE_DAL_575，己方的牌召唤随从时召唤两次），奶酪后面两次召唤各翻了倍。引擎是对的（第三次复现时逐个打印场上随从才看出来），是这条场景没有钉住随机结果。现在打奶酪之前先把战场填到只剩三个格子，召进来的正好三个，费用都是奶酪这一级的；另加一条卡德加在场时召唤翻倍（三个变五个，直到战场满）的断言。`league-neutral-2` 通过。教训记进 `docs/PITFALLS.md` 的 Proofs 一节。

**2026-12-12 模拟器多报三样东西**：(1) 同一个玩家连着做三十次一模一样的动作就停下，并说出是哪一个动作——原来要到一个回合三百个动作的上限才报，恶魔猎手、中立三两批的冒烟局各花了半天才找到是哪个攻击在重复；(2) 0 血还在场上的随从在它出现的那一步就报，说出是哪一张——引擎没把它标成「待销毁」，或者效果做完没跑死亡结算，才算错；效果中途等着的不算（野猪术内战随机对随机种子 1 的第 40 步：多米诺效应先打 2 点再问往哪边，这期间被打倒的随从留在场上是合法的）；(3) 牌表把环境统计文件里记的备牌交给引擎——带指挥官碧阿崔克丝（JAIL_397）的 clone-mech-paladin 原来在模拟器里开不了局。贪心策略没有改：把空转保护扩到攻击之后，重放检查录下来的那几局跟着变了，新的一局里重放器跟不上一张对局中途生成的牌（第 9 节记着的局限），所以收回了。另有一处自己的错：动作做完之后再取它的文字描述会抛异常，改成在做之前记。验证（容器里）：全套联赛 proof `PASS 30 league proofs`，`league-selfplay` 里四个新场景都在。

**2026-12-12 卡牌数据库和版本指纹**：`tools/league/carddb.py` 管卡表的版本。`update` 联网下载最新卡表、在 `facts/league/db/` 存一份差量（一行一张卡，带改前改后的记录；战棋、佣兵的变化只记张数）、重新生成卡牌定义并列出要复核的卡；`diff` 看两次更新之间变了什么，`show ID` 看一张卡的历次变化，`stale` 列出卡文件里版本指纹过期的卡，`bump ID` 复核后更新指纹。生成的定义每行多一个 `fp`：费用、攻防、类型、职业、关键字、种族、英雄技能和中英文文本算出的 12 位指纹。dbfId 不随平衡补丁变（2026-12-10 那次改了 7 张狂野卡，dbfId 一张没变），不能当版本用。第一次更新抓到 2026-12-10 的上游补丁：BE_009（费用 9 改 10）和 BE_349（召唤的元素 2/2 改 2/1）在对手的牌表里；BE_349 的衍生牌 BE_349t 不在牌表里，引擎还按自带的 2/2 召唤，已补进 `tokens.txt` 进校正（校正 41 张变 44 张）。`league-facts` 钉住联赛对局召唤 2/1、普通对局 2/2，不再写死校正的张数。旧入口 `tools/league/fetch_cards.py` 转到 `carddb.py update`。工具测试 57 个（新增 15 个），容器里全套联赛 proof 34 组通过。

## 3. 实测数据（2026-12-08，用引擎的卡牌注册表实测）

- **对手池**：HSMonk 狂野，钻石到传说，近 7 天，原型总表更新于 2026-12-08，共 314,892 局。32 个原型占全场 74.6%（猎人只有 2 个原型）。205 套带卡组代码的牌表。4 个原型没有成型牌表，用详情页的卡牌清单近似：Cta Paladin、XL HL Leoroxx Hunter、Ohn'ahra Big Shaman、Big Shaman。
- **卡牌缺口**：205 套牌表共 579 张不同的卡。引擎已实现 223 张，有定义没有行为的 7 张（`ULD_726`、`DRG_056`、`DRG_024`、`DRG_204`、`ULD_286`、`ULD_717`、`DRG_071`），连定义都没有的 349 张。所以现在没有一套牌表能直接开打。连副牌组和近似卡池一起算，共 690 个不同的 ID，引擎缺 413 个。
- **引擎的覆盖范围**：2019 年及以前的扩展包全部实现了，2025 到 2026 年的扩展包也实现了，缺的是 2020 到 2024 年。
- **量具复测（2026-12-09，T0）**：上面 579 张的数字全部复现。全池 690 个 ID 里，已实现 268，有定义没行为 9（牌表里 7 张，副牌组里另有 `DRG_082`、`ULD_156`），连定义都没有 413。所以要补的卡是 422 张，“缺 413”只是其中连定义都没有的那部分。补卡分批：28 个有成型牌表的原型各做主版本要 315 张，每个原型最多做 3 个版本 345 张，205 个版本全做 374 张。野猪术对局数最多的主版本缺 8 张：`BAR_910`、`BT_300`、`SW_075`、`Story_09_RitualofDoom`、`TSC_908`、`TTN_463`、`WW_092`、`WW_441`。4 个近似原型共缺 91 张。引擎注册表里有 2 个 dbfId 重复，没有影响这次的查询，原因没查。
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
  - （2026-12-10：这 9 张和两个衍生都补上了，这副牌表现在整套能打，见第 2 节。这一节其余的数字是 2026-12-08 量的，补卡之后没有重跑。）
- **引擎的机制支持**：已有规则类的有可交易、潜探、基尔丹、流放、注能、任务线、地标、秘密、巨型、转生、死骑符文和尸体、40 张牌组。灌注有通用的规则类 `Actions/ImbueRules.cs`（2026-12-09 更正，之前写的是“还没有”；它覆盖到哪一步没有核实）。还没有的有锻造、挖掘、法术迸发、狂乱、终场、快枪、荣誉击杀、星舰、迷你化、法力饥渴、通用泰坦技能（只有 `BE_784` 一张专用实现）、通用副牌组（只有 `JAIL_397` 一格和 `JAIL_831` 三格）。

## 4. 为什么这样设计

- **联赛卡牌定义另放 `facts/league/`**：自带定义文件的生成工具不公开，上游的测试按字节和条数校验它，所以不动它。新定义从卡表生成，放在子目录里，免得被按 `facts/<meta>*.json` 列举文件的代码（多语言加载、插件资源、安装器打包）读到。
- **英文名字和文本也要**：上游插件的 AI（`plugin/Npc/World/AutoDeckPlan.cs`，已随插件删除）按英文卡牌文本识别卡牌角色，所以新卡必须有英文文本。卡表和生成器现在还是这么出的。
- **41 张校正卡要按对局生效，不能全局覆盖**：全局覆盖会改掉 golden 的回放结果、安装器里 13 种语言的文本哈希校验，以及一批卡牌 proof。引擎的经典模式已经有同样的做法可以照抄：`ClassicMatchCatalog.Resolve(game, card)`，调用点在 `Entity.FromCard`、`Actions/Generic.cs` 两处、`Auras/Aura.cs`。这就是 M1 的核心。
- **413 张新卡先全部排除在旧随机池之外**：引擎里有不少 proof 会遍历全部卡，新增的收藏级中立卡如果不设 `ExcludeFromLegacyRandomPools = true`，这些 proof 会失败。
- **标签 183（扩展包）不校正**：经典卡现在归“怀旧”，引擎把它们记在经典或核心系列，改了会牵动随机池和模式规则。
- **被否掉的做法，不要再提**：从别的 SabberStone 分支移植旧卡（不需要，上游的旧卡实现是全的）；用 hsdata 当卡牌数据来源；用另一个工程的模拟通道训练（那是只看自己手牌的单边模型）；把 HSMonk 的数字说成多来源核实过的。

## 5. 引擎里写卡的做法（已查明，照这个来）

- **定义和行为分开**：费用、攻血、种族、关键字来自 `facts/`，行为写在 `engine/SabberStoneCore/src/CardSets/Client/Sets/<扩展包>/<卡名>.cs`，一卡一个文件，类里写 `internal static void Configure(Card card)`。
- **登记**：`EffectModules.Apply`（`CardSets/Client/EffectModules.cs`）里用本地函数 `Register(int dbfId, string id, Action<Card> configure = null)` 登记，它会核对 `card.AssetId == dbfId`。狂野专用的卡走 `WildModules`，不要用 `[StandardCard]`。
- **联赛卡的登记（T2 任务 2 已做）**：`Sets/League/LeagueCards.cs`，一张卡一个文件，由 `Loader/CardContainer.cs` 在 `LeagueFacts.Bind` 之后调用，因为校正卡到那时才存在。新卡和衍生用 `register(dbfId, id, Configure)`。校正卡用 `RegisterId(id, Configure)`：取校正版再配置，并且必须赋一个新的 `Power` 对象（校正版和注册表那张共用同一个 `Power`，就地改会连普通对局一起改）。
- **`Power` 的槽位**：`PowerTask`（打出时）、`DeathrattleTask`、`Trigger`、`Aura`、`Enchant`、`ComboTask`、`TopdeckTask`、`HandEntryTask`、`OverkillTask`、`LocationActivation`（地标）。
- **常用的积木**：`DamageTask`、`DrawTask`、`SummonTask`、`DiscardTask`、`DestroyTask`、`WeaponTask`、`AddEnchantmentTask`、`HealTask`、`SilenceTask`、`TransformTask`、`ArmorTask`、`CustomTask`、`ConditionTask`、`ComplexTask.Create`、`AddCardTo`、`DiscoverThenContinueTask`。需要目标的卡用 `card.SetPlayRequirements(...)`。
- **弃牌触发**：`new Trigger(TriggerType.DISCARD) { TriggerActivation = TriggerActivation.HAND, TriggerSource = TriggerSource.SELF, SingleTask = ... }`。
- **“本局死了几只”**：`card.ConsumesHistory = true;` 之后查 `source.Game.HistoryFacts.Query.Deaths()`。
- **看牌库底几张选一张**：照 `Actions/DredgeRules.cs` 的写法（`DeckZone.Take(3)`、`DiscoverThenContinueTask`、`DeckZone.PutOnTop`）。
- **英雄牌**：定义里的标签 380 是英雄技能的编号，用 `Cards.GetHeroPower(assetId)` 取；英雄技能（类型 10）要单独登记。
- **哪些随从算数**：用引擎的共用方法 `BoardZone.Interactable` 及其 `Any`、`Count`、`First`、`LastInteractable`，不要每张卡自己写循环。
- **测试**：放 `tests/league/`，写 `[GroupProof("<短横线名字>")] internal static void Run()`，断言用 `Proof.Check(条件, 说明)`。`dotnet run -c Release --project tests/league/LeagueProof.csproj` 跑全部，加 `-- --<名字>-only` 跑一个。

## 6. 模拟器接口（`sim/league`，2026-12-10 核对）

上游的搜索 AI（`BotDriver`、`GoldenPilot`、束搜索）随插件一起删了，下面是现在的接口。模拟器只引用引擎、只走引擎公开的接口（`sim/league/LeagueSim.csproj`）；引擎自己不挑动作，谁驱动对局谁挑。

- **一副牌表**：`DeckList`（`sim/league/Decks.cs`）。牌表字符串和游戏里复制出来的相同，由引擎自带的 `DeckSerializer` 解出英雄和 30 张牌。`DeckList.FromMetaFile(路径, deck_id)` 从 `data/league/` 的环境统计文件里取一副；`AllFromMetaFile(路径)` 取带牌表字符串的每一副；`FromCode(字符串, id, 名字)` 直接从字符串建；`FindFile(相对路径)` 从当前目录往上找仓库里的文件。
- **一局的输入**：`GameSpec(Deck1, Deck2, Seed, FirstPlayer)`（`sim/league/Runner.cs`）。
- **开局**：`Runner.NewGame(spec)` 填 `GameConfig`：狂野格式、`WildLeague = true`、`StartPlayer` 取 `FirstPlayer`、`Shuffle = true`、`RandomSeed` 取 `Seed`、`SkipMulligan = false`、`History = false`、`Logging = false`，玩家名是 “Player 1”“Player 2”；然后 `StartGame()`。
- **合法的决定**：`Runner.Legal(game)`，顺序固定。换牌时是“留下哪几张”的全部选法（引擎的换牌选项是留下的清单，`ChooseTask.Mulligan`）；挂着待回答的选择时是各个选项（`ChooseTask.Pick`）；其余时候是 `game.CurrentPlayer.Options()`。
- **执行**：`Runner.Act(game, task)`。挂着待选的效果时只有 `game.TryAnswer(...)` 这一条路（先 `game.GetPendingDecisions()` 取挂着的决定）；别的时候 `game.Process(task)`。两边都换完牌之后由它调用 `game.MainBegin()`。
- **打完一局**：`Runner.Play(spec, policy1, policy2, afterStep, check)` 返回 `GameResult`（赢家、是否平局、是否打完、回合数、动作数、双方英雄血量、没打完的原因）。没打完不抛异常：回合超过 200、动作超过 20000、一个回合超过 300 个动作、没有合法动作、策略点了不合法的动作、引擎拒绝，都记在 `Error` 里。`check` 为真时每一步之后查不变量。
- **不变量**：`Invariants.Check(game)`。手牌不超上限、场面不超格、法力水晶在 0 到上限之间、剩下的法力不为负、对局没结束时英雄血量大于 0。
- **策略**：`IPolicy.Choose(game, player, legal)` 返回一个合法的决定；`Policies.Create(名字, 种子)` 按名字建（`sim/league/Policies.cs`）。`"greedy"` 是简单的贪心：能出的牌都出、先出贵的，法力有剩就用英雄技能，能换掉对面随从自己又不死就换，不然打脸；换牌全留，别的选择随机挑。它不懂具体的卡，也不看隐藏信息。`"random"` 在合法决定里随机挑，换牌全留。种子只决定策略的随机部分。之后接神经网络的也是这个接口，那时输入要换成只含这个玩家看得见的信息。
- **命令行**（说明在 `sim/league/Program.cs` 开头，参数在 `sim/league/CommandLine.cs`）：`dotnet run -c Release --project sim/league/LeagueSim.csproj -- [--games N] [--seed S] [--deck ID] [--opponent ID] [--policy greedy|random] [--opponent-policy ...] [--check] [--verbose] [--log-dir DIR] [--list] [--describe]`。默认是野猪术内战（`db69f7397791` 对自己）、贪心、种子 1 起 20 局，先手逐局交替。`--check` 每步之后查不变量；`--verbose` 每局打一行；`--log-dir` 每局写一个只有结果摘要的文本文件，不是轨迹；`--list` 列出对手池里的牌表；`--describe` 列出一副牌表里的每一张牌，没有行为的标 `NO BEHAVIOUR`。全部打完退出码 0，有一局没打完是 1。
- **自对弈的底线**：`tests/league/LeagueSelfPlayProof.cs`（`league-selfplay`）。proof 工程引用模拟器（`tests/league/LeagueProof.csproj`），所以 league proof 和模拟器用的是同一份代码。
- **并行**：模拟器现在是一局一局顺着打的，没有并行。每局由随机种子决定（对局的种子，加两个策略各自的种子），同一个种子重放得到同一局。删减之前查明的“关掉 `History` 就能多线程同时跑很多局”这一轮没有复核。
- **快照和克隆**：`game.SaveSnapshot()`、`Game.LoadSnapshot(...)` 和 `game.CloneForSimulation(种子)` 引擎里都有，模拟器现在不用；`game.TryAnswer(...)` 模拟器在用（见上面“执行”）。`league-fracking-viscidus` 验过挂着的选择存快照再读回还能作答，`league-pool` 验过克隆带着联赛池。
- **牌表准入**：`Game` 构造时什么卡都能装进去，狂野格式不检查扩展包；`Cards.IsFormatLegal`（`Model/Cards.cs`）另外要求可收集、有行为。别的牌表还有没有缺行为的卡，`--describe` 会逐张标出来；第 3 节量过缺口，补卡之后没有重新量过。
- **重放**：有了（2026-12-10）。`dotnet run -c Release --project sim/league/LeagueSim.csproj -- --replay <文件> ... [--replay-dir 目录] [--verbose]` 把记录在引擎里重演，每步之前比可见状态；记录格式以 `tools/league/replay_from_log.py` 开头的 RECORD FORMAT 为准，摆牌库底的约定见第 2 节“液压压裂的结算”，试跑的现状也见第 2 节“日志校验”。引擎自己写的记录（`--record-dir`）重演要求全部步骤对上；对不上的报告第一处差异，不算异常。

## 7. 踩过的坑

删减后不再适用、只作历史记录的条目：快照自动发现的命名空间、遍历全部卡的 proof、仓库扫描、完整套件耗时、`engine-proof` 整套耗时、加卡会动两个数。

- **容器里的 git**：挂载进去的仓库属于另一个用户，容器里的 git 会报 “dubious ownership” 而拒绝读取，命令里要加 `-c safe.directory=*`（第 0 节的容器命令已改）。

- **SDK**：`global.json` 不许换 SDK 版本，机器上有别的 .NET 版本时很容易跑错，先看 `dotnet --version`。
- **量具读引擎内部字段**：`Card.ExcludeFromLegacyRandomPools` 是 internal，工程外读标签 `(GameTag)2936` 或 `4445`。`GameTag` 枚举在 `engine/SabberStoneCore/src/Enums/Native.cs`。
- **卡表字段**：武器的耐久和地标的冷却都在 `health` 里。`race` 是主种族，`races` 是全部种族且顺序不保证。多职业卡用 `classes`（标签 476 是 `1 << (职业编号 - 1)` 的和）。死骑符文在 `runeCost`（标签 2196、2197、2198）。
- **`hearthstone` 包**：它的 `CardSet` 里没有 `BE`，编号取引擎自带定义里的 1994。其余枚举编号与官方数据一致（2026-12-08 用带名字的 337 个标签核对过）。
- **卡组代码格式**：保留字节 0、版本 1、格式、英雄、单张、双张、多张，然后 1 字节标记有没有副牌组；有的话依次是单张、双张、多张三段，每段里是（卡、拥有者）。解码结果是 `(卡 dbfId, 张数, 拥有者 dbfId)`。
- **HSMonk**：牌表编号固定 12 位十六进制。页面数据块里一副牌的代码后面直接跟着下一行的行号，正则不能把它吃进去。同一副牌会出现在多档榜单里，按卡组代码去重。行标题比代码里的名字多“with 某某牌”的后缀，按名字配对。匿名最多看 5 页，按职业筛选要登录。请求时要带上 gzip（一页 1.6 MB，不压缩 14 到 21 秒，压缩后 3 到 4 秒）。
- **遍历全部卡的 proof**：加卡之后要跑 `CardPowerWiringProof`、`CrossClassPlayabilityProof`、`ChooseOneElusiveProof`、`HistoryMaterializationProof`、`AzalinaDeckSizeProof`（带标签 997 的收藏卡必须与 `plugin/LocalDecks.cs` 的 `VendorDeckSizes` 一致）、`ClassHeroesProof`、`tests/progression/ArenaChecks.cs`。
- **别往快照会自动发现的命名空间里加新类型**：快照的编号表（`Snapshots/SnapshotSchema.cs`）按类型全名排序，自动收 `Model`、`Config`、`Enums`、`Tasks` 等命名空间下的全部类型。新加一个类型，排在它后面的编号全部变，历史记录里嵌的快照字节跟着变，`goldens` 和 `engine-proof` 里的 Core golden 就对不上（2026-12-09 T1b 把 `LeaguePools` 放进 `Model` 时踩到，4 局对局状态哈希变了）。放别处（比如 `Loader`），或者按那个文件的写法追加到表尾。
- **仓库扫描要在没编译过的副本里跑**：在编译过的目录里跑，`--skip-git` 会让它连 `obj/`、`bin/` 一起扫，报出一串编译产物里的路径和二进制（2026-12-09 在容器里踩到，退出码 1）。换一个干净的副本再跑就是 0 条。
- **完整套件要半小时左右**（2026-12-09 在容器里实测 29 分钟，其中 `engine-proof` 656 到 705 秒、`ai-golden` 233 秒、`goldens-rerecord` 156 秒）
- **`engine-proof` 整套要 11 到 12 分钟**：某个 proof 失败时套件当场中止，所以“114 秒跑完”其实是失败退出，不是跑完了。改了引擎之后给它留够时间。
- **加卡会动两个数**：`ReprintIdentitySourceCheck` 不许核心代码里直接比较卡的 ID 或 dbfId，确有需要的要登记进它的 `Allow` 并写原因；`CoreCouplingSourceCheck` 数核心代码里的卡牌 ID 字面量，上限写死在 `CardIdLimit`（T1 后是 1394），卡表变大后原本查无此卡的字符串会突然算成卡牌 ID。
- **中文输出**：Windows 上有些终端会把工具的中文输出显示成乱码，需要时把输出写进文件再看。

- **读真实对局日志的规矩**（`Power.log` 带玩家名和账号；2026-12-10）：
  - 日志只在负责人本机读，不入库；生成的重放记录也不入库。
  - 脚本里要关掉 hslog 自己的日志输出：它解析不了一行的时候，会用告警打出那一行的原文。做法是在根记录器上挂一个什么都不放行的过滤器，只挂读日志的那一下，不动全局的日志开关（`tools/league/replay_from_log.py` 的 `_Quiet`、`_read_line`）。不要打印数据包对象，玩家引用里有名字。
  - 扫描日志的脚本要把 `Entity=` 后面的裸名字、`Player=`、`entityName=`、`GameAccountId=` 都遮掉。日志的文件名、目录名也可能是人随手起的，不原样带进记录、输出文件名和标准输出（工具里目录名不是 `Hearthstone_年_月_日_时_分_秒` 的，会话名换成 `log-` 加文件路径的摘要）。
  - 子代理不读日志。

- **卡牌事件和触发的坑**（2026-12-12，batch-19-hunter）：
  - 触发器任务的参数是「source=持有者、target=事件源」（`Trigger.ProcessInternal` 里的入队注释）。事件源不要从 `Game.CurrentEventData` 读：SUMMON 这类事件不发它，读出来是空或上一次事件的残留（神话观察者 TTN_078、尸蜂大军 NX2_013 踩到）。触发器的 `Condition` 拿到的参数也是事件源，不是持有者；持有者自己的判断（在不在场上、休眠没休眠）要放 `OwnerCondition`（它拿持有者），两边的比较放任务里做。
  - 附魔里带光环（Power.Aura）不能挂在地标上：`Generic.AddEnchantmentBlock` 对 BoardObject 目标带 Aura 时直接跳过（引擎注释明说 location 光环不支持，触发和亡语可以）。鹦鹉圣地 VAC_409 的解法是挂英雄、地标经 `Enchantment.Creator` 带着走。
  - `Zone.Add` 不把实体从手牌挪走，从手牌召唤要先 `HandZone.Remove` 再 `SummonBlock`（野兽之王莱洛克斯 BT_214 踩到：召唤后实体同时在手牌和场上）。
  - 引擎开局总会发 3/4 张随机牌（`Game.BeginDraw`），`GameConfig` 的 `Player1StartingHand` 是在这一批之外**追加**的手牌，不是替换。proof 要精确的手牌就开局后 `SetHand`（把手牌扫回牌库再摆）。

## 8. 任务清单

状态只有三种：没开始、进行中、完成。没有负责人点头不要开工。

### M0 迁移脚本和数据（完成）

- [x] 卡表的下载和精简、卡牌字典（`tools/league/cards.py`）
- [x] 卡组代码按 ID 解码（`tools/league/deckcode.py`）
- [x] HSMonk 抓取和对手池构建（`tools/league/metapool.py`、`fetch_pool.py`）
- [x] 对手池落库（`data/league/wild-meta-2026-12.json`）
- [x] 卡牌定义生成器（`tools/gen_league_facts.py`）和生成的两份定义
- [x] 单测（`tests/league-tools/`，23 个）
- [x] 把 `tools/league/coverage/` 改到能用的状态（T0，2026-12-09 完成）：`Program.cs`、`analyze.py`、`batches.py` 改读 `hero_ids`、`sideboard` 和近似原型的 `card_ids`，缺卡清单按卡牌 ID；环境总局数由 `Program.cs` 写进 `meta.tsv`，不再写死在脚本里。
- [x] `league-tools` 接进 `tests/run.py` 和 CI：不再适用，两者 2026-12-09 都删了。
- [x] 决定要不要合并上游的新提交（`369ea43` 起）：不合。负责人 2026-12-09 定，这个分支以后全是自己的开发。

### M1 引擎加载联赛卡（完成，T1，2026-12-09；行为登记一项挪到 T2）

- [x] 413 张新卡进卡表并设 `ExcludeFromLegacyRandomPools = true`（`LeagueFacts.AddTo`，由 `CardLoader.Load` 调用）；41 张校正卡放进按对局生效的查找表（`LeagueFacts.Bind`、`LeagueFacts.Resolve`）。
- [x] `GameConfig.WildLeague`（默认 `false`），`Game.WildLeague` 只读；`GameConfig.Clone()` 是逐字段复制，克隆对局自动带上，`LeagueFactsProof` 里有检查。
- [x] 四个调用点统一改成 `MatchDefinitions.Resolve(game, card)`（`Loader/MatchDefinitions.cs`），它先走 `ClassicMatchCatalog.Resolve` 再走 `LeagueFacts.Resolve`。没有在四处各写一遍两个调用。校正卡保留原卡自己的标签 183。
- [x] 联赛行为的登记入口：`Sets/League/LeagueCards.cs` 和 `RegisterId`（T2 任务 2，2026-12-09）。实际做法和原来的设想不同：登记在 `Loader/CardContainer.cs` 里 `LeagueFacts.Bind` 之后，不在 `EffectModules.Apply` 里，见第 5 节。
- [x] `tests/league/LeagueFactsProof.cs`：每个 ID 都能查到且编号、名字对得上；没登记行为的新卡 `Implemented == false`；新卡不在 `Cards` 的任何池里；校正只在开关打开时生效，注册表里的那张从不被改；开关关着时上游每一张卡逐字段不变（见第 2 节）。
- [x] 验证：Release 编译、`engine-proof` 整套（第 7 节的遍历类 proof 都在里面）、`cards`、`goldens`、`launcher` 套件、仓库扫描，结果见第 2 节。

### 狂野随机池和发现池（T1b，完成，2026-12-09）

- [x] 联赛对局（`GameConfig.WildLeague = true`）里，随机和发现效果的候选是整个狂野池：新建联赛清单 `OfflinePoolManifest.League`（`Loader/LeaguePools.cs`），已安装清单的 `Standard` 原样保留，`Past` 接上引擎里已有行为的狂野卡。
- [x] `WildLeague` 隐含 `PoolFormat = Wild`，并且要求 `FormatType = FT_WILD`（否则构造 `Game` 时报错）。校正卡和池跟着同一个开关走。
- [x] 进池规则只有一条：可收集、有行为、不是英雄牌、不是任务、清单里没有它的另一个版本。补一张卡的行为，它就自动进池。
- [x] 两个入口都接上：老式 `DiscoverType` 和随机任务（`MatchRandomPool` 的 `WildExtra`），新式脚本（`OfflineCardPools.Candidates`：联赛清单上 `Standard` 范围等于 `Wild` 范围）。
- [x] 校正卡在池里用校正后的数值（筛选和发出来的卡都是）。24 张有行为的校正卡，其中 16 张是补进池的。
- [x] 快照和克隆带着联赛清单；读快照时配置的 `WildLeague`、池格式都要和对局一致。
- [x] `tests/league/LeaguePoolProof.cs`：清单的成员恰好等于规则；联赛对局里发现亡语、找海盗能出旧狂野卡；英雄牌、任务、没行为的联赛卡、同一张卡的第二个版本不进池；不开开关的对局逐张不变；快照往返和配置拒绝。
- [x] 验证：见第 2 节。

已知局限：

- 2014–2019 旧卡的实现质量参差，发现出来可能有错，边打边修。上游用 `ExcludeFromLegacyRandomPools` 标记的卡（`Zephrys`、`Grafted Knight` 等）也进池：那个标记的意思是“不在冻结的老列表里”，不是“不进池”。
- 上游给“过去的扩展包”这类效果留的 `Past` 范围，在联赛对局里等于“标准池以外的全部狂野卡”。
- 地标只在脚本池里出，随机池不收（上游的规则，没有改）。

### M2 野猪术本体与全链路（进行中：前两项完成，T2；第三项的模拟器有了，轨迹文件等训练的新设计；后三项等训练的新设计）

- [x] 实现第 3 节列的 9 张卡和 2 个衍生（`Story_09_RitualofDoom`、`SW_075`、`TSC_908`、`WW_092`、`WON_103`、`WW_441`、`MIS_027`、`TTN_463`、`BT_300`、`CS3_002t`、`SW_075t`），每张配 proof。T2 任务 3 到 6，2026-12-09 完成；液压压裂的结算 2026-12-10 按真实对局日志改过（第 2 节）。proof 在 `tests/league/` 的 `LeagueCardsProof`、`LeagueViscidusProof`、`LeagueFinleyDominoProof`、`LeagueElwynnBoarProof`；`CS3_002t` 没有自己的效果，由末日仪式的 proof 盖住。
- [x] 这套牌里效果也变了的旧卡要在联赛对局里用新行为（T2 任务 2、3）：`LOOT_017` 黑暗契约（回血 8）、`LOOT_417` 灾祸（5 费，只弃 2 张）、`BOT_568` 灵魂档案（抽到的牌是临时的；上游脚本已经是对的，只补 proof）。
- [x] 联赛跑法 `sim/league`：野猪术镜像自对弈，每一步之后可以查不变量（T2 任务 7，2026-12-09）。`league-selfplay` proof 钉着底线：牌表整套进对局、90 局内战都打完、同一个种子重放是同一局。接口见第 6 节。
- [ ] 把每步的局面、合法动作、选的动作和胜负写成轨迹文件。（模拟器的 `--log-dir` 现在只写每局一行的结果。等训练的新设计。）
- [ ] 训练管线（行为克隆、PPO 加 V-trace、导出 ONNX）。（2026-12-09：训练重新设计，这条等新设计。）
- [ ] 推理接回。原来写的是接 `plugin/Npc/BrainOptions.cs` 的 `Value` 槽；插件已删除，训练重新设计时一并定。模拟器的 `IPolicy` 是为它留的接口（`sim/league/Policies.cs` 的注释）。
- [ ] 在野猪术镜像上把“自对弈、轨迹、训练、ONNX、推理”整条链路跑通。（等训练的新设计。）

### M3 补齐 32 个对手原型（进行中：第一批完成，2026-12-10）

负责人 2026-12-09 定了本轮的最终目标是多卡组模拟对抗（野猪术和其他主流狂野卡组的模拟对战都要能正确打完），所以这一节提到训练的前面，对应第 10 节的 T6。第一批（9 张有定义没行为的卡）2026-12-10 完成，见第 2 节；下面其余各条还没有开始。开工前先用 `tools/league/coverage/` 重新量一次缺口：第 3 节的数字是补卡之前量的。

- [x] 给有定义没行为的 9 张卡补行为：`ULD_726`、`DRG_056`、`DRG_024`、`DRG_204`、`ULD_286`、`ULD_717`、`DRG_071`，以及副牌组里的 `DRG_082`、`ULD_156`（后两张是 T0 复测新发现的）。（2026-12-10 完成，见第 2 节）
- [ ] 每个原型最常见版本的缺卡（约 300 张）。
- [ ] 其余版本、副牌组和近似卡池里的卡（累计 356 张牌表缺卡，最多到 413 张）。
- [ ] 牌表用到的引擎级机制：通用副牌组（`TOY_330` 奇利亚斯、`ETC_080` 乐队经理）、雷纳索尔王子（`REV_018`，40 张牌组和 40 血）、灌注、锻造、挖掘、法术迸发、狂乱、终场、快枪、荣誉击杀、星舰、迷你化、法力饥渴、通用泰坦技能。
- [ ] 复核剩下 29 张效果文本变了的校正卡的脚本。
- [ ] 高方差的橙卡可以先写近似版，登记在 `docs/CARD_FIDELITY.md`，之后补精确版。
- [ ] 出口条件：所有牌表都能加载；AI 互打的循环赛跑完没有崩溃；各原型胜率与 HSMonk 相差超过 5 个百分点的要查原因。

### M4 多卡组对抗联赛训练（没开始，等训练的新设计）

- [ ] 野猪术专用网络和共享对手网络。
- [ ] 行为克隆冷启动。
- [ ] 按环境占比抽对手的联赛自对弈，历史快照按优先级采样，定期放剥削者，对第一个可靠版本加 KL 约束。
- [ ] 晋升门：换边配对胜率超过 55%，并在留出的种子上复测。
- [ ] 可中断续跑：权重、配置、种子、对局数全部落盘。

### M5 交付（没开始）

- [ ] 军师读取最新一局的状态，输出留牌建议和本回合前三候选（卡牌 ID 加中文名、目标、一句话理由、预计胜率差），每回合 1.5 秒内出结果。原先计划的 `python -m hsbot advise` 属于另一个工程，现在要在本仓库里做，形态待定。
- [ ] 用负责人的真实对局日志回放对账。日志在本机，不入库。（2026-12-10：这件事已经提前在做，负责人把它列为本轮三条任务里的第二条。记录生成器能用，引擎那边的重放器还在做，见第 2 节“日志校验”。）
- [ ] 命令行版本验证之后再接悬浮窗。

## 9. 等负责人决定

- 2026-12-09 已定：仓库在 `main` 上删减到引擎加联赛数据和工具；和上游切割，只借引擎。
- 2026-12-09 已定：训练和模型重新设计，不用上游的搜索 AI。
- 2026-12-09 已定：先不并进 `hs_game_bot`，两边分开，引擎在这个仓库里先做好。以后要用就加一层桥，不重写。
- 2026-12-09 已定：本轮的任务改成三条。① 把项目精简到只剩模拟和引擎，让 AI 能快速打完对局，并保证对局正确；② 用本机的真实对局日志（Power.log，不入库）校验引擎的正确性；③ 实现野猪术内战对抗模拟。①③ 的交付物都在仓库里了（精简后的仓库、模拟器、内战自对弈），② 在做（第 2 节）。
- 2026-12-09 已定：本轮的最终目标是多卡组模拟对抗，野猪术和其他主流狂野卡组的模拟对战都要能正确打完（第 10 节的 T6，下一步）。
- 2026-12-09 已定：可以多个子代理并行做；每完成一个任务推送一次 `main`。

- 2026-12-09 已定：子任务分解见第 10 节；T0、T1、T1b 已完成，下一步是 T2 野猪术可玩。（2026-12-10：T2 也完成了，下一步是 T6。）
- 2026-12-09 已定：不合并上游的新提交，这个分支以后全是负责人自己的开发。
- 2026-12-09 已定：狂野随机池和发现池收全部已实现的狂野卡（标准池之外，2014–2019 的旧狂野卡和 2020–2024 的联赛新卡，只要可收集且已有行为就进池）。已知代价：旧卡的实现质量参差，发现出来可能有错，边打边修。
- 2026-12-09 已定（T2 的三个口径）：埃尔文野猪的计数只算自己一方的，对面死掉的不算；芬利换牌时手牌最后抽到的那张（最右边）放到牌库最底，牌库最底那张进手牌最右边（后半句是按同一个对应关系推的，负责人没有单独确认）；多米诺效应整条链打完后统一结算死亡。
- 2026-12-10 已定（M3 第一批，死亡之影）：抽牌烧牌路径（手牌满）不结算 TopdeckTask（`Actions/Draw.cs` 的 CompleteDraw 只在卡进了手牌时结算），被烧掉的暗影/地雷/炸弹都不施放。零售规则里「抽到时施放」被烧也会触发，负责人拍板不改：引擎口径就是烧掉的不施放，所有 casts-when-drawn 卡一律如此。
- M5 的交付形态。
- 仓库现在是公开的，里面有暴雪卡牌数据（和上游的做法一样），从另一个工程迁来的脚本也随本仓库按 AGPL 发布。想改成私有，在 GitHub 的仓库设置里改。

## 10. 子任务分解（2026-12-09 负责人点头）

完成只有一种判法：本节的验证命令跑出本节写的数字，并记进第 2 节。没有“看起来好了”。

| 子任务 | 对应 | 内容 | 达成条件 | 怎么判断 |
|---|---|---|---|---|
| T0 修好覆盖量具 | M0 | `tools/league/coverage/` 的 `Program.cs`、`analyze.py`、`batches.py` 改读 schema 2（`hero_ids`、`sideboard`、近似原型的 `card_ids`），缺卡清单按卡牌 ID | 在 `wild-meta-2026-12.json` 上跑通，数字与第 3 节一致：205 套牌表共 579 张卡，223 已实现、7 张有定义没行为、349 张没有；全池 690 个 ID，缺 413；4 个近似原型计入 | 量具输出逐项对数；`tests/league-tools` 全过，含新增的回归用例 |
| T1 引擎加载联赛卡 | M1 | 第 8 节 M1 原样（行为登记挪到 T2） | 第 8 节 M1 的验证全部通过 | proof、套件、编译、仓库扫描 |
| T1b 狂野随机池和发现池 | 无（T1 做完时发现的缺口） | 联赛对局里“随机”“发现”“生成”的候选池从只有标准卡变成整个狂野池：新建联赛清单（标准清单加自动生成的狂野卡），`Game.StartGame` 在 `WildLeague` 对局里用它，补上空着的 `WildExtra`，`OfflineCardPools` 按狂野范围取候选，快照校验认这个清单。已完成，见第 8 节“狂野随机池和发现池” | 联赛对局里发现亡语、战吼、海盗等能发现到旧狂野卡和已有行为的联赛卡，衍生牌仍然不进池；不开开关的对局候选与现在逐张相同；钉着池成员的 proof 全过 | 每种池各一条 proof（按卡牌 ID 断言）；现有套件 |
| T2 野猪术可玩<br>**完成（2026-12-10）** | M2 前两项 | 9 张卡和 2 个衍生，加 3 张效果变了的旧卡 | 牌表 `db69f7397791` 能加载；固定种子镜像自对弈 100 局 0 异常。实际打了 90 局（三种对阵各 30 个种子，先手交替），全部打完；计划里的 `BotDriver` 已随插件删除，改用模拟器的贪心和随机策略 | 每张卡的 proof；跑局的退出码。每张卡的 proof 在 `tests/league/`，`league-selfplay` 钉着自对弈。细计划：`docs/superpowers/plans/2026-12-09-t2-boarlock-playable.md` |
| T3 轨迹采集<br>**等训练的新设计** | M2 第三项 | `sim/league`：每步的可见局面、合法动作、选的动作、胜负，写成带版本号的轨迹文件。模拟器已经有了，轨迹文件还没有 | 1000 局的文件全部被训练侧解析器接受 | 解析校验报告 0 错误，坏文件必须报出来 |
| T4 训练管线<br>**等训练的新设计** | M2 第四项、M4 | 行为克隆，然后 PPO 加 V-trace；快照池、剥削者、晋升门、可续跑 | 崩溃后能从落盘状态恢复；晋升门是换边配对胜率超过 55% 并且留出的种子复测通过 | 晋升门写成代码阈值；评估脚本出胜率表 |
| T5 ONNX 接回引擎<br>**等训练的新设计** | M2 后两项 | 导出 ONNX，C# 推理，接 `plugin/Npc/BrainOptions.cs` 的 `Value` 槽（插件已删除，这个槽没有了，接到哪里等新设计） | Python 与 C# 对同一局面推理结果一致；每回合 1.5 秒内 | 双端对拍测试；延迟基准 |
| T6 补齐 32 个原型<br>**进行中（第一批完成，2026-12-10）** | M3 | 第 8 节 M3 原样。负责人 2026-12-09 定的本轮最终目标：野猪术和其他主流狂野卡组的模拟对战都能正确打完 | 第 8 节 M3 的出口条件 | 量具报告；循环赛汇总 |
| T7 交付军师 | M5 | 第 8 节 M5 原样 | 真实对局日志回放对账通过；1.5 秒内 | 对账脚本的偏差输出；延迟基准 |

顺序（2026-12-10 改）：T0、T1、T1b、T2 已经依次做完。下一步是 T6，本轮的最终目标。T3、T4、T5 等训练的新设计，新设计出来再排；T7 保留在最后。用真实对局日志校验引擎是负责人本轮三条任务里的第二条（第 9 节），不在上表里，已经在做：记录生成器能用，引擎那边的重放器还在做（第 2 节）。每个子任务开工前先把本节展开成带测试的细计划。

**2026-12-09 修订**：T2 的验证里凡是上游套件（`engine-proof` 整套、`goldens`、`cards`、`ai`、`classic-cards`、完整套件）一律不跑，它们已经删了。T2 的出口条件不变：每张卡的 proof、牌表能加载、固定种子镜像自对弈 100 局 0 异常。T4、T5 的训练部分等新设计。

**2026-12-10 修订**：T2 完成。达成条件里的“100 局”实际是 90 局（三种对阵各 30 个种子），计划里的 `BotDriver` 换成了模拟器的策略，详见第 2 节。负责人的三条新任务和本轮的最终目标见第 9 节：T6 提到下一步，T3、T4、T5 等训练的新设计。

**定下的做法**（2026-12-10 注：下面是 2026-12-09 按上游的束搜索机器人写的，它已随插件删除。第一条的“可替换的接口”现在是模拟器的 `IPolicy`；“老师带随机性”一条不再适用；其余几条没有被推翻，训练相关的等新设计。）

- 建议来源做成可替换的接口，先挂引擎现成的束搜索当第一版军师，网络训好再换。交付、对账、延迟这些框架不用等训练。
- 野猪术镜像先行，不等 413 张卡补齐。高方差的卡先写近似版，登记在 `docs/CARD_FIDELITY.md`。
- 老师带随机性：束搜索是确定性的，同一局面只教一招，行为克隆会学成死板套路。生成数据时在候选里按分数加权抽。
- 特征编码单独成一层，只含看得见的信息；Python 和 C# 共用同一份带版本号的输入输出约定，用双端对拍测试防两边走样。
- 轨迹文件带版本号，旧版本明确报错，不猜着读。

**可选的增强，等 T4 做到那里再定**

- 训练时给网络看一部分额外信息（比如对手手牌），逐步撤掉；推理时仍然只用看得见的信息。这是 Suphx 的做法，不违反“输入只给玩家看得见的信息”。
- 行为克隆的结果明显弱于老师时，在进 PPO 之前先用离线强化学习（IQL 或 CQL）过渡。

**顺带发现的风险**

- 联赛工具的单测不在 CI 里。
- 自对弈的吞吐只量过单进程顺着打的：容器里 90 局 3.3 秒，每局 37 毫秒（2026-12-10 的 `league-selfplay`）。并行的吞吐、挂载目录的读写速度没有量过。
- 对手池只覆盖环境的 74.6%，只有一个来源；4 个原型只有近似卡池，胜率对账时对它们的预期要放宽。
- 卡表是 2026-12-08 的快照，平衡补丁后会过期，用 `fetch_cards.py` 刷新。
- `batches.py` 的“覆盖够了就停”没有生效：它拿覆盖比例去比 9.0，永远不成立，所以 B 档总是做满 3 个版本。本意可能是 90%（0.9），没有改，等负责人定；改成 0.9 后 B、C 两档的张数会变少。
- 狂野池已经补上（T1b）。没开 `WildLeague` 的对局仍然是标准池，这是有意的：goldens 和上游的 proof 都钉着它。
- 补一张联赛卡的行为，这张卡就自动成为发现候选。所以实现错了的卡不只自己错，还会被别的卡发现出来。
- `WildLeague` 和 `FormatType` 之间现在有约束（2026-12-10 更正，这条原来写的是没有）：`WildLeague` 隐含 `PoolFormat = Wild`，并且要求 `FormatType = FT_WILD`，别的格式配 `WildLeague = true` 在构造 `Game` 时报错（`Model/Game.cs`），`league-pool` proof 里有检查。
- 校正卡只改数值和文本，不改效果；而且按精确 ID 解析，同一张卡的重印版本不会被校正。
