# 狂野联赛 / 野猪术军师：任务跟踪与交接

> 这是整个工作的唯一进度记录。换机器、换会话都从这里接手，每次收工先更新第 2 节“现状”，再提交推送。
> 本文件只写换一台机器也成立的内容，不带任何本机路径。最后更新：2026-12-13。

## 0. 接手须知

**范围（负责人 2026-12-09 定）**

- 仓库在 `main` 上直接删减：只留引擎、卡牌数据、联赛数据和工具、联赛测试。插件、安装器、上游的 48 个套件、golden、CI、发布扫描和上游文档都删了，一个提交，内容都在历史里。本仓库和上游切割，只借用了它的引擎。
- 训练和指导重新设计，不用上游插件里的搜索 AI（它随插件一起删了）。第 1 节“方案要点”里训练的几条不再作为约束，新设计等负责人给出。
- 所有修改、脚本、数据和执行都在本仓库里做。
- 另一个 Python 工程 `hs_game_bot` 目前只读。负责人问过把引擎重写进去：不重写（规则核心 6.3 万行、卡牌脚本 11 万行都已在跑），负责人 2026-12-09 定：先不合并，引擎在这个仓库里单独先做好。
- 负责人 2026-12-09 把本轮的任务改成三条：① 把项目精简到只剩模拟和引擎，让 AI 能快速打完对局，并保证对局正确；② 用本机的真实对局日志（Power.log，不入库）校验引擎；③ 野猪术内战对抗模拟。之后又定：本轮的最终目标是多卡组模拟对抗，野猪术和其他主流狂野卡组的模拟对战都要能正确打完。全文见第 9 节，进度见第 2 节。
- 负责人没有明确说“开始”之前，不要执行第 8 节的任务。可以读、核对、提问。
- 负责人 2026-12-12 把卡牌这一块换成新做法，排在补卡前面：先做卡牌编译器，再把手写卡拆成“一张卡一个 `.cs`，带版本指纹”，测试要在补丁之后和随机效果下仍然站得住。补卡的工作流当天由负责人停掉，没有叫恢复就不要恢复。全文见第 8 节 C 组和第 9 节。

**新机器上手**

1. `git clone https://github.com/AssassinQuin/soloStone.git`，进入目录，确认 `git log` 里能看到本文件。
2. .NET SDK：`global.json` 锁定 10.0.402，并且不许换到别的版本，所以要用同版本；`dotnet --version` 要报 10.0.402。宿主机不装也行，用下面容器。
3. Python 3.11，再装 `pip install -r tools/league/requirements.txt`（`hearthstone` 和 `hslog` 两个依赖）。
4. 自检：`python -I -B -m unittest discover -s tests/league-tools -p "test_*.py"`，应报 `Ran 94 tests ... OK`（2026-12-13 夜）；`dotnet run -c Release --project tests/league/LeagueProof.csproj`，应报 `PASS 143 league proofs`（容器的 Linux 卷上约 30 秒）；`dotnet run -c Release --project sim/league/LeagueSim.csproj` 不带参数打 20 局野猪术内战，应报 `finished 20 of 20`，退出码 0。（数字是 2026-12-13 的。）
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
| 快：编译、proof、模拟器、量具在容器的 Linux 卷上跑（改卡、重编、只跑这张卡的 proof 一轮 20 秒） | `bash tools/league/container.sh --fast '<命令>'`，例如 `--fast 'dotnet run -c Release --project tests/league/LeagueProof.csproj -- --card-AV_205-only'`。别的会话的半成品让共享树编不过时用 `--head [--with <文件>] '<命令>'`，量的是 HEAD。要留住生成的文件、或者要读 `private/`，用上面两行那种挂载盘的跑法 |
| 写进本文件的数字（proof 数、定义数、工具单测数、卡表指纹、量具的三样） | `python -I -B tools/league/numbers.py --gauge` |
| 跑联赛模拟器 | `dotnet run -c Release --project sim/league/LeagueSim.csproj`。不带参数：贪心策略打 20 局野猪术内战。参数写在 `--` 后面，例如 `-- --games 30 --seed 1 --policy greedy --opponent-policy random --check --verbose`；`--list` 列出对手池里的牌表，`--describe` 列出一副牌表里的每一张牌。全部参数和默认值见 `sim/league/Program.cs` 开头和 `sim/league/CommandLine.cs`。先手逐局交替；全部打完退出码 0，有一局没打完是 1。接口见第 6 节 |
| 从对局日志生成重放记录（只在负责人本机跑；日志和记录都不入库） | `python -I -B tools/league/replay_from_log.py --out <目录> [--dump [--states]] [--game N ...] <Power.log> ...`。每局一个 JSON 文件（`game-<会话名>-<第几局>.json`），格式 `solostone-replay/1` 写在文件开头。读日志的规矩见第 7 节 |
| 把本机的对局存成记录库（不入库；给训练校验挑局用，只在负责人本机跑） | `python -I -B tools/league/replay_store.py update private/replay-store --logs <客户端的 Logs 目录>`：没转过的会话（或日志变长了的）逐局转成记录，重写 `index.json`；跳过的局按原因记在 `sessions.json`。`add <库> <记录或目录>` 收进别处生成的记录。然后问引擎、重放、并进索引：`python -I -B tools/league/replay_store.py cards <库> > 卡牌清单`，`dotnet run -c Release --project sim/league/LeagueSim.csproj -- --cards <卡牌清单>` 回答每张卡有没有行为（在引擎自己的进程里问）；`-- --replay-dir private/replay-store/records --replay-report <文件>` 重放并写检查结果；`replay_store.py index <库> --replay-report <文件> --support <回答>` 并进索引。布局和条目见工具开头的说明 |
| 刷新卡表（联网） | `python tools/league/carddb.py update`（下载最新卡表、记下这次更新的差量、重新生成卡牌定义、列出要复核的卡；旧入口 `tools/league/fetch_cards.py` 转到这里） |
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
- **2026-12-14 已定（负责人）：要记录赢法、输法；对不同类型的卡组权重不一样。** 原话：「要记录赢法，输法，对战不同卡组类型权重应该不一样，比如快攻，只需要复活恩佐斯，召唤随从，就可以做终端；对战控制，慢速 可以找otk组建赢，对战okt，就要全力找组建，或者使用复活恩佐斯召唤随从，压死」。 同日又说：「某些卡，打某些对局特别好用，先后手区别也很大，这些都是权重」。记录的工具有了（`tools/train_league.py winloss`，第 3 节「赢法和输法」）；按类型分三套打法还没有做，等原型分类定下来（第 9 节）。

## 2. 现状（2026-12-10）

### 2.1 现在的状态（做完一个单元就改这张表；最后一次：2026-12-16，价值网络 V2 的设计定稿，只改文档，代码没动；引擎和卡牌没动）

| 项 | 现状 |
|---|---|
| 引擎机制 | E1 到 E21 做完；E21（牌族）在 2026-12-13 傍晚类 A 的那一次提交里。E23 荣誉击杀、E24「英雄攻击过几次」、E25 英雄技能的「复原此技能」在 2026-12-13 夜类 B 的那一次提交里；E26 手牌锁、E27 伤害上限、E28「奥秘不会被揭示」、E29 配药、E30「在你交易此牌后」、E31「在你发现一张牌后」在 2026-12-13 夜类 D、E、C 的那一次提交里，同一次修了两处引擎：「本回合受到的伤害」双方英雄都清零、伤害上限先于伤害转移者。E22（一个回合的触发批次等决定）在 2026-12-13 夜 `exp/exact-matchups` 的 `aaea0d7` 里，同一次提交里从牌库上场的随从先离开牌库（`SummonTask`）、刻在树人身上的法术没有合法的目标就不施放（`TaughtSpellRules`）；E 清单到此都做完了；E32 任务线的下一段直接进任务位在 2026-12-13 深夜的那一次提交里；E31 的缺口同一次补上了，卡面写「发现」的联赛卡都发「发现之后」的事件（`league-discover-event`）。模拟器的不变量改了两处（`runner-invariant`：类 B 那一次认得等着选择的 0 血随从，`aaea0d7` 报手牌或牌库的清单里列着不在这里的牌），贪心策略给回手的牌一回合三次的上限；并进 main 之后重打出来的两类（邪魂狱卒 `CS3_003` 的亡语、托瓦格尔 `JAIL_852` 的洗手牌）在 `20695a4` 里 。2026-12-14 晚（第一代的问题清单）：普通战吼开出选择或挂起效果时，打出的收尾等答案再跑（`Actions/PlayTailRules.cs`，proof `play-tail-choice`）；拆法力水晶时已用的法力跟着降、底是 0（`Generic.ChangeManaCrystal`，proof `living-mana`）；引擎其余部分没有动，没有改任何一张卡的行为 。2026-12-14 深夜（实战重演补完）：责难（`GIL_203`）的生效窗口照实战日志改到「下个回合」（`Sets/League/Rebuke.cs`，LeagueCards.cs 登记，proof `card-GIL_203`；`Aura.RenewAll` 学会 `OP_HAND`）；重演器补上三类机制（没揭晓的抽牌按条件候选补种、记录新增 `deck_out`（从牌库里施放/销毁的牌）并补种回牌库底、本地手牌逐步对齐记录（`AlignLocalHand`/`AlignHandCosts`）） |
| 数字 | 联赛 proof 164 个，联赛卡 716 行；对手池里没有行为的卡 0 张，牌表 209 副里 205 副能开，主版本能开的原型 28 个（共 32）；工具测试 111 个。`python -I -B tools/league/numbers.py --gauge` 一次出全，不手抄。2026-12-14 午夜量具在 `container.sh --head --with <自己的 32 个文件>` 上跑过一次（那时共享树里有别的会话的半成品，157 个 proof）；中午训练流水线这一次是在干净的工作树上跑的，161 = 157 加训练这一线的 4 个（`league-observation`、`league-samples`、`league-boarlock-line-policy`、`league-neural-policy`），工具测试 111 = 94 加 `test_train.py` 的 17 个 。2026-12-14 晚（第一代的问题清单修完）：163 = 161 加 `play-tail-choice`、`living-mana`；工具测试 111 个不变；是在 `container.sh --head --with <自己的 16 个文件>` 的私有快照上量的（那时共享树里有另一个会话半成品的卡文件，编不过）。2026-12-15：工具测试 111 加 `test_cost_report.py` 的 7 个，共 118 个（主机上跑的，引擎侧没动） |
| 恩佐斯的召唤的池（2026-12-14） | 恩佐斯的召唤（`BE_017t3`「发现并召唤一个法力值消耗大于或等于（5）点的亡语随从」）的池按有行为的卡算，在引擎进程里量（`sim --cards`，`CORE_`、`VAN_` 的重印并进原版）：术士加中立 111 张不同的卡，补之前 69 张有行为，现在 83 张；全职业 213 张，现在 136 张。第一类 14 张（一句话亡语，引擎有现成任务）2026-12-14 做完，各一个 `card-<ID>` proof。还剩 28 张：第二类 19 张（随机池、手牌和牌库效果，引擎零件都有，要逐张组合）、第三类 9 张（新机制或要对局历史，先出设计），清单在第 9 节 2026-12-14 那一条里；补到哪一步等负责人定。停放着的 C2 生成器的规则表最多读得懂原来缺的 42 张里的 10 张，这次没有用它 |
| 数字 | 联赛 proof 192 个（191 绿；`league-replay` 一条红——本批 25 张可收集卡进了随机池，重演器对「全池随机召唤」的候选压制没跟上，seed 103 第 81 步：引擎召唤 JAIL_851、记录里是 CORE_ULD_280；诊断和归宿等重演线处理，见 2.3），联赛卡 770 行；对手池里没有行为的卡 0 张，牌表 209 副里 205 副能开，主版本能开的原型 28 个（共 32）；工具测试 118 个。`python -I -B tools/league/numbers.py --gauge` 一次出全，不手抄。2026-12-15（恩佐斯的召唤池第二批 28 张做完，分支 `exp/nzoth-pool-2` 并进 main）：192 = 164 加本批的 28 个 `card-<ID>` proof；联赛卡 716 → 770（tokens.txt 加 55 个 ID，校正行 44 → 45，`DRG_086e` 是第一张校正的附魔）；量具三样没变（0、205/209、28/32）。同日早些：工具测试 111 加 `test_cost_report.py` 的 7 个共 118（主机上跑的）。2026-12-16（0.6 探针落地后全套重跑）：192 条 proof 191 绿不变，`league-replay` 仍是已知的红 |


| 完全可模拟的对战（`exp/exact-matchups`，2026-12-13；问题清单当晚修完并回了 main） | 跑通了，负责人要的两样都有：卡组对卡组的胜率表（横纵轴都是原型）、每局一份日志。62 副完全可模拟的牌表（7 个原型）两两各 20 局，39,060 局，101 局没打完（0.26%），按类 11 种；另有 1 处对局打完了但结果是错的（恩佐斯的操纵打自爆绵羊只有 2 下，负责人出剑的循环转一轮就断）。这是贪心对贪心的基线，和真实天梯差 50 个点以上，不能当卡组强度。问题清单当晚修了：95 局的 6 类各有原因、修复和 proof，结果错的那一条也修了。修完之后按原来的 62 副牌表、各对 20 局、同样的种子把整张矩阵重打了一遍（39,060 局）：原先没打完的 66 组牌表对（1320 局）全部打完；没打完 15 局（0.04%），9 类，都在原来打得完的牌表对里（并进 main 的 E21 之后随机池变了，这些对局是新走出来的）。两张表、负责人的真实赢法、攻略对照都在第 3 节「完全可模拟的对战实测」。剩下的 15 局（7 类）2026-12-13 夜修完了（四个根因，`aaea0d7`）：同样的 62 副牌表再打一遍，39,060 局全部打完（470 秒），并进 main（类 B）之后再打一遍也是全部打完（512 秒），见第 3 节「第二张问题清单的修的结果」。那张矩阵用的是当时完全可模拟的 62 副牌表；现在对手池里没有行为的卡是 0 张、能开的牌表 205 副，并进 main（类 D、E、C）之后重打出来的 2 类 3 局也修了（`20695a4`），再打一遍 39,060 局全部打完（546 秒）。按新范围（205 副）重打等负责人定。没有推送 |
| 接下来（负责人定的顺序做完了） | 类 B → 类 D → 类 E → 类 C 2026-12-13 夜全部做完，13 张单卡缺口清零。接下来三件事等负责人点头，建议的先后：① 量具里剩的 4 副牌表、4 个原型是四个没有成型牌表的原型（Cta Paladin、XL HL Leoroxx Hunter、Ohn'ahra Big Shaman、Big Shaman，卡池来自详情页，缺卡 0 张）：模拟器的 `--list` 列的是 205 副、28 个原型，这四个不在里面（没有牌表代码）；要不要照详情页给它们各凑一副牌表，等负责人定；② 完全可模拟的对战按新的牌表重打（上一次 62 副、7 个原型）；③ 联赛里写「发现」的卡发不出「发现之后」事件的那几处 2026-12-13 深夜补完了（E31） |
| 等负责人定 | 都在第 9 节。2026-12-14 晚新加三条：① 改已有卡牌要先改成规范的单独文件加指纹的形式（负责人的规则），两个指纹的拆分本身还没做，要不要先做；② 「接着比」模式跳过一张抽牌的卡之后，对手的手牌补不回来，要不要让重演器照记录重建；③ 贪心策略的循环保护改变了贪心的对局，要不要量它多久触发一次、要不要重打第一代的胜率表。2026-12-14 新加：恩佐斯的召唤的池剩下的 28 张补不补、补到哪一步，全职业范围的 77 张管不管，两条读法，自带文件里的卡没有指纹可钉。2026-12-13 下午新加一条：卡牌提速剩下的三件（AGENTS.md 的 Pitfalls 改索引、设计定稿后交不交子代理、剩下的卡做到哪算完）。2026-12-13 夜新加的两件，负责人深夜都定了「要按照真实实现」：任务线的下一段直接进任务位做完了（E32），每张写「发现」的卡都发「发现之后」的事件也做完了（E31） |
| 训练流水线和第一代（2026-12-14） | 编码（`sim/league/Observation.cs`）、样本文件（`Samples.cs`）、野猪术的线策略（`BoarlockLinePolicy.cs`，老师）、网络策略（`NeuralPolicy.cs`，读 ONNX，带防空转的护栏）、训练器（`tools/league/train`）都在仓库里；引擎没有动。proof 4 个（`league-observation`、`league-samples`、`league-boarlock-line-policy`、`league-neural-policy`），训练器的测试 17 个。第一代是线策略的克隆：留出的局上吻合 92.0%，换牌 100%；同样的种子上自己打 34.4%，老师 38.0%；不加护栏时 9.8% 的局空转。价值头不能用（Brier 0.27）。两个座位一起学的对照是 35.2%，加一轮「网络自己打、老师标答案」是 36.0%，都带护栏。赢法和输法按原型记了（`winloss`）。老师对贪心 38.0% 是第一张像样的野猪术胜率表，全部数字和没过的线在第 3 节「野猪术军师的第一代」。下一段等负责人定（第 9 节 2026-12-14 的五条） 。2026-12-14 晚：第 3 节问题清单的四条都修了（那张表下面有「修的结果」）；贪心策略加了循环保护（`GreedyPolicy`，proof `league-selfplay`）；贪心打出来的对局因此和之前不同，第一代的胜率表没有重打（负责人的规矩：修完并进 main 不另跑矩阵） |
| 搜索式前端探针（0.6，2026-12-16） | 第一版 MCTS 进了模拟器：`sim/league/MctsPolicy.cs`（UCT + `CloneForSimulation` 定化，每次模拟独立派生种子；贪心 rollout；克隆失败显性退回并计数；换牌不搜索），`Policies.cs` 注册 `mcts`、`CommandLine.cs` 加 `--mcts-simulations`（默认 64）。实测（Boarlock 镜像、25 种子 × 2 座位、先手交替）：**对贪心 50 胜 0 负**；1,008 个可搜索决定**回退 0**、树 100% 选出动作、每个决定 64/64 次模拟跑满；**293–295 ms 每决定**（每局 5.9–6.1 秒，25/25 打完）；与线策略老师判票一致率 26.5% / 28.6%。探针计数在 `MctsPolicy`（Decisions/Fallbacks/SearchBuilt/SumRootVisits/TotalMs），`Sampling.cs` 的 `LabelAgreement` 在不记样本配 `--labeler` 时请老师判票，`Program.cs` 汇总两行。0.6 的三个数都量出来了，通过线和隐藏信息的处理等负责人定（第 9 节 2026-12-16 那条） |
| 价值网络 V2（设计定稿，2026-12-16；代码没动） | 设计在 `docs/superpowers/specs/2026-12-16-value-network-v2-design.md`，是路线 A 阶段 0.3 的重写。负责人定的：一个共享网络，输出最终胜率（主任务）、策略（标签仍是线策略老师）、换牌，加三个新头——终结、威胁、路线；新头的标签自动生成：抽样的决定点上用真实局面往后模拟（标签可以用暗牌，输入不用），终结是其中我方在己方回合获胜的比例，威胁是对方在对方回合获胜的比例，路线是赢了的局按终局痕迹聚类。输入编码不改：自己的卡组已经都在输入里，对手的原型不加标记行（路线 A 的 0.2(c) 取消），网络从对方打过的牌自己认。留出按种子切。验收五条：赢过固定胜率基线、按对方原型分表、校准、终结和威胁赢过只看伤害的对照、辅助任务不拖累价值头（三个网络并排训练来比）。达标后还要在搜索里做配对的对战测试（55%）才能替换旧模型。做的先后在设计文档的「路径」一节，共 8 步，前三步是路线 A 的 0.1、0.2(a)、0.5，都还没落地。等负责人的三条在第 9 节 2026-12-16 那一条 |
| 没提交的 | 2026-12-16：拉取 origin/main 的 7 个提交（恩佐斯池第二批由另一会话做完并推送）后本地 main 与 origin 持平。工作区未提交——外部第一版 MCTS 的 7 个文件（`MctsPolicy.cs` 新增，`Policies.cs`、`CommandLine.cs`、`Program.cs`、`NeuralPolicy.cs`、`Observation.cs`、`ObservationProof.cs`）、`Overflow` 门控恢复旧口径（proofs pin 的行为）、`container.sh` 的机器识别（macOS 的 timeout 兜底）、探针计数与打印（`Sampling.cs`、`Program.cs`）、本表与第 9 节、PITFALLS 两条。全套 proof 191/192 绿。提交与否等负责人定。此前：恩佐斯的召唤池第二批（28 张 + 九张 Prime + 青玉机制）在分支 `exp/nzoth-pool-2` 做完，已并进 main 并推送（2026-12-16 拉到的 origin/main 即含它）。此前：
**一个会话做一组**（同机制的几张卡，或两三个设计已定的机制，一起做：查规则、读引擎入口、跑整套、写文档各一次。一个会话连做几张，上下文越滚越大，2026-12-13 实测同一会话的第 1 到第 3 张卡是 2,180 万、2,800 万、4,010 万 token，所以一组做完就换新会话）：

1. 查卡：ID 在 `origin/main` 上没被登记；下载卡页，补丁记录读到最后一行（那是最新版本）；引文对照原页核过。
2. 机制：先在 2.2 找汇合点，再读命中的那几处。规则写在 `engine/SabberStoneCore/src/Actions/<Mechanic>Rules.cs`，出处写在它的注释里；proof 是 `tests/league/<Mechanic>Proof.cs`（直接场景，用 `MechanicProof.cs` 的辅助）。
3. 卡：`Sets/League/<ID>.cs`，proof `tests/league/Cards/<ID>.cs`（卡表数值、行为、8 局冒烟），衍生牌进 `facts/league/tokens.txt`，`python tools/gen_league_facts.py` 重新生成（它要写文件进树，不用 `--fast`）。
4. 循环：`bash tools/league/container.sh --fast '<命令>'`。改卡、重编、只跑这张卡的 proof 一轮约 20 秒，一次调用；一类里的几张可以先都写完，再一起跑构建和修复（负责人 2026-12-13 傍晚：“可以多几个卡实现后一起执行修复”）。
5. 收尾：整套 proof（`--fast`，约 28 秒，当后台命令跑）；`python -I -B tools/league/numbers.py --gauge` 出数字；改这张表；新坑写进 `docs/PITFALLS.md` 和 `AGENTS.md` 各一条；第 8 节勾掉。
6. 提交（标题一句话）并推送。证明里的数字从卡表读，不靠记。

### 2.2 挂钩点索引（引擎里要加一样东西，从哪里进）

路径都在 `engine/SabberStoneCore/src/` 下。站点按符号搜，不记行号：`git grep -n -F '<符号>' origin/main -- engine/SabberStoneCore/src`，或者 codebase-search，读命中的那几处再动手。引擎代码里不点卡牌 ID：卡在自己的文件里声明（`card.<属性>` 或一个标签），只有一张卡有的规则是一个声明出来的机制（`Actions/<Mechanic>Rules.cs`），闸是 `engine-ids`（1452 处）。

| 要加的东西 | 入口 | 还要看 | 搜这个符号（先例） |
|---|---|---|---|
| 只有一张卡有的规则 | 新文件 `Actions/<Mechanic>Rules.cs`，规则出处写在注释里 | 卡在自己的文件里声明 | `CounterRules`、`GameCountersRules`、`TurnStartChoiceRules` |
| 卡表的行里没有标签的一组牌（星灵、异虫、人族、圣契） | `Actions/FamilyRules.cs`：卡在自己的文件里申报，引擎只问 `Is` | 这组牌减费：`CostLess`（挂在玩家身上的附魔带着光环）、`RemovedWhenPlayed`（打出那一种牌时撤掉） | `FamilyRules.` |
| 一个玩家动作（点场上的牌才发生的） | `Tasks/PlayerTasks/PlayerTask.cs` 的 `PlayerTaskType` 加一项，任务类放 `Tasks/PlayerTasks/<X>Task.cs` | 列出它的地方 `Model/Entities/Controller.cs`；选项按类型分组的输出 `Kettle/PowerOption.cs`；贪心策略按 `PlayerTaskType` 分支（`sim/league/Policies.cs`），看一眼它会不会用 | `PlayerTaskType.TITAN`、`PlayerTaskType.LAUNCH_STARSHIP` |
| 回合开始、结束时发生的事，和会等的选择 | `Model/Game.cs` 的 `MainStartTriggers`（两个阶段）和 `MainEnd`；触发是一个批次，留了决定的触发让后面的等（`ProcessBatch`、`GameEventBus.RaiseBatch`、`Game.ResumeHeld`） | 暂停和续跑 `TurnStartWaiting`、`TurnEndWaiting`、`ResumeTurnStart`、`ResumeTurnEnd`；批次里的任务一个一个走（`TaskQueue.ParkRest`）；`Model/GameEventManager.cs` | `MainStartTriggers`、`TurnStartChoiceRules` |
| 记一个数（本局计数、用过的次数） | 玩家或实体上的标签（`Envs/Native.cs` 的 `GameTag`，内部标签从 32700 起） | 在事情发生的地方各记一笔：抽牌 `Actions/Draw.cs`、打出 `Actions/PlayCard.cs`、换区和烧牌 `Actions/Generic.cs`、`Model/Game.Locations.cs` | `GameCountersRules.`、`TitanRules` |
| 手牌里的进度（腐化、注能、绽放、熔锻） | `Actions/HandProgressRules.cs`（`HandProgressMode`）和 `Actions/HandActionRules.cs` | 快照要认得它：`Model/Snapshots/SnapshotSchema.cs` | `HandProgressMode` |
| 费用（上限、下限、自己算费用） | 费用管理器 `Model/Entities/Playable.ManageCostEffects.cs` | 界限钳在费用的出口、不动隐藏费用：`Actions/CostRules.cs`；`Enchants/Effect.cs` 的 `EffectOperator`；`Auras/AuraType.cs` | `EffectOperator.FLOOR`、`CostRules.AtLeast` |
| 打出前后的几步（反制、战吼、打出的触发） | `Actions/PlayCard.cs`；战吼的选择 `Actions/DecisionBattlecry.cs` | `Actions/OnPlayRules.cs`；留下一个选择时挡住后面的运行；奥秘要先知道自己会不会是被取走的那个反制：`CounterRules.First` | `CounterRules.`、`WaitsForChoice`、`ResumeAfterChoice` |
| 荣誉击杀（Honorable Kill） | `Actions/HonorableKillRules.cs`：卡侧 `card.HonorableKillTask`，判在 `Model/Entities/Character.cs` 的 `TakeDamage`（引擎判 Overkill 的地方） | 来源控制者的回合、这一下正好把目标打到 0；本局的加成记在技能实体自己的标签上 | `honorable-kill`、`card-AV_200` |
| 英雄牌（换英雄、加护甲、装技能） | 引擎原来就会：`Actions/PlayCard.cs` 的 `PlayHeroCore`；卡文件里只有战吼和衍生牌 | 沿用原英雄的生命基线和已受的伤害（带雷纳索尔是 40），多职业的英雄牌不换职业；技能文本里的 `$N` 是英雄技能伤害（`Hero.HeroPowerDamage`），不是法术伤害 | `card-SC_004`、`card-AV_200` |
| 英雄技能的「复原此技能」和「英雄攻击过几次」 | `Actions/HeroPowerRefreshRules.cs`（技能位上的技能这一回合又能用）；`GameCountersRules.HeroAttacks`（记在 `Actions/Attack.cs` 提交攻击的两处） | 带触发器的技能被换掉以后触发器还在，任务里认 `c.Hero.HeroPower == s`；没造成伤害的攻击也算，被攻击不算 | `hero-power-refresh`、`hero-attack-counter`、`card-AV_204` |
| 只能打最左和最右的手牌（手牌锁） | `Actions/HandLockRules.cs`：附魔卡在自己的文件里申报 `Declare`，被限制的玩家自己的回合结束撤掉（`Expiry()`） | 三个出牌入口都问 `BlocksPlay`：`Actions/PlayCard.cs`、`Controller.Options`、`Playable.IsPlayableByPlayer`；左和右在打出那一刻算 | `hand-lock`、`card-MAW_014` |
| 「你的英雄每次只会受到 N 点伤害」 | `Actions/DamageCapRules.cs`：卡侧 `Declare(card, n)`（带光环的随从，或挂在英雄身上的附魔） | 只在 `Character.TakeDamage` 问一次 `HeroCap`，在护甲和受击前的触发之前；伤害转移者接走的是压过的那一下 | `damage-cap`、`card-REV_504` |
| 「奥秘不会被揭示」 | 卡侧 `card.SecretsCantBeRevealed = true`；`Actions/SecretRevealRules.cs` 的 `RevealBlocked` | 两处问它：`Triggers/Trigger.cs` 派发奥秘的触发之前、`CounterRules.First`；沉默了不算（卡表标成光环） | `secret-reveal`、`card-MAW_032` |
| 「在你交易此牌后」「在你发现一张牌后」 | 卡侧 `card.AfterTradeTask`（`Actions/TradeRules.cs`，`TradeCardTask` 交易走完后调）；`DiscoverRules.AfterDiscover(task)`（`TriggerType.AFTER_DISCOVER`） | 发现的事件发在 `Actions/DiscoverRealRules.cs` 的 `Completed`，只有带 `DiscoverRealRules.PrepareDiscover` 的发现配方才算；还没覆盖的构造见第 9 节 | `after-trade`、`after-discover` |
| 「制造一张自定义药水」 | `Actions/PotionCraftRules.cs` 的 `Craft("<药水的 ID>")` | 成分池是卡扎库斯 1 费那一路，每步三张；拼定义走 `GeneratedDefinitionRules.Potion` | `potion-craft`、`card-VAC_523` |
| 「你的英雄本回合受到的伤害」 | `Hero.DamageTakenThisTurn`；`Model/Game.cs` 的 `MainEnd` 每个回合结束给双方英雄清零 | 被护甲吸收的不算，治疗回去的照算 | `card-GDB_125` |
| 换区、交换、变身、复制、临时牌 | `Actions/Generic.cs`（`RemoveFromZone`、`AddHandPhase`、`SummonBlock`、`LeaveTheGame`） | `Actions/SwapRules.cs`、`TransformRules.cs`、`Copy.cs`、`TemporaryRules.cs`（临时牌先进手之前标记） | `Generic.LeaveTheGame`、`TemporaryRules.` |
| 发现和选择 | `Effects/DiscoverThenContinueTask.cs`；抉择的选项牌 `Loader/ChooseOneOptions.cs` 的 `Resolve` | 随机池和发现池 `Loader/LeaguePools.cs`；不进任何池 `Actions/DeckbuildingRules.cs` 的 `NeverGenerated` | `DiscoverThenContinueTask`、`ChooseOneOptions` |
| 任务线和任务（进度、奖励、换段、独占） | `Actions/QuestRules.cs`；每段在卡自己的文件里登记 `QuestDefinition(进度, 奖励种类, 奖励牌)` | 换段是 `QuestRewardKind.NextStepIntoPlay`（`QuestRules.InstallNextStep`，一段完成的当场装进任务位）；`CanInstall` 管独占：任务线在位时另一条任务线和普通任务都拒，任务在位时任务线也拒 | `questline-step` |
| 关键词，和「哪些随从算数」 | `Actions/KeywordRules.cs`；`Model/Zones/BoardZone.cs` 的 `Interactable` 一族 | 打出时才判定的关键词（压轴、法力渴求、快速射击），它的选目标也在这里判 | `KeywordRules.`、`CountInteractable` |
| 先后 | 进场顺序 `OrderOfPlay`，不看战场位置；死亡结算 `Model/Game.cs` 的 `DeathProcessingAndAuraUpdate` | 「第一个」都按 `OrderOfPlay` 排 | `OrderOfPlay` |
| 牌表（副牌组、合成随从） | `Actions/DeckbuildingRules.cs`；`Actions/GeneratedDefinitionRules.cs` | 模拟器从 meta 文件带副牌组：`sim/league/Decks.cs` | `DeckbuildingRules.`、`GeneratedDefinitionRules.` |

### 2.3 历史（按时间的叙述，2026-12-13 之前每一步一条；不必读，有疑问再按加粗的标题查）

**现在在哪（2026-12-12）**：野猪术整套牌在引擎里能打了（T2 完成），模拟器能自动打完野猪术内战。补卡：16 个批次全部合进 `main` 并推送（最后一批是 2026-12-12 的中立第 3 批，`23c2cd7`）；补卡的工作流当天 10:37 在验收这一步被负责人停掉，验收的数字和文档这一步没有做。还有 74 张卡没有行为：批次 01 到 03 的 61 张（多数缺引擎级机制）和各批跳过的 13 张。引擎对不对，现在靠两件事把关：38 个联赛 proof 全过；负责人的真实对局日志能整理成匿名的重放记录，引擎照着重放的程序还在做。2026-12-12 中午起先做卡牌这一块的新做法（见本节最后两条）：卡牌数据库已完成；下午方案敲定，顺序改成先做引擎机制，法术迸发试点已经做完（单卡文件、版本指纹、`[LeagueCard]` 自登记一起进了仓库），卡牌编译器的生成器停在半路停放。T6（野猪术和其他主流狂野卡组的模拟对抗，负责人 2026-12-09 定的本轮最终目标）排在它后面。2026-12-12 夜的进度见本节最后几条：引擎机制 E1 到 E12 做完（泰坦的四个也是泰坦机制的一部分），没有行为的卡剩 46 张，联赛 proof 74 个全过。2026-12-13：E13 星舰做完，E 清单到此结束，没有行为的卡剩 44 张，联赛 proof 77 个全过，接下来是按对手池用量排的单卡缺口。2026-12-13 交接之后：单卡缺口开工，重量是 38 张不是 44 张；E14（每回合切换的英雄技能）加孤胆游侠雷诺做完，另有近似原型里的三张核心系列牌，量具不再把奇利亚斯的外观件当缺牌；没有行为的卡剩 33 张，联赛 proof 82 个全过。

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

细计划原在 `docs/superpowers/plans/2026-12-09-t2-boarlock-playable.md`（2026-12-13 连同其余三份已完工的实施计划一起删了，要看在历史里：`git show 40f3b9e:<路径>`）。任务 3 起是一个人直接做的，不再每个任务派两个评审。对着计划和 `tests/league/` 下的 proof，七个任务的状态：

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
- 计划让一起改的 `facts/league/README.md` 和 `CLAUDE.md` 还没有改，见下面“还没做的”。（2026-12-13：`CLAUDE.md` 只留了导入 `AGENTS.md` 的一行，它过期的段落随删；`facts/league/README.md` 没有动。）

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
| 重放记录生成器：读 Power.log，出匿名的重放记录，给引擎照着重放、逐步比对 | `tools/league/replay_from_log.py`、`tests/league-tools/test_replay_from_log.py` | 能用（2026-12-13 又补）：合成日志上 18 个用例通过；不成记录的局带原因（`build_game`），战棋一上来就跳过，两个玩家编号不是 1 和 2 的局不成记录。重放器是 `sim/league/ReplayPlayer.cs`（`--replay`） |
| 本机的重放记录库：按会话存匿名的重放记录、编索引，给训练校验挑局用 | `tools/league/replay_store.py`、`tests/league-tools/test_replay_store.py`、`private/replay-store/`（不入库） | 能用（2026-12-13）：7 个用例通过；库里 19 局（见下面“2026-12-13 午后”和“傍晚”），11 局各留一份裁剪过的日志（`logs/`）。索引里每局带座位、职业、结果、步数、本地玩家的决定点、双方打出的牌、出现过的卡、引擎缺的卡、重放检查结果 |

**还没做的**

- T6：野猪术对其他主流狂野卡组的模拟对抗（第 8 节 M3），本轮的最终目标。野猪术这副牌表的卡都有行为了；别的牌表还缺多少卡没有重新量（第 3 节的数字是补卡之前量的）。
- 重放器往深了推：8 份匿名记录里 7 份停在引擎侧差异上（上面“试跑查出来的引擎差异”补齐那些卡后能再往前走）；带随机性的效果靠“换随机数流重试”，随机池里的发现抽不中时照记录把结果换进来，这两条都只能到记录看得到的地方。
- 训练、轨迹文件、推理接回：等训练的新设计（第 10 节 T3、T4、T5）。
- 军师的交付（第 8 节 M5）。
- `facts/league/README.md` 和 `CLAUDE.md` 里过期的句子。前者还写着 413 张新卡没有行为、proof 在 `tests/engine-proof`、新卡都不在池里；后者写着只依赖 `hearthstone`，也没有模拟器和读日志的规矩。T2 计划的任务 7 列了要改，还没改。（2026-12-13：`CLAUDE.md` 只留了导入 `AGENTS.md` 的一行，它那些过期的句子随删。）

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

**2026-12-12 卡牌这一块换成新做法（负责人定），卡牌编译器排第一，还没有开始做**：负责人看了补卡的做法之后，把卡牌的任务改成三条：① 卡牌按“卡牌版本、一张卡一个 `.cs`”维护，不是都堆在一个文件里；② 建一个能更新的卡牌数据库，每次有补丁或新版本都能发现哪些卡改了、哪些是新增的；③ 现在的测试有问题——补丁上线以后之前的测试怎么办，随机发现、随机释放怎么判断，测试怎么保证正确性。量出来的原因：`Sets/League/LeagueCards.cs` 里是全部 319 条登记，每个批次都改它，是唯一的冲突点；304 个行为文件里有 290 个只有一个类，但 `Deathknight.cs` 有 22 个类、`Hunter.cs` 21 个；dbfId 不随平衡补丁变，认不出改过的卡；proof 有 36 个文件、2211 条断言，按批次一个文件，运行器遇到第一个失败就停，只有圣骑士那一批钉住了随机池。已经做完的是卡牌数据库（上一条，`dd318d7`）。第 ② 条完成；第 ① ③ 条的任务在第 8 节 C 组，编译器的做法由负责人一条条定下（第 9 节）。编译器还没有开始：引擎那一侧的改动（卡上记版本指纹、`[LeagueCard]` 单卡自登记）写了一版，没有编译验证过，不在仓库里，做法记在第 5 节；写出来的草稿和交棒说明留在仓库里不入库的 `.superpowers/sdd/2026-12-09-t2-boarlock-playable/compiler/` 目录（`HANDOFF.md`、`engine-leaguecard.patch`、`LeagueCardAttribute.cs`、`cardgen-draft.py`），换一台机器就没有，要用到的内容本文件第 5 节和第 8 节 C2 都记了。同一天另有一件小事：这台机器访问 GitHub 时好时坏，原因是 github.com 的域名解析被污染；按负责人的要求用便宜的子代理写了一个只改 GitHub 专用设置的小程序，不入库。

**2026-12-12 下午：方案敲定，法术迸发试点做完**：负责人当天下午定下的都在第 9 节，一句话：覆盖率按管道口径算（规则直接编的、代理照工单写的都算），缺引擎机制的卡纳入管道逐个做，每个机制先出设计给负责人定，再做引擎，再做卡；顺序先做引擎机制，从法术迸发开始；完成标准是 proof 加冒烟，重放只抽查。为什么不是纯文本规则（当天用脚本量过，不用再量）：632 张定义 1,047 句话，752 种句式，其中 642 种只出现一次（61% 的句子是独一无二的），45 种出现三次以上的只覆盖 275 句；规则表第一版读得懂 231 句（22%）、56 张卡（9%），把常见的效果族都加上也只到 20–25% 上下。所以 60–80% 要靠“文本清成结构、出工单、自动验收”的管道，规则表只管它读得懂的那一部分。这一条进仓库的东西：(1) 引擎侧基础——`Card.FactsVersion`（定义行的 `fp`）、`Sets/League/LeagueCardAttribute.cs`（`[LeagueCard("ID", dbfId, Version = "fp", Corrected = …)]` 挂在 `static void Configure(Card)` 上，反射自登记；重复登记、该校正却没标 `Corrected`，都在加载时抛错并说出卡号）、`EffectModules` 的 `HasModule` / `HasLeagueId` / `HasLeagueModule` / `LeagueVersions`、`league-versions` proof（指纹过期的卡一次列全，现在 3 张）、`GroupProofs` 改成一个失败不停、一次报全、`tools/league/container.sh`（整个仓库读写挂进容器，编译和生成的文件直接落在这棵树上）。(2) 法术迸发，第一个引擎级机制：在 `Actions/SpellburstRules.cs`（`SpellburstRules.Trigger(task)`），没有另写判断，每条规则落在引擎现成的哪一处写在文件说明里。规则出处是 Hearthstone Wiki 的 Spellburst、Triggered effect、Counterspell 三页（2026-12-12 查，没有暴雪官方的规则文档，论坛上玩家的说法和 Wiki 一致）：只认从手里打出的法术，效果施放的不算；在场上才算；法术结算完才触发，亡语排在前面；随从没活到那时候就不触发，被「对手施放法术后」的奥秘打死是例外，照常触发；回手再打出、复活都是新的一张，重新算；被法术反制反制的法术没有施放完，不触发也不消耗。三张卡各一个文件，是头一批 `[LeagueCard]` 单卡文件：星际研究者（`GDB_728`，2 费 2/2，战吼和法术迸发：抽一张圣契）、虚灵神谕者（`GDB_310`，3 费 2/3，法术伤害 +1，法术迸发：抽两张法术牌）、困窘的机械师（`GDB_463`，2 费 2/1，圣盾，法术迸发：抽一张德莱尼）。按条件抽牌都用引擎现成的 `EffectContext.DrawWhere`（没有符合的就不抽、不吃疲劳）。圣契没有标签（卡表的行不带 1546），按卡牌 ID 认 Wiki 的 Libram 一页列的七张。没有行为的卡从 74 张到 71 张。(3) proof：`tests/league/SpellburstProof.cs`（`spellburst`）九个规则场景加 16 局贪心对镜子（全部打完，三张牌都打出过，法术迸发在 12 个随从身上用掉过）；`tests/league/Cards/<ID>.cs` 三张各一个（`card-<ID>`：登记一次、数值、文本里的每个效果）。整套 38 个 proof 全过。负责人另定了一条（2026-12-12）：用沉默法术沉默带法术迸发的随从，沉默不触发它的法术迸发，那一张法术自己也不触发；引擎本来就是这样（沉默时触发被摘掉），proof 钉住了。还停着的：编译器 C2 的生成器（`tools/league/cardgen`、`CompiledPlan` / `CompiledRules`、`Compiled/` 下的五个生成文件和三个 proof、`carddb.py` 的改动和它的测试）没有进仓库，在两个 stash 和不入库的 `.superpowers/sdd/2026-12-09-t2-boarlock-playable/compiler/wip-2026-12-12/` 的补丁里；已知的毛病：对表不认上游 `*CardsGen.cs` 给的旧行为（给已经有行为的卡生成了文件），`AT_053` 被编了以后它的校正版文本和指纹不对（原因没查）；指纹拆成两个（行为指纹、数值指纹）还没有做。

**2026-12-12 晚：注能（E2）做完，引擎机制接着往下做**：负责人看完法术迸发说「把引擎做完，有问题的搜索确认」，所以不再每个机制停下来等设计确认；顺序按对手池里出现得多的先做（71 张没行为的卡的排序见本节下一条）。注能没有另起一套：引擎本来就有一套「手牌里的卡按进度变形」的框架（`Actions/HandProgressRules`，原来只有「持有者施放法术」「持有者回合结束」两种进度），加了一种「友方随从死去」（`HandProgressMode.FriendlyDeaths`），接在死亡结算那一步（`Game.GraveYard`，地标的混合死亡那条路也接了）：卡在手里时友方随从每死去一个前进一格，数到 0 换成卡表里「已注能」的那张。规则出处（Hearthstone Wiki 的 Infuse 页）：数字只在手里时数；已注能的卡保留手里的附魔，之后不会变回去（洗回牌库再抽到也是）；没注满的卡离开手牌再回来从头数；每张卡各数各的；对手的随从死去不数。proof 抓到并修了引擎原框架的一处：变形时费用上的附魔被清掉，注能这一种现在按差值补回去（攻血上的附魔原来就会重放；别的两种进度没有动）。卡：暗影之门（`REV_938`，1 费法术，抽一张法术牌，已注能再加一张临时复制）、灌能战斧（`REV_933`，3 费 2/3 武器，英雄攻击后受伤的随从 +1/+2，已注能 +2/+2）和它们的已注能版（`REV_938t`、`REV_933t`，进 `facts/league/tokens.txt`，联赛定义 588 → 590）。没有行为的卡从 71 张到 69 张。proof：`infuse`（七个规则场景加 16 局贪心对镜子，实战里 6 张注能过）、`card-REV_938`、`card-REV_933`；整套 41 个全过。模拟器的策略（`sim/league/Policies.cs`）现在不认识可交易的换牌动作，也没有「在手里点一下」这类动作；接下去的熔锻、微型化、巨型化要加这类动作，策略那边一起补。

**2026-12-12 夜：第二批引擎机制做完（E3–E9：熔锻、腐化、微型化/巨型化、压轴、法力渴求、快速射击、绽放），剩下的引擎机制按用量排在第 8 节 E10 到 E13**：接着注能往下做，规则有疑问就搜（出处：Hearthstone Wiki 的 Forge、Corrupt、Miniaturize、Finale、Quickdraw、Manathirst 各页，和 Heat Wave、Infinitize the Maxitude、Astalor Bloodsworn、Thornmantle Musician、Murloc Growfin 各卡的页面，2026-12-12 查；维基的 `?action=raw` 对脚本返回 403，用网页抓取）。引擎侧只有几个入口，卡上各写一行。(1) 打出时判定的关键字（`Actions/KeywordRules.cs`）：压轴 `Finale(c)` 是付完这张牌的费用以后剩 0 费（看现在的费用，不要求真花法力，效果施放的法术也判）；法力渴求 `Manathirst(c, n)` 是永久水晶够 n 个（临时的不算，过载锁住的算）；快速射击 `Quickdraw(card)` 是这张牌这一回合进的手牌、并且此刻正从手里被打出（`HandZone.Add` 在牌上记进手牌的回合，开局发牌那一步不记；`Facts.PlayingEntity` 认「正在打出」；效果施放、重复施放不算）。目标跟关键字走：引擎原有的`Card.TargetingAvailabilityPredicate` 只看得到持有者，新加了看这一张牌自己的 `Card.SourceTargetingAvailabilityPredicate`，三处判定（`Playable.IsValidPlayTarget`、`Playable.GetValidPlayTargets`、`Controller.GetTargets`）都走；卡上写 `KeywordRules.ManathirstTarget(card, n)` 或`KeywordRules.QuickdrawReplacesTarget(card)`，配 `REQ_TARGET_IF_AVAILABLE`：条件不成立时这张牌没有目标，成立且有合法目标时必须选。(2) 手牌动作（熔锻）：`Tasks/PlayerTasks/HandActionTask.cs`（`PlayerTaskType.HAND_ACTION`）和 `Actions/HandActionRules.cs`（有哪几种、花多少、做了什么；现在只有熔锻：2 费，换成 `card.ForgeTarget`，留在原来的手牌位置，保留附魔，不是打出一张牌）。`Controller.Options()` 列出它，Kettle 的选项和重放（`ReplayPlayer`）认它；以后加手牌动作不加任务种类，只加 `HandActionRules.Kind`。(3) 腐化：`HandProgressMode.HigherCostPlayed`，`Actions/PlayCard.cs` 在打出的牌结算完以后调 `HandProgressRules.AfterCardPlayed`（两边都看当时的费用）。(4) 微型化/巨型化：`Actions/OnPlayRules.cs`，随从进场以后、战吼之前把 `card.OnPlayAdds` 里的牌加进原来的手牌位置；被召唤的不加。(5) 绽放：引擎原有的 `HandProgressMode.OwnerTurnEnds`（再造林在用），雪莲幼苗直接用。卡 15 张，都是单卡文件：阿斯塔洛·血誓和它的后两段（`RLK_222`、`RLK_222t1`、`RLK_222t2`）、清理污染和熔锻版（`YOG_502`、`YOG_502t`）、造物协议（`TTN_430`、`TTN_430t`）、泰坦锻造陷阱（`TTN_302`、`TTN_302t`）、提克特斯和腐化版（`DMF_118`、`DMF_118t`）、绒绒虎（`TOY_811`、`TOY_811t`）、滑冰元素（`TOY_375`、`TOY_375t`）、水宝宝鱼人（`MIS_307`、巨型版 `MIS_307t1`、模塑鱼人宝宝 `MIS_307t`）、热浪来袭（`WW_377`）、持枪要挟（`WW_411`）、雪莲幼苗和雪莲成株（`TTN_930`、`TTN_930t`）、清冷音韵和清冷元素（`ETC_369`、`ETC_369t`）、巅峰无限（`ETC_206`）、布吉舞乐（`ETC_318`）、刺鬃乐师和它的附魔刺鬃缪斯（`ETC_831`、`ETC_831e`）。衍生 13 张进 `facts/league/tokens.txt`，联赛定义 590 → 603。没有行为的卡从 69 张到 54 张（照第 2 节的清单数的；C8 开工前要用 `tools/league/coverage/` 重量一次）。查明的几处：快速射击是「这回合进手牌并且从手里打出」，不是法力条件；微型化/巨型化是打出时的效果，不是手牌动作；法力渴求过载锁住的水晶也算（Blizzard 论坛帖的说法，Wiki 只说永久的算）；阿斯塔洛三段的渴求线是 5、8、10（25.2.2 把第一段从 4 改成 5）；热浪来袭的快速射击版是对所有敌人 2 点（不是 3）；刺鬃乐师的卡面文本没有战吼，是打出时的压轴效果。有一处是我的读法、没找到明文：水宝宝鱼人的鱼人宝宝「属性值等同于本随从的」，照 Wiki 列的机制（设置攻击、设置生命）做成攻击力和生命值上限，不带本随从受的伤。proof：七个机制 proof（`finale`、`manathirst`、`quickdraw`、`forge`、`corrupt`、`miniaturize`、`blossom`，每个 2 到 8 个规则场景加 8 局贪心对镜子）和 15 个 `card-<ID>`；整套 63 个全过，工具测试 57 个过。新加共用的 `tests/league/MechanicProof.cs`（摆法力、过回合、找动作、回答发现、冒烟）；运行器（`GroupProofs`）现在把跑飞的 proof 的调用栈也打出来。要知道的：发现池只有有行为的卡那么大——持枪要挟（发现另一职业的快速射击牌）的池现在只有热浪来袭 1 张，上游的「pool too small」检查（`OfflinePoolAdmission`）在这个分支里没有人调用；泰坦锻造陷阱的秘密池有 16 个猎人秘密。冒烟里贪心策略一次都没有熔锻、没有腐化（手牌动作的分数和未知动作一样；腐化要打出更贵的牌），这两个机制靠直接场景钉。还剩的引擎机制按对手池里的用量排：通用副牌组（乐队经理 `ETC_080`、奇利亚斯 `TOY_330` 和它的模块，一共 512 次）、雷纳索尔王子（`REV_018`，86 次）、泰坦（五张，41 次，规则已查，见第 8 节 E12）、星舰配件（`SC_405`）；之后是单卡的缺口。泰坦的规则这次也查了，记在 E12。

**2026-12-12 夜：副牌组（E10）做完，乐队经理精英牛头人酋长和奇利亚斯豪华版3000型在引擎里能打了；没有行为的卡从 54 张到 52 张，下一个是 E11 雷纳索尔王子**：规则出处是 Hearthstone Wiki 的 E.T.C., Band Manager 和 Zilliax Deluxe 3000 两页（2026-12-12 查）。上游已经有一套副牌组框架（`Actions/DeckbuildingRules.cs`，为 2025 年的两张构筑卡写的）和一个「两张合成一张」的合成器（`GeneratedDefinitionRules.Creation`，僵尸野兽用），这次把两张卡接进这两处，没有另起炉灶。(1) 乐队经理（`ETC_080`）：乐队正好三张，遵守普通构筑规则——本职业或中立、和主牌组合计不超张数上限（传说 1 张、其余 2 张）、奇利亚斯在黑名单里、英雄牌不行；`Validate` 校验，不合规的对局不开（和上游那两张一样）。战吼从乐队剩下的牌里发现一张（同一张放了两张只列一次，见第 9 节），选中的进手牌并离开乐队：第一次三选一，再战吼二选一，然后是那一张，乐队空了就没有选项。乐队记在玩家名下，复制来、偷来的乐队经理从自己的乐队里发现，没有乐队就发现不了；乐队里的牌不算在牌库里。发现照上游 `JAIL_831` 的写法（`DecisionBattlecryTask` 加 `DiscoverThenContinueTask`），拿取是 `DeckbuildingRules.TakeFromBand`。(2) 奇利亚斯（`TOY_330`）：必须正好两个不同的模块；外观件（`TOY_330t5` 到 `t12`）只是外观，引擎收下不用，没有也行。开局建牌库时就把这张牌造成合成后的样子（`Game` 建牌库处调 `DeckbuildingRules.StartingCard` → `GeneratedDefinitionRules.Deluxe`，和僵尸野兽是同一个合成器）：费用、攻击力、生命值是两个模块的和，关键词取并集，两个模块的文本都在，战吼、亡语、触发、光环按模块拼起来，模块编号记在标签 471、472 上。八个模块各写各的行为（`Sets/League/TOY_330.cs`）：递归（亡语洗回牌库，洗回去的是合成后的这张）、失控（回合结束对自己的英雄 3 点）、能量（回合开始攻击力翻倍，走卡表里的附魔 `TOY_330t94e`）、输能（其他友方随从 +1 攻击）、病毒（无法被锁定、剧毒）、复制（战吼召唤一个复制）、计数（每有一个友方随从费用减 1）、完美（圣盾、嘲讽、吸血、突袭）。计数加输能是环境里的组合之一：手里的费用光环和场上的光环要按区域拆开（`GeneratedDefinitionRules.SplitsAuras`，原来只认僵尸野兽；这次把 `MultiAura` 两处、`Playable.ResetCost` 一处的硬编码并到它上面）。奇利亚斯不进任何随机和发现池（`DeckbuildingRules.NeverGenerated`；`league-pool` proof 里独立写的那条规则同步改了）。(3) 模拟器：`sim/league/Decks.cs` 从环境统计文件里带上这两张的副牌组（引擎认得了就自动带）。(4) 衍生：递归模块 `TOY_330t92`、病毒模块 `TOY_330t96`（环境统计里没有牌表用它们，所以不在对手池里）和附魔 `TOY_330t94e` 进 `tokens.txt`，联赛定义 603 → 606。(5) proof：`tests/league/SideboardProof.cs`（`sideboard`）——乐队的校验 14 条、一张一张拿走（3、2、1、0 个选项）、乐队属于玩家、乐队里有重复的牌、铜须加满手牌（第二次发现的牌被烧掉，但同样离开乐队）、奇利亚斯的校验、56 种模块次序两两合成、环境里四种组合各打一张、四个模块组合的效果各一个场景（含沉默把失控和能量一起去掉）、不进池；然后按环境统计文件逐副校验：93 副带副牌组的牌表（87 副乐队、58 副奇利亚斯）全部过构筑规则，奇利亚斯的组合是完美+复制 36、完美+失控 15、计数+输能 5、失控+能量 2；乐队里引擎还没有行为的只有 4 张、17 副：无界空宇（`GDB_142`）14 副、`MAW_032` 2 副、`MAW_006` 1 副、`GDB_841` 1 副（都在「没有行为」的名单里），其余乐队用牌上游都有行为。冒烟是环境统计里带乐队经理的两副、带奇利亚斯的一副打贪心对镜子各 6 局，全部打完，乐队经理打出 37 次、奇利亚斯 2 次（带这类牌的牌表只能从环境统计文件取：牌表字符串经 `DeckList.FromCode` 不带副牌组）。两个 `card-<ID>` proof；全套 66 个 proof 通过，工具测试 57 个通过。查明的几处：乐队的经典牌（卑劣的脏鼠等）在引擎自带的卡表里有上游行为，拿联赛定义去数会以为 85 副乐队都缺牌；合成随从的模板在引擎里有四处硬编码，漏一处就在打出时崩在 `AdaptiveCostEffect.Update`；攻击力翻倍要用引擎带类型的效果（`ATK.Effect`），普通 `Effect` 写标签随从不读。留给后面的：合成后的奇利亚斯在快照续接（换进程重放）那条路上没有试，做重放器时对一次真实日志；死骑的符文限制没有给乐队建模（环境里的乐队都过）。

**2026-12-12 夜：雷纳索尔王子（E11）做完，带他的牌表开局 40 血；没有行为的卡从 52 张到 51 张，下一个是 E12 泰坦**：规则出处是 Hearthstone Wiki 的 Prince Renathal 一页（2026-12-12 查）。效果是被动的，没有战吼：牌表里带他的那名玩家开局 40 点初始生命（「作用类似开局生效的效果」）；后来才进对局的雷纳索尔王子（生成、发现，或开局牌表里没有他的对局里打出）什么都不改。引擎侧都在 `Actions/DeckbuildingRules`：`ApplyStartingHealth(Game)` 在 `Game.StartGame` 里 `DeckbuildingRules.Prepare` 旁边调一次——英雄和牌表在构造对局时已经建好，这一步一局只跑一次，在第一回合之前、开局触发（`TriggerManager.OnGameStartTrigger`）之前；主牌表（`Controller.DeckCards`，只在构造对局时填）里认得出他的玩家 `Hero.BaseHealth = 40`，和阿扎利娜的 `PrepareDecks` 是同一个赋值。40 张的牌组数量引擎照旧不检查（第 9 节）。「裂魂者阿扎莉娜和雷纳索尔王子不能放进同一副牌」进了 `Validate`：两样都在主牌里的牌表拒开，报错说出两张卡的 ID。乐队经理的乐队黑名单合成一条谓词 `ChangesDeckBuilding`（带副牌组的四张和雷纳索尔王子都不进乐队）：乐队经理自己的那张原来靠传说合并张数上限挡住，现在谓词先挡、拒收的信息跟着变了，`sideboard` proof 里这条的期望信息照实改，传说的合并张数上限另用铜须（主牌和乐队各一张）钉住。卡是单卡文件 `Sets/League/REV_018.cs`，只有「已实现」和「不进旧随机池」，没有 Power；补上行为后他按进池规则自动进了联赛的随机和发现池（`LeaguePools.Extras` 只认「可收集、有行为」）。proof：`renathal`（带他的 40 张牌表开局 40 血、对面 30；5 点伤害剩 35、一次 10 点治疗回不到 40 以上；开局牌表里没有他的对局里打出一支什么都不改；双卡牌表在 `Validate` 和建对局两处都被拒；乐队拒收；环境统计里 73 副带他的牌表全是 40 张，镜像种子 1 两边都 40 血开局；冒烟取缺得最少的一副 XL 血死骑 `7ab521fada72`——四十张主牌全部有行为，8 局贪心对镜子全部打完，雷纳索尔王子打出 7 次）、`card-REV_018`（3 费 3/4 中立传说、没有 Power、没有副牌组）；`sideboard` 的乐队校验加了乐队里放雷纳索尔王子被拒的一条。全套 68 个 proof 通过，工具测试 57 个通过。

**2026-12-12 夜：泰坦（E12a）机制做完，灭世泰坦萨格拉斯能用了；没有行为的卡从 51 张到 50 张，下一个是 E12b（另外四个泰坦）**：规则出处是 Hearthstone Wiki 的 Titan 页和 Sargeras, the Destroyer 页（2026-12-12 查）。机制在 `Actions/TitanRules.cs`：泰坦的三个技能各是一个玩家任务 `TitanTask`（`PlayerTaskType.TITAN`，排在枚举末尾），在 `Controller.Options` 里代替攻击列出——还有技能没用完的泰坦不列攻击（`BlocksAttack`）；「一局一次」记在实体自己的标签 32703（位掩码），回手（`Minion.Reset`）、换定义（`Generic.ChangeEntity`）清掉，复制照抄（`Copy.cs`、`SummonCopyTask`、`TransformCopyTask` 三处，全部用完的复制上场就能攻击，同古神的 `FinishCopy`），复活是照卡面建的新实体所以自然重置；「一回合一个」和「用完最后一个的那回合不能再攻击」走引擎自己的攻击账（用一次技能记一次本回合攻击数、按 `CombatRules.AttackLimit` 置召唤失调，回合开始 `MainReady` 照常清零），进场回合能用是因为列技能不看召唤失调，风怒的上限也因此自动对；冻结、沉默、被禁止攻击在 `CanUse` 查（Wiki「Titans can't use their abilities if they are prevented from attacking, by cards like Annoying Fan」——2026-12-12 夜审查时改正：机制文件原先引的是一句页面上没有的话，说的是相反的规则，`CanUse` 也照着漏了这一条），沉默后能不能攻击交回引擎常规判断（`Minion.Silence` 对泰坦调 `UpdateAttackReadinessAfterKeywordLoss`，没用过技能就被沉默的带上召唤失调，Wiki 原话「removing the Titan keyword also removes the Charge that's bundled with it」）。技能**不是法术**：不建法术实体、不走 `Actions/CastSpell`，直接把技能牌的 PowerTask 以泰坦为来源进任务队列——「随从施放法术后」的 AFTER_CAST 事件只在从手里打的那条路上发，这里自然没有，法术伤害、施放计数、墓地都碰不到（选这条路而不是效果施放那条：效果施放会写一条 Effect 种类的施放记录、法术实体还要进墓地，技能什么都不是才干净）；要目标的技能照牌的目标要求列（Options 里走 `GetTargets`），没有合法目标就不列、任务校验非空。卡侧只写一行 `card.TitanAbilities = new[] { … }`（照卡面顺序），技能牌是自己的 `[LeagueCard]`（`Sets/League/TTN_960.cs`，一张卡的衍生都在它的文件里）。泰坦不进随机和发现池（Wiki「Titans can't be randomly summoned, transformed into, Discovered, or generated」），`DeckbuildingRules.NeverGenerated` 认，`league-pool` proof 里独立写的那条规则同步加了 `TTN_960`。模拟器：贪心策略里泰坦技能按未知动作打 9 分（一个技能一局一次，不会空转），记录里泰坦那一步的 `pick` 写技能牌的卡牌 ID，重放按它认是哪一个技能（`ReplayPlayer` 的战场来源分支）。萨格拉斯自己的话：战吼召唤扭曲虚空传送门（`TTN_960t`，11 费 0/1 UNTOUCHABLE，「cannot be affected or targeted by any means」——引擎的 `Interactable` 自然看不见它），传送门在它主人的回合结束召唤两个 3/2 小鬼（`TTN_960t6`）；三个技能都要有**友方**传送门才有效果（被召唤而不是被打出的萨格拉斯技能能用、没传送门就什么都不做，Wiki 注明），地狱火（`TTN_960t5`，6 费 6/6，引擎自带定义、无行为可写）由「地狱火！」从传送门召唤，军团入侵给传送门挂邪能灌注（`TTN_960t4e2`），之后从传送门出来的小鬼、地狱火带 `TTN_960t4e`（+2 生命和嘲讽，生命用带类型的 `Health.Effect`）；「送入虚空！」不是消灭，是移出对局（不走死亡、亡语不触发，照吞食者穆坦努斯的写法进旁区）。衍生七张进 `tokens.txt`，联赛定义 606 → 613。proof：`titan`（进场回合就能用、打出的和召唤的各一条；一回合一个、用完不给第二个技能也不给攻击、下一回合技能照给攻击照旧不给；每个一局一次；三个用完的那回合不能攻击、之后照普通随从攻击；沉默——没用过技能的被沉默有召唤失调、用过的那回合被沉默不能接着攻击、之后的回合被沉默马上能攻击；冻结什么都不给；被禁止攻击时技能也不给；复制照抄用过的记录、进场那一回合还能动只是少一个可选的技能、全部用完的复制上场就能攻击、进场回合被沉默有召唤失调；风怒一回合两个动作（两个技能，或最后一个技能加一次攻击）；年轻的酒仙回手再打出三个全回来；复活的新实体三个全回来；技能不是法术——手写的 AFTER_CAST 监听器不亮、从手里打的硬币亮；传送门 0/1 不可选中、主人回合结束两个 3/2 小鬼、对手回合结束不召唤；送入虚空两边其他随从移出对局、亡语不触发、萨格拉斯和传送门留下；地狱火两个 6/6、之后的回合结束小鬼照旧；军团入侵不加在场的、之后的小鬼 3/4 嘲讽、地狱火 6/8 嘲讽；没传送门时三个技能都没效果但照常算用过；四局带萨格拉斯的记录写成记录、重放每步都对上——每局 112 步、24 回合、打出 4 次用技能 6 次；环境统计 16 副带他的牌表全部能开；冒烟上不了环境统计的牌表——16 副全带 Marin 那类英雄牌，换完英雄的英雄技能多数没实现、打出就崩——改用一副牧师高墙镜像（两张萨格拉斯都在起手），8 局贪心对镜子全部打完、打出 16 次用技能 32 次）、`card-TTN_960`（9 费 6/12 术士传说恶魔、三个技能照卡面顺序、只有战吼；传送门、三个技能牌、两个附魔、小鬼各一条；地狱火来自自带文件、不需要登记）。全套 70 个 proof 通过，工具测试 57 个通过。查明的读法都在第 9 节：技能在卡面上的顺序、地狱火算不算「从扭曲虚空召唤的恶魔」、多传送门时军团入侵给谁。

**2026-12-12 夜：泰坦的另外四个（E12b）做完，「随从用了泰坦技能之后」的钩子进了引擎；没有行为的卡从 50 张到 46 张，下一个是 E13（星舰）**：规则出处是 Hearthstone Wiki 的 Titan 页和 Eonar, the Life-Binder、Aman'Thul、Golganneth, the Thunderer、Yogg-Saron, Unleashed 四张卡的页面（2026-12-12 查，原文逐句核过）。引擎侧只有一处新东西：「随从用了泰坦技能之后」（艾欧娜尔、阿曼苏尔、尤格-萨隆三张的卡面）是一个只认自己的触发，照引擎 `CARD_DESTROYED` 的五个位置各加一份——`Enums/Triggers.cs` 的 `AFTER_TITAN_ABILITY`（紧跟 `CARD_DESTROYED`，`TriggerSource` 自己的枚举，没有数字移动）、`Model/Events/GameEvents.cs` 的 `AfterTitanAbilityEvent`、`Model/TriggerManager.cs` 的事件 `AfterTitanAbilityTrigger` 和收发的两个 `case`、`Triggers/Trigger.cs` 挂摘的两处——发事件在 `TitanRules.Use` 里技能自己的事件块结束之后、泰坦还在场上时（`TriggerSource.SELF` 只认它自己的技能，卡写 `card.Power.Trigger = TitanRules.AfterAbility(task)`）。造成伤害的技能是随从的动作（Titan 页「Titan abilities are instead considered actions of the minion, and are affected by Lifesteal and Poisonous」「not increased by Spell Damage」）：引擎的伤害路径对随从来源本来就结生命偷取和剧毒（`Character.TakeDamage` 读来源随从自己的 LIFESTEAL/POISONOUS 标签，技能牌以泰坦为来源就直接生效，`DamageTask` 默认不加法术伤害），不用新代码；「A Titan will break Stealth if it uses an ability that deals damage」在 `TitanRules.Use` 里按伤害记录揭（本回合伤害记录里有这个泰坦做来源的一笔就揭，常驻潜行不揭，揭法和 `Attack` 同一处规则）。E12a 的一处返工：「送入虚空！」原来手写了 `Generic.RemoveMinionFromGame` 的五步，这次照改（`Actions/Generic.cs` 的那一个调用，跳过泰坦自己和传送门不变，`TitanProof` 的场景原样通过）。四张卡是四个单卡文件（`Sets/League/TTN_903.cs`、`TTN_429.cs`、`TTN_800.cs`、`YOG_516.cs`）：**艾欧娜尔**（`TTN_903`，10 费 5/7 德鲁伊）技能后召唤 5/5 嘲讽的永恒古树（`TTN_903t4`，「抽到满」照地下城宝藏 Bag of Stuffing 的写法一张一张抽、「英雄回满」是 `HealFullTask(EntityType.HERO)`、「法力回满」照 BE 的 `RefreshMana` 惯例只降 RESOURCES_USED）；**阿曼苏尔**（`TTN_429`，7 费 3/10 牧师）技能后发现一张任意职业的传说随从进手牌——现成的 `DiscoverType.LEGENDARY_MINIONS` 选项动作是召唤（那是寻宝宝藏王冠的效果），改用发现任务的 Criteria 构造（`CardType.MINION` + `RARITY=LEGENDARY`）配 `ChoiceAction.HAND`；塑造星辰（`TTN_429t`）照幕后写生人（`TitanographerOsk`）已有的同款效果用 `Generic.Copy` 加上游的附魔 `TTN_429e`（+2/+2，不在这里登记第二遍）；扫出历史（`TTN_429t2`）目标拿掉第一个（`Generic.RemoveMinionFromGame`，不走亡语），第二个是续接的选择——技能是间接触发的效果，引擎在线内就地选（不挂给玩家），后面的发现挂着等人答；对手少于两个随从时不给用（目标可用性谓词）；英雄视界（`TTN_429t3`）是 `RandomMinionTask(GameTag.COST, 6)` 加召唤，嘲讽和生命偷取照 Griftah、Nebula 的写法直接写在召唤实体的标签上；**高戈奈斯**（`TTN_800`，6 费 5/7 萨满）是真爱永恒同款的切换光环（`SwitchingAura(AuraType.HAND, SpellsPlayedThisTurn(0), CAST_SPELL, ReduceCost(3))`）；狂海怒涛（`TTN_800t`）是 `DamageTask(3, ENEMIES)` 加 `HealTask(6, FRIENDS)`（FRIENDS 是友方随从加英雄），天空之王（`TTN_800t2`）20 点带 `REQ_NONSELF_TARGET`，沙加恩之怒（`TTN_800t3`）照投资良机的 `LeagueDraw` 抽牌库前三张过载牌；**尤格-萨隆**（`YOG_516`，9 费 7/5 中立）技能后施放两个随机法术——简报写的是 `LeagueMageCasts.Cast`，同款文本引擎里已有更好的写法（命运守望者尤格-萨隆的神秘魔盒：`CastRandomSpellTask`），本局随机池里挑有行为的法术、自选合法目标、顺手答掉法术自己挂起的选择，就用了它（报告里记了）；混沌统治（`YOG_516t`）是引擎自己的 `ControlTask`；诱引狂乱（`YOG_516t2`）照狂乱的强制攻击写法逐个对手随从 `AttackTask`（引擎的强制战斗不花动作数，Titan 页「A Titan that is forced to attack will perform minion combat」是引擎自己的规则）；触须攒聚（`YOG_516t3`）照钱袋的写法往手里填混乱触须——触须（`YOG_514`）连「施放随机法术、改良未来的触须」一起注册在上游的 `THE_LOST_CITY/ChaoticTendril.cs` 里，这里只填不登记。衍生十三张进 `tokens.txt`，联赛定义 613 → 626。proof：`titan` 新增钩子和四卡的场景（钩子——三个技能三个回合、每次结算完了才来古树、三个用完就没有东西可跑；艾欧娜尔——抽完牌库就停不掉疲劳、英雄回满、法力回满、满场召唤不出古树技能照常算用过；阿曼苏尔——友方随从复制 +2/+2、泰坦自己列在目标候选里选了技能照常花掉什么都不做（幕后写生人的形状）、对手一个随从时扫出历史不给用、两个才给、扫出历史整条路（目标移出、不走亡语、第二个就地选）、发现挂三张等回答、英雄视界召唤 6 费随从带嘲讽生命偷取、满场召不出；高戈奈斯——在场第一张法术少 3、打过一张照旧、打了第一张再抽到的照旧、下回合恢复、他不在场不变（`SetHand` 只换手牌不跑光环更新，断言前手动结一次）；狂海怒涛全场 3 点（场上有一个 +1 法术伤害的随从也只打 3）友方全体回 6、天空之王打自己什么都不做、技能是随从动作的三条——生命偷取回自己的英雄 20、剧毒打死 6/27、用了造成伤害的技能揭潜行、沙加恩之怒没有过载牌一张不抽、两张过载牌只抽两张；尤格-萨隆——混沌统治换控制权、技能后施放随机法术（施放记录至少多两条）、诱引狂乱每个对手随从攻击我这边一个随机随从、被强制的泰坦不花动作数还能用技能、没有对手随从就什么都不发生、触须攒聚填满手牌、打出一条触须战吼施放一个随机法术、满手一张也放不进；钩子的随机法术抽到过「放出野兽」（往手里塞 +1/+1），手上的触须不作死的数值断言，1/1 用直接召唤的实体钉）、`card-TTN_903`、`card-TTN_429`、`card-TTN_800`、`card-YOG_516`（数值、职业、种族、传说、`TitanAbilities` 顺序、Power 的形状、每个衍生一张一条；`TTN_429e` 和 `YOG_514` 在上游文件里、不需要联赛登记各一条）。`league-pool` 的 `NeverInThePool` 和它独立写的进池规则加了四个泰坦；`league-facts` 的张数 626。冒烟：四个泰坦各用 E12a 那副墙的 14 张墙镜子打 8 局贪心（泰坦的 dbfId 是全牌库最小，两张都在起手），局局打完、泰坦打出、技能用过——艾欧娜尔 10 次打出 26 次技能、阿曼苏尔 14/29（发现来的传说随从也会被贪心接着打）、高戈奈斯 15/35、尤格-萨隆 13/27（触须被打了 5 次）。池子大小都印在 proof 里：传说随从发现的池子按发现任务的口径 493 张、6 费随机随从池 201 只、随机法术池 1085 张有行为的法术（2026-12-12 夜审查时更正：子代理把「一次给出 3 张选项」当成了池子的大小，写成最薄的发现池）。审查还改了三处：塑造星辰（非泰坦随从）和天空之王（另一个随从）的技能目标原先把泰坦自己列在里面、选了没效果，现在 `Controller.Options` 的泰坦段判技能牌的 `SourceTargetingPredicate`，两张技能牌各写一条，泰坦自己不再列（原先记成了读法，已撤）；艾欧娜尔的文件注释多写了一个她没有的嘲讽标签；沙加恩之怒的抽法标成近似。全套 74 个 proof 通过，工具测试 57 个通过。查明的读法在第 9 节：扫出历史只有一个敌方随从时、阿曼苏尔的发现进手牌、混乱触须的改良数值、随机法术的池子口径、沙加恩之怒的抽法。

**2026-12-12 夜：查了暴雪官方对结算先后的说法，并对照了引擎（搜索加读代码，2026-12-13 又用场景量了一遍；没有改引擎）**：暴雪没有规则书，也没有就死亡结算、亡语、奥秘的先后发过蓝贴。「按打出顺序」这一整套先后是社区（HearthSim 等）实测出来的，成文在 Hearthstone Wiki 的 Advanced rulebook（https://hearthstone.wiki.gg/wiki/Advanced_rulebook ，2026-12-12 下载原页逐节读过）。它的 465 条引用里出自暴雪的只有四处：① 官方论坛公告 Patch 22.0 Card Effect Priority Update（https://us.forums.blizzard.com/en/hearthstone/t/patch-220-card-effect-priority-update/76118 ，读了官方原文）：效果冲突时，引用自身属性的卡（Eye Beam）优先于持续引用其他卡属性的效果（光环，Taintheart Tormentor），后者优先于一次性引用其他卡属性的效果（冰冻陷阱 `EX1_611`）；同一类里按打出先后，后打的压在先打的上面；少数卡为按设计生效而破例。② Game Mechanics Updates（https://hearthstone.wiki.gg/wiki/Game_Mechanics_Updates ）转录的官方机制说明：9.2.0.21517 的 whenever/after 触发要在触发序列开始前就已存在且有效，序列里的触发先全部校验再逐个发动（疯狂的科学家拉出镜像实体，镜像实体不触发）；11.2.0.24769 反制法术压过 whenever 和 after 触发，召唤和打出触发按手牌里的数值判定（不受场上修正和战吼影响），不从手牌进场的随从其召唤触发早于场上修正；12.0.0.25770 复制保留附魔（向「反方向」的区域复制除外）；13.0.0.27845 伤害转移能连成链，每个只发生一次，转移后的伤害只打最终目标一次；29.2.0.198037 强制施放也查目标合法性；1.0.0.4944 奥秘改成只在对方回合触发；2.0.0.7234 群体治疗同时结算、相关触发仍逐个发动。③ 2020-08-11 官方 AMA，工程师 syah_hs 说规则靠单元测试和内部文档维护（原帖本机打不开，读的是维基的转录）。④ Ben Brode 的推文：附魔按打出顺序叠加并动态重算，区域满了就什么都不发生（原帖没读到，只有维基转引）。社区实测的先后（写引擎规则时的依据）：① 一个玩家动作是一个序列，序列由阶段组成；阶段开始时建队列，能响应的触发按打出顺序入队，队列一开始结算就不再收新条目；后果深度优先，一个事件的全结算完才轮到下一个；阶段中途不判死。② 最外层阶段结束时依次是光环更新（生命/攻击）、召唤结算步、光环更新、死亡创建步（致命伤和待摧毁的随从一起离场，按打出顺序各记下站位）、光环更新（其他）；有死亡就进死亡阶段，死亡阶段可以再接死亡阶段。③ 死亡阶段里死亡按打出顺序排队；对每一个死亡，它引出的亡语、死亡触发的奥秘和其他死亡触发按打出顺序混排，亡语没有优先权（先挂 Duplicate（`FP1_018`）再下 Abomination（`EX1_097`），复制先于亡语；反过来亡语在先）；例外是救赎永远排在该死亡的最后。④ 「每当你召唤一个随从」不在召唤当场触发：召唤事件攒到召唤结算步（最外层阶段结束后、死亡创建步之前，每个死亡阶段之后也走一次）才按打出顺序结算；让战吼或亡语翻倍的卡（布莱恩、瑞文戴尔）在事件开始前检查，由某个亡语召唤出来的那一张不让这个亡语自己翻倍，后面的亡语才受益（这是规则书的说法，Rivendare 自己的页面说中途到场的光环要到阶段结束才生效，两处有出入）。⑤ 回合结束：结束触发 → 判胜负 → 换手（到期附魔失效、本回合计数清零、给对方补水晶、武器和奥秘换手、英雄技能复原）→ 回合开始触发 → 判胜负 → 抽牌 → 判胜负。法术：打出阶段（「每当你施放法术」和反制法术都在这里；规则书说反制拦不住同一阶段的触发，官方 11.2 的机制说明相反，见后面）→ 法术文本（一个阶段，目标不再复查；分步的法术在步与步之间能插触发）→ 施放后阶段 → 判胜负。随从：打出阶段（「每当你打出」，「每当你召唤」也在这里）→ 战吼 → 打出后阶段（镜像实体、狙击、忏悔、审判这些奥秘，然后飞刀、船载火炮这些「召唤后」）→ 判胜负。战斗：准备阶段（被提议的攻击事件，奥秘在这里）→ 判胜负（序列中途判胜负的唯一已知例外）→ 伤害同时结算 → 攻击后触发 → 判胜负。⑥ 容易写错的：英雄死亡不立刻结束对局，序列走完才判，双方都死是平局；致伤未死（0 血及以下）的随从还在场上、还能触发，伤害类触发（飞刀、随机伤害、冰冻陷阱、镜像实体、狙击）当它不存在，治疗、增益、群体效果和奥秘 Frozen Clone 照常算它；复仇、救赎、Effigy 三个奥秘的条件查两次（入队时和触发时），Duplicate 要求手牌不满；「本回合有随从死亡」和各类复活查的是死亡事件缓存而不是墓地，磨掉、弃掉的不算死，复活不消耗记录；亡语召唤的随从落在这张卡离场时记下的站位（先死的先算位置），Feign Death、Stalagg、Feugen 等固定落在最右；双方都有触发时先手玩家（PLAYER_ID=1，和谁先出牌无关）的先结算；转生、毒种、亵渎这类卡在法术文本中途强制走一遍死亡创建和死亡阶段。对照引擎（2026-12-13 用 HEAD `d00d5da` 的快照在容器里跑场景量过；观察文件是 `private/order-observations/OrderObservationsProof.cs`，不入库，只打印不断言；读的代码是 `Model/Game.cs` 的 `GraveYard`、`DeathProcessingSteps` 和回合的各步，`Actions/Attack.cs`、`Actions/PlayCard.cs`，`Triggers/Trigger.cs`，`Model/TaskProcessor.cs`，`Model/Events/GameEventBus.cs`）：回合起止（先补水晶，再回合开始触发，再抽牌，每一步后都走一次死亡处理和胜负判定）、法术和随从的序列（打出前校验、打出触发、文本或战吼、施放后或打出后触发、最后判胜负）、战斗准备阶段之后单独判一次胜负、死亡创建步（按 `OrderOfPlay` 排序、记站位）和死亡阶段的循环、召唤结算步，都照规则书做了。四处里真有分别的只有两处；另外两处上一版记成了「不同」，是记错了，在这里改掉。**① 亡语与死亡监听者（真不同，对局里看得见）。** 监听者在死亡创建步里先入队，亡语和被赋予的亡语后入队，没有监听者选「按打出顺序」时就是这个先后：`TaskProcessor.OrderDeathResponses` 只在有一个监听者打开 `Trigger.OrderDeathByPlay` 时，才把这一个死亡的全部响应（亡语、其他监听者一起）按打出顺序排一遍，打开的只有 5 张卡（Duplicate（`FP1_018`）、Cheat Death（`LOOT_204`）、Frontline Ironborn、Acolyte of Death、Scavenging Flytrap）。场景（队列在死亡创建步之后读）：Cult Master（`EX1_595`）比要死的 Loot Hoarder（`EX1_096`）晚出场时，引擎是监听者先、亡语后，规则书是亡语先；有 Duplicate 在场时，同一个死亡的亡语和别的监听者会一起被排对（两种出场顺序都对）；**Redemption（`EX1_136`）加 Explosive Sheep（`GVG_076`），不论谁先挂，引擎都是救赎先把绵羊以 1 血救回来、绵羊自己的亡语再把它打死，场上空了；规则书是救赎永远排在该死亡的最后，场上留一只 1 血的绵羊**。**② 先手玩家的触发先结算（先后不同，这个例子的局面没有分别）。** 两边各有一个 Flesheating Ghoul（`tt_004`）、二号玩家的先出场，一个随从死掉时引擎先调二号玩家的（`GameEventBus.Dispatch` 按订阅先后，不分玩家）；规则书是 PLAYER_ID 1 的先。**③ 奥秘（上一版记成了不同，是记错）。** 规则也是事件开始时把能响应的触发一次全部入队、轮到谁结算时谁再查自己的条件（`Trigger.Process` 在入队时查，任务里的条件在结算时查），引擎的结构相同；Explosive Trap（`EX1_610`）后挂 Freezing Trap（`EX1_611`）、Freezing Trap 后挂 Misdirection（`EX1_533`）、Snipe（`EX1_609`）后挂 Mirror Entity（`EX1_294`）、Mirror Entity 后挂 Snipe 四个例子，引擎的结果都和规则书一致（没有有效目标的奥秘不触发也不消耗，被狙击打死的随从不被镜像）。**④ 死亡创建步之后的光环更新（上一版记成了不同，是记错）。** 引擎在死亡处理开头做一次光环更新，致伤未死随从的光环那时就关掉（`Auras/Aura.cs` 的 `Update`），离场随从的光环在死亡创建步之后再清一遍；`DeathProcessingSteps` 末尾那句「未实现」的注释指的是没有拆成「生命/攻击」和「其他」两次。Mal'Ganis（`GVG_021`）和 Abomination（`EX1_097`）同死时自己的英雄掉 2 血，Auchenai Soulpriest（`EX1_591`）和 Zombie Chow（`FP1_001`，卡面上它的亡语是回 5 血）同死时对面英雄回血而不是掉血，Baron Rivendare（`FP1_031`）和 Haunted Creeper（`FP1_002`）同一批死时亡语不翻倍（不论谁先出场）、他活着时翻倍，都和规则书一致。只有一处维基自己说法相反：Rivendare 在死亡阶段中途被 Ancestral Spirit（`CS2_038`）救回来时，后面的亡语引擎只结算一次，这和 Rivendare 自己的页面一致（中途到场的光环到阶段结束才生效），和规则书「后面的亡语能受益」不一致，要真实对局来定。影响面（在引擎自己的进程里问注册表，对手池 690 张卡）：有行为的奥秘 8 张（Objection!（`MAW_006`）没有行为），死亡监听者 2 张（Redemption 在 Cta Paladin，Glugg the Gulper（`TSC_639`）在 Big Shaman，各约 0.1% 的对局）；野猪术自己的牌表里没有死亡监听者，有四张亡语随从（自爆绵羊、艾尔文野猪、腐心树妖、残暴的恐龙统领）。顺带量到一处：被 Counterspell（`EX1_287`）反制的法术不触发 Mana Wyrm（`NEW1_012`）的「每当你施放法术」，也不触发 Wild Pyromancer（`NEW1_020`）的「施放法术之后」，没有反制法术时两个都触发——引擎和官方 11.2.0.24769 的说法（反制法术压过 whenever 和 after 触发）一致，和规则书的说法（拦不住同一阶段的触发）不一致。要不要改见第 9 节。

**2026-12-13：星舰（E13）做完，E 清单到此结束；没有行为的卡从 46 张到 44 张，接下来是单卡缺口**：规则出处是 Hearthstone Wiki 的 Starship 页（2026-12-12 下载原页读过）。机制在 `Actions/StarshipRules.cs`：本方一张星舰配件（定义行带 3568，`STARSHIP_PIECE`）的随从死去，就把它的卡牌 ID 和**死时**的攻击、生命记在这名玩家自己的标签上（32720 起；不放在英雄身上，英雄会被换掉；克隆带着走）；两个死亡结算点各挂一次（`Game.GraveYard` 和 `Game.ResolveMixedBoardDeaths`，同注能的调用处，数值在进墓地之前记下——进墓地会把附魔清掉）；移出对局、回手都不是死亡。「发射星舰」是一个玩家动作（`Tasks/PlayerTasks/LaunchStarshipTask.cs`，`PlayerTaskType.LAUNCH_STARSHIP`，排在枚举末尾），在 `Controller.Options()` 里列出：轮到本方、账上至少一张配件、法力够 5、战场没满；付费用打出的牌那条路（`Generic.SpendMana`）；先写攻血再召唤（2026-12-13 审查时改：0/0 进场会在进场触发中间的死亡结算里被当成已死），船是 0/0 的定义行——圣骑士、萨满、战士是战列巡航舰 `SC_999t`（机械），其余是流亡者的希望 `GDB_100t2`——发射的当回合召唤失调，下一回合照普通随从攻击；然后照死亡顺序、以船为来源结算每张配件的「发射时也会触发」（卡侧 `card.StarshipLaunchTask`）；发射后清账（下一张死掉的配件开一艘新船），「这局发射过」的旗一直在（`LaunchedThisGame`）。「这局中你发射过星舰的话，变身」的卡是卡侧的 `card.TransformAfterLaunch = "<目标 ID>"`：发射那一刻场上和手里的都换（场上走换定义、手里的照注能那条保留手牌附魔的换法），牌库里的副本不碰，发射之后从手里打出的进战场就是变换后的那张（`PlayCard` 路径上一次调用）。等待发射的星舰不建实体、不占战场格（近似）。卡：超级电容器 `SC_405`（2 费 1/1 圣骑士机械，星舰配件；战吼「每有一个其他友方随从，便获得+1/+1」，同一个任务挂在战吼和发射效果上）和恶火 `SC_412`（4 费 4/4 圣骑士机械，其他友方随从具有 +1 攻击力；发射后变成恶蝠 `SC_412t`，+2 攻击和突袭），附魔 `SC_405e`、`SC_412e1`、`SC_412e2`，两艘船，六张进 `tokens.txt`，联赛定义 626 → 632。模拟器：贪心策略把发射和泰坦技能一样打 9 分（一艘要等下一张配件死去才再有，不是空转动作），记录里那一步的 `pick` 写船的卡牌 ID、来源记成 `STARSHIP`，重放按它认。proof：`starship`（没有配件死过时没有账也没有动作；不是配件的随从死了不记；第一张配件记下死时的攻血；两张累加、长大过的按死时记 3/3；对方的配件记对方的账；移出对局和回手不算死亡；第二个结算点（地标和随从同一批死）也记；4 费不给发射、满场不给；发射召唤战列巡航舰、攻血是总和、发射效果对着船上数（1/1 的和加三个其他友方随从 = 4/4）、付了 5 费；两张配件各跑各的发射效果（2/2 加两轮 +3/+3 = 8/8）；发射当回合不能攻击、下一回合能；清账后下一张配件开新船、旗还在；过一回合旗还在；克隆带着账走；恶火发射那一刻场上和手里的变成恶蝠、对面的不变、牌库里的不变、之后打出的进战场就是恶蝠、抽到手里不变、再打出去才变；两艘船的卡表数值和登记）、`card-SC_405`、`card-SC_412`。冒烟：圣骑士高墙镜子 8 局贪心，局局打完，发射 6 次、恶火变过身，超级电容器打出 14 次、恶火 9 次。全套 77 个 proof 通过，工具测试 57 个通过。这一轮的经过：GLM-5.3 子代理做到证明文件还剩 4 个类型错误时被负责人中断，主会话接手修完、审查、补文档。查明的读法和没建模的在第 9 节。

**2026-12-13：会话结束时的交接——剩余工作，按先后排在下面（E 组到此全部做完，`origin/main` 是 `d00d5da`）**：① **单卡缺口，接下来做的**：没有行为的卡 44 张，按对手池里的用量从高到低补，一卡一个文件加一个 `card-<ID>` proof。开工前先在引擎自己的进程里重量一次这 44 张——现在的数是从各批的报告数出来的，`tools/league/coverage/` 回答的是「多少副牌表能开」，脚本读联赛定义又看不见基础文件里旧卡的上游行为。写一张之前按卡牌 ID 在 `origin/main` 上查有没有登记。乐队里没有行为的 4 张（`GDB_142` 14 副、`MAW_032` 2、`MAW_006` 1、`GDB_841` 1）也在其中。牌表用到而还没有通用支持的四个机制——灌注（`Actions/ImbueRules.cs` 有规则类，覆盖到哪一步没有核实）、挖掘、狂乱、荣誉击杀——哪张卡先碰到，就照 E 组的做法为它做：一个带出处的 `Actions/<机制>Rules.cs`、规则场景一个 proof、然后是卡。② **C 组没做完的**（第 8 节 C）：C2 生成器停在半路——`stash@{1}` 是它的改动文件，`stash@{0}` 是 `tests/league-tools/test_carddb.py`，二十个新文件只在 `.superpowers/sdd/2026-12-09-t2-boarlock-playable/compiler/wip-2026-12-12/cardgen-wip-main.patch` 里；取回之前先和仓库对表，C1 做完以后其中一部分已经在仓库里，补丁里那五张生成的卡（`EX1_606`、`AT_053`、`CS2_013` 等）不能照原样回来，它们已经有行为。其余：C3 手写卡拆成单卡文件；C4 随机开关；C5 把 16 个按批写的 proof 拆成每卡一个；C7 重放用记录里的随机结果（先给设计）；C8 文本清洗管道（先拿现成的 8B 模型量 300 句）；C9 自动验收和 80% 的覆盖率。两个指纹拆开（行为的、数值的）也还没有做。③ **M3 的出口条件还没有验**：所有牌表都能加载、循环赛跑完不崩、各原型胜率和 HSMonk 差超过 5 个百分点的要查原因。T6（野猪术对其他主流狂野卡组的模拟对抗）排在卡牌这一块后面。④ **等负责人定的**（全文在第 9 节）：发现池要不要定下限（持枪要挟的池只有 1 张）；贪心策略要不要学会手牌动作；C2 的生成器现在收尾还是等 C8；E10 到 E13 的十几处读法；结算先后的三处（另一个会话的调研，它在追踪表里的条目还没有提交）；批次 01 到 03 剩下的 61 张和各批跳过的 13 张怎么补；合并各批时留下的 `work/lane1` 到 `lane6`、`work/replay` 分支和 `.superpowers/wt/` 下的工作树要不要清；M5 的交付形态。⑤ **工作树里没提交的东西**：这个文件里有另一个会话写的 3 行（结算先后的调研条目和第 9 节对应的一条），不属于这里的工作，没有提交也没有动；`.video_agent/` 两个目录不入库。⑥ **环境**：GitHub 直连时好时坏，推不上去就用 `127.0.0.1:10809` 的代理；ctx 的一次调用 30 秒上限，编译和证明放后台命令跑；子代理会话第一次调用工具要负责人批准；`container.sh` 被中断后留下空锁目录的事故已经修了（`4ed74fc`）。

**2026-12-13 午后：负责人最新的对局进了本机的记录库、重放了一遍，模拟器的问题点了一遍（都没有提交）**

- **记录库**（负责人要本机的日志格式化保存，给训练校验用）：`tools/league/replay_store.py`，库在 `private/replay-store/`（不入库）。起因是客户端只留最近 6 个会话的 Power.log：12-10 试跑用的 5 个会话已经滚掉了，只剩当时转出的 8 份记录，这次收进了库。现在的 6 个会话（12-10 21:21 到 12-12 19:56）一共 95 局：酒馆战棋 83 局，两个玩家编号是 1 和 3 的一局（日志里没有模式，一局里 12 个 GAME_RESET），天梯 11 局成了记录。库里现在 19 局 1092 步，负责人用野猪术 14 局、用盗贼（`HERO_03az`，12-12 的那个会话）5 局。`index.json` 每局带座位、职业、结果、步数、本地玩家的决定点（发出选项、结束回合、其中是交易的、回答选择、换牌留几张）、双方打出的牌、出现过的卡、引擎缺的卡、重放检查结果。
- **重放的结果**（工作树；82 个 league proof 全过，其中含另一个会话没提交的）：19 局里整局对上的 1 局（12-08 那局 8 步的），重演时引擎抛异常的 2 局，其余 16 局停在各自的第一处差异；1092 步只比了 177 步（16%）。
- **第一处差异的原因**（逐局查过）：
  - 引擎里卡的行为，负责人自己的卡：`CATA_490` 魔眼秘术师两局（战吼是「选择你手牌中的一张牌并弃掉」，引擎里是上游的旧行为，打出来不带目标，`Sets/CATACLYSM/CataclysmCards.cs`）；`DED_004` 黑水弯刀一局（交易之后手牌里一张法术减 1，引擎只做了可交易，那个文件注释里记着是近似，交易触发还没有）；`SW_405` 简略情报一局（抽到的 `RLK_217` 天灾幻术师的亡语没有把 `REV_015` 放进手牌）。
  - 对手的 `SW_448` 黑暗主教本尼迪塔斯两局（对战开始时英雄技能换成 `EX1_625t`）：一局它是换牌时补抽进手的，重放器建的牌库里开局没有它，引擎的对战开始规则只在开局记牌库里的牌——这是推断，没有单独验证；另一局“英雄技能记的是 3 点伤害、引擎 1 点”查清了（傍晚）：不是随从光环，就是这次换技能——引擎用的还是原来的技能（那一下是加 2 点血，13 → 15），记录里是换过的心灵尖刺 `EX1_625t`（掉 2 点血，13 → 11）。
  - 记录里没有牌表、引擎那边全是填充卡带出来的：`TSC_079` 雷达探测一局（扫牌库底 5 张抽机械牌，填充卡里没有机械）；`TOY_518` 一局（打出来带两只随从出牌库，记录不记这些出牌库的牌）；对手打 `WW_092` 一局（选项是隐藏的，`deck_bottom` 是空的，引擎开出来三张食人魔）。
  - 引擎里没有这张卡：`SCH_147` 骨网之卵（对手 `TLC_451` 选到的，连带 `SCH_147t`）一局，第 1 步就走不了；`WORK_026` 失火一局，在对手的开局手牌里，换牌留牌就对不上。
  - 引擎抛异常的两局：`ETC_080` 乐队经理一局（重放器建对局时没有副牌组，引擎拒绝：`Missing sideboard selections for ETC_080`）；12-09 的一局牧师在第 2 步抛 `NullReferenceException`（12-10 试跑时这一局走到第 3 步，是之后带进来的）。
  - 修掉的一处：液压压裂之后牌库 22 张对 21（`game-2026_12_11_22_11_40-01`）。选项是 [`WW_441`, `UNG_830`, `MIS_027`]，炉底燃料抽上来的正好是另一张 `UNG_830`；重放器摆牌库顶时把牌库底那个选项挪到了顶上，它先被抽进手，底段少销毁一张。挑选的回答那一步现在先把底段占住（`DeckScripting.ReserveBottom`，`league-replay` 里加了场景 `BottomOffersStayPut`），这一局从第 3 步走到第 5 步。
- **这些对局里的卡在引擎里什么情况**（`--cards`，316 个卡牌 ID）：有行为 227。可收集的卡里 13 张有卡、没有行为：`AV_205`、`DED_527`、`DRG_315`、`GDB_138`、`GDB_142`、`GDB_320`、`LEG_CS3_033`、`MAW_006`、`SCH_259`、`SC_004`、`SW_433`、`TSC_032`、`ULD_139`；24 张引擎里没有：`DED_522`、`DEEP_016`、`DMF_060`、`DMF_119`、`ETC_384`、`ETC_540`、`GDB_852`、`GDB_862`、`MIS_101`、`MIS_107`、`NX2_010`、`REV_313`、`SCH_147`、`SCH_333`、`SC_003`、`SC_023`、`TOY_851`、`TSC_960`、`VAC_438`、`WON_066`、`WORK_026`、`WORK_027`、`YOP_004`、`YOP_019`。其余是皮肤英雄和技能（30 张引擎里没有、7 张没有行为；重放时按职业换回基础英雄，不算缺口）和衍生卡（14 张引擎里没有，其中 `BT_019t`、`BT_123t`、`BT_309t`、`BT_713t` 四张终极形态是负责人自己的盗贼打出来的）。逐局的清单在库的 `index.json`（每局的 `cards_engine_lacks`）。
- **重放器自己的缺口**（除上面那一处都没修，按影响排）：① 一局只报第一处差异，后面的步骤不再比，19 局只比了 177 步；要一种「对不上就照记录把可见状态校正过来、接着往下比」的模式，一份记录才报得出全部差异。② 英雄技能只按玩家认，记录里每一步的 `power.card` 不比也不照着换，本尼迪塔斯这种换技能的要到伤害对不上才看得出来。③ 带牌库的效果（扫牌库底、从牌库跳出、按条件从牌库抽）在填充卡的牌库上重不出来，换随机数流也救不了。④ 对手隐藏的选择（`WW_092` 的选项）记录里是空的；生成器可以按选中的那张在选项里的位置记 `deck_bottom`，没选中的记 null。⑤ 开局手牌里有引擎没有的卡时，换牌留牌对不上。⑥ 对战开始时生效的卡是换牌时抽到的，重放器没有为它声明。⑦ 带副牌组的卡（`ETC_080`、奇利亚斯）记录里没有副牌组，引擎拒绝。⑧ 两个玩家的编号不是 1 和 2 的局，生成器原来照样出记录、重放器读不了；现在不成记录，原因记在库的 `sessions.json`。
- **模拟器本体**：贪心策略不交易、不熔锻（负责人真实对局里第 4 回合就在交易 `DED_004`）；对手池里没有负责人 12-12 用的这套盗贼。
- **建议的下一步**（顺序等负责人定）：先给重放器做「接着比」，一份记录能报出全部差异，卡按这个顺序补；单卡缺口里先补负责人自己打出来的（`CATA_490`、`DED_004` 的交易触发、`SW_405` 和 `RLK_217`、四张终极形态），再按这些对局里对手用的补。原始日志只留 6 个会话，而记录里没有牌表、没有对手没揭晓的手牌：要不要在滚掉之前把原始日志另存一份（不入库），等负责人定。

**2026-12-13 傍晚：日志裁剪入库；重放器会「接着比」；11 局的差异按卡列出来；`CATA_490` 查清了（都没有提交）**

- **日志裁剪入库**（负责人要每局日志格式化保存）：库的 `logs/` 里每局一份 `game-<会话>-<序号>.log`，只留对局内容的行（动作块、标签变化、实体进区出区），去掉加载、资源、断言这些噪音；战棋和不成记录的局不存；玩家名换成 `Player1` / `Player2`，账号字段清零。11 份一共 9.5 MB（原始的 6 个会话 202 MB）。核对：11 局从裁剪后的日志重新转出的记录和原来的一份不差；这些日志里出现过的 33 个玩家名在裁剪后的文本里一个都搜不到。踩到的坑：hslog 给同一个玩家记两个名字（`PlayerName=` 里的显示名和别处的战网标签），只遮一个，有两局的对手换牌留牌就对不上——现在照它自己的玩家表两个都换（`replay_from_log.PlayerNames`）。
- **接着比**（`--replay-continue`，结果用 `--replay-report` 写成 JSON）：一处对不上记一行，然后照记录把引擎的可见状态整个校正过来（英雄、法力、牌库张数、手牌连费用、战场连旗标、武器、英雄技能用没用过），下一步从记录里的状态出发，所以清单上每一行都是那一步自己的事，不是上一处的后遗症。同时补的：记录里的英雄技能引擎认得、引擎里却是另一张时照记录换（本尼迪塔斯两局）；换牌留牌留下的卡引擎没有时用填充卡留着；带手牌目标的打出（下面 `CATA_490`）；手里同名几张时按记录的手牌位置挑那一张。`league-replay` 里加了三个场景：一处毛病只报一行（血量差 1；一步打出引擎没有的卡，随从和手牌照记录摆回来），带手牌目标的打出能重放。**已知缺口，没有留在 proof 里**：重摆之后武器没保住（下一处动作之后武器和英雄攻击力就没了，原因没查）；手牌重摆之后费用附魔丢了（整只手的费用差同一个数）。
- **11 局的结果**（HEAD `2ebea52` 加这里的改动，在私有快照里量的）：严格重放（一处对不上就停）11 局都没有整局对上，558 步比了 132 步（下午是 90 步）。每局的第一处：

  | 局（会话-序号） | 第一处 | 原因 |
  |---|---|---|
  | `08_46_21-05` | 第 10 步（回合 5） | 对手结束回合后法力剩 3，记录是 0：对手有没记进步骤的动作 |
  | `08_46_21-06` | 第 31 步（回合 9） | 对友方随从用了 `WON_103` 之后，记录里它 2 血、没疲劳，引擎里 1 血、疲劳 |
  | `08_46_21-07` | 第 25 步（回合 8） | 对手手牌记录 8 张、引擎 4 张（抽 4 张的卡在填充牌库上抽不出） |
  | `22_11_40-01` | 第 5 步（回合 2） | `TOY_518` 之后对手场上 3 只、牌库 27，引擎 2 只、28 |
  | `22_11_40-02` | 第 34 步（回合 10） | 同第二行（`WON_103`） |
  | `22_11_40-03` | 第 8 步（回合 4） | 对手压裂的选项没揭晓，选中的 `TLC_451` 不在引擎的选项里 |
  | `10_50_39-07` | 第 1 步 | 对手 `TLC_451` 选到 `SCH_147`，引擎没有这张卡 |
  | `10_50_39-08` | 第 6 步（回合 4） | `DED_004` 之后一张手牌记录里 1 费、引擎 2 费（交易触发） |
  | `10_50_39-09` | 第 5 步（回合 3） | `TSC_079` 记录抽了 4 张，引擎没抽 |
  | `10_50_39-10` | 第 1 步 | 对手 `TIME_701` 选到 `SCH_333`，引擎没有这张卡 |
  | `10_50_39-11` | 第 14 步（回合 3） | `SW_405` 之后对手手牌 3 张，引擎 2 张 |

  接着比把 558 步走完，306 步干净，281 处差异，按性质分五类（几类之间有零星重叠，第五类是扣出来的约数）：
  1. **重放器自己的缺口 123 处**：武器和英雄攻击力 114（重摆之后没保住），费用附魔 9。
  2. **引擎里没有这张卡 38 处、15 个 ID**：`SCH_147`、`SCH_333`、`WORK_026`、`GDB_852`、`DMF_060`、`ETC_384`、`REV_313`、`NX2_010`、`VAC_438`、`DMF_119`、`TOY_851`、`TOY_330t9`，连带衍生物 `SCH_147t`、`ETC_540`（打出来 17 处；之后指向它——场上是占位的填充卡——19 处；选中它 2 处）。要先有定义行（加进对手池或 `facts/league/tokens.txt`，重跑 `python tools/gen_league_facts.py`）才谈得上行为。
  3. **记录里没有的隐藏信息 21 处**：对手压裂、发现的选项没揭晓 10 处（`CATA_723`、`BT_300`、`WW_441`、`TLC_451`、`UNG_830`、`TSC_908`、`ETC_076`、`RLK_573`、`JAIL_201`、`SCH_427`）；对手结束回合之后 11 处（没记进步骤的动作，多半是交易）。
  4. **地标 `BE_017` 13 处**：激活在日志里是攻击块、引擎里是「激活」8 处；进场位置 5 处。
  5. **引擎有行为、和记录不一样 约 86 处**：`BE_721` 8 处 2 局、`TTN_903` 7 处、`KAR_711` 5 处 3 局、`ETC_076` 5 处、`WON_103` 3 处 3 局、`JAIL_504` 3 处 3 局、`DED_004` 3 处 2 局、`BOT_907` 3 处、`DMF_519` 3 处、`LOOT_017` 3 处；2 处的有 `BE_012`、`DMF_515`、`NX2_022`、`RLK_573`、`SW_075`、`TSC_079`、`VAC_460`、`JAIL_504t3p`；其余各 1 处（`ULD_139`、`GDB_320` 是有卡没有行为）。负责人自己的牌在里面的：`WON_103`、`DED_004`、`SW_405`，压裂和炉底燃料的回答之后 4 处（记录里那只随从 1 血、疲劳，引擎里 2 血、不疲劳），都还没有逐张查。
- **`CATA_490` 查清了，引擎不用改这张卡**：引擎里是上游的行为（`Sets/CATACLYSM/OcularOccultist.cs`），战吼之后开一个选择，选一张手牌弃掉——结果和真实对局一样。差的是真实对局在**打出时**就指手牌里的目标（日志的目标记在打出的那一块上）。引擎没有「带手牌目标的打出」这种出牌要求，所以这件事不归一张卡：是一个机制，要做就进第 8 节的 E 组、先给负责人看设计（`MutanusTheDevourer` 是同一类）。现在重放器把两者接上：`MatchAction` 认不带目标的打法，`ExecuteStep` 照记录的目标答打出之后挂着的那个选择（对手打出来的也一样）。四局都越过这一步：`08_46_21-05` 从第 7 步走到第 10 步，`22_11_40-02` 从第 7 步走到第 34 步。
- **这一轮没有做的**（顺序等负责人定）：第 5 类逐张查、补；第 2 类的 15 个 ID 加进定义；重放器的武器、费用附魔两处缺口；地标的激活和进场位置；带手牌目标的打出要不要做成机制。记录库的索引里，重放结果一栏还是下午那一遍的（`replay_store.py` 还不会读接着比的报告）。

**2026-12-13 傍晚：会话结束时的交接——重放这一线的剩余工作，按先后排在下面（`HEAD` 是 `2ebea52`，这一线的改动都没有提交）**：① **工作树里这一线的改动**（`HEAD` 加这些文件在私有快照里验过：`league-replay` 通过，工具单测 67 个通过；备份在 `private/handoff-2026-12-13-evening/`，不入库）：`sim/league/ReplayPlayer.cs`（接着比：`Resync` 把可见状态整个校正过来，连同 `ResyncHand`、`ResyncBoard`、`ResyncWeapon`、`ResyncSecrets`、`UnscriptDraws`、`IgnoreLeftovers`、`Revive`、`CatchUp`、`Unstick`；`AdoptHeroPowers` 照记录换英雄技能；`TargetsOwnHand` 带手牌目标的打出；同名手牌按记录的手牌位置挑）、`sim/league/Program.cs`（重演的汇总和 `WriteReplayReport`、`--cards`）、`sim/league/CommandLine.cs`（`--cards`、`--replay-report`、`--replay-continue`）、`sim/league/DeckScripting.cs`（`ReserveBottom`）；`tools/league/replay_store.py`（新）、`tools/league/replay_from_log.py`（`build_game`、不成记录的原因、`PlayerNames`、`read_log`）、`tests/league-tools/test_replay_store.py`（新，7 个）、`tests/league-tools/test_replay_from_log.py`（加 3 个）；`tests/league/LeagueReplayProof.cs`（`BottomOffersStayPut`、`ContinueStaysClean`、`MergedHandTargetReplays`）。`AGENTS.md`、`docs/PITFALLS.md` 和这个文件里，这一线的行和另一个会话没提交的行混在一起，提交时要分开：这一线的是这个文件里「2026-12-13 午后」「傍晚」三条，PITFALLS 里 Simulation、Building、Match logs 三节标着 2026-12-13 的条目（接着比的两个缺口、带手牌目标的打出、同名手牌、一个玩家两个名字、共用工作树被改到一半、ctx 的 `String.raw`），AGENTS.md 里 Pitfalls 末尾那几条。② **接着做的，按先后**：(1) 等负责人定「带手牌目标的打出」要不要做成机制（`CATA_490`、`MutanusTheDevourer` 这一类）：做的话先写设计进第 8 节的 E 组，再是引擎（`Actions/<机制>Rules.cs` 带出处），再是卡。(2) 重放器的两处已知缺口：校正之后武器没保住（原因没查）；重排手牌丢了费用附魔。补上以后把 `league-replay` 里拿掉的两个场景加回去（一步结束回合做不了；一步换成手里另一张牌），写法在 PITFALLS 的 Simulation 一节。(3) 地标 `BE_017`：激活在日志里是攻击块、引擎里是「激活」（8 处）；进场位置（5 处）。(4) 引擎没有的 15 个 ID：先有定义行（加进对手池或 `facts/league/tokens.txt`，重跑 `python tools/gen_league_facts.py`，产出要和入库的逐字节一致），再谈行为。(5) 引擎有行为、和记录不一样的那约 86 处，逐张查、补，每张先按卡牌 ID 在 `origin/main` 上查有没有登记：先负责人自己的 `WON_103`（3 局：对友方随从用完，记录里 2 血、没疲劳，引擎里 1 血、疲劳）、`DED_004` 的交易触发、`SW_405`，再按处数 `BE_721`、`TTN_903`、`KAR_711`、`ETC_076`、`JAIL_504`。(6) `tools/league/replay_store.py` 的 `replay_of` 读接着比的报告（`mismatches`、`steps_clean`、`continued`），重跑 `index <库> --replay-report <报告> --support <回答>`，索引里每局带上这一遍的重放结果（现在还是下午那一遍的）。(7) 隐藏信息：对手的选项没揭晓（生成器按选中的那张在选项里的位置记 `deck_bottom`，没选中的记 null）；对手没记进步骤的交易。③ **怎么接着干**：更新库是 `python -I -B tools/league/replay_store.py update private/replay-store --logs <客户端的 Logs 目录>`；量是 `dotnet run -c Release --project sim/league/LeagueSim.csproj -- --replay-dir private/replay-store/records --replay-continue --replay-report <文件>`（不带 `--replay-continue` 是一处对不上就停），按卡归并是 `python -I -B .superpowers/replay/worklist.py <报告> .superpowers/replay/cards-answer.txt 2026_12_11 2026_12_12`；proof 是 `dotnet run -c Release --project tests/league/LeagueProof.csproj -- --league-replay-only`。`.superpowers/replay/` 下的本地辅助脚本（`snap.sh`、`worklist.py`、`culprits.py`、`rec_view.py`、`cards-answer.txt`、最近两份报告）不入库。④ **等负责人定的**：「带手牌目标的打出」；原始日志只留 6 个会话，要不要在滚掉之前另存一份（不入库）；第 5 类先补哪些。⑤ **环境**：另一个会话在同一棵工作树里改引擎时，共用树上的构建会被它半路的改动挡住（2026-12-13 下午两次：一个缺分号，一个 `No suspended effect`）——量自己的改动用私有快照，`bash .superpowers/replay/snap.sh '<命令>'`（`HEAD` 解到容器的 `/cache/snap-replay`，每次只盖上这一线的文件；另一个会话不再改引擎时可以直接在共用树上跑）；ctx 的一次调用 30 秒上限，编译和证明放后台命令；ctx 的 JavaScript 调用会把非 ASCII 写成 `\uXXXX`，`String.raw` 把它留成字面文本（写文件用普通模板串，写完搜一遍 `\u`）；验证性的「构建、跑 proof」连着三轮以上还没有头绪时，先停下来把情况和选项报给负责人。

**2026-12-13（交接之后）：单卡缺口开工——重量是 38 张不是 44 张；E14「每回合切换的英雄技能」加孤胆游侠雷诺；近似原型里的三张核心系列牌；量具不再把奇利亚斯的外观件当缺牌；没有行为的卡 38 → 33 张**：① **重量**（引擎进程里，`tools/league/coverage/cardcov`，输出在 `private/cov/`）：对手池 690 个 ID，有行为 652、没有行为 38、缺席 0——交接写的 44 是从各批报告数出来的。38 张里 7 张是英雄牌（`WW_0700`、`AV_205`、`SC_004`、`AV_204`、`AV_200`、`AV_113`、`AV_258`），1 张是量具误报（见 ④）。② **E14 每回合切换的英雄技能**（雷诺的卡先碰到）：规则出处（Hearthstone Wiki，2026-12-13 下载原页读过）——Swap effects 页：「Cards that swap their effects usually have a triggered effect that denotes when their effects are swapped.」「This is the same for hero powers and other cards that say "Swaps each turn". These cards generate a new card in their place, instead of changing the original card's text.」换在哪一刻只写在爆炸博士的页面上（他的技能是同一句话）：「The Hero Power does not switch until the end of turn.」「Note that though the hero powers read "Swaps each turn", the hero powers do not swap during the opponent's turn.」「Dr. Boom, Mad Genius will not change into the same Hero Power twice in a row, but it is otherwise chosen at random.」雷诺子弹的页面这三条都没有，照同一句话套用是读法（第 9 节）。机制在 `Actions/SwappingHeroPowerRules.cs`：`EachTurn(pool)` 是挂在技能上的回合结束触发（不带 EitherTurn，只认己方回合，引擎默认如此），`Replace` 用引擎自己的 `ReplaceHeroPower` 换成池里随机另一个（不连续两次相同）。查明的两处：被换下来的技能进旁区时引擎不摘它的触发（`Zone.Remove` 摘、`SetasideZone.Add` 不摘），第一个回合换下来的子弹在第二个回合结束又换了一次，往后每回合多一次——`Replace` 现在自己摘，触发自己也先核对「我还在技能位上」；上游爆炸博士的技能带着同样的隐患，没有动（他不在对手池里）。③ **孤胆游侠雷诺**（`WW_0700`，59 个牌表版本，卡在 `Sets/League/WW_0700.cs`）：8 费 30 血 5 甲中立传说英雄牌。卡面「Battlecry: If your deck started with no duplicates, remove all enemy minions from the game.」（Reno, Lone Ranger 页；页面的备注是他不换玩家的职业，引擎里中立英雄牌本来就不换）。牌表开局时没有重复的牌（`DeckbuildingRules.StartedWithNoDuplicates`——这句话原来在深矿者布莱恩、枪手库尔特鲁斯、瑞亚斯特拉萨、坏地之灵四张卡里各写一份，照仓库规矩并成一个）就把敌方随从全部移出对局（`Generic.RemoveMinionFromGame`；Remove from game 页：「cards that are removed from the game don't activate any on-discard effects and don't count as having died that game.」）。英雄技能雷诺的手枪（`WW_0700p`，「发射当回合的魔法枪弹！」）和七种子弹（`WW_0700p1` 到 `WW_0700p7`：奥术复原 2 个法力水晶、冰霜获得 4 点护甲值、火焰再对所有敌方随从 1 点、神圣随机一个友方随从 +2/+2（附魔 `WW_0700p4e1`）、自然发现一张法术牌、暗影随机召唤一个 3 费随从、邪能抽一张牌；都是 2 费「造成$2点伤害」，每回合切换）各是一个 `[LeagueCard]`；九张衍生进 `tokens.txt`，联赛定义 632 → 641。打出雷诺时手枪先就位、随即换成本回合的子弹（先上膛后战吼）：依据是同一页的修正记录（补丁 28.2.1，2023-12-08）：「Fixed a bug where, if Reno, Lone Ranger was played while Hero Powers were disabled (like with a Mindbreaker in play), his Hero Power would not update.」——第一次换在哪一刻页面上没有明写，是读法（第 9 节）。手枪自己也带着切换的触发（留在技能位上过了一回合也会换）。proof：`swapping-hero-power`（己方回合结束换、对手的回合不换、不连续两次相同、每次结束只换一次、池里只有一张）和 `card-WW_0700`（十张牌各一组断言，含无重复牌表的移出对局、有重复时战吼不生效、职业不变、伤害和护甲继承；8 局贪心冒烟全部打完，雷诺打出 13 次，子弹开火 11 次）。英雄牌是第一次进模拟器的冒烟：`Runner`、贪心策略和不变量检查都不用改。④ **量具**：`TOY_330t5` 是奇利亚斯乐队里的外观件（`TOY_330t5` 到 `TOY_330t12`，纯粹是外观、不进对局），量具把它当缺牌，58 副带奇利亚斯的牌表被挡成不能开；现在跳过（`DeckbuildingRules.IsZilliaxArt`）。重量：能开的牌表 83 → 89 副，主版本能开的原型 6 → 7 个。⑤ **近似原型里的三张核心系列牌**（XL HL Leoroxx Hunter 的详情页卡牌清单，383 局；不在乐队里）：`CORE_LOE_011` 雷诺·杰克逊、`CORE_FP1_030` 洛欧塞布的战吼和原版一字不差，行为照原版（上游的高地条件加回满血；上游的附魔 `FP1_030e`）；`CORE_REV_018` 雷纳索尔王子的核心版——引擎的开局 40 血、和阿扎莉娜不同牌表、乐队拒收原来只认 `REV_018`，现在也认核心版（`DeckbuildingRules.RenathalCore`）。三个 `card-<ID>` proof。没有行为的卡 38 → 33 张，联赛 proof 77 → 82 个全过，工具测试 57 个通过。

**2026-12-13（下午）：E15「回合开始的选择会等」加感知宝珠；雷诺技能一回合多次用的调研；引擎里点名卡牌 ID 的审查和一把闸；没有行为的卡 33 → 32 张**：① **E15 回合开始的选择会等**：感知宝珠的卡先碰到——回合开始时让玩家选，选完才抽牌。规则出处（2026-12-13 下载原页读过）：社区 Advanced rulebook 的回合结构「Start of Turn Phase: All 'start of turn' Triggers (including Corruption and Nightmare and Competitive Spirit) are Queued and resolved. … Hearthstone checks for win/loss/draw. Draw a Card Phase: Your opponent draws one card, and any consequences are resolved now.」两个阶段一先一后，触发里的选择没答，抽牌阶段不会开始。引擎原来不等人：`Game.MainStartTriggers` 里触发挂起选择之后照常走到抽牌；目标牌（任务牌那一类）给自己开过一个私有的等待（`ObjectiveRules.Start/Resume`，标签 `ObjectiveState.PendingStart`）。现在做成通用的（`Actions/TurnStartChoiceRules.cs`）：回合开始的序列分两段——目标牌、「回合开始」的触发——停在哪一段就记在哪（`Game.TurnStartWaiting`，沿用原来那个标签号 32902，快照不受影响）；答完以后 `Game.ResumeTurnStart` 从那一段接着走：目标牌那段把目标牌再问一遍（走过的自己跳过），触发那段在回答时任务队列已经排空，只剩结算和抽牌。目标牌的私有等待并了进去（`ObjectiveRules.Resume` 删了）。卡侧不用新接口：触发里挂一个可挂起的配方（`SuspendableTask` 加 `DiscoverThenContinueTask`，和发现续接的法术同一个写法）就行。另外给牌库加了 `DeckZone.PutOnBottom`（`PutOnTop` 的镜像）。proof `turn-start-choice`：抽牌等选择、答完接着抽、触发不重跑（新的命运只摆出来一次）、目标牌和出选择的触发在同一个回合开始里（样本是天启四骑士的饥荒 `BE_090t1`：走一下、不重走）、从「目标牌」那段接着走会跑触发、空牌库不出选择。目标牌自己出选择的那种停顿今天没有卡能摆出来（登记的十张目标牌走的时候都不出选择，以前也没有 proof 盯着它），那一段是把阶段人为改过去验的。② **感知宝珠**（`SCH_259`，49 个牌表版本，卡在 `Sets/League/SCH_259.cs`）：1 费 0/4 中立传说武器，卡面「At the start of your turn, look at your top card. You can put it on the bottom and lose 1 Durability.」（18.0.0 加入，卡面没改过；这张卡没有蓝贴）。页面备注：「At the of start of the turn, the player is shown a Discover scene with two cards. The first is the card to be drawn normally, while the second is A New Fate.」「To normally draw a card, the player simply chooses the first card.」「To draw a different card, the player chooses A New Fate. Doing this costs 1 Durability of the weapon, and the first card is then put on the bottom of the deck.」衍生牌新的命运（`SCH_259t`，0 费法术「另抽一张牌。」）只是选项，不被打出；进 `tokens.txt`，联赛定义 641 → 642。选新的命运：这张放到牌库底、武器失去 1 点耐久（耐久掉到 0 武器就碎）、这个回合照常抽到的是下一张；牌库是空的就不出选择。proof `card-SCH_259`：宝珠和衍生牌各一组断言，8 局贪心冒烟全部打完，宝珠打出 18 次、问了 61 次——回合开始带选择的牌是第一次进模拟器，`Runner`、贪心策略（这个二选一它随机选）和不变量检查都不用改。③ **雷诺技能一回合多次用**（负责人提的）：查到了来源，不是场上的随从——是刷新类效果：猎人任务线「保卫矮人区」的最终奖励塔维什·神射手（`SW_322t4`，「战吼：本局中你每施放一个法术，刷新你的英雄技能。」），法师的寒光智者是另一条路（英雄技能不限次数）。一个回合里用的是同一颗子弹，回合结束才换：官方论坛上玩家的两个实测帖（116674、117151，带视频，不是蓝贴）说「换技能」是换成一个新英雄技能，原来技能身上的改动（占据高地给的 0 费）不带过去。这两张任务线牌不在对手池里、引擎里也没有行为，现在不用做；`card-WW_0700` 加了一个场景钉住「刷新之后」的样子（同一回合第二次用的还是同一颗，回合结束才换）。引擎里没有通用的「刷新英雄技能」接口，场景里照引擎自己的做法直接点亮（`IsExhausted = false`）。④ **引擎审查**（负责人：哪些能合并、哪些是机制唯一、不允许 `if id == xxx`、不要补丁式实现）：量出来卡牌定义（`CardSets/`）之外，引擎代码在 1181 行里点名卡牌 ID 1456 次（Actions 630、Loader 482、Model 148、Presentation 72、Tasks 60、Kettle 34、Config 22、Conditions 3、Effects 5）；其中「`==` / `case` 分支」形态的 256 行逐行看了，判定和整改顺序在第 8 节 G 组。一句话：**没有一处该留在引擎代码里**——每处的 ID 都是三种东西之一的替身（卡牌的一个属性、效果给的一个状态、一个持续效果），都能改成卡在自己的文件里声明；确实是独特规则的，做成声明的机制，ID 只留在卡自己的文件里。加了一把闸：`engine-ids` proof 数这个数，基线 1456，多了就不过，清理之后改小。今天并掉的一处：目标牌的私有等待并进通用的回合开始序列。⑤ 重量（引擎进程里，`tools/league/coverage/cardcov`）：对手池的 ID 有行为 657、没有行为 32（感知宝珠做完了）；能开的牌表 89 → 99 副，主版本能开的原型 7 → 8 个。联赛 proof 82 → 85 个全过；工具测试全过（本会话工作树里 66 个，含另一个会话还没提交的回放存储测试）。

**2026-12-13（傍晚）：E18「本局计数」加无界空宇；E20「战吼留下的选择会挡住下一次运行」；冒烟局翻出马林的一个旧缺陷；没有行为的卡 32 → 31 张**：① **E18 本局计数**（无界空宇的卡先碰到）：抽到、打出、被消灭各记在每个玩家身上（`Actions/GameCountersRules.cs`，三个内部标签），不靠 History。为什么不读引擎的对局事实流水：流水里有「打出」和「随从死亡」，没有「抽牌」这一种（抽牌记成进手牌或被烧掉，抽到就施放的牌两者都不是）。记在哪里：抽牌完成一处、打出一次一处、被消灭八处（两个死亡结算、场所退役、武器离场、场外销毁三处、手牌满了烧牌）。两条规则有出处，都是 2026-12-13 下载原页读的（Hearthstone Wiki 的 Draw 页）：「The initial hand and mulligan at the start of the game also draws 3-4 randomly selected cards, although this takes place before regular game mechanics become active and do not trigger effects related to card drawing.」——开局发牌和换牌不算抽牌；「Overdraw also does not count as card draw for game purposes, since the game never attempts to draw the card into the hand, but rather destroys it since there is no room.」——手牌满了烧掉的牌不算抽牌，算被消灭（我原先记成「抽到一次加被消灭一次」，读了原页才改对）。先手在自己的第 1 回合开始抽一张，这一张算（PITFALLS 里早有记录：负责人的真实对局日志里就是这样；我这次又按「先手第一回合不抽」写错了期望）。近似：秘密被摧毁不计数。proof `game-counters`：各自的回合开始各抽一张、抽牌法术、打出的牌、随从死于伤害和被效果消灭、武器耐久掉光和被换掉、场外销毁、烧牌、移出对局和弃牌不算。这个 proof 抓到我自己的一个错：武器那一笔我用脚本插在了 `if (武器有亡语)` 和它的执行体之间，结果只有带亡语的武器才计数、「触发亡语」还变成了无条件执行——脚本改代码之后要回看插入的位置。② **无界空宇**（`GDB_142`，49 个牌表版本，卡在 `Sets/League/GDB_142.cs`）：100 费 10/10 中立传说随从，卡面「Costs (1) less for each time a card was drawn, played, or destroyed. Battlecry: Destroy all other minions.」（补丁 35.0.0，2026-03-10，125 → 100 费；官方论坛没有员工帖）。页面备注「This card is also discounted by cards that are destroyed from the deck, such as through Altar of Fire, not just cards destroyed on the battlefield.」费用走引擎的动态费用光环（血肉巨人的同一个写法），在手里时按两边的计数现算，不少过 0；卡面没有写「你的」，两边都算（读法，第 9 节）。战吼是消灭（引擎的 `DestroyTask`，除了来源之外的所有随从），不是移出对局。proof `card-GDB_142`：费用跟着计数走（开局 1 个事件、抽打抽之后 4 个、死两个随从之后 6 个）、不少过 0、战吼消灭双方的其他随从；8 局贪心冒烟打完（它一次也没被打出来：冒烟局里事件不够多）。③ **冒烟局翻出的三个问题**（新卡进了牌表，同一副牌表同一个种子就换了一局，PITFALLS 里早写着冒烟局不是回归测试）：(a) 模拟器抛异常时只报异常名。现在和停摆一样报出第几回合第几步、什么动作，外加引擎里最靠上的几帧（`sim/league/Runner.cs`）。(b) **经理马林**（`VAC_702`）的旧缺陷：选中的宝藏进手牌时没有先从旁区拿出来（引擎的 `AddHand` 不会自己摘，联赛里另外九处都是先走 `Generic.RemoveFromZone`）。战吼只触发一次时不崩，但那张牌同时列在手牌和旁区；战吼触发两次时第二次交付去旁区拿「其余的宝藏」，撞上它，`ZoneException`。已修，`league-neutral-1` 加了直接场景「马林加铜须」。(c) **E20 战吼留下的选择**：酒保鲍勃（`BG31_BOB`）的战吼触发两次、第一次选中的绝技是「刷新酒馆」（它自己带一个发现）时，第二次战吼想隔着那个发现再开一个选择，抛出 "Cannot start a suspendable effect over an existing choice"。这是引擎层面的缺口，照 E 组的做法做：绝技被战吼打出时，它的发现是一个「裸选择」（没有决策法术、没有挂起的效果、任务队列是空的，只是有个选择开着）；现在战吼的余下运行等它答完（`Actions/DecisionBattlecry.cs`：`WaitsForChoice`，动作处理的收尾处 `ResumeAfterChoice` 接着跑，快照校验认这种等待）。规则出处：战吼页和鲍勃页都没有写这种情况，「第二次运行排在第一次运行打出的法术之后」是读法（第 9 节）。proof `decision-play-wait`：选刷新酒馆后绝技的发现开着、战吼的打出还在等着；答完第二次战吼才开；两次都选带发现的绝技；等着的时候整局可以复制（模拟器每一步都这么做）。调试期间另一个会话的模拟器文件正在改、编不过，共享的工作树跑不了证明：改成照 PITFALLS 的快照办法——`git archive HEAD` 解到容器的 `/cache/snap-e18`，把我自己改过的文件打包盖上去，在那里编译和跑（全套就是在那里跑过的）。④ 重量（引擎进程里，`tools/league/coverage/cardcov`）：对手池的 ID 没有行为 31 张（无界空宇做完了）；能开的牌表 121 副，主版本能开的原型 10 个。联赛 proof 85 → 88 个全过；工具测试全过（本会话工作树里 67 个，含另一个会话还没提交的）。

**2026-12-13（夜）：E16「反制」加剑圣奥卡尼和异议；没有行为的卡 31 → 29 张**：① **E16 反制**（`Actions/CounterRules.cs`）。规则出处都是 2026-12-13 下载原页读的。Hearthstone Wiki 的 Counter 页：「Counter is an ability that causes the next card of a specified type played by the opponent to be removed from the game without taking effect.」备注：「Countered cards are removed from the game and cannot be returned with Resurrection effects. Cards are countered before they enter play, and they will not activate on-play Triggered effects. Counters will only activate when the card is directly played. Cast spell effects will not be interrupted.」谁挂着反制：效果挂上去的，状态是那张牌身上的一个标签（每种牌各占一位，一张牌可以同时反制一张随从牌和一张法术牌），牌离场就没有了；秘密自己就是（卡在文件里声明 `card.Counters`），在秘密区里就有效。在哪里判：打出流程里，随从在进战场之前，法术在打出自己的触发之后（社区高级规则本讲被反制的法术：「Counterspell will not stop triggers in this Phase, but will prevent the Overload and Spell Text Phase and send the spell to the Graveyard.」）。法术接引擎原有的「被反制」分支（法术反制那张秘密一直走的那一条）；随从走新的一处：不进战场、战吼不触发、法力白费、移出对局（不在墓地，复活不回来）。效果施放的法术不经过打出，不被拦。几个反制同时挂着：先入场的先用（奥卡尼页：「only the first one will go off」；引擎给进战场的随从和进秘密区的秘密都盖了入场顺序 `OrderOfPlay`）。我原先按「场上从左到右」挑，证明里第二张奥卡尼被打在最左边，于是用错了那一个；改成按入场顺序之后，秘密和随从也就是同一条规则了。异议页的补丁记录 25.4.0.165029：「Fixed a bug where both Blademaster Okani and Objection can both Counter the same minion played (thus wasting one of the Counter effects).」——一张牌只用掉一个反制。引擎里「移出对局」原来在两处是手写的（雷诺用的 `Generic.RemoveMinionFromGame`、吞噬者穆坦努斯吞掉的那张牌），这次并成一个 `Generic.LeaveTheGame`，第三处（被反制的随从）也走它。② **剑圣奥卡尼**（`TSC_032`，38 个牌表版本，卡在 `Sets/League/TSC_032.cs`）：4 费 2/6 中立传说随从，卡面「Battlecry: Secretly choose to Counter the next minion or spell your opponent plays while this is alive.」（没有蓝贴）。战吼开出两个选项——0 费法术代币反制随从 `TSC_032t`、反制法术 `TSC_032t2`，两张进 tokens.txt，联赛卡 642 → 644——选哪个就挂哪种；「秘密」是选择只开给主人。战吼触发两次：第二次只给没选的那个（页面备注），两种都挂着、各用掉一次（读法）。proof `card-TSC_032`：卡表数值、两个选项只开给主人、反制随从不拦法术、反制法术不拦随从、铜须加倍的战吼；8 局贪心冒烟打完，它被打出 17 次：提问 14 次，另外 3 次是被对面的奥卡尼反制了（镜子两边都有它，冒烟局自己把「随从被反制之后这一局照常打完」跑了一遍）。③ **异议**（`MAW_006`，乐队经理带进对手池的那一张）：3 费法师奥秘「Secret: When your opponent plays a minion, Counter it.」。卡在 `Sets/League/MAW_006.cs`，只有一行声明 `card.Counters = CardType.MINION`；对手打出的下一张随从被反制，奥秘翻开、进墓地。proof `card-MAW_006`：进秘密区、拦一张随从、不拦法术、冒烟局里被打出 18 次。④ 近似和读法（第 9 节）：被反制的随从不触发任何「打出随从」的触发。异议页的补丁记录 36.4.0.250339：「Fixed a bug where Objection! could trigger before Double Cross, preventing Double Cross from resolving correctly.」说的是被反制时别的秘密照常结算；引擎里随从没进战场，就没有触发。沉默后的奥卡尼：反制页、奥卡尼页、沉默页都没有写，卡面只说「while this is alive」，引擎里沉默不动这个状态。⑤ proof `counter`（规则场景，样本是这两张牌）：随从被反制、法术被反制且打出的触发照常（加基森拍卖师抽牌）、效果施放的法术不被拦（酒保鲍勃的绝技）、挂着的随从死了就没了、两个奥卡尼各用一次、不拦主人自己的牌、秘密翻开、秘密和随从只用掉一个。⑥ 写证明时又踩了「数字要读不要记」：火球术是 4 费，我按 6 费（它的伤害）写了期望，两处期望错在引擎对的地方。联赛 proof 88 → 91 个全过；工具测试全过（本会话工作树里 67 个）。重量：对手池里没有行为的卡 29 张，能开的牌表 126 副，主版本能开的原型 10 个。

**2026-12-13（深夜）：E17「费用下限」加锋鳞；没有行为的卡 29 → 28 张**：① **E17 费用下限**（引擎里「上限」的镜像）。规则出处都是 2026-12-13 下载原页读过的。Hearthstone Wiki 的 Razorscale 页：卡面「Cards can't cost less than (2).」；备注「Razorscale's enchantment is a unique one, where it does not follow the usual card effect priority rules of: Change own property > Change other cards' properties constantly > Change other cards' properties in a single instance.」「Razorscale falls into the second group, which means cards like Eye Beam that reference their own properties should take priority over it. However, Razorscale in this instance takes priority to never let any card cost less than 2.」；补丁记录「Patch 27.0.0.181554 (2023-07-25): Added.」「Patch 27.2.0.183876 (2023-08-22): Fixed a bug where cards that reduce their own Cost were able to cost less than 2 when Razorscale was in play.」官方论坛的蓝贴「Patch 22.0 Card Effect Priority Update」（员工帖，2021-12-01，全文读过）：「Cards referencing their own properties (e.g. Eye Beam) take priority over cards referencing other cards' properties continuously (e.g. Taintheart Tormentor), which then take priority over cards referencing other cards' properties in a single instance (e.g. Freezing Trap).」「When cards in the same category interact with each other, then priority is based on the order the cards are played, with later cards applying on top of earlier cards.」「As always, there may also be some special cases where certain cards break the general rules so that they can work as intended.」——锋鳞就是那个特例。同站的 Cost 页说下限怎么夹：「This minimum of 0 is only enforced after all other cost modifications have been taken into account」「The hidden cost is simply the original mana cost with all subsequent modifications, and has no lower limit. The actual cost, which is displayed on the card or Hero Power and charged when the card is played or the Hero Power is used, is the greater of the hidden cost and 0.」怎么做：引擎的费用管理器里本来就有「上限」（`EffectOperator.CAP`，不能多于多少，只在一个地下城宝藏上用）。下限是它的镜像（`EffectOperator.FLOOR`，不能少于多少）：作为费用光环挂在双方手牌的牌上，不进隐藏费用，只在实际费用的出口处夹（`CostManager.GetCost`、一次性减费之后的 `Actions/CostRules.AtLeast`）。所以持续的减费、一次性的减费、牌自己算出来的费用都到下限为止（27.2.0 修的就是最后这一种）；下限跟着光环撤销（锋鳞死了、被沉默）；下限消失时被它压住的隐藏费用原样回来。蓝贴的三类优先级本身没有做：引擎现在算费用的顺序是「牌自己身上的附魔 → 光环按挂上的先后 → 牌自己算的费用（巨人们那一种）→ 上限」，不是蓝贴的三类。锋鳞按它的页面不走那三类，所以这张卡不需要；要不要把整套费用算法改成蓝贴的三类，记在第 9 节等负责人定。② **锋鳞**（`TTN_924`，34 个牌表版本，卡在 `Sets/League/TTN_924.cs`）：3 费 2/4 的中立史诗龙，卡在文件里只有一行声明（在双方手牌上挂「不能少于 2」的光环）。近似：只挂手牌里的牌——卡面说的是「卡牌」，英雄技能和牌库里的牌不挂。proof `card-TTN_924`：卡表数值、进战场之后双方手牌里的牌、照新费用付钱；8 局贪心冒烟打完，被打出 18 次。proof `cost-floor`（规则场景）：双方手牌、两个巫师学徒的持续减费到 2 为止、隐藏费用保留（幸运币的隐藏费用是 -2，夹到 2；洛欧塞布加 5 之后是 3，不是 7）、伺机待发的一次性减费到 2 为止、自己算费用的无界空宇到 2 为止、锋鳞死了或被沉默就撤、复制一局下限还在。③ 两处又是我写证明时的小错，引擎是对的：锋鳞页的补丁记录我第一次没读到（只读到了目录），写成「20.0.0 加入、没改过」，实际是 27.0.0 加入、27.2.0 修过；期望无界空宇的费用是 100 减 50，漏算了打出锋鳞本身那一次事件（是 49）。联赛 proof 91 → 93 个全过（快照上，HEAD 加这一单元的文件）；工具测试全过（本会话工作树里 67 个）。重量：对手池里没有行为的卡 28 张，能开的牌表 131 副，主版本能开的原型 11 个。

**2026-12-13（夜深）：E19「法力上限设为 20、抉择的英雄技能」加野性之心古夫；没有行为的卡 28 → 27 张**：① **法力上限「设为 N」**（`Actions/Generic.SetMaxMana`）：上限是控制者身上的 `MAXRESOURCES`（New Heights 的先例：每回合开始长水晶、各处获得水晶都以它为顶）；是「设为」，不是「加到」。规则出处（Hearthstone Wiki 的 Wildheart Guff 页和 Mana 页，2026-12-13 下载原页读过；这张卡没有蓝贴）：卡面「Battlecry: Set your maximum Mana to 20. Gain an empty Mana Crystal. Draw a card.」；备注「When played, the maximum mana for the player is increased to 20 instead of 10. This effect remains for the rest of the game even if the player plays another hero card.」；补丁记录「Patch 22.0.0.126807 (2021-11-30): Added.」「Patch 24.2.2.149417 (2022-09-09): Now reads: "Battlecry: Set your maximum Mana to 20. Gain an empty Mana Crystal. Draw a card."」「Patch 30.2.0.205267 (2024-08-20): Fixed a bug where if your max mana was already above 20, Wildheart Guff wouldn't reset it to 20.」；Mana 页「A player's default maximum mana crystals are 10. This can be increased by some cards, e.g. Wildheart Guff and New Heights, after which the same rules apply but for the new maximum mana. The cap for permanent mana crystals is 99.」读法：原来高于新上限的水晶跟着丢掉（页面没有写这种情况）。② **抉择的选项牌由卡自己声明**（`card.ChooseOneOptions`，G 组 ③ 的第一步）：引擎找选项时先看卡上的声明（`Loader/ChooseOneOptions.Resolve`），再看留给上游卡的旧表（17 处 ID 没动，旧表照旧管那些卡，顺序有证明守着）。抉择的英雄技能本身引擎原来就会（技能位列出两个分支，用哪个就结算哪张选项牌）；古夫的技能是联赛里第一张走声明的。③ **野性之心古夫**（`AV_205`，17 个牌表版本，卡在 `Sets/League/AV_205.cs`）：5 费 30 血 5 甲的德鲁伊传说英雄牌；英雄技能「培育」`AV_205p`（2 费，抉择）和两张选项牌进 tokens.txt（山谷植根 `AV_205pb`「抽一张牌。」、冰雪绽放 `AV_205a`「获得一个空的法力水晶。」，都是 2 费法术），联赛卡 644 → 647。proof `card-AV_205`：卡表数值、英雄牌打出后的样子、8 局贪心冒烟打完（被打出 20 次，培育被用了 23 次——贪心策略每次都选「抽一张牌」那一个分支，选哪个是策略和训练的事）。proof `mana-cap`：设为 20、空水晶、抽牌、之后每回合长到 20 为止、高于 20 的被拉回 20、换别的英雄牌还留着、复制一局还在。proof `choose-one-options`：声明被引擎找到、旧表照旧、技能位的两个分支各做什么。④ 这一步没做的（第 9 节）：旧表里的上游卡搬到声明上（G 组 ③ 的范围，动的是上游文件）；「同时选两样」对抉择的英雄技能生不生效没有钉（抉择页没有写英雄技能的情况）。⑤ 写证明时又有三处是我写错期望、引擎是对的：卡面文本里句子中间有换行，我按整句去找；上限拉回 20 颗之后再「获得一个空的水晶」没有位置了（引擎按上限不给）；雷诺打完之后技能位上是当回合的子弹，不是手枪那张牌。联赛 proof 93 → 96 个全过（快照上，HEAD 加这一单元的文件）；工具测试全过（本会话工作树里 67 个）。重量：对手池里没有行为的卡 27 张，能开的牌表 147 副，主版本能开的原型 13 个。

**2026-12-13（夜深，会话结束时的交接）**：① **做完了的，都已推送**：E15 回合开始的选择（感知宝珠 `SCH_259`）`1b4f7bc`；E18 本局计数（无界空宇 `GDB_142`）和 E20 战吼留下的选择 `c8ef115`；E16 反制（剑圣奥卡尼 `TSC_032`、异议 `MAW_006`）`2ebea52`；E17 费用下限（锋鳞 `TTN_924`）`6fa5c66`；E19 法力上限设为 20 和抉择的英雄技能（野性之心古夫 `AV_205`）就在本条所在的提交里。数字：联赛 proof 96 个，联赛卡 647 行，对手池里没有行为的卡 27 张，能开的牌表 147 副，主版本能开的原型 13 个。② **下一步**：剩下的没有行为的卡 27 张，按对手池里的用量（牌表版本数）：凯瑞甘 `SC_004`（英雄牌，14）、孵化池 `SC_000`（场所，9）、寻求指引 `SW_433`（法术，8）、公诉人梅尔特拉尼克斯 `MAW_014`（7），其余在 5 个版本以下：奥尔多侍从 `BT_020`、智慧圣契 `BT_025`、明澈圣契 `GDB_137`、神性圣契 `GDB_138`、斩星巨刃 `GDB_726`、铁匠锤 `DED_527`、脱罪力证 `REV_504`、裂魔者库尔特鲁斯 `AV_204`、混调师 `VAC_523`、光子炮台 `SC_753` 等。各先碰到什么机制，按用量做到它时再查（已经知道的几条在 E 列表和上面「还有几张单卡踩到的缺口」那一句里：交易之后的触发、发现完成后的挂钩、英雄每次只受 1 点伤害的上限）。③ **等负责人定的**：都在第 9 节——E14 雷诺的子弹、E15 感知宝珠、E16 被反制的随从不触发「打出随从」的触发和沉默后的奥卡尼、E17 蓝贴的三类优先级要不要整套做进引擎、E19 的读法和两件没做的、G 组（引擎里点名卡牌 ID 的 1456 处）的范围和顺序、C 列表的几件。④ **工作树里留着别的会话没提交的行**：`sim/league/*`、`tests/league/LeagueReplayProof.cs`、`tests/league-tools/*`、`tools/league/replay_from_log.py`、`replay_store.py`，还有三份文档里它们的行；共享树上 `league-replay` 因此失败，那边提交后就好。我的每次提交里，三份文档都是「HEAD 加自己的改动」生成的 blob，没有带上它们的行。⑤ **接着做的方法**（一张卡一个单元）：下载卡页，补丁记录读到最后一行（那是「最新版本」）；找引擎里现成的汇合点（这几张卡都是加在现成的机制上：费用管理器的上限、进战场前的那一步、控制者身上的标签）；要机制就先做机制（规则出处写在机制的注释里）+ 规则证明，再做卡和 `card-<ID>`，8 局冒烟；全套在快照上跑（`git archive HEAD` 解到容器的 `/cache/snap-<名字>`，自己的文件打包盖上去；`private/snap/changed.txt` 列的是最近一次的清单）；量具、工具测试、`carddb.py stale`；文档按锚点改（`private/docedits*.js`，提交时对 HEAD 的文本再跑一遍生成 blob）；提交、推送；更新记忆。证明里数字从卡表读，不靠记（这一天我在火球术的费用、雷诺技能位这些地方各错过一次）。

**2026-12-13（下午）：卡牌提速，先做了流程这一半——构建搬到容器的 Linux 卷、数字脚本、第 2 节开头的状态表和挂钩点索引（都不改规则）**：起因是负责人问一张卡为什么要 38–52 分钟。实测（一个会话连做雷诺、感知宝珠、无界空宇三张）：每张 111–123 次模型请求、2,180 万到 4,010 万 token，73% 的墙钟时间是模型在生成；模型时间里约 45% 在读引擎代码找挂钩点，约 33% 在写 proof、卡和文档。项目五天的 32.6 亿 token 里 98.6% 是反复重发的上下文。所以先动流程：① `tools/league/container.sh --fast` 把工作树同步进容器的 Linux 卷再跑（挂载盘上空编译 15 秒、改一个卡牌文件重编 24 秒；卷上 4 秒和 14 秒，同步 3 秒）。实测改卡、重编、只跑这张卡的 proof 一轮 20 秒，整套 96 个 proof 28 秒，原来每轮要三次往返。② `--head [--with <文件>]` 量的是已提交的 HEAD：别的会话的半成品让共享树编不过时，不用再手工解包快照（负责人选的这个，不改「直接在 main 上工作」）。③ `tools/league/numbers.py` 一条命令出 proof 数、定义数、工具单测数、卡表指纹检查和量具的三样，不再手抄。④ 本节开头加了 2.1 状态表和 2.2 挂钩点索引：原来每个会话开头要读的第 2 节是 8.2 万字符，现在读这两块；2.2 对付的是那 45%。⑤ 提交标题回到一句话。没做的、等负责人定的在第 9 节。

**2026-12-13（下午）：清理多余的文件和目录（负责人：“删除，多余文件，目录”）**：宿主机上挂载盘时代留下的 `bin`、`obj`、`__pycache__` 和插件的标记文件 `.video_agent/`（已加进 `.gitignore`）；`private/` 里各会话的一次性脚本、日志、旧快照包和已提交文件的备份（留下记录库、研究笔记、方案文件、wiki 页面、ID 审查的原始数据、最新一次量具输出和 `docedits8.js`）；六条批次和重放一线的 worktree 与分支（它们的文件 main 里都在），scratch worktree；Docker 卷 lane1 到 6、fixcards、wtreplay 和卷里五个旧快照目录（卷从 2.07 GB 到 0.65 GB）；仓库里停掉的工作流留下的四份已完工实施计划（`docs/superpowers/plans/`，在历史里）；`CLAUDE.md` 只留导入 `AGENTS.md` 的一行。没动：生成器的半成品（两个 stash、补丁、`tools/league/cardgen/` 的编译产物），等负责人定 C2。

**2026-12-13（傍晚）：类 F 五张、类 A 九张和 E21「牌族」；`--fast` 的同步漏编修好；模拟器的不变量认得了等着选择的死随从；没有行为的卡 27 → 13 张**：① 负责人 2026-12-13 定了剩下的 27 张的顺序 F → A → B → D → E → C，一类一个单元、一次提交，并说「可以多几个卡实现后一起执行修复」，所以这一批十四张先写完、再一起跑。② **类 F（现有效果拼起来的五张）**：智慧圣契 `BT_025`（附魔 `BT_025e` 带 +1/+1 和亡语；「你的手牌」读作被附魔随从的操控者，卡页没有写打在敌方随从上的情况）、跳虫 `SC_010`、潜入 `GDB_902`、大主教奈丽 `GDB_846`（英雄技能「追踪」`GDB_846hp`）、艾瑞达蛮兵 `GDB_320`；各一个 `card-<ID>` proof。③ **类 A（牌族）**：E21，规则、机制和九张卡写在第 8 节的 E 组里；读法、近似和没做的在第 9 节。④ **`--fast` 漏编**（`tools/league/container.sh`）：同步时 `find` 找「比上次同步新的文件」，把上一次编译写出的 `bin/`、`obj/`（那天 124 个文件）也算了进去，一次 `touch` 给它们和改过的源文件同一个时间戳，MSBuild 于是不重编，runner 报 `no league proof is named card-BT_025`（七秒跑完）。现在只给树清单里改过的文件盖时间戳；修好之后同一轮里改过的已有文件都重编了（源文件 09:22:49，引擎 dll 09:22:58，proof dll 09:23:01）。第一次修的时候 `xargs` 把起点接在 `find` 的表达式后面，同步在 `set -euo pipefail` 下停住，调用什么都没打印、退出码却是 0；两件事都记进了 PITFALLS 和 AGENTS.md。⑤ **两处旧的断言是随机结果变了才翻出来的**：`league-facts` 的死骑活池例外原来按 `Class == DEATHKNIGHT` 挑，活池其实收「死骑牌组能放的卡」，多职业的异虫牌（`SC_000`、`SC_010`、`SC_015`，`MULTIPLE_CLASSES` 8453，职业记的是 INVALID）也在里面，改用引擎自己的 `CardClassRules.IsAllowedInDeck`；`league-mage` 的「唤醒填满手牌，都是法师法术」原来按 `Class == MAGE` 判，不认法师、术士双职业的回响 `JAM_031`，改成同一个谓词。⑥ **模拟器的不变量**：法师冒烟局种子 38 停在「player 1 keeps RLK_547 on the board at 0 health」——是冰霜打击（`RLK_025`，法师用棱彩元素从「任意职业的法术」里发现的）打死随从以后先开发现、答完才清场（零售的次序），属于合法的等待；不变量原来只认 `Resolution` 里挂起的效果，不认旧式的选择。改了 `sim/league/Runner.cs` 的 `Invariants`（两种等待都认），加 `runner-invariant` proof（正反两面）。⑦ C2 的生成器 2026-12-13 量过一次，负责人定停着（第 8 节 C 组）。⑧ 下一单元是类 B（英雄牌五张：凯瑞甘、库尔特鲁斯、晨拥、塔维什、布鲁坎），按「一个会话做一组」换新会话做；它们要用的卡页已经下载到不入库的 `private/wiki/b/`（五张英雄牌和它们的技能、衍生牌、六张强化的奥秘、四种元素的祈咒，共 24 页，还没读）。五张的英雄技能和衍生牌都还不在卡表里，约 30 个 ID 要进 `tokens.txt`；凯瑞甘召唤的巢群虫后（`SC_003`）和塔维什的六张强化奥秘各有自己的行为，不是单纯的衍生牌。数字见 2.1。

**2026-12-13（夜）：类 B 英雄牌五张和 E23 到 E25；五个子代理各在一个工作树里并行；没有行为的卡 13 → 8 张**：① **怎么做的**：负责人说过「可以多几个卡实现」之后第一次五个子代理并行。每个子代理一个工作树（`.worktrees/b-<名字>`，不入库，做完就删），共享的文件先放好再开工作树（29 张衍生牌进 `tokens.txt`，`wild.json` 659 → 688 行，`LeagueFactsProof` 的张数），要改已有引擎文件的子代理把 `git diff` 存成补丁、主会话来并。五个都回来了：凯瑞甘 36 分钟 1,190 万 token、晨拥 37 分钟 1,020 万、塔维什 41 分钟 1,650 万、布鲁坎 42 分钟 1,950 万、库尔特鲁斯 67 分钟 1,960 万（它多两个机制，还动了两处已有的引擎文件）。② **凯瑞甘 `SC_004`**（`Sets/League/SC_004.cs`，巢群虫后 `SC_003`、幼虫 `SC_003t`、变形幼虫 `SC_003te`、技能毁灭跳击 `SC_004hp` 在同一个文件）：战吼先召唤两只 2/5 的巢群虫后、再对全部敌人各 3 点（先后出自负责人 2026-12-10 那一局）；巢群虫后在拥有者回合结束给幼虫，幼虫在拥有者回合开始变成随机的异虫随从（池里没有巢群虫后），变形幼虫带着它每回合接着变；毁灭跳击的总伤害 = 3 + 你控制的异虫随从数，再加英雄技能伤害，随机分到所有敌人，每跳 1 点。英雄牌本身（沿用原英雄的生命基线、加 5 甲、装技能、多职业不换职业）引擎原来就会，`card-SC_004` 钉住。③ **E23 荣誉击杀加晨拥 `AV_200`**：判定在伤害结算处（`Model/Entities/Character.cs` 的 `TakeDamage`），卡侧 `card.HonorableKillTask`，规则和出处在 `Actions/HonorableKillRules.cs`；奥术爆裂 `AV_200p2` 荣誉击杀时 +2 伤害，记在技能实体自己的标签上。晨拥的战吼对每个施放过的法术派系各随机重放一个（`LeagueMageCasts`，和星空投影球同一个形状）。`honorable-kill`、`card-AV_200`。④ **塔维什 `AV_113`**（11 张一个文件）：战吼两次发现、选中就施放（`DecisionBattlecryTask` 加 `DiscoverThenContinueTask`），池是六张强化奥秘里还没挂在奥秘区的；技能召唤宠物走 `CompanionRules`；六张强化奥秘各有行为，强化冰霜陷阱同时是卡在这里声明的一个法术反制，所以 `CounterRules` 加了 `First`（几个反制里最早进场的那个），让一份奥秘先知道自己会不会是被取走的那个。`card-AV_113`。⑤ **布鲁坎 `AV_258`**（12 张一个文件）：战吼两步选择，四个祈咒里选两个当场生效（跑英雄技能的任务，不施放法术），然后换成没选的两个之一；四个祈咒和两个总技能每回合切换（E14 的 `SwappingHeroPowerRules.EachTurn`）。`card-AV_258`。⑥ **E24「英雄攻击过几次」、E25 英雄技能的「复原此技能」加库尔特鲁斯 `AV_204`**（4 张一个文件）：计数并进 E18 的 `GameCountersRules`（`HeroAttacks`，记在 `Actions/Attack.cs` 提交攻击的两处）；刷新是 `Actions/HeroPowerRefreshRules.cs`；陨烬之怒的 +2 攻击由陨烬之力 `AV_204e` 在回合结束清掉。`hero-attack-counter`、`hero-power-refresh`、`card-AV_204`。⑦ **主会话审出来的问题**（都写进了 `docs/PITFALLS.md` 和 AGENTS.md）：毁灭跳击的 `$3` 被接到了法术伤害上、每一跳还各加一次英雄技能伤害（重写成先算总量再拆）；规则注释里 36 句英文引文对下载的原页，3 句不精确（省略号、拼接、网页标记）；五个子代理写的中文卡名和「卡表文本」都是自己翻译的（毁灭跳击写成「蹂躏」、陨烬之怒写成「灰羽之怒」、强化写成「改良」、祈咒写成「祈愿」等），全部换成 `cards.zh.json` 的官方文本；幼虫的池只有一张，proof 却把大小和那一张钉死了（改成只断言性质）；`league-versions` 单独跑时注册表没建、一条没查也报通过（先建表、先数张数）；`git apply --stat` 其实什么也没并进来；主树的 `HEAD` 在这个会话干活时被重放一线推进了九个提交，没提交的改动都在，但之前读到的数字都过期了（E22 的编号被它用掉）。牌族那五条的查证写在第 9 节。⑧ **数字**：联赛 proof 115 → 123 个，联赛卡 659 → 688 行，没有行为的卡 13 → 8 张，能开的牌表 157 → 173 副（共 209），主版本能开的原型 15 → 19 个（共 32），工具单测 94 个，`engine-ids` 1455 没动。⑨ 读法和近似在第 9 节「类 B 英雄牌五张」那一条。下一个单元是类 D。

**2026-12-13（夜）：类 D、E、C 八张和 E26 到 E31；八个子代理各在一个工作树里并行；对手池里没有行为的卡 8 → 0 张**：① **怎么做的**：照类 B 的做法，负责人说「D、E、C 全部一起做」之后八张卡八个子代理各一个工作树（`.worktrees/dec-<ID>`，不入库，做完就删），共享的文件先放好（8 张衍生牌进 `tokens.txt`：`MAW_014e2`、`REV_504e`、`DED_527e`、`SW_433t`、`SW_433t2`、`SW_433t3`、`SW_433t3a`、`VAC_523t`；`wild.json` 688 → 696 行）。八个都回来了：治疗石 14 分钟 640 万 token、梅尔特拉尼克斯 27 分钟 1,550 万、脱罪力证 32 分钟 1,320 万、无语的证人 34.5 分钟 1,350 万、混调师 35 分钟 2,680 万、铁匠锤 35.5 分钟 3,180 万、游侠斥候 37 分钟 2,260 万、寻求指引 55 分钟 4,520 万（五个卡牌一个文件；它交完报告以后被等锁的旧通知又叫醒了四次，主会话把它停了）。② **E26 手牌锁加公诉人梅尔特拉尼克斯 `MAW_014`**：附魔牌真·无法使用 `MAW_014e2` 在自己的文件里申报，战吼把它装到对手身上；引擎在三个出牌入口问（`Actions/PlayCard.cs`、`Controller.Options`、`Playable.IsPlayableByPlayer`），被限制的玩家自己的回合结束撤掉。`hand-lock`、`card-MAW_014`。③ **E27 伤害上限加脱罪力证 `REV_504`**：卡侧 `DamageCapRules.Declare(card, n)`，`Character.TakeDamage` 在护甲和受击前的触发之前问一次。引擎原来在 `Actions/CombatRules.cs` 里写死了活化铠甲 `LOE_119` 和博尔夫·碎盾 `AT_124` 两张卡的 ID，这次改成声明；引擎原来让碎盾先接走整击，规则书 DH7 的例子是上限先压、碎盾接走 1 点。`damage-cap`、`card-REV_504`。④ **E28「奥秘不会被揭示」加无语的证人 `MAW_032`**：卡侧 `card.SecretsCantBeRevealed = true`，`Triggers/Trigger.cs` 派发奥秘的触发之前、`CounterRules.First` 两处问；沉默不算（卡表把它标成光环）。`secret-reveal`、`card-MAW_032`。⑤ **E29 配药加混调师 `VAC_523`**：`Actions/PotionCraftRules.cs` 的 `Craft("<药水的 ID>")`，卡扎库斯 1 费的成分池两次选成分，拼出大师特调 `VAC_523t`。`potion-craft`、`card-VAC_523`。⑥ **E30「在你交易此牌后」加铁匠锤 `DED_527`**：卡侧 `card.AfterTradeTask`，`TradeCardTask` 在交易走完之后调（支付、进牌库、抽替代牌、死亡与光环结算之后）。同一批把黑水弯刀 `DED_004`、狗狗饼干 `CORE_DED_009` 的「交易之后」从近似改到这个触发上。`after-trade`、`card-DED_527`。⑦ **E31「在你发现一张牌后」加游侠斥候 `GDB_841`**：`TriggerType.AFTER_DISCOVER`，事件发在 `Actions/DiscoverRealRules.cs` 的 `Completed`，只有带 `DiscoverRealRules.PrepareDiscover` 的发现配方才算（塔维什的两处发现同一次补上）。宝库闯入者 `TLC_483` 原来由引擎扫全场点名，改成卡自己声明。`after-discover`、`card-GDB_841`。还有几处发不出这个事件，见第 9 节。⑧ **治疗石 `GDB_125` 和引擎的一处修正**：「本回合受到的伤害」原来只给当前玩家的英雄清零，英雄在对手回合受到的伤害会留到自己的下个回合里；现在 `Model/Game.cs` 的 `MainEnd` 每个回合结束给双方清零，`card-GDB_125` 钉了跨回合的场景。⑨ **寻求指引 `SW_433`**（五个卡牌一个文件）：三段按打出那一刻的实付费用数，前两段的奖励是「从你的牌库中发现」的复制进手牌；下一段进手牌再打出是近似，见第 9 节。⑩ **主会话审出来的问题**（都写进了 `docs/PITFALLS.md` 和 AGENTS.md）：治疗石和脱罪力证两处，子代理照引擎的旧行为记成了读法，页面上或规则书里写的是相反的，都按出处改了；寻求指引的一句引文把两页的句子拼成了一句（恶魔之种页的和任务线页的），改回任务线页的原句；一个自己起的中文名（`HandLockRules` 的注释里）；`git apply --3way` 遇到一个对不上的文件时把整个补丁的文件一个都没应用，却每个文件都印「Applied」，四个 proof 在主树失败——重新并的时候 `--exclude` 手改过的文件、并完逐个文件看 `git status`；`league-mage` 里一条旧断言写着脱罪力证没有行为。旧批次的 `Hunter.cs` 里有 17 个不是卡表的中文名，留作清理项（第 9 节）。⑪ **数字**：联赛 proof 123 → 137 个，联赛卡 688 → 696 行，对手池里没有行为的卡 8 → 0 张，能开的牌表 173 → 205 副（共 209，剩的 4 副是四个没有成型牌表的原型），主版本能开的原型 19 → 28 个（共 32），工具单测 94 个，`engine-ids` 1455 → 1452（`CombatRules` 两处、`DiscoverRealRules` 一处，都是扫全场找某张卡，改成了声明）。⑫ 读法和近似在第 9 节「类 D、E、C 的八张」那一条。负责人定的顺序（F → A → B → D → E → C）到此做完。

**2026-12-13（深夜）：`Sets/League/` 注释里的中文名统一成卡表的**：负责人定「要统一」。做法：脚本把注释里「中文名（ID）」对 `facts/league/source/cards.zh.json`，86 处不一样（61 个文件），逐处换成官方名；写在 ID 前面的描述性短语（「孵化池的附魔（SC_000te）」「回手的载体（GDB_138e2）」这类）改成「官方名（ID，说明）」；同一张卡段落开头同名的 21 处一起换。校验：改动的行全是注释行（`git diff -U0` 里没有一行不是 `//`），复查 560 处全部一致，139 个 proof 全过。tracker 和 AGENTS.md 里的中文名（埃尔文野猪、荒诞塔姆辛、星际研究者这些）没有跟着改，文档里沿用原来的叫法。**接着把 proof 注释里的也统一了**（同一夜的再一次提交）：`tests/league/` 的 15 个文件 72 处（逐处 10、同一张卡的段落里同名 62），加统一脚本没认出的两种写法 4 处——带引号的「名字」（ID）（`Sets/League/PebblyPage.cs` 的砾岩荷载 `WON_090e`）和 `Sets/DRG/BadLuckAlbatross.cs` 的 1 处。复查：`tests/league/` 302 处、`Sets/League/` 561 处「名字（ID）」和卡表一致（剩下报出来的 7 处是 `TURN_START` 这类标签名，「某某英雄（HERO_07）」这类描述）；`CardSets` 下其余 387 个带中文注释的文件只有 `Sets/DRG` 那 1 处。全是注释行，141 个 proof 全过。

**2026-12-13（深夜）：任务线换段照线上的做法（E32）**：负责人定「要按照真实实现」。一个子代理在工作树里做（`.worktrees/q-questline`，不入库，做完就删；32 分钟 3,000 万 token）。① **做法**：`QuestRewardKind.NextStepIntoPlay`，一段完成后 `QuestRules.Advance` 把完成的收进坟场、`InstallNextStep` 把下一段装进任务位；恶魔之种、寻求指引、一决胜负三条线的中间段改用它，末段的奖励牌照旧进手牌。规则出处是 Questline 页的导语和 Notes、The Demon Seed 页和 Final Showdown 页的 Notes，原句写在 `QuestRules.InstallNextStep` 的注释里。② **审查时改的四处**：子代理把规则出处写成了小写的转述，改回原页原句的引文；它报出一个旧缺口——任务线在位时另一条任务线和普通任务照样能打出——Notes 上有明文，一并修了（`CanInstall`），场景补在 `questline-step`；「换段不产生打出/施放事件」原先是一句没有挂监听器的断言，改成挂两个监听器加一个对照；下一段装不进任务位时原先是打一行日志就丢掉，改成抛错。一决胜负的注释里「汲取动力：费用减少(2)」和卡表不符（卡表是每段（1）），改正。③ **顺带更正**：上一条说「16 处任务奖励一起改」不对，要改的只有三条任务线的八个中间段，其余 13 处是普通任务的奖励牌。④ 子代理还把这两个文件里的两个中文名改成了卡表的（`SW_091t` 是建立连接，`SW_039t` 是汲取动力）——带「」的「名字」（ID）写法逃过了统一的脚本。读法见第 9 节。

**2026-12-13（深夜）：每张写「发现」的卡都发「发现之后」的事件（E31 的缺口）**：负责人定「要按照真实实现」。一个子代理在工作树里做（`.worktrees/d-event`，不入库，做完就删；52 分钟 4,360 万 token），主会话催它收尾时还有 3 个 proof 没复跑；并进主线重编后整套 143 个里 2 个不过，都是测试里手写的监听器还按「选中的那张牌的主人」判己方——引擎已经改成按发现的人判，监听器换成同一个口径就过了（`MechanicProof.DiscoverListener`）。做法、量出来的清单和数字见 E31。审查改的：一个中文名（`JAIL_319` 是万能钥匙）。

**2026-12-14：恩佐斯的召唤发现池的第一类 14 张做完，术士加中立的池从 69 张到 83 张（共 111 张）**：① **怎么量的**：卡表里可收集、5 费及以上、带亡语的随从，重印版并成一张，在引擎进程里用 `sim --cards` 逐张问。术士加中立缺 42 张（37 张连定义行都没有，5 张有行没行为），全职业缺 91 张。② **停放着的生成器**：照它的规则表（补丁里的 `CompiledRules.cs`）逐句比对这些卡面，没有跑生成器本身：今天读得懂 1 张，只差衍生牌行的 6 张，被它自己的断行规则挡住的 3 张，其余是规则表不收的句型。负责人看了定「先仅做第一类，做完提交」，没有用它。③ **做的**：召唤固定衍生牌的 8 张（火刃侍僧 `BAR_072`、龙喉巡天者 `BT_726`、沼泽兽 `REV_012`、火圈鬼母 `DMF_533`、邪鬼皇后 `TOY_914`、石裔干将 `REV_375`、改进型恐惧魔王 `BT_304`、淤泥喷射者 `WON_128`）和 8 张衍生牌；伤害 4 张（强音雷象 `ETC_086`、裂肤石像鬼 `RLK_029`、巨型猫头鹰 `AV_704`、罪奔者 `REV_251`）；回血加复生的卡塔图防御者 `ULD_208`、抽牌的八爪巨怪 `ULD_177`。④ **规则**：14 张卡页都没有备注，卡面就是全部；补丁记录读到最后一行，改过的只有种族标签。亡语在随从移出战场之后结算（Hearthstone Wiki 的 Deathrattle 页，原页读过），引擎的 `Game.GraveYard` 也是先离场再触发，所以满场时它腾出的位置正好给召唤物；召唤物用 `SummonSide.DEATHRATTLE` 落在它死掉的位置（上游 Core2026 的写法），外面包一层「场满就不召唤」的条件，本体活着、场满时被触发不漏 STOP。引文 53 处都对过原页和卡表。⑤ **登记**：12 张带指纹的单卡文件；`ULD_208`、`ULD_177` 的定义在自带文件里、和卡表一致，没有联赛行，登记在 `LeagueCards.cs`。20 个卡牌 ID 进 `tokens.txt`，`wild.json` 696 → 716 行。⑥ **数字**：157 个联赛 proof 全过，是在 `--head --with` 自己的 32 个文件上跑的（共享树里有别的会话的 `sim/league` 半成品）；`engine-ids` 1452 不变；量具三样没变。第一轮 14 个 proof 只有一个期望值算错（八爪巨怪满手牌：手里 8 张时进手 2 张、烧 6 张，不是 1 和 7），改了场景。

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
- **完全可模拟的对战实测（2026-12-13，分支 `exp/exact-matchups`）**：负责人口径是先跑、先看问题，修在 main 上依次做。数字来自 `tools/league/matrix.sh` 的产物和 proof 的输出。
  - **「完全」**：有行为，并且行为里没有 `// 近似` 标记。池里 689 个 ID：662 个有行为，其中 40 个近似，完全的 622 个。205 副牌表共用的 579 张卡里 555 张有行为，33 张近似，完全的 522 张。209 副牌表里 147 副能开，62 副完全，分 7 个原型：野猪术 18、XL HL Igneous Warrior 20、Pirate Warrior 12、XL Deios Druid 8、N'Zoth Rogue 1、Igneous Warrior 2、XL Blood DK 1。
  - **跑法**：牌表用键指（牌表字符串的 sha1 前 12 位，`--list` 列出；36 副没有 `deck_id`，只能用键）。整张矩阵：`bash tools/league/matrix.sh <输出目录> <名字> <份数> -- [--games N --trace-games N …]`，一次容器调用里并行几份，产物是 `<名字>.tsv`（每局一行）、`.summary`、`<名字>-trace/`（每局一个日志）和胜率表（`.winrates.md` 原型对原型，`.winrates.tsv` 每副对每副）。一局：`dotnet run -c Release --project sim/league/LeagueSim.csproj -- --deck <键> --opponent <键> --seed N --first 1|2 --check`。接口见第 6 节。
  - **贪心对贪心的矩阵**（每对 20 局，先手逐局交替，`--check` 开；39,060 局 403 秒，6 个进程；行对列的胜率）：

    | 行对列 | 野猪术 | XL HL Igneous Warrior | Pirate Warrior | XL Deios Druid | Igneous Warrior | N'Zoth Rogue | XL Blood DK |
    |---|---|---|---|---|---|---|---|
    | 野猪术 | 52.8 | 1.4 | 1.4 | 9.8 | 1.8 | 9.1 | 1.2 |
    | XL HL Igneous Warrior | 98.6 | 51.3 | 18.3 | 70.9 | 84.0 | 83.2 | 57.1 |
    | Pirate Warrior | 98.6 | 81.7 | 52.9 | 96.2 | 93.3 | 99.6 | 87.3 |
    | XL Deios Druid | 90.2 | 29.1 | 3.8 | 46.7 | 38.8 | 57.9 | 22.3 |
    | Igneous Warrior | 98.2 | 16.0 | 6.7 | 61.2 | 53.3 | 60.0 | 28.9 |
    | N'Zoth Rogue | 90.9 | 16.8 | 0.4 | 42.1 | 40.0 | 50.0 | 5.9 |
    | XL Blood DK | 98.8 | 42.9 | 12.7 | 77.7 | 71.1 | 94.1 | 63.2 |

  - **没打完的 101 局，按类**（修的次序按这张表；每一行都能用上面「一局」的命令复现）：

    | 类 | 局数 | 在哪 | 复现（牌表键、种子、先手） |
    |---|---|---|---|
    | `RLK_706` 亚历山德罗斯·莫格莱尼：英雄身上已经有一个激活的触发时再挂一个，`already has an activated trigger`（`Sets/League/Deathknight.cs` 里挂触发时没像别的图腾 sigil 那样按已有的触发走附属） | 79 | 带 XL Blood DK 的格子：对 XL HL Igneous Warrior 29、对 XL Deios Druid 21、对野猪术 20 | `cd4e5e7a7d1f` 对 `445bf35513db`，种子 13，先手 1，第 16 回合 |
    | `TRL_309t` 猛虎之灵的虎 0 血留在场上（基础卡 `TRL_309` 和一张 0 费法术；`Card.GetTigerCard` 改的是共享的定义） | 7 | 野猪术对 N'Zoth Rogue | `3c6a5bb337bb` 对 `ce99334d07d1`，种子 19，先手 1 |
    | 打英雄牌被引擎拒绝：`BOT_042` 2 局、`WW_0700` 1 局 | 3 | XL HL Igneous Warrior 对 XL Deios Druid | `de1e639fb8ed` 对 `f3a41b8edb59`，种子 8，先手 2；`7b094ef90c65` 对 `7bac224aac47`，种子 8，先手 2 |
    | `TOY_330` 齐利亚克斯 0 血留在场上（`EDR_238` 之后） | 3 | XL HL Igneous Warrior 内战 2、对 XL Deios Druid 1 | `7b094ef90c65` 对 `d43cc594e29d`，种子 13，先手 1，第 45 回合 |
    | 结束回合时抽牌要开一个带选择的效果，而选择已经挂着：`Cannot start a suspendable effect over an existing choice`（`DiscoverRealRules.TryReplaceNormalDraw`） | 2 | XL HL Igneous Warrior 内战 | `76a94c891d51` 对 `d43cc594e29d`，种子 3，先手 1，第 32 回合 |
    | `DAL_752` 进 `DrawMinionTask` 时越界（`DrawMinionTask.cs:47`） | 2 | 野猪术对 XL Deios Druid | `e652a1b759e5` 对 `a90f56ec5a26`，种子 17，先手 1 |
    | `CAP_405tb1`（卡扎库斯）空引用（`GodfatherKazakus`） | 1 | N'Zoth Rogue 对 XL Deios Druid | `ce99334d07d1` 对 `f3a41b8edb59`，种子 20，先手 2 |
    | 空转：`MINION_ATTACK REV_015 UNG_830` 连着 30 次 | 1 | 野猪术对 N'Zoth Rogue | `8a071d0c9eab` 对 `ce99334d07d1`，种子 9，先手 1 |
    | 空转：`MINION_ATTACK TSC_937t BOT_700` 连着 30 次 | 1 | XL HL Igneous Warrior 内战 | `d43cc594e29d` 对 `46940e7a0879`，种子 8，先手 2 |
    | `Suspended effect decision does not match its frame`（`ResolutionScheduler.ValidateEffects`） | 1 | XL HL Igneous Warrior 内战 | `de1e639fb8ed` 对 `ea1af5292011`，种子 2，先手 2，第 38 回合 |
    | `TRL_306` 0 血留在场上 | 1 | N'Zoth Rogue 对 XL Blood DK | `ce99334d07d1` 对 `445bf35513db`，种子 8，先手 2 |

  - **修的结果（2026-12-13 晚，分支 `exp/exact-matchups`，并回了 main，没有推送）**。并进 main（E21）之后随机池变了，同样的种子打的是别的对局，所以「没再出现」不等于「修了」；下面只把找到了原因、有直接场景证明的算修了。
    - 修了（94 局）：莫格莱尼 79（`d820773`：英雄身上已有触发时挂附属的，`league-deathknight`）；猛虎之灵的虎 7（`585ab19`：虎带着自己的属性值进场，不改共享的定义）；齐利亚克斯 3（`219856f`：默丽莎复活的是墓地里的那一份定义，带着模块，`EffectContext.Summon(Card)`）；`DAL_752` 2（同一个提交：按实体抽，`Generic.DrawFromDeck`）；打出被拒绝 3（`2b53741`：被反制的随从不进战场、也不发「打出之后」的事件，为它验过的触发却留着，下一个同种事件来就触发，不管是谁打的。翻出来的是弗洛普 `BOT_434` 把对手打出的牌当成「自己上一个打出的随从」抄了过去，还归了对手，列得出来、付不了钱。现在反制撤掉那一次验证，手牌里不归自己的牌不列出来，`counter`）。
    - 一起修掉的（1 局）：0 血随从不死。引擎只销毁受过伤的、或被销毁效果点名的随从，改成属性值的 0/0 一直留在场上（`Actions/DeathCreationRules.cs`，规则本的 Rule 4a；`585ab19`）；「空转：`MINION_ATTACK REV_015 UNG_830`」那 1 局和齐利亚克斯那 3 局的 0 血壳都是它。结果错的那一条（操纵打自爆绵羊只有 2 下）：`d8e1878`，`league-boarlock-sword-loop` 通过，出剑的循环转 8 轮。
    - 模拟器（`a47e2a9`）：两边都没有 Choice、却挂着新式决定时先答它；动作被拒绝时写出当时挂着什么（这一批里拒绝的原因查了十轮左右才找到，办法记在 PITFALLS）。
    - 重打：修完之后按原来的 62 副牌表、各对 20 局、同样的种子把整张矩阵重打了一遍，39,060 局，没打完 15 局（0.04%）。原先没打完的 66 组牌表对（1,320 局）全部打完。下面 9 类都在原来打得完的牌表对里，是下一张问题清单，提出来的那一轮没有动（2026-12-13 夜修完，见下面「第二张问题清单的修的结果」）。

    | 类 | 局数 | 复现（牌表键、种子、先手、回合） |
    |---|---|---|
    | 感知宝珠（`SCH_259`）的选择答了以后 `Suspended effect decision does not match its frame`（`ResolutionScheduler.ValidateEffects`，动作是 `CHOOSE - - SCH_259t`）。原来那一局也是它 | 4 | `2c511bc40905` 对 `c3b168896e50`，种子 9，先手 1，第 18 回合 |
    | 打出去的随从 0 血或负血留在场上：`VAC_702t4` 2 局（0 血、-7 血）、`SCH_526` 1 局（-17 血）。原来 `TRL_306` 那一局是同一种 | 3 | `a9a62d97d31a` 对 `af0fca84f792`，种子 10，先手 2，第 38 回合 |
    | `MEND_046t` 打出去时空引用（`Generic.AddEnchantmentBlock`）。三局都是对着 `e267910ad636`、种子 2、先手 2、第 27 回合的同一个动作 | 3 | `76a94c891d51` 对 `e267910ad636`，种子 2，先手 2，第 27 回合 |
    | 结束回合时开着的旧式选择活到了下一回合的抽牌，`Cannot start a suspendable effect over an existing choice`（E22，2026-12-13 夜做了） | 2 | `0b8da07b2a4e` 对 `57f245524cd8`，种子 9，先手 1，第 26 回合 |
    | 同一家的：结束回合时要自动打出一张牌，而一个决定挂着，`Cannot autoplay over a pending decision`（`AutoPlayRules.Play`） | 1 | `e1e9d40e6cf5` 对 `ea687d855b2c`，种子 9，先手 1，第 25 回合 |
    | 空转：`PLAY_CARD TIME_042t` 指着 `SCH_428` 连着 30 次 | 1 | `106834d67c14` 对 `76a94c891d51`，种子 10，先手 2，第 25 回合 |
    | `VAC_528` 打出去时 `Draw source must be in the specified game's source deck`（`Generic.DrawFrom`） | 1 | `e1e9d40e6cf5` 对 `e267910ad636`，种子 5，先手 1，第 36 回合 |

    - 原先各 1 局、重打里没有再出现的两类：卡扎库斯的药水 `CAP_405tb1` 空引用、`TSC_937t` 的攻击什么也不变。没有复现，没有修，不算修了。

  - **第二张问题清单的修的结果（2026-12-13 夜，分支 `exp/exact-matchups`，`aaea0d7`，并回了 main，没有推送）**：上面表里 7 类 15 局都复现了，四个根因；每一个先查了规则上该是怎样，再写直接场景证明。
    - 一个回合的触发批次不等决定（E22；表里第 1、4、5 类，7 局）。回合开始和结束的触发是一个批次，留了决定的触发让后面的等，回合的其余部分也等，答完接着走，批次在下一个决定处再停。出处（社区 Advanced rulebook 的回合结构）、设计和做法写在第 8 节 E22。proof `turn-trigger-batch`：回合开始三种顺序、回合结束四种、挂起时复制一局；把挂起换掉的那次对照里，读到的前五段都不成立，报的就是那三种异常。
    - 从牌库上场的随从没离开牌库（第 2、7 类，4 局）。`SummonTask` 可以把别的区域里的牌直接召上场，这里是 Madam Goya（`CFM_672`）带着布朗尼的旧换牌；引擎的 `Add` 不会把牌从原来的区域摘掉，它就同时在场上和牌库的清单里。之后抽到的是同一个实体，带着它在场上受过的伤：再打出去，`VAC_702t4` 就 0 血、-7 血留在场上，`SCH_526` -17 血（第 2 类）；All You Can Eat 的 `VAC_528` 挑牌库里的牌时它不在牌库（第 7 类）。现在召唤之前先离开原来的区域；模拟器多一条不变量（手牌或牌库的清单里列着不在这里的牌）。proof `league-base-cards`、`runner-invariant`。只报出来、没有改的一条：Madam Goya 还是补丁 28.2.0.190416 之前的文本（引擎基础文件；wiki 写了改文本的原因是「due to causing many bugs」），不在联赛定义里，也不在任何牌表和 E.T.C. 的乐队里，只从随机池里来。
    - 刻在树人身上的法术没有目标（第 3 类，3 局）。Bashana Runetotem 的树人 `MEND_046t` 刻着核心系列的野性印记 `CORE_CS2_009`，双方场上都没有随从时打出，它把法术施放给一个没有给它的目标。Hearthstone Wiki 的 Battlecry 页（Targeting）：「If no suitable target is available, the Battlecry simply will not occur.」。现在只朝着法术认的目标施放，没有就不施放（`Actions/TaughtSpellRules.cs`）。proof `card-MEND_046`。
    - 回手的牌一直出（第 6 类，1 局）。无穷香蕉 `TIME_042t` 每出一次目标都变大一点，空闲保护拦不住它；那一局它不花法力，贪心策略出到模拟器报「同一个动作 30 次」。规则上玩家可以一直出，这是策略的事：贪心策略一回合里一张回手的牌最多出 3 次（`GreedyPolicy.RepeatablePlays`）。proof `league-selfplay`。它不选目标这件事没有动，等负责人定（第 9 节）。
    - 重打：修完之后同样的 62 副牌表、各对 20 局、同样的种子再打一遍，39,060 局全部打完（6 个进程 470 秒，每局 69 毫秒，每一步之后查不变量）。表里 7 组复现的那几局都打完了。原型对原型的胜率表跟上一次只差三个格子的最后一位（Boarlock 对 N'Zoth Rogue 9.2 → 8.9，反过来 90.8 → 91.1，XL HL Igneous Warrior 的内战 51.0 → 50.9）。并进 main（类 B 的那一次提交）之后随机池又变了，同样的种子再打一遍：还是 39,060 局全部打完（512 秒），带类 B 英雄牌的牌表走了别的对局，原型表有十来个格子动了一位小数（N'Zoth Rogue 的内战 65.0 → 75.0 是动得最多的一个）。并进 main（类 D、E、C）之后又打出来 2 类 3 局（下一条），修完再打一遍：39,060 局全部打完（546 秒），原型表跟上一次只差两个格子的最后一位。三张完整的表在 `private/exact-run/m3.winrates.md`、`m4.winrates.md`、`m6.winrates.md`，不入库。
    - 并进 main（类 D、E、C）之后重打出来的两类，2026-12-13 夜也修了（`20695a4`）。① 邪魂狱卒（`CS3_003`，1 局）：亡语「移回弃掉的牌」只看那张牌还在不在对手的墓地。恩佐斯的操纵让活着的狱卒先触发了一次亡语，牌回了手；对手把它打出去，它死了，躺回墓地；狱卒真的死时又把同一个实体移回手牌，带着致命伤，再打出来是 -1 血留在场上。现在弃掉的那张还是「弃掉时的那张」才移回（还在对手的墓地，没有上过场），一张牌只移回一次（`Sets/League/FelsoulJailer.cs`；卡页没有备注，沿用这张卡自己写下的读法）。proof `card-CS3_003`。② 托瓦格尔（`JAIL_852`，2 局，同一个出牌人对两个对手）：「将双方玩家的手牌放在一起洗混」抛空引用。洗手的规则把「身上挂着持续效果」当成「自己带着光环」，去开一张没有光环的牌的光环；那一局里是伯瓦尔·弗塔根（`GVG_063`），它在手里涨的攻击是挂在牌上的持续附魔。同一个文件里西塔尔的互换（`ExchangeHandCards`）早就先问有没有光环，现在照它（`Actions/SwapRules.cs`）。卡页的备注写明洗完各家拿回的张数等于打出这张牌之后手里的张数，引擎本来就是这样。proof `league-base-cards`。

  - **对局打完了、结果不对的一条**：恩佐斯的「操纵」（`BE_017t4`，触发另一个友方随从的亡语两次）打在自爆绵羊上。真实对局（2026-12-11 第 3、1 局的日志）：两次触发先做完，再结算死亡，绵羊被自己第一下炸死，它的亡语是第三下；恩佐斯和 5/5 的恐龙统领各受 6 点，恐龙统领死了。引擎（`Sets/BE/NzothDreamsEnd.cs` 操纵那一支）：两次触发之间就结算了死亡，一共 2 下，恐龙统领剩 1 血。后果：出剑的循环转一轮就断（下一节详述），而这是攻略里这套牌的标准杀法。钉着它的是 `league-boarlock-sword-loop`（当晚修了，`d8e1878`，现在通过）；这条线上其余环节和真实对局一致，钉在 `league-boarlock-line`（通过）：一回合激活两次、每个技能一次、亡语大军拉回的互不相同、召唤、领域、操纵打恐龙统领拉回两个恩佐斯。
  - **负责人的真实赢法**（本地记录库里 14 局野猪术，赢 8 局）：
    - 出剑 1 局：2026-12-08 第 13 局，第 12 回合。绵羊循环转了 8 轮，第十只野猪死掉，装上 15/3 的剑。
    - 恩佐斯循环把场面滚起来、对手投降 5 局：12-11 第 1 局（绵羊循环，第 15 回合）、第 3 局（内战，绵羊循环加操纵恐龙统领，第 11 回合）、第 6 局（操纵恐龙统领拉回两个恩佐斯，召唤发现龙脉混血兽 `CATA_723`，领域加操纵，第 11 回合）、12-09 第 9 局（第 13 回合起）、12-10 第 7 局（第 14 回合起）。
    - 对手提前退 2 局：12-08 第 20 局（第 5 回合）、12-09 第 14 局（第 13 回合，恐龙统领加黑暗契约拉回恩佐斯之后）。
    - 共同点：恩佐斯是弃掉的，不是打出去的（飞翼焊装 3 局、时空利爪的英雄攻击 2 局、维希度斯的窟穴 1 局）；本局只弃恩佐斯这一张随从，所以恐龙统领每死一次必定拉回一个没用过技能的恩佐斯；恐龙统领当回合下、当回合死（黑暗契约 1 费或 `CS3_002`），一共 6 费，循环在第 11 到 15 回合；每个恩佐斯一回合激活两次，一局里激活 2 到 16 次。
    - 绵羊循环每一轮：亡语大军拉回恐龙统领、绵羊、野猪；操纵打绵羊，三下把它们全炸死（野猪的死加一）；恐龙统领的亡语拉回一个新恩佐斯。一个恩佐斯转一轮，野猪加一。
    - 模拟里（贪心的野猪术对乱打的对手，其余 62 副各 30 局，1,860 局，每局留了日志）：输的 1,452 局里 91% 是牌库抽空被疲劳磨死；野猪剑一次没出；恩佐斯从手里打出去 130 局（赢 43）；英雄技能一局只用 2 到 3 次。
  - **和真实天梯比**（HSMonk，钻石到传说，近 7 天；它按职业统计，这里拿对方原型的职业那一格对照）：

    | 原型 | 真实总胜率 | 模拟内战 | 差得最远的格子（模拟 / 真实对那个职业） |
    |---|---|---|---|
    | 野猪术 | 59%（26,026 局） | 52.8 | 对 Pirate Warrior 1.4 / 71；对 XL Deios Druid 9.8 / 59；对 N'Zoth Rogue 9.1 / 54；对 XL Blood DK 1.2 / 68 |
    | XL HL Igneous Warrior | 53% | 51.3 | 对 N'Zoth Rogue 83.2 / 60；对 XL Deios Druid 70.9 / 47；对 Pirate Warrior 18.3 / 55 |
    | Pirate Warrior | 59% | 52.9 | 对 N'Zoth Rogue 99.6 / 59；对 XL Deios Druid 96.2 / 73；对野猪术 98.6 / 48 |
    | XL Deios Druid | 58% | 46.7 | 对 Pirate Warrior 3.8 / 73；对野猪术 90.2 / 58 |
    | Igneous Warrior | 57% | 53.3 | 对 Pirate Warrior 6.7 / 60；对 XL HL Igneous Warrior 16.0 / 60 |
    | N'Zoth Rogue | 57% | 50.0 | 对 Pirate Warrior 0.4 / 55；对 XL Blood DK 5.9 / 74；对野猪术 90.9 / 54 |
    | XL Blood DK | 48%（472 局，样本小） | 63.2 | 对 N'Zoth Rogue 94.1 / 32；对野猪术 98.8 / 45 |

    镜子那一格和真实总胜率对得上是巧合（只有 XL Deios Druid 差 11 个点）。其余格子差 50 个点上下：六个原型里四个是组合牌（野猪术、N'Zoth Rogue、XL Deios Druid 是 OTK，Igneous Warrior 叠甲），贪心不攒组件，两边都打不出自己的牌。
  - **攻略的出处和能用的部分**：HSMonk 每个原型一页（`https://hsmonk.com/meta/wild/<原型 slug>`），有换牌后留在手里的胜率、留牌率和对各职业的胜率，是上面那张表的来源；野猪术留牌率最高的是自爆绵羊 91%、艾尔文野猪 90%、腐心树妖 87%、液力压裂 86%、咒怨之墓 85%、恩佐斯 79%，扔掉的是末日仪式 14%、芬利 13%、时空利爪 14%、黑暗契约 17%、锅炉燃料 20%。旅法师营地「无伤过补丁！补丁后最强——狂野30猪刀术」（2026-11-01，`iyingdi.com/tz/post/5812552`）的原话和负责人的赢法一致：「注意只能弃恩佐斯，除此以外的随从别被弃了」「核心恩佐斯直接丢掉」「打战士快攻留机械绵羊」「就是小吃手速」。HearthPwn 和 NGA 对直接的抓取回 403，Reddit 这台机器连不上，没读到正文；Rock Paper Shotgun 的 N'Zoth Rogue 攻略是 2017 年的，不看。
  - **对训练的含义**：
    1. 先修引擎再自对弈。上面那一条算错的直接砍掉这副牌的标准杀法，没修之前网络学到的是「循环不存在」；清单第 1 条让 XL Blood DK 一整行没有结果。
    2. 贪心不能当对手，也不能当冷启动的老师。训练前每个原型要有会攒组件的策略，或者至少给贪心换上攻略的留牌表。
    3. 赢法不止一种（出剑、滚场面、发现亡语）正是只用胜负做奖励的理由；野猪死了几只、恩佐斯回来了没有适合做辅助预测头，不适合做成中间奖励。
    4. 循环一回合要做十几个动作，模拟器没有时钟；军师给建议时要限制一回合的建议步数，不然真实对局里烧绳打不完。
    5. 六个对手原型也要各做一条主线的直接场景证明，做法同 `league-boarlock-line`。
- **野猪术军师的第一代（2026-12-14，训练流水线跑了一遍）**。流程是「老师打 → 每个决定记成样本 → 训练器学 → 导出 ONNX → 网络在模拟器里打」，接口见第 6 节；样本、模型和每局的记录都在本机的 `private/train-run/`（不入库）。数字全部来自那几次运行。
  - **老师（线策略 `line-boarlock`）对贪心**：野猪术（`db69f7397791`）对 205 副牌表各 20 局，种子 1 到 20、先后手逐局交替，4,100 局打完 4,097 局，**38.0%**。贪心拿同一副牌是 0.8% 到 9.6%（第 3 节「完全可模拟的对战实测」）。这不是卡组强度：对手是贪心，四个组合技原型在贪心手里攒不出组件。
    | 原型 | 局数 | 老师 | 第一代（带护栏） |
    |---|---|---|---|
    | XL HL Igneous Warrior | 520 | 26% | 25% |
    | Shadow Priest | 500 | 35% | 33% |
    | Miracle Rogue | 440 | 57% | 49% |
    | Boarlock（别的野猪术牌表，贪心） | 360 | 67% | 62% |
    | XL Highlander Warlock | 320 | 17% | 16% |
    | Pirate Warrior | 280 | 11% | 8% |
    | N'Zoth Rogue | 200 | 42% | 35% |
    | XL Highlander Druid | 180 | 34% | 25% |
    | XL Deios Druid | 160 | 38% | 36% |
    | Big Questline Priest | 160 | 37% | 26% |
    | Igneous Warrior | 120 | 33% | 31% |
    | Lynessa Libram Paladin | 100 | 55% | 46% |
    | Clone Mech Paladin | 100 | 31% | 32% |
    | Token DH | 100 | 42% | 44% |
    | Thief Priest | 80 | 42% | 46% |
    | Miracle Druid | 60 | 80% | 80% |
    | Illusionist Rogue | 60 | 60% | 58% |
    | XL HL Exodia Mage | 60 | 25% | 18% |
    | Highlander DH | 60 | 32% | 22% |
    | XL Seedlock | 40 | 65% | 60% |
    | XL Highlander Hunter | 40 | 30% | 25% |
    | XL HL Shudder Shaman | 40 | 30% | 25% |
    | XL HL Lpg Mage | 20 | 40% | 35% |
    | XL Highlander DH | 20 | 40% | 40% |
    | XL HL Blood DK | 20 | 25% | 20% |
    | XL HL Rainbow DK | 20 | 20% | 20% |
    | Hostage Mage | 20 | 25% | 35% |
    | XL Blood DK | 20 | 30% | 40% |
    | **全部** | 4,100 | **38.0%** | **34.4%** |
  - **老师的线走到哪一步**（它自己的一号位 4,475 局）：恩佐斯上过场 64%，出过剑 14%（出过剑的局 81% 赢，没出剑的 26%）；第一次激活在第 12 回合上下，每局激活 9.9 次。
  - **样本**：A 是老师打的，种子 1001 到 1025、每副牌表 25 局，5,125 局、331,825 个决定；B 是双方都记的（对手的动作由贪心标答案），种子 5001 起、每副 5 局，1,025 局、107,751 个决定。25 个种子只有 25 种自己的洗牌，每一种对 205 个对手各打一遍，所以「每第 5 局留出」其实只留了 5 种洗牌：留出的局出剑 5%，其余的局 17%。按局留出的线统计不能当代表，下面的线统计都按全部的局算。
  - **第一代 v1**（只学 A）：两层的小 Transformer，837,827 个参数；GPU 上一轮 75 秒，12 轮 15 分钟。留出的 1,030 局、67,832 个带答案的决定上，和老师**吻合 92.0%**，换牌整手留对 100%；分阶段：线以外的出牌 88.4%（35,210 个）、弃牌 98.6%、送墓 95.5%、起手 93.8%、循环 95.8%。价值头的 Brier 0.267，比恒猜一个数（0.23）还差，不能用。
  - **对拍**（`parity`）：模拟器的 ONNX Runtime 和 torch 在 49 个真实的决定上，动作的分数最多差 8×10⁻⁶，胜率 5×10⁻⁷，换牌 5×10⁻⁶；Python 的 onnxruntime 对 torch 8×10⁻⁶。
  - **v1 自己打**（同样的种子 1 到 20，老师在旁边标答案）：不加护栏的时候，4,100 局里 401 局（9.8%）一个回合超过 300 个动作没打完，最后一步都是激活恩佐斯或者在它的选择里挑；打完的局 34.0%。原因见下面「没过的线」的第 2 条。加了护栏（一个回合里同一种动作至多 24 次，`NeuralPolicy.RepeatLimit`）以后：4,100 局打完 4,098 局（2 局没打完，在问题清单里），**34.4%**，比老师低 3.6 个点。它自己打的局里和老师在线吻合 89.1%：循环 87.2%、线以外的出牌 90.2%、弃牌 99.6%、送墓 94.5%、起手 92.8%。线统计（一号位 3,580 局）：恩佐斯上过场 63%，出过剑 24%（比老师高），每局激活 14.2 次（老师 9.9）。
  - **两个座位一起学的对照 v2**（A 加 B，对手的动作也学）：留出的局上吻合 92.4%（v1 是 92.0%）：线以外的出牌 89.1%、弃牌 99.3%、送墓 97.1%、起手 93.0%、循环 95.9%，Brier 0.259。自己打（同样的种子，带护栏）：**35.2%**，4,100 局打完 4,097 局；和老师在线吻合 91.0%（循环 89.7%、线以外的出牌 91.7%、弃牌 99.0%、送墓 96.0%、起手 93.6%），Brier 0.260；退回贪心的决定 2.7%，护栏起作用的约 1%；恩佐斯上过场 64%，出过剑 25%，每局激活 15.3 次。比 v1 高 0.8 个点，在噪声范围里。对手的动作是贪心标的，所以这里的「一起学」只是多了 10 万个带答案的决定，对手并没有变强；真正的「一起成长」是第二段的事（第 9 节 2026-12-14 的第 1 条）。
  - **加一轮「网络自己打、老师在旁边标答案」（v3，A 加 v1 带护栏自己打的 4,120 局）**：只训了 4 轮。留出的局上吻合 91.8%（v1 是 92.0%），Brier 0.225；自己打（同样的种子）**36.0%**，4,100 局全部打完（3 局平局）；和老师在线吻合 94.1%（循环 96.8%、线以外的出牌 91.8%、弃牌 99.6%、送墓 94.2%、起手 94.4%），Brier 0.164；每局激活 9.9 次（和老师一样多了，v1 是 14.2 次），护栏起作用的决定从每份 500 到 600 个降到 22 到 48 个。这一轮是对的：它学到了老师多的一部分「该停了」，三个模型里最好，离老师还差 2 个点。
  - **三个模型放在一起**（同样的种子 1 到 20，都带护栏）：v1 34.4%、v2 35.2%、v3 36.0%，老师 38.0%。
  - **赢法和输法**（负责人 2026-12-14：“要记录赢法，输法”；`tools/train_league.py winloss`，一局按「出过剑、恩佐斯上过场、恩佐斯弃掉了」归成一类）。老师自己 5,150 局：赢 34%（靠剑 11%、靠恩佐斯站场没出剑 19%、恩佐斯没出来就赢了 3%），输在恩佐斯还没弃掉就死了 12%、弃了但恩佐斯没上场 26%、恩佐斯在场没出剑 26%、出了剑还输 2%。v3 的 4,120 局：赢 36%（靠剑 20%、靠恩佐斯站场 13%、没出来就赢了 3%），输在没弃就死 12%、没上场 26%、在场没出剑 24%、出了剑还输 2%。按原型（老师；v3 的整张表在本机 `private/train-run/winloss-v3.txt`）：
    | 原型 | 局数 | 赢 | 靠剑 | 靠恩佐斯站场 | 没出恩佐斯就赢 | 输：没弃就死 | 输：弃了没上场 | 输：在场没出剑 | 输：出了剑还输 |
    |---|---|---|---|---|---|---|---|---|---|
    | Pirate Warrior | 350 | 15% | 8% | 7% | 0% | 38% | 32% | 13% | 1% |
    | XL HL Igneous Warrior | 650 | 19% | 10% | 9% | 0% | 8% | 18% | 50% | 4% |
    | Igneous Warrior | 150 | 25% | 15% | 9% | 0% | 2% | 21% | 44% | 8% |
    | Shadow Priest | 625 | 28% | 7% | 15% | 6% | 27% | 37% | 8% | 0% |
    | Token DH | 125 | 41% | 15% | 24% | 2% | 3% | 23% | 31% | 2% |
    | Highlander DH | 75 | 23% | 5% | 17% | 0% | 25% | 32% | 20% | 0% |
    | XL Highlander Warlock | 400 | 20% | 10% | 10% | 0% | 17% | 28% | 34% | 1% |
    | Big Questline Priest | 200 | 26% | 8% | 18% | 0% | 6% | 31% | 35% | 2% |
    | XL HL Exodia Mage | 75 | 23% | 15% | 8% | 0% | 7% | 19% | 49% | 3% |
    | XL HL Shudder Shaman | 50 | 24% | 10% | 14% | 0% | 8% | 22% | 42% | 4% |
    | XL HL Rainbow DK | 25 | 8% | 4% | 4% | 0% | 8% | 44% | 32% | 8% |
    | Hostage Mage | 25 | 16% | 12% | 4% | 0% | 0% | 32% | 44% | 8% |
    | XL HL Lpg Mage | 25 | 28% | 16% | 12% | 0% | 8% | 32% | 32% | 0% |
    | XL Highlander Hunter | 50 | 26% | 8% | 18% | 0% | 16% | 20% | 28% | 10% |
    | XL HL Blood DK | 25 | 32% | 12% | 20% | 0% | 16% | 28% | 24% | 0% |
    | XL Blood DK | 25 | 28% | 12% | 16% | 0% | 16% | 32% | 24% | 0% |
    | XL Highlander DH | 25 | 12% | 4% | 8% | 0% | 12% | 28% | 44% | 4% |
    | XL Highlander Druid | 225 | 23% | 12% | 11% | 0% | 6% | 32% | 34% | 5% |
    | Thief Priest | 100 | 27% | 17% | 10% | 0% | 5% | 30% | 34% | 4% |
    | Clone Mech Paladin | 125 | 26% | 8% | 18% | 0% | 22% | 33% | 19% | 1% |
    | Lynessa Libram Paladin | 125 | 35% | 10% | 25% | 0% | 10% | 29% | 25% | 1% |
    | N'Zoth Rogue | 250 | 33% | 11% | 21% | 1% | 8% | 32% | 25% | 1% |
    | XL Deios Druid | 200 | 46% | 16% | 28% | 2% | 4% | 18% | 28% | 6% |
    | XL Seedlock | 50 | 48% | 8% | 38% | 2% | 16% | 16% | 18% | 2% |
    | Miracle Rogue | 550 | 55% | 11% | 34% | 10% | 4% | 21% | 17% | 3% |
    | Illusionist Rogue | 75 | 61% | 15% | 40% | 7% | 0% | 15% | 23% | 1% |
    | Miracle Druid | 75 | 68% | 19% | 39% | 11% | 0% | 17% | 12% | 1% |
    | Boarlock（内战，对面贪心） | 475 | 67% | 17% | 39% | 12% | 3% | 13% | 16% | 1% |
    | **全部** | 5,150 | 34% | 11% | 19% | 3% | 12% | 26% | 26% | 2% |
    读法（和负责人同一天的规则对得上）：对快攻（海盗战 15%、两个 Igneous Warrior 19% 和 25%、暗影牧 28%），输的局里一大半死在恩佐斯上场之前（海盗战 70%），整套组合等不起；对组合技（奇迹贼 55%、幻象贼 61%、奇迹德 68%、种子术 48%、德鲁伊 46%），赢得最多的是「恩佐斯站场、没出剑」；对慢速控制（XL 的那一排 20% 上下、任务线牧师 26%、流放法师 23%），最多的输法是「恩佐斯在场、没出剑」（50% 上下），循环被打断或者转不完。老师现在对所有对手是同一套打法。
  - **先后手和单卡的权重**（负责人同日：“某些卡，打某些对局特别好用，先后手区别也很大，这些都是权重”）。老师自己的 5,146 局打完的对局，按对手的三个类型分（类型是我的草案，见第 9 节）：
    | | 先手 | 后手 | 差 |
    |---|---|---|---|
    | 快攻 | 20%（1,001 局） | 27%（972 局） | −7 |
    | 控制和慢速 | 23%（728 局） | 25%（671 局） | −2 |
    | 组合技 | 49%（676 局） | 47%（623 局） | +2 |
    | 全部 | 32%（2,650 局） | 35%（2,496 局） | −3 |
    野猪术在后手反而略好（有硬币），对快攻后手好 7 个点。单个原型上差别大的：XL Deios Druid 先手 38%、后手 53%；Igneous Warrior 18% 对 32%；XL HL Igneous Warrior 14% 对 25%；暗影牧 24% 对 32%；海盗战反过来，先手 18%、后手 12%；恩佐斯贼 37% 对 29%。
    单卡（「这局打过这张牌」的局对比没打过的局，只看打过至少 20 局、没打过也至少 20 局的；这只是相伴关系，不是因果：一张牌只在线走顺的对局里才轮得到打）：
    | 牌 | 快攻：打过 对 没打 | 控制和慢速 | 组合技 |
    |---|---|---|---|
    | 黑暗契约 `LOOT_017` | 33% 对 6% | 30% 对 10% | 50% 对 40% |
    | 残暴的恐龙统领 `UNG_830` | 34% 对 5% | 31% 对 5% | 53% 对 20% |
    | 末日仪式 `Story_09_RitualofDoom` | 25% 对 14% | 25% 对 15% | 局数不够 |
    | 咒怨之墓 `TLC_451` | 24% 对 14% | 25% 对 15% | 局数不够 |
    | 飞翼焊装 `TTN_463` | 28% 对 12% | 25% 对 22% | 47% 对 49% |
    | 亵渎 `ICC_041` | 26% 对 20% | 24% 对 25% | 44% 对 56% |
    | 时空之爪 `END_016` | 26% 对 20% | 24% 对 24% | 45% 对 51% |
    | 维希度斯的窟穴 `WON_103` | 17% 对 30% | 17% 对 32% | 41% 对 57% |
    | 海中向导芬利爵士 `TSC_908` | 22% 对 24% | 19% 对 30% | 37% 对 60% |
    | 古尔丹之手 `BT_300` | 23% 对 24% | 23% 对 26% | 42% 对 60% |
    | 魔眼秘术师 `CATA_490` | 23% 对 25% | 21% 对 39% | 43% 对 67% |
    | 强力裁决 `CAP_404` | 25% 对 22% | 22% 对 27% | 44% 对 51% |
    | 多米诺效应 `MIS_027` | 25% 对 20% | 23% 对 28% | 44% 对 57% |
    | 液力压裂 `WW_092`、锅炉燃料 `WW_441` | 差不多 | 差不多 | 差不多 |
    读法：杀恐龙统领的（黑暗契约）、起手的组件和两张清场过牌（末日仪式、咒怨之墓、飞翼焊装）在快攻对局里和赢相伴最强；窟穴、芬利、古尔丹之手、魔眼秘术师这些慢牌，打过的局反而输得多，对组合技最明显（芬利 37% 对 60%）。要变成真正的权重得靠反事实（搜索或者强化学习里的「这张牌这回合出不出」），现在的相伴关系只能当线索。整张表在本机 `private/train-run/weights-teacher.txt`。
  - **没过的线**（线是我自己定的，如实对）：① 按阶段吻合 90%：循环、弃牌、送墓、起手过了，线以外的出牌 88.4% 没过（那一段的答案是贪心的选择，同一种局面里有好几个一样好的动作）；② Brier 0.20 以内：没过；③ 局都打得完：加护栏以后过了；④ 胜率不比老师低：没过，低 3.6 个点。
  - **为什么空转**：老师靠「这一回合转了几轮」的计数决定停不停（野猪没死过只转两轮，死了就转 30 轮），这个数不在编码里。同一种局面老师既标过「转」也标过「停」，网络只能学多数的那个，就一直转。护栏挡住了空转，但没有让网络学会该停：它比老师转得多（每局 14.2 次对 9.9 次），出剑多、赢少。
  - **问题清单（2026-12-14 午后只标注；当晚负责人说先修，四条都修了，结果见表下）**：
    | # | 卡组（原型、牌表） | 类型 | 卡牌 | 现象 | 证据 |
    |---|---|---|---|---|---|
    | 1 | Big Questline Priest 四副：`b713fa65f203`（带 Elder Word: Foresight 和 Potion of Madness）、`030dc7aa02ba`（带 Potion of Madness）、`26b63bb1ac8a`（带 Potion of Madness 和 Shadow Word: Devour）、`3799c4485426` | 引擎异常 | 对方打出的随从：档案员艾丽西娜（`DAL_736`）、癫狂公爵西塔尔（`REV_238`）、惬意的沃金（`VAC_957`，目标艾尔文野猪 `SW_075`）、虚灵大盗拉法姆（`LOE_092`）。前几步里还有送葬者安德提卡（`TRL_537`）、海盗帕奇斯（`CFM_637`），以及在感知宝珠（`SCH_259`）的选择里选新的命运（`SCH_259t`） | `InvalidOperationException: Cannot start a suspendable effect over an existing choice.`，栈是 `SuspendableTask.Process`，从 `FinishMinionPlay` 进来：牧师打出带选择的随从时，上一个选择还挂着 | 四次运行里 6 局（老师种子 11、7、20；采样种子 1024；第一代种子 11；v2 种子 11 两副）。本机 `private/train-run/t2-trace/` |
    | 2 | Miracle Druid with Funnel Cake `32b40a812217` | 引擎状态不对 | 活体法力（`UNG_111`）和它的法力树人（`UNG_111t1`） | 德鲁伊的法力水晶都变成了树人以后，它回合开始时剩余法力是 −1（上限 1）：`InvalidOperationException: after step 69: player 2 has -1 mana left` | 1 局（种子 1016）。本机 `private/train-run/trace-negmana/` |
    | 3 | N'Zoth Rogue 两副：`55c6a10a54a0`、`729889751766` | 引擎列出了一个什么也没改变的攻击 | 假面狂欢者（`REV_015`）打残暴的恐龙统领（`UNG_830`） | `the same action 30 times in a row: 2 MINION_ATTACK REV_015 UNG_830`。按 AGENTS.md 的规则这是卡的问题，要在 `Sets/League/` 里修并用直接场景钉住 | 2 局（第一代种子 17，v2 种子 14）。本机 `private/train-run/net-v1g/`、`net-v2/` |
    | 4 | （工具，不是卡组）`sim/league/DeckScripting.cs` 的 `FillerCandidates` | 工具 | 火元素（`CS2_042`） | 注释说是「白板」填充随从，清单里却有带指向战吼的火元素。低优先级 | 代码 |
    **修的结果（2026-12-14 晚，提交 `1407e13`，在本地 `main` 上、没有推送；全长的那一份在 `docs/PITFALLS.md` 的「Fixing the first generation's problem list」）**：
    1. 大任务线牧师的 6 局：是引擎的错，不是那四张随从的。决策战吼和法术的收尾本来就等选择答完再跑；普通战吼（沃金用 `LeagueChoices.PickExisting` 开出的选择）没有这道闸，选择还挂着，打出后的触发里任务线一段凑满的进度配方（一个要开发现的 `SuspendableTask`）就跟着跑，撞上挂着的选择。现在普通战吼的收尾同样押到答案之后（`Actions/PlayTailRules.cs`）。种子 7 那局重打能打完（25 回合）。proof `play-tail-choice`。
    2. 奇迹德的 1 局：活体法力拆水晶时已用的法力 `+= amount`（负数）没有底，6 水晶本回合花 5、拆 6 颗记成 −1，凭空多出 1 点法力，下一回合开始报 −1。底改成 0（`Generic.ChangeManaCrystal`）。wiki 的 Living Mana 页（2026-12-14 下载原页读过）：只动永久水晶，没有「回合结束时树人死去」一条，树人留着是对的。种子 1016 带 `--check` 重打能打完。proof `living-mana`。
    3. 恩佐斯贼的 2 局：**不是引擎的错**。假面狂欢者的亡语从牌库的随从里复制；那两局里盗贼牌库剩下的随从只有假面狂欢者，复制出来的还是它（2/2、突袭）；野猪术这局弃掉的随从只有恐龙统领，统领的亡语每次都把它召回。贪心策略让狂欢者一直撞统领：三步一循环，统领还是满血。卡页补丁记录（26.4.0.175913）写明亡语排除的只是死去的那一个实体（“not this minion”），引擎的读法是对的；该停手的是策略。贪心策略加了循环保护，两局重打都能打完（种子 17：21 回合 111 个动作；种子 14：21 回合 114 个动作），都带逐步不变量检查。proof `league-selfplay` 的「双方都在再生」场景。
    4. 填充随从清单去掉了火元素，条件里加上「没有文本、没有 PowerTask」。
    连带修掉的三处：`container.sh` 的 `--head --with` 清单去重（重复的那一份被当成「没了」从卷上删掉）；记录器把「压裂没选中而被销毁的小鬼」记成从牌库顶抽的牌，现在标 `bottom`（`league-replay` 加了直接场景）；`league-replay` 的两项「接着比」检查原来写死成「步数减一都干净」，改成按重演器自己的账对（每一步要么干净、要么报了一行、要么换随机数流重做过），挑出来换成未知卡的那一步也改成不抽牌的。
    没有做的：第一代的胜率表没有重打；贪心的对局因为循环保护变了（`league-replay` 录的 5 局步数都变了、2 局赢家变了），循环保护在普通对局里多久触发一次没有量；「接着比」模式跳过一张抽牌的卡之后手牌补不回来（33 行连锁），等负责人定。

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
- **编译器要用到的（2026-12-12 读代码查明，做第 8 节 C2 时不用再找）**：
  - 命名空间：`EntityType` 在 `SabberStoneCore.Tasks.SimpleTasks`；`ComplexTask.Create(params ISimpleTask[])` 在 `SabberStoneCore.Tasks`；`Power`、`Enchant` 在 `SabberStoneCore.Enchants`；`Zone` 枚举在 `SabberStoneCore.Model.Zones`；`GameTag`、`PlayReq` 在 `SabberStoneCore.Enums`。引擎工程没有开 ImplicitUsings，警告当错误。
  - 构造：`DamageTask(int amount, EntityType entityType, bool spellDmg = false)`、`HealTask(int amount, EntityType entityType)`、`DrawTask(int count)`、`ArmorTask(int amount, bool opponent = false)`、`DestroyTask(EntityType entityType, bool forcedDeathPhase = false)`、`SilenceTask(EntityType type)`、`SetGameTagTask(GameTag tag, int amount, EntityType entityType)`。冻结没有专门的类，写 `new SetGameTagTask(GameTag.FROZEN, 1, EntityType.X)`。过载不用写：`Actions/Generic.cs` 的 `OverloadBlock` 在打出时按卡上的 `OVERLOAD` 标签自动加。
  - `EntityType`：`TARGET`、`HERO`（自己的英雄）、`OP_HERO`、`HEROES`、`MINIONS`（自己的随从）、`MINIONS_NOSOURCE`、`FRIENDS`（自己的角色）、`OP_MINIONS`、`ENEMIES`（对方的全部角色，含英雄）、`ALL`、`ALL_NOSOURCE`、`ALLMINIONS`、`ALLMINIONS_NOSOURCE`。没有 `FRIENDLY_MINIONS`。
  - 出牌要求的惯例（`Sets/League`、`Sets/CORE` 里数过）：任意目标只要 `REQ_TARGET_TO_PLAY`；限随从加 `REQ_MINION_TARGET`；限敌方加 `REQ_ENEMY_TARGET`；限友方加 `REQ_FRIENDLY_TARGET`。`hearthstone` 包里的卡牌定义没有官方的目标要求，目标表只能手写。
  - 关键字的标签由生成器从卡表的 `mechanics` 写进定义行，只有关键字的卡只要标“已实现”。引擎的 `GameTag` 枚举里没有 `ELUSIVE` 这个名字，它是 `(GameTag)1211`。`Card.Text` 在文本带 `$` 时后面会多一个 `" @spelldmg"`，读文本前去掉；文本里 `$` 后的数受法术伤害加成影响，`#` 后的不受。`Loader/CardContainer.cs` 里没有 `Power` 的卡也算已实现。
  - 登记：`EffectModules.ApplyLeague` 里的 `Register` / `RegisterId`。问“有没有行为”用 `EffectModules.ByDbfId.ContainsKey(card.AssetId)` 和 `EffectModules.LeagueByCardId.Contains(id)`；这两个属性会先等注册表建完，登记进行中不能调；登记进行中用不查注册表的 `HasModule` / `HasLeagueId` / `HasLeagueModule`（2026-12-12 已加）。单卡文件（`[LeagueCard]`）登记过的卡和它们写成时对照的指纹在 `EffectModules.LeagueVersions`。校正卡（在 `wild-patch.json` 里的）的行为必须配在校正版上（`RegisterId`），配在注册表那张上联赛里走不到。
  - 版本指纹只有带定义行的卡才有（`wild.json`、`wild-patch.json` 每行的 `fp`），所以编译器能处理的是联赛定义里的卡；给了范围外的卡牌 ID 就报“先加进对手池或 `facts/league/tokens.txt`，再跑 `python tools/gen_league_facts.py`”。
  - proof 的帮助函数都在 `tests/league/LeagueCardsProof.cs`：`NewGame(league, params hand)`、`SetHand`、`PutOnTop`、`Summon(Game 或 Controller, id)`、`Play(Game, id, target = -1)`。弄死随从：`m.Destroy(); game.DeathProcessingAndAuraUpdate();`，之后 `m.Zone.Type == Zone.GRAVEYARD`。直接造成伤害：`hero.TakeDamage(source, n)`，来源不能是 null（`CombatRules.Outgoing` 要读来源）；护甲同理（`ArmorTask` 没有来源就什么都不做）；用 `MechanicProof.Damage`、`MechanicProof.Armor`。当靶子的经典白板：`CS2_179`（3/5 嘲讽）、`CS2_200`（6/7）、`CS2_172`、`CS2_182`、`CS2_120`（2/3，是野兽 River Crocolisk，不是 Frostwolf Grunt）。用哪张当靶子之前照卡表核一遍名字、费用、种族。运行器在 `tests/league/GroupProofs.cs`，一个失败不停、一次报全（2026-12-12 改，以前停在第一个失败上）。
  - 新写的卡一张一个文件（2026-12-12 起）：`Sets/League/<ID>.cs`，类名照卡名；`[LeagueCard("ID", dbfId, Version = "<fp>", Corrected = …)]` 挂在 `static void Configure(Card)` 上（挂在方法上，不在类上），proof 是 `tests/league/Cards/<ID>.cs`（`[GroupProof("card-<ID>")]`）。`Version` 是定义行的 `fp`。校正卡（在 `wild-patch.json` 里的）必须写 `Corrected = true`，行为配在校正版上。已经在 `LeagueCards.cs` 里的卡先不动，等 C3 拆。
  - 法术迸发：`Power.Trigger = SpellburstRules.Trigger(task)`（`Actions/SpellburstRules.cs`，规则和它们落在引擎哪一处写在文件说明里）。相关的引擎事实：`AFTER_CAST` 事件只在 `Actions/PlayCard.cs` 的 `PlaySpell` 里发出（从手里打出的法术），效果施放（`Actions/CastSpell.cs`）没有这个事件；监听者在法术序列开始时校验（`Trigger.ValidateTriggers`），法术的任务和死亡结算都完了才发（`FinishSpellPlay`）；随从进墓地时它的触发跟着摘掉（`BoardZone`），被沉默也摘（`Minion.Silence`）。随从自带法术伤害的写法是 `Enchant = new Enchant(new Effect(GameTag.SPELLPOWER, EffectOperator.ADD, 1))`（`AdaptiveEffect` 的第三个参数要 `Func<Playable, int>`）。按条件抽牌用 `EffectContext.Task(ctx => { ctx.DrawWhere(p => …); return TaskState.COMPLETE; })`，没有符合的不抽、不吃疲劳，抽到的是牌库里随机一张符合的。
  - 定义行里的标签是数字，按名字读，不要按位置数：`HEALTH` 是 45、`ATK` 是 47、`COST` 是 48、`CARDRACE` 是 200、`CARDTYPE` 是 202、`RARITY` 是 203、法术迸发是 1427。数值用 `card.Cost`、`card[GameTag.ATK]`、`card[GameTag.HEALTH]` 读。
  - proof 里要对手出牌、指定谁结束回合，或者从效果施放一个法术：写法在 `tests/league/SpellburstProof.cs`（`Play(Controller, id, target)`、`EndTurn(Controller)`、`Generic.CastSpell.Invoke(controller, game, spell, null, 0)`）；`LeagueCardsProof.Play` 只替一号玩家出。引擎里没有「对手施放法术后」的奥秘卡带行为（压力板 `ULD_152` 没写），要试这一类就在 proof 里用引擎的触发器现挂一个。
  - 打出时判定的关键字（2026-12-12 起）：只在 `Actions/KeywordRules.cs` 判，卡上调 `KeywordRules.Finale(c)`、`Manathirst(c, n)`、`Quickdraw(card)`。目标跟关键字走：法力渴求的「造成 2 点伤害」这类写 `card.SetPlayRequirements({REQ_TARGET_IF_AVAILABLE})` 加 `KeywordRules.ManathirstTarget(card, n)`；快速射击的「改为对所有敌人」写`REQ_TARGET_IF_AVAILABLE` 加 `KeywordRules.QuickdrawReplacesTarget(card)`。引擎原有的 `Card.TargetingAvailabilityPredicate` 只看得到持有者（`Controller, Card`），看这一张牌自己的条件用 `Card.SourceTargetingAvailabilityPredicate`（`IPlayable`），`Playable.IsValidPlayTarget`、`Playable.GetValidPlayTargets`、`Controller.GetTargets` 三处都判。
  - 手里的动作（熔锻）：卡上只写 `card.ForgeTarget = "<熔锻版的卡牌 ID>"`。动作是 `Tasks/PlayerTasks/HandActionTask.cs`（`PlayerTaskType.HAND_ACTION`），种类、费用、效果在 `Actions/HandActionRules.cs`；`Controller.Options()` 列出它。腐化：`card.Tags[GameTag.TAG_SCRIPT_DATA_NUM_1] = 1; card.HandProgress = new HandProgressDefinition("<腐化版>", 1, HandProgressMode.HigherCostPlayed);`。绽放：`HandProgressDefinition("<绽放版>", 3, HandProgressMode.OwnerTurnEnds)`，计数标签照注能那样在 `Configure` 里写。微型化/巨型化：`card.OnPlayAdds = new[] { "<微型版或巨型版>" };`。
  - 带发现的法术（2026-12-12 查明）：`new DecisionSpellTask("league/<id>/v1", 步骤…)`，步骤里放 `DiscoverThenContinueTask`：`new DiscoverThenContinueTask(CardType.SPELL)` 是职业加中立的法术池，`(OfflinePoolFilter)` 是登记过的池，`(Func<Game, Controller, IEntity, TaskStack, Card[]>)` 是自己算的选项（返回空的就不开选择）。选中的牌停在搁置区，下一步用 `k.Playables.LastOrDefault()` 取它：进手牌写 `Generic.AddHandPhase(c, c.SetasideZone.Remove(chosen))`，施放写 `Generic.CastSpell(c, g, (Spell)chosen, null, 0)`。登记池照 `Sets/League/VastWisdom.cs`：`[OfflinePool("ID", dbfId)] internal static PoolRequirement[] Pools()`。proof 里回答发现用 `MechanicProof.Answer(game, player)`。
  - 挂在持有者身上的触发（「你召唤的下一只野兽获得+1/+1」这类）：附魔牌进 `tokens.txt`，给它写 `[LeagueCard]` 和 `Trigger`；卡上写 `Generic.AddEnchantmentBlock(g, Cards.FromId(附魔ID), (IPlayable)s, c)`。触发器任务里事件源是目标（`t`），持有者是来源（`s`）；`AFTER_SUMMON` 对打出来的随从也发（`PlayCard.cs` 的 `AfterSummonTrigger`）。
  - 几个会绊一下的：`Power` 在 `SabberStoneCore.Enchants`，随从的战吼就是 `PowerTask`（没有 `BattlecryTask`）；`CustomTask` 只有不返回值的一种构造，表达式写法的返回值被丢掉，块里写 `return` 报 CS8030；`ArmorTask` 没有来源就什么都不做；`Card.OnPlayAdds`、`Card.ForgeTarget`、`KeywordRules`、`HandActionRules` 是 internal，proof 工程看得到（`InternalsVisibleTo LeagueProof`）。
  - proof 的共用帮助函数（2026-12-12 起）在 `tests/league/MechanicProof.cs`：`Mana(player, crystals, used)`、`Play(player, source, target)`（找不到打法时印出能选的目标和剩下的法力）、`Finds` / `Find`、`EndTurn(player)`、`Damage(game, target, n)` 和 `Armor(player, n)`（都带来源）、`Answer` / `PendingOptions`（滤掉 `GetPendingDecisions()` 里那一条「可选动作」）、`Deck(…)`、`Smoke(…)`（15 张牌各两张，8 局贪心对镜子）、`Registered(ids…)`（有行为、各登记一次）。
  - 卡表英文文本的样子：真换行符、`<b>`、`<i>`、`[x]`、不换行空格；斜体里有的写着会改变效果的补充说明，不能一律当说明文字删掉。联赛的 657 张定义（`wild.json` 613、`wild-patch.json` 44；2026-12-12 夜量）按类型：法术 278、随从 259、附魔 80、武器 23、地标 10、英雄 7。
  - 副牌组和构筑时合成的卡（2026-12-12 起）：都在 `Actions/DeckbuildingRules.cs`——`HasSideboard`、`SlotCount` 认哪几张卡带副牌组、几个位置；`Validate` 是构筑规则；`StartingCard` 是开局建牌库时每张牌用的定义（奇利亚斯在这里合成）；`TakeFromBand` 是乐队经理的拿取。会挂起的带发现的战吼照上游 `JAIL_831`：`new DecisionBattlecryTask("league/<id>/v1", new DiscoverThenContinueTask(选项), new CustomTask(续接))`。两张牌合成一张走 `GeneratedDefinitionRules.Compose`（`Creation` 是僵尸野兽，`Deluxe` 是奇利亚斯），模板要进 `SplitsAuras`。只被合成用的牌（模块）各写各的行为，合成器去读 `Power` 的 `PowerTask`、`DeathrattleTask`、`Trigger`、`Aura`。带副牌组的 proof 用 `tests/league/SideboardProof.cs` 里的 `NewGame(deck1, deck2, sideboards1, sideboards2)`、`Band(…)`、`Modules(…)`、`ZilliaxGame(第一个模块, 第二个)`；冒烟用 `MechanicProof.SmokeList(label, DeckList)`。
  - 雷纳索尔王子（2026-12-12 起）：开局血量、双卡拒开和乐队黑名单都在 `Actions/DeckbuildingRules.cs`——`ApplyStartingHealth(Game)` 是开局那一步的钩子（`Game.StartGame` 里 `DeckbuildingRules.Prepare` 旁边调一次，认主牌表里有没有他，有就 `Hero.BaseHealth = 40`）；`ChangesDeckBuilding` 是「改变构筑的卡」（带副牌组的四张和雷纳索尔王子），乐队经理的乐队不收；`Validate` 拒收雷纳索尔王子和裂魂者阿扎莉娜（`JAIL_430`）同牌的牌表。卡上没有 Power。
  - 泰坦（2026-12-12 起）：机制和规则出处都在 `Actions/TitanRules.cs`。卡上只写 `card.TitanAbilities = new[] { "<技能1>", "<技能2>", "<技能3>" }`（照卡面顺序）加它自己的其他文字；三个技能牌是 0 费法术衍生物，各写各的 `[LeagueCard]`（一张卡的衍生都在它的文件里，`Sets/League/TTN_960.cs` 的样子），`Power.PowerTask` 就是技能的效果。动作是 `Tasks/PlayerTasks/TitanTask.cs`（`PlayerTaskType.TITAN`），`Controller.Options()` 里代替攻击列出、`Kettle/PowerOption.cs` 也列；记录里那一步的 `pick` 是技能牌的卡牌 ID。「随从用了泰坦技能之后」的钩子有了（2026-12-12 夜，E12b）：`TriggerType.AFTER_TITAN_ABILITY`，`TitanRules.Use` 在技能结算完、泰坦还在场上时发事件，卡写 `card.Power.Trigger = TitanRules.AfterAbility(task)`（`TriggerSource.SELF` 只认自己用的技能）；用了造成伤害的技能在 `Use` 里按伤害记录揭潜行（生命偷取、剧毒由引擎的伤害路径按随从来源自己结）。泰坦技能的目标候选按技能牌列（`GetTargets`，没有来源上下文）：「不能选自己」这类要求在 Options 里看不出来，任务里挡（塑造星辰、天空之王的形状）。
  - 星舰（2026-12-13 起）：机制和规则出处都在 `Actions/StarshipRules.cs`。一张星舰配件是定义行带 3568 的卡，卡上不用为它写什么；「发射时也会触发」是 `card.StarshipLaunchTask = <任务>`（通常就是它战吼的那一个）；「这局中你发射过星舰的话，变身」是 `card.TransformAfterLaunch = "<目标卡牌 ID>"`。发射是 `Tasks/PlayerTasks/LaunchStarshipTask.cs`（`PlayerTaskType.LAUNCH_STARSHIP`），`Controller.Options()` 里列出、`Kettle/PowerOption.cs` 也列；记录里那一步的 `pick` 是船的卡牌 ID、来源是 `STARSHIP`。规则要问引擎的：`StarshipRules.Building(owner)`（「If you're building a Starship」）、`StarshipRules.LaunchedThisGame(owner)`。

## 6. 模拟器接口（`sim/league`，2026-12-10 核对）

上游的搜索 AI（`BotDriver`、`GoldenPilot`、束搜索）随插件一起删了，下面是现在的接口。模拟器只引用引擎、只走引擎公开的接口（`sim/league/LeagueSim.csproj`）；引擎自己不挑动作，谁驱动对局谁挑。

- **一副牌表**：`DeckList`（`sim/league/Decks.cs`）。牌表字符串和游戏里复制出来的相同，由引擎自带的 `DeckSerializer` 解出英雄和 30 张牌。`DeckList.FromMetaFile(路径, deck_id)` 从 `data/league/` 的环境统计文件里取一副；`AllFromMetaFile(路径)` 取带牌表字符串的每一副；`FromCode(字符串, id, 名字)` 直接从字符串建；`FindFile(相对路径)` 从当前目录往上找仓库里的文件。
- **一局的输入**：`GameSpec(Deck1, Deck2, Seed, FirstPlayer)`（`sim/league/Runner.cs`）。
- **开局**：`Runner.NewGame(spec)` 填 `GameConfig`：狂野格式、`WildLeague = true`、`StartPlayer` 取 `FirstPlayer`、`Shuffle = true`、`RandomSeed` 取 `Seed`、`SkipMulligan = false`、`History = false`、`Logging = false`，玩家名是 “Player 1”“Player 2”；然后 `StartGame()`。
- **合法的决定**：`Runner.Legal(game)`，顺序固定。换牌时是“留下哪几张”的全部选法（引擎的换牌选项是留下的清单，`ChooseTask.Mulligan`）；挂着待回答的选择时是各个选项（`ChooseTask.Pick`）；其余时候是 `game.CurrentPlayer.Options()`。
- **执行**：`Runner.Act(game, task)`。挂着待选的效果时只有 `game.TryAnswer(...)` 这一条路（先 `game.GetPendingDecisions()` 取挂着的决定）；别的时候 `game.Process(task)`。两边都换完牌之后由它调用 `game.MainBegin()`。
- **打完一局**：`Runner.Play(spec, policy1, policy2, afterStep, check, traced)` 返回 `GameResult`（赢家、是否平局、是否打完、回合数、动作数、双方英雄血量、没打完的原因）。`traced` 每一步做完之后调用一次（对局、这一步的动作、第几步、这个动作在做之前的写法），对局日志用它；动作的写法要在做之前取，做完之后实体的位置就不可靠了。没打完不抛异常：回合超过 200、动作超过 20000、一个回合超过 300 个动作、没有合法动作、策略点了不合法的动作、引擎拒绝，都记在 `Error` 里。`check` 为真时每一步之后查不变量。
- **不变量**：`Invariants.Check(game)`。手牌不超上限、场面不超格、法力水晶在 0 到上限之间、剩下的法力不为负、对局没结束时英雄血量大于 0。
- **策略**：`IPolicy.Choose(game, player, legal)` 返回一个合法的决定；`Policies.Create(名字, 种子)` 按名字建（`sim/league/Policies.cs`）。`"greedy"` 是简单的贪心：能出的牌都出、先出贵的，法力有剩就用英雄技能，能换掉对面随从自己又不死就换，不然打脸；换牌全留，别的选择随机挑。它不懂具体的卡，也不看隐藏信息。`"random"` 在合法决定里随机挑，换牌全留。种子只决定策略的随机部分。之后接神经网络的也是这个接口，那时输入要换成只含这个玩家看得见的信息。
- **命令行**（说明在 `sim/league/Program.cs` 开头，参数在 `sim/league/CommandLine.cs`）：`dotnet run -c Release --project sim/league/LeagueSim.csproj -- [--games N] [--seed S] [--deck ID] [--opponent ID] [--first 1|2] [--policy greedy|random] [--opponent-policy ...] [--check] [--verbose] [--log-dir DIR] [--trace-dir DIR] [--trace-games N] [--list] [--describe]`，另有矩阵模式 `[--matrix 键,键,…] [--vs 键] [--shard i/n] [--out 文件]`。`--deck`、`--opponent` 和矩阵里的牌表都认 `deck_id`，也认键（牌表字符串的 sha1 前 12 位，`--list` 列出）。默认是野猪术内战（`db69f7397791` 对自己）、贪心、种子 1 起 20 局，先手逐局交替，`--first` 指定第一局谁先手。`--check` 每步之后查不变量；`--verbose` 每局打一行；`--log-dir` 每局写一个只有结果摘要的文本文件，不是轨迹；`--trace-dir` 每局写一个日志，一步一行（谁、哪张牌、打谁、选了哪个选项，和这一步之后的局面），用来核对模拟对不对，`--trace-games` 是每对牌表留日志的局数（没打完的局都留）；`--list` 列出对手池里的牌表；`--describe` 列出一副牌表里的每一张牌，没有行为的标 `NO BEHAVIOUR`。矩阵模式把两两的牌表各打 `--games` 局，先手逐局交替，每局一行写进 `--out`（两边牌表的键、原型、种子、先手、赢家、回合数、动作数、血量、没打完的原因）。全部打完退出码 0，有一局没打完是 1。2026-12-14 给训练那一线加的：`--as-deck ID --as-policy 名字`（拿着这副牌表的座位用这种策略，它在矩阵里两个座位都会坐到）、`--labeler 名字`（在旁边标答案的老师，网络自己打的时候用）、`--samples-dir 目录 --sample-seats deck|both|1|2`（每个要记的座位一个样本文件，文件名是这一轮的说明加座位；`--fast` 的容器里看不见宿主机的目录，要记样本就不加 `--fast`）、`--model 文件 --temperature T`（`neural` 要的）、`--dump-model 文件 [--dump-decisions N]`（网络策略打 `--games` 局，把前 N 个决定的输入和输出一行一个 JSON 写出来，给训练器的 `parity` 对拍）。
- **野猪术的线策略**（`sim/league/BoarlockLinePolicy.cs`，名字 `line-boarlock`，2026-12-14）：照攻略的赢法写的脚本老师。它按次序判：换牌（该留的留下）；恩佐斯在场就激活它，并挑技能和目标（循环是「大军」把恐龙统领、自爆绵羊、艾尔文野猪拉回来，「操纵」打在绵羊身上；野猪死满十只装上锯齿符文剑；野猪一只都没死过的对局出不了剑，每回合至多转两轮）；挂着的选择（弃牌按次序：先恩佐斯，再别的法术，别的随从放最后；发现按「现在多想要哪张」）；起手（下了恐龙统领，同一回合就杀它）；送墓（用末日仪式送绵羊和野猪）；其余交给贪心，先拿走会弄坏线的动作。它实现 `IJudging`：`Judge` 只判，`Last` 是刚才那一步的判，`Watch` 看做完的一步（录音策略用它记每局的统计）。proof：`league-boarlock-line-policy`。它不是卡组强度：拿着野猪术对贪心的 205 副牌表各 20 局是 38.0%（第 3 节）。
- **网络策略**（`sim/league/NeuralPolicy.cs`，名字 `neural`，2026-12-14）：`NeuralPolicy(model, seed, temperature)` 把 `Observation.Build` 的行补到 192 行交给 ONNX Runtime（`Microsoft.ML.OnnxRuntime` 1.32.0，和 Python 那边同一个版本），取动作行里分数最高的那一个，带温度时按分数加权抽。三种情况不硬答，退回贪心并记一次：输入里有训练时没见过的卡、行数超过 192、模型指的那一项不在合法清单里。`IValuePolicy.LastValue` 是模型报的胜率。proof：`league-neural-policy`；它用的 `tests/league-tools/data/tiny-policy.onnx` 由 `tools/league/train/fixture.py` 生成，里面没有网络，只有输入输出的接法。
- **编码**（`sim/league/Observation.cs`，2026-12-14）：一个玩家看得见的一切编成整数行，每行是「哪张卡、第二张卡、哪一种行、16 个数」。词表是整张卡表按 ID 排的 11,429 张。行依次是：全局 1 行；我的英雄、英雄技能、武器和对方的这三样各 1 行；我的手牌从左到右（至多 10 行）；我的随从（至多 7）；对方的随从（至多 7）；计数（我的牌库、我的墓地、对方的墓地、我弃掉的、我打出的、对方打出的、我的奥秘，各至多 64 行）；最后每个合法动作一行（至多 96）。动作行的「卡」是动的这一张（一个选择里是挑中的那一张），「第二张卡」是目标，或者引出这个选择的那张。对手的手牌、牌库的内容和次序、哪个奥秘是哪一张，都不读。proof：`league-observation`（把对手的暗牌换掉，输入一个字节不变）。
- **样本文件**（`sim/league/Samples.cs`，格式 `solostone-samples/1`，2026-12-14）：`RecordingPolicy` 包着任何一个策略，每个决定写一段（一局里第几个决定、谁的、第几回合、种类（换牌 / 普通）、答案、阶段、策略当时报的胜率、各段几行和全部的行），一局写完写输赢、回合数和 8 个每局统计。答案：普通决定是合法清单里的下标，换牌是手牌各行的「留」压成的位。答案的来源有两种：策略自己会判（线策略，阶段是它分的：2 线以外的出牌、3 弃牌、4 送墓、5 起手、6 循环），或者点了 `--labeler`，请老师在旁边判。读它的是 `tools/league/train/samples.py`。proof：`league-samples`。
- **训练器**（`tools/league/train`，入口 `tools/train_league.py`，2026-12-14）：`fit` 学三个头（策略头学答案、价值头学这一局的输赢、换牌头学留哪几张），`--samples` 里每第 n 局留出、只量不学，每一轮末在留出的局上量吻合率和 Brier，存 `.pt`、`.onnx` 和一份 `.json`；`evaluate` 逐个决定比网络挑的和老师标的是不是同一个动作；`parity` 拿模拟器 `--dump-model` 写的输入和输出，和 torch、onnxruntime 算的对拍；`winloss` 把一轮里野猪术的每一局归成「靠剑赢、靠恩佐斯站场赢、恩佐斯没出来就赢、没弃就死、弃了没上场、在场没出剑、出了剑还输」，按对手的原型分开数。网络是两层的小 Transformer（约 84 万个参数，多数在卡牌的嵌入上）。它要 torch、onnx、onnxruntime，在 `private/` 下的一个虚拟环境里（torch 带 CUDA），系统 Python 没有。测试是 `tests/league-tools/test_train.py`。
- **自对弈的底线**：`tests/league/LeagueSelfPlayProof.cs`（`league-selfplay`）。proof 工程引用模拟器（`tests/league/LeagueProof.csproj`），所以 league proof 和模拟器用的是同一份代码。
- **并行**：矩阵模式按份并行（`--shard i/n`，第 i 份共 n 份）。`bash tools/league/matrix.sh <输出目录> <名字> <份数> -- <模拟器的参数>` 在一次容器调用里构建、起几份、把每局一行的 tsv 收成一份，再调 `python -I -B tools/league/winrates.py` 出胜率表（原型对原型打到标准输出；`--lists` 每副对每副，`--matrix` 整张矩阵）。2026-12-13 实测 6 个进程 403 秒 39,060 局（`--check` 开，约六成的局留了日志）；1、2、4、9、12 份的吞吐没有量。每局由随机种子决定（对局的种子，加两个策略各自的种子），同一个种子重放得到同一局。删减之前查明的“关掉 `History` 就能多线程同时跑很多局”这一轮没有复核。
- **快照和克隆**：`game.SaveSnapshot()`、`Game.LoadSnapshot(...)` 和 `game.CloneForSimulation(种子)` 引擎里都有，模拟器现在不用；`game.TryAnswer(...)` 模拟器在用（见上面“执行”）。`league-fracking-viscidus` 验过挂着的选择存快照再读回还能作答，`league-pool` 验过克隆带着联赛池。
- **牌表准入**：`Game` 构造时什么卡都能装进去，狂野格式不检查扩展包；`Cards.IsFormatLegal`（`Model/Cards.cs`）另外要求可收集、有行为。别的牌表还有没有缺行为的卡，`--describe` 会逐张标出来；第 3 节量过缺口，补卡之后没有重新量过。
- **重放**：有了（2026-12-10）。`dotnet run -c Release --project sim/league/LeagueSim.csproj -- --replay <文件> ... [--replay-dir 目录] [--verbose]` 把记录在引擎里重演，每步之前比可见状态；记录格式以 `tools/league/replay_from_log.py` 开头的 RECORD FORMAT 为准，摆牌库底的约定见第 2 节“液压压裂的结算”，试跑的现状也见第 2 节“日志校验”。引擎自己写的记录（`--record-dir`）重演要求全部步骤对上；对不上的报告第一处差异，不算异常。2026-12-13 加了两个开关：`--replay-report <文件>` 把这次重演的结果写成 JSON（一局一条，读不了的、抛了的也各有一条），`--cards <清单>` 在引擎自己的进程里回答清单里每张卡有没有、有没有行为（每行：卡牌 ID、implemented / no-behaviour / missing、职业、费用、类型）。两样都并进本机记录库的索引（第 0 节常用命令）。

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

- **副牌组和合成随从的坑**（2026-12-12，E10）：
  - 合成随从的模板在引擎里有四处硬编码（`MultiAura` 两处、`Playable.ResetCost`、`GeneratedDefinitionRules.CompositeMinion`），漏掉一处，带手里费用光环的合成随从一打出就崩在 `AdaptiveCostEffect.Update`。现在三处都读 `GeneratedDefinitionRules.SplitsAuras`，新的合成牌加在那里。
  - 改属性的附魔要用引擎带类型的效果（`ATK.Effect(EffectOperator.MUL, 2)`、`Effects.Attack_N(n)`）；`new Effect(GameTag.ATK, …)` 挂得上、写得进标签，随从的攻击力不读它。
  - 牌表字符串不带副牌组：`DeckList.FromCode` 出来的牌表没有乐队和模块，带乐队经理、齐利亚斯的会被引擎拒掉；冒烟要从环境统计文件取牌表（`MechanicProof.SmokeList`）。
  - 「有没有行为」要在引擎进程里问：乐队的经典牌在引擎自带的卡表里、有上游行为，拿联赛定义去数会以为 85 副乐队都缺牌（引擎里只缺 4 张）。
  - `EX1_295` 是寒冰屏障，布莱恩·铜须是 `LOE_077`。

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
  - 引擎的 `Add` 不会把牌从原来的区域摘掉，从牌库召唤也一样（Madam Goya 的旧换牌：随从同时在场上和牌库的清单里，之后抽到的是同一个实体，2026-12-13）：`SummonTask` 现在先 `RemoveFromZone`，模拟器把「清单里列着不在这里的牌」报成不变量。同一天晚上的另外两条：回合开始和结束的触发是一个批次，留了决定的触发让后面的等（E22）；刻在树人身上的法术没有合法的目标就不施放。经过都写在 `docs/PITFALLS.md`。

## 8. 任务清单

状态只有三种：没开始、进行中、完成。没有负责人点头不要开工。

### C 卡牌维护和测试重做（负责人 2026-12-12 定，排在 M3 前面；进行中：C1 完成，C2 的引擎侧基础进了仓库、生成器停着；下午起先做 E 组的引擎机制）

负责人 2026-12-12 停掉补卡的工作流，把卡牌这一块换成下面的任务。顺序就是下面的顺序；每做完一项更新第 2 节，提交，推送。负责人对做法的决定见第 9 节，编译器用得上的引擎事实见第 5 节最后一条。同一天下午负责人又定了顺序：先做 E 组的引擎机制（从法术迸发试点开始，已完成），C2 的生成器停着等；卡牌这一块最后要做成一条管道（C8、C9）。

- [x] **C1 卡牌数据库**：`tools/league/carddb.py` 的 `update`、`diff`、`show`、`stale`、`bump`，每行定义带版本指纹 `fp`。（2026-12-12 完成，`dd318d7`，见第 2 节）
- [ ] **C2 卡牌编译器**（负责人：优先级最高）。2026-12-12 下午的状态：引擎侧的基础已经进了仓库（`Card.FactsVersion`、`[LeagueCard]` 单卡自登记、`HasModule` / `HasLeagueId` / `HasLeagueModule` / `LeagueVersions`、`league-versions` proof、`GroupProofs` 一次报全、`tools/league/container.sh`）；生成器 `tools/league/cardgen`、`CompiledPlan` / `CompiledRules`、生成的文件和它们的 proof 写了大半、没有跑通，停在 stash 里（第 2 节）。接着做之前要先改两处：对表要认上游 `*CardsGen.cs` 给的旧行为（现在把已经有行为的卡当成没有）；指纹按负责人的决定拆成两个——行为指纹由卡文件钉住，数值指纹单列，只改费用、改身材的补丁由生成器重新生成，不用动手写的文件。负责人定了的：（2026-12-13 量过一次：生成器对今天的引擎能编过，csproj 加一行；今天能生成的有效结果是 0 张，27 张里只有跳虫 1 张，还是补丁里预生成的那份，它自己的 proof 没过；状态表把 `AT_053`、`CS2_013`、`EX1_606` 报成「没有行为」，引擎里它们是已实现的。负责人定：停着，先做剩下的 27 张。量过的状态存在不入库的 `private/cardgen-measured-2026-12-13.patch`。）
  - 生成器是引擎解决方案里的一个 C# 小程序（放 `tools/league/cardgen/`，引用引擎工程，照 `tools/league/coverage/cardcov.csproj` 的写法），在容器里跑。
  - 入口是一批卡牌 ID：批量生成能编的，并和已经实现（已有行为）的卡牌对表，看这一批是否完毕。
  - 所有卡一个规则：一张卡一个 `.cs`，带版本指纹。编译出来的简单卡也是单独的 `.cs`，挂 `[LeagueCard("ID", dbfId, Version = "<fp>")]`。
  - 运行时走卡牌行为（`card.Power`），和手写卡同一条路；只有复杂效果才手写。
  下面是做的时候的做法，可以照实现时的判断改：
  - 命令行给 ID，或者 `--ids <清单文件>`；不给就是整个联赛范围（`wild.json` 和 `wild-patch.json` 里的卡）。它问引擎的注册表，对每个 ID 列状态：已经有行为（引擎自带的，或者手写的联赛卡）、这次能编、要手写（跟第一句读不懂的话）；另外报不在注册表里的、没有定义行（没有指纹）的。最后一句总结：这一批多少张，有行为多少，这次编了多少，还要手写多少。
  - 产物一张卡两个文件，都以卡牌 ID 命名，文件头写明是编译器生成的、不要手改：`engine/SabberStoneCore/src/CardSets/Client/Sets/League/Compiled/<ID>.cs` 和 `tests/league/Compiled/<ID>.cs`（`[GroupProof("card-<ID>")]`）。手写复杂卡的时候不碰 `Compiled/` 目录。
  - 引擎侧要加的：卡上记下定义行的 `fp`（`Card` 上一个 `FactsVersion`，`ClientOverlay.CreateCard` 和 `LeagueFacts.Correct` 各赋一次值）；`Sets/League/LeagueCardAttribute.cs` 的 `[LeagueCard(…, Version = "…", Corrected = false)]` 挂在 `static void Configure(Card)` 上，反射自登记（照 `CardSets/Client/StandardCardAttribute.cs`），在 `EffectModules.ApplyLeague` 里手写卡登记之后调用。重复登记、该校正却没标 `Corrected`，都在加载时抛错并说出卡号（登记两次整张卡表起不来）。它记下每个 ID 的指纹和它配在了哪张卡上，给 `league-versions` 用。
  - 生成的卡文件建议写成一句带类型的声明（例如 `Configure(Card card) => CompiledRules.Apply(card, Plan.Spell(Plan.Damage(6, Plan.AnyTarget, spell: true)))`）：“声明到 `Power`”和“声明到摆靶子核对”各是手写一次的 C#，生成器只拼一行，每张卡的 proof 文件只有几行。
  - 规则表第一版：整句是关键字的随从（嘲讽、冲锋、突袭、圣盾、风怒、超级风怒、潜行、吸血、剧毒、复生、魔免的两种说法、无法攻击、法术伤害 +N、过载 N）；七种效果（造成 N 点伤害、恢复 N 点生命、抽 N 张牌、获得 N 点护甲、消灭、沉默、冻结），目标说法查一张手写的表；触发只有战吼和亡语；类型随从、法术，外加没有文本的附魔（只要标已实现）。法术的那句话原文里数字前是 `$` 的，伤害吃法术伤害加成。随从的战吼、亡语里“所有随从、所有友方随从、所有角色”换成不带来源的 `*_NOSOURCE`（战吼结算时它还没进战场，亡语结算时它已经死了）。读不懂的都报原因，不猜：读不懂的触发、效果、目标说法；战吼亡语之外的效果；亡语要选目标；两句都要选目标；消灭和沉默涉及英雄；文本说有关键字而卡表的 `mechanics` 里没有；`mechanics` 里有规则表不认识的。
  - proof：一个共用的 runner 按声明摆四个观察对象（友方随从、敌方随从、双方英雄），打一遍核对——没被碰到的血量不变，死了的在墓地，其余血量等于按声明算出来的值，冻结、沉默逐个查是或不是；有治疗效果的先扣 3 血。每张卡另有自己的断言：在注册表里、有行为、费用（随从还有攻血）等于定义行。另加 `league-versions`：所有带 `[LeagueCard]` 的卡，文件里的指纹和卡当前的指纹不一致的一次列全。`GroupProofs.Run` 改成一次报全部失败。
  - 子命令：`--status` 只列不写；`--check` 重新生成一遍和仓库里的文件比，不一样就退出 1，提交之前跑。卡表更新（`python tools/league/carddb.py update`）之后重跑生成器，编译卡的文件和 proof 里的数字跟着变。
  - 做完要交：AGENTS.md 的 Cards 一节写上编译器的用法；第 2 节记下第一次在联赛范围里跑的结果（还有多少没行为的卡能编、多少要手写）。
- [ ] **C3 手写卡拆成单卡文件**：`LeagueCards.cs` 的 319 条登记和多类的文件（`Deathknight.cs` 22 个类、`Hunter.cs` 21 个、`SymphonyOfSins.cs` 11 个等）拆成 `Sets/League/<ID>.cs`，每个挂 `[LeagueCard("ID", dbfId, Version = "<fp>", Corrected = …)]`，`LeagueCards.cs` 删掉。之后版本检查生效：指纹过期的卡由 `python tools/league/carddb.py stale` 列出来、`league-versions` 报出来，逐张对照卡牌文本复核，不用改的用 `bump` 更新指纹，要改的连 proof 一起改。
- [ ] **C4 随机开关**：引擎里加一个只给测试用的开关，指定随机取第几个结果，配 proof。
- [ ] **C5 proof 拆分**：16 个按批写的 proof 文件拆成每张卡一个，按批的帮助函数收进各自的帮助类；然后派子代理把依赖随机池的测试改掉（钉住池、用随机开关把每种结果都跑一遍、或者断言性质）。每张卡在自己的 proof 里有一条专属断言。
- [ ] **C6 文档**：每一步更新 `AGENTS.md` 和本文件（第 2 节、第 8 节），提交，推送。
- [ ] **C7 真实对局重放时用记录里的随机结果**：要改引擎，先给设计再做，排在最后。
- [ ] **C8 文本清洗和标注管道**（负责人 2026-12-12 下午定）：每张卡的文本先清成结构（效果、目标、时机、关键字），给编译器当输入。先量再说：拿 300 句话当考题（规则表读出来的就是标准答案），在本机用现成的 8B 模型加约束解码跑一遍，量出准确率；够用就直接用，不够再考虑微调，不先训练。清出来的结构把每张卡分到三条路：规则读得懂的交给编译器；要手写的出工单给代理（带规则出处和验收的 proof 写法）；缺引擎机制的进 E 组。新增卡牌、新增关键字、新增机制都走这条管道：卡表更新后跑一遍，差量就是新的工单。
- [ ] **C9 自动验收**：代理照工单写完的卡，自动跑它的 proof、冒烟局和 `league-versions`，过了才算完。覆盖率按管道口径算（规则直接编的、代理照工单写的都算），目标 80% 以上；数字由生成器的对表给。

### E 引擎机制（负责人 2026-12-12 下午定：排在 C2 的生成器前面，逐个做）

每个机制三步：先出设计给负责人定，再做引擎，再做用它的卡。规则去卡牌维基和规则书里查明文，写在机制文件的说明里；查不到的单列出来问负责人。（2026-12-12 晚起负责人定：不停下来等设计确认，规则有疑问就搜索确认。）完成标准是 proof 加冒烟，重放只抽查。

- [x] **E1 法术迸发**（2026-12-12 完成，见第 2 节）：`Actions/SpellburstRules.cs`，三张卡各一个文件，`spellburst` proof 和三个 `card-<ID>` proof。
- [x] **E2 注能（infuse）**（2026-12-12 晚完成，见第 2 节）：`HandProgressMode.FriendlyDeaths`，暗影之门、灌能战斧和它们的已注能版。
- [x] **E3 熔锻（forge）**（2026-12-12 夜完成，见第 2 节）：通用手牌动作 `HandActionTask` + `Actions/HandActionRules`；清理污染、造物协议、泰坦锻造陷阱和它们的熔锻版。
- [x] **E4 腐化（corrupt）**（2026-12-12 夜完成）：`HandProgressMode.HigherCostPlayed`；提克特斯和它的腐化版。
- [x] **E5 微型化（miniaturize）和巨型化（gigantify）**（2026-12-12 夜完成）：`Actions/OnPlayRules`；绒绒虎、滑冰元素、水宝宝鱼人和它们的版本。
- [x] **E6 压轴（finale）**（2026-12-12 夜完成）：`Actions/KeywordRules.Finale`；清冷音韵、巅峰无限、布吉舞乐、刺鬃乐师。
- [x] **E7 法力渴求（manathirst）**（2026-12-12 夜完成）：`Actions/KeywordRules.Manathirst` 和 `ManathirstTarget`；阿斯塔洛三段。
- [x] **E8 快速射击（quickdraw）**（2026-12-12 夜完成）：`Actions/KeywordRules.Quickdraw` 和 `QuickdrawReplacesTarget`；热浪来袭、持枪要挟（池只有 1 张，见第 2 节）。
- [x] **E9 绽放（blossom）**（2026-12-12 夜完成）：引擎原有的 `HandProgressMode.OwnerTurnEnds`；雪莲幼苗和雪莲成株。
- [x] **E10 通用副牌组（sideboard）**（2026-12-12 夜完成，见第 2 节）：`Actions/DeckbuildingRules.cs` 接上乐队经理（`ETC_080`）和奇利亚斯（`TOY_330`），合成走 `GeneratedDefinitionRules.Deluxe`；八个模块在 `Sets/League/TOY_330.cs`；`sideboard` proof 和两个 `card-<ID>` proof。乐队里引擎还没有行为的 4 张牌（`GDB_142`、`MAW_032`、`MAW_006`、`GDB_841`）在下面的单卡缺口里。
- [x] **E11 雷纳索尔王子（`REV_018`，86 次）**（2026-12-12 夜完成，见第 2 节）：`Actions/DeckbuildingRules.ApplyStartingHealth` 开局 40 血，`Validate` 拒收和裂魂者阿扎莉娜的同牌；`renathal` 和 `card-REV_018`。
- [x] **E12a 泰坦（titan）机制 + 灭世泰坦萨格拉斯（`TTN_960`，17 次）**（2026-12-12 夜完成，见第 2 节）：机制在 `Actions/TitanRules.cs`（规则和出处写在文件说明里），卡侧 API 是 `card.TitanAbilities`，动作是 `PlayerTaskType.TITAN`；萨格拉斯和他的衍生在 `Sets/League/TTN_960.cs`；`titan` 和 `card-TTN_960`。规则已查（Hearthstone Wiki 的 Titan 页，2026-12-12）：三个技能，每回合可以用一个、代替攻击，每个只能用一次；进场的回合就能用（打出的、召唤的都算）；三个都用完以后像普通随从一样攻击；被沉默就不能再用但能攻击（没用过技能就被沉默的，有召唤失调）；冻结跳过它的下一次行动；回手重打、复活以后三个技能都回来；被禁止攻击的不能用技能（烦人风扇那类）；技能不是法术。
- [x] **E12b 泰坦的另外四个**（2026-12-12 夜完成，见第 2 节）：生命的缚誓者艾欧娜尔（`TTN_903` 10）、阿曼苏尔（`TTN_429` 7）、雷霆之神高戈奈斯（`TTN_800` 4）、脱困古神尤格-萨隆（`YOG_516` 3）。「随从用了泰坦技能之后」的钩子进了引擎（`TriggerType.AFTER_TITAN_ABILITY`，卡写 `TitanRules.AfterAbility`）；用了造成伤害的技能揭潜行在 `TitanRules.Use` 里。四张卡和它们的技能牌在 `Sets/League/TTN_903.cs`、`TTN_429.cs`、`TTN_800.cs`、`YOG_516.cs`；阿曼苏尔的附魔 `TTN_429e` 和混乱触须 `YOG_514` 用上游已有的行为（不登记第二遍）。proof：`titan`（钩子和四卡的场景）、`card-TTN_903`、`card-TTN_429`、`card-TTN_800`、`card-YOG_516`。
- [x] **E13 星舰（starship）**：超级电容器（`SC_405`，5 个牌表版本）、恶火（`SC_412`，4 个，发射后变身的那张）（2026-12-13 完成，见第 2 节）：机制在 `Actions/StarshipRules.cs`，动作是 `PlayerTaskType.LAUNCH_STARSHIP`；`starship`、`card-SC_405`、`card-SC_412`。巨型（colossal）现在没有牌表用到。
- [x] **E14 每回合切换的英雄技能（swapping hero power）**：孤胆游侠雷诺（`WW_0700`，59 个牌表版本）的手枪和七种子弹（2026-12-13 完成，见第 2 节）：机制在 `Actions/SwappingHeroPowerRules.cs`（规则和出处写在文件说明里），卡侧是 `SwappingHeroPowerRules.EachTurn(pool)`；`swapping-hero-power`、`card-WW_0700`。上游爆炸博士的技能是同一句话，有自己的卡代码，没有挪过来。
- [x] **E15 回合开始的选择会等（turn-start choice）**：感知宝珠（`SCH_259`，49 个牌表版本；2026-12-13 完成，见第 2 节）：机制在 `Actions/TurnStartChoiceRules.cs`（规则和出处写在文件说明里；序列和阶段在 `Game.MainStartTriggers`、`Game.ResumeTurnStart`，目标牌原来的私有等待并了进来）。卡侧不用新接口：触发里挂一个可挂起的配方。`turn-start-choice`、`card-SCH_259`。
- [x] **E16 反制（counter）**：剑圣奥卡尼 `TSC_032`（38 个牌表版本）先碰到，异议 `MAW_006` 是同一个缺口（2026-12-13 完成，见第 2 节）。规则出处（Hearthstone Wiki 的 Counter 页、奥卡尼页，2026-12-13 下载原页读过）：「Counter is an ability that causes the next card of a specified type played by the opponent to be removed from the game without taking effect.」「Countered cards are removed from the game and cannot be returned with Resurrection effects. Cards are countered before they enter play, and they will not activate on-play Triggered effects. Counters will only activate when the card is directly played. Cast spell effects will not be interrupted.」奥卡尼页的备注：被反制的牌「its effects do not activate. The card disappears and the mana crystals are wasted.」；战吼触发两次只剩另一个选项；两个奥卡尼各自独立，先满足的先反制。这张卡没有蓝贴。设计：反制是卡侧声明的一个状态（反制哪一类、由哪张卡挂着），在「直接打出」那一步生效；奥卡尼的暗选是打出时的秘密二选一。 机制在 `Actions/CounterRules.cs`，proof `counter`、`card-TSC_032`、`card-MAW_006`（见第 2 节）。
- [x] **E17 费用下限（cost floor）**：锋鳞 `TTN_924`（34 个牌表版本），「Cards can't cost less than (2).」（2026-12-13 完成，见第 2 节；蓝贴的三类优先级没有做，见第 9 节）。规则出处是蓝贴——官方论坛公告「Patch 22.0 Card Effect Priority Update」（2021-12-01）：「Cards referencing their own properties (e.g. Eye Beam) take priority over cards referencing other cards' properties continuously (e.g. Taintheart Tormentor), which then take priority over cards referencing other cards' properties in a single instance (e.g. Freezing Trap).」「When cards in the same category interact with each other, then priority is based on the order the cards were played, with later cards applying on top of earlier cards.」锋鳞页的备注说它是声明的特例，压过第一类（「Razorscale's enchantment is a unique one, where it does not follow the usual card effect priority rules」）。设计：费用修正按蓝贴分三类、同类按打出先后，锋鳞是一个带类别的下限；引擎的 `CostRules` 现在既没有「下限」，也没有类别。 下限做完了：引擎费用管理器里的 `EffectOperator.FLOOR`，在 `Actions/CostRules.AtLeast` 夹；proof `cost-floor`、`card-TTN_924`。
- [x] **E18 本局计数（game counters）**：无界空宇 `GDB_142`（49 个牌表版本）先碰到，现行 100 费 10/10，「Costs (1) less for each time a card was drawn, played, or destroyed. Battlecry: Destroy all other minions.」（2026-12-13 查完，还没做）。补丁 35.0.0（2026-03-10）125 → 100 费；官方论坛搜了，没有员工帖。页面只注明牌库里被消灭的也算（「This card is also discounted by cards that are destroyed from the deck, such as through Altar of Fire, not just cards destroyed on the battlefield.」）；「双方都算」没有明文（读法，第 9 节）。设计：每个玩家三个本局计数的标签（抽过的牌、打出过的牌、被消灭过的牌），在抽牌、打出、死亡结算三处各记一笔，不靠 History。2026-12-13 完成：机制在 `Actions/GameCountersRules.cs`，记在十处汇合点上，proof `game-counters`、`card-GDB_142`（见第 2 节）。
- [x] **E19 法力值上限设为 20、抉择的英雄技能**：古夫 `AV_205`（17 个牌表版本），现行文本（补丁 24.2.2 起）「Battlecry: Set your maximum Mana to 20. Gain an empty Mana Crystal. Draw a card.」；补丁 30.2.0（2024-08-20）的修正记录说明是「设为 20」不是「至少 20」；页面备注说换了别的英雄牌也保留（2026-12-13 完成，见第 2 节）。英雄技能「培育」`AV_205p` 是抉择（选项牌 `AV_205a` 冰雪绽放「获得一个空的法力水晶。」、`AV_205pb` 山谷植根「抽一张牌。」）。设计：上限沿用 `MAXRESOURCES`（`NewHeights` 的先例）加「设为」的写法；抉择的选项牌现在是引擎里的 ID 表（`Loader/ChooseOneOptions.cs`，17 处）——照 G 组的做法改成卡侧声明，古夫的技能是第一个走新写法的。 做完的样子：`Actions/Generic.SetMaxMana`（设为，不是加到）；卡侧声明 `card.ChooseOneOptions`，旧表留给还没搬的上游卡；proof `mana-cap`、`choose-one-options`、`card-AV_205`。
- [x] **E20 战吼留下的选择（decision play waits）**：酒保鲍勃（`BG31_BOB`）的战吼触发两次、第一次选中的绝技自己带发现（2026-12-13 完成，见第 2 节）：余下的运行等那个选择答完，机制在 `Actions/DecisionBattlecry.cs`（`WaitsForChoice`、`ResumeAfterChoice`）。`decision-play-wait`。
- [x] **E21 牌族（card family）**：星灵、异虫、圣契这三组牌，卡表的行里没有它们的标签（2026-12-13 傍晚完成，见第 2 节）。规则出处（Hearthstone Wiki 的 Faction 页和各卡页，2026-12-13 下载原页读过）：「The Zerg faction contains the Death Knight, Demon Hunter, Hunter, and Warlock classes.」「The Protoss faction contains the Druid, Mage, Rogue, and Priest classes.」「The Terran faction contains the Paladin, Shaman, and Warrior classes.」；卡页的标签表里有 ZERG=1、PROTOSS=1，圣契是 1546=1；HearthstoneJSON 不导出它们。机制在 `Actions/FamilyRules.cs`：卡在自己的文件里申报（`FamilyRules.Declare(card, CardFamily.Protoss)`，衍生牌也申报），引擎别处只问 `FamilyRules.Is`；两个辅助给用它的卡：`CostLess`（「你的某族某种牌费用减少 N」，手牌加牌库，或只手牌）和 `RemovedWhenPlayed`（打出那一种牌时撤掉，写法同血帆桨手）。星际研究者（`GDB_728`）原来按卡牌 ID 列的七张圣契改成了问它。`family` proof；九张卡：奥尔多侍从 `BT_020`、斩星巨刃 `GDB_726`（圣契本局减 1）、光子炮台 `SC_753`、建造水晶塔 `SC_755`、护盾充能器 `SC_759`（下一张星灵牌减 2；「本回合」靠一回合效果的标签 362）、坑道虫 `SC_015`、孵化池 `SC_000`（联赛里第一个有行为的场所）、明澈圣契 `GDB_137`、神性圣契 `GDB_138`。读法和没做的见第 9 节。
- [x] **E22 一个回合的触发批次等决定（2026-12-13 夜完成，见第 3 节「修的结果」）**：起因是完全可模拟的对战重打后的 7 局，三种异常。回合开始时感知宝珠（`SCH_259`）的选择挂着，排在它后面的米斯塔·维斯塔（回合开始时自动施放）照常执行，抛 `Cannot autoplay over a pending decision`；纯净龙巢的旧式发现开在宝珠的选择上，答的时候抛 `Suspended effect decision does not match its frame`；顺序倒过来，宝珠抛 `Cannot start a suspendable effect over an existing choice`；回合结束时旧式的选择（`Controller.Choice`）活到下一回合的抽牌（`DiscoverRealRules.TryReplaceNormalDraw`）。规则出处（社区 Advanced rulebook 的回合结构，2026-12-13 下载原页读过，引文对照过）：「End of Turn Phase: All 'end of turn' Triggers (as well as the special case Shadow Madness) are Queued and resolved.」「Start of Turn Phase: All 'start of turn' Triggers (including Corruption and Nightmare and Competitive Spirit …) are Queued and resolved.」「Draw a Card Phase: Your opponent draws one card, and any consequences are resolved now.」一个阶段的触发排成一队依次结算，上一个留下的选择答完才轮到下一个，阶段之间也是这个次序。设计（比当时报的那一条宽：回合开始和结束一样，等的是任何一种决定，停下的是整批）：批次里留了决定的触发让后面的等，任务队列停下后面的任务（`TaskQueue.ParkRest`、`HoldCurrentQueue`），触发派发停下后面的触发（`GameEventBus.RaiseBatch`）；回合的其余部分也等（`TurnStartWaiting`、`TurnEndWaiting`）；答完接着走（`Game.ResumeHeld`，只在答的时候调），批次在下一个决定处再停；复制一局时带着等着的批次（`TaskQueue.CloneHeld`、`GameEventBus.RestoreCloneSubscriptions`；实体用 `Game.CopyOf` 找副本，控制器不在 `IdEntityDic` 里）。规则和出处写在 `Actions/TurnStartChoiceRules.cs` 的注释里，proof `turn-trigger-batch`（回合开始三种顺序、回合结束四种、挂起时复制一局；把挂起换掉的那次对照里，读到的前五段都不成立，报的就是上面三种异常）。
- [x] **E23 荣誉击杀（Honorable Kill）**：魔导师晨拥 `AV_200` 的技能奥术爆裂 `AV_200p2` 先碰到，卡面「Deal $2 damage. Honorable Kill: Gain +2 damage.」（2026-12-13 夜完成，见第 2 节）。规则出处（Hearthstone Wiki 的 Honorable Kill 页，2026-12-13 下载原页读过）：「Honorable Kill triggers when a minion or spell deals exact damage required to kill a character, during the owner's turn.」「Overkilling a character will not trigger Honorable Kill.」「Honorable Kill also triggers when you reduce a hero to zero health.」判定在伤害结算那一处（`Model/Entities/Character.cs` 的 `TakeDamage`，引擎判 Overkill 的地方），卡侧是 `card.HonorableKillTask`（`Actions/HonorableKillRules.cs`）。`honorable-kill`、`card-AV_200`。两条读法在第 9 节。
- [x] **E24 「你的英雄本局对战攻击过几次」（hero attacks counter）**：裂魔者库尔特鲁斯 `AV_204` 先碰到，卡面「Battlecry: Summon two 1/4 Demons with Rush. (Improved by your hero attacks this game.)」（2026-12-13 夜完成，见第 2 节）。并进 E18 的本局计数：`Actions/GameCountersRules.cs` 的 `HeroAttacks`（标签 34813），记在引擎提交攻击的地方（`Actions/Attack.cs` 两处）。规则出处是库尔特鲁斯卡页的补丁记录（2026-12-13 下载原页读过）：「Fixed a bug where Kurtrus, Demon-Render would not upgrade if the attack did not cause damage (such as attacking into a Divine Shield or a Bulwark of Azzinoth).」（没造成伤害的攻击也算）、「Fixed a bug where Kurtrus, Demon-Render counted times your hero was attacked as well as times you attacked with your hero.」（被攻击不算）。`hero-attack-counter`、`card-AV_204`。
- [x] **E25 英雄技能的「复原此技能」（refresh）**：库尔特鲁斯的技能陨烬之怒 `AV_204p`「在本回合中+$a2攻击力。在一个友方随从攻击后，复原此技能。」（2026-12-13 夜完成，见第 2 节）。机制在 `Actions/HeroPowerRefreshRules.cs`：技能位上的技能这一回合又能用，卡侧 `Trigger = HeroPowerRefreshRules.AfterFriendlyMinionAttack()`。规则出处（Ashfallen's Fury 页和 Hero Power 页，2026-12-13 下载原页读过）：「Usually you can only use each Hero Power once per turn.」「At the beginning of the player's turn, it flips back up to indicate it is usable once more.」。`hero-power-refresh`、`card-AV_204`。第 9 节「雷诺技能一回合多次用」里等的那一个机制就是它。
- [x] **E26 手牌锁（hand lock）**：公诉人梅尔特拉尼克斯 `MAW_014`（7 个牌表版本），卡面「战吼：你的对手在其下回合中只能使用最左边和最右边的牌。」（2026-12-13 夜完成，见第 2 节）。规则出处（Hearthstone Wiki 的 Lock in hand 页和卡页，2026-12-13 下载原页读过）：「Lock in hand is an ability that renders a card unable to be played from hand.」「Cards that are locked in the hand can still forcibly be put into play by effects like Dirty Rat.」机制在 `Actions/HandLockRules.cs`：附魔牌在自己的文件里申报（`HandLockRules.Declare(card)`），引擎在三个出牌入口问 `BlocksPlay`（`Actions/PlayCard.cs`、`Controller.Options`、`Playable.IsPlayableByPlayer`），期限是 `HandLockRules.Expiry()`——被限制的玩家自己的回合结束撤掉，不用回合数记。`hand-lock`、`card-MAW_014`。读法和一条近似在第 9 节。
- [x] **E27 伤害上限（damage cap）**：脱罪力证 `REV_504`「直到你的下个回合，你的英雄每次只会受到1点伤害。」（2026-12-13 夜完成）。规则出处（Hearthstone Wiki 的 Damage 页、社区规则书 Advanced rulebook 的 DH7，2026-12-13 下载原页读过）：「Animated Armor triggers if the Damage Event has a proposed damage greater than 1, reducing the proposed damage of the Damage Event to 1.」「Just before a Damage Event is created, Predamage triggers will queue and resolve in play order.」「Additionally, Animated Armor has an early priority.」机制在 `Actions/DamageCapRules.cs`：卡侧 `DamageCapRules.Declare(card, n)`（带光环的随从，或挂在英雄身上的附魔），`DamageCapRules.HeroCap` 在 `Model/Entities/Character.cs` 的 `TakeDamage` 问一次，在护甲和受击前的触发（冰块）之前。引擎原先在 `Actions/CombatRules.cs` 里写死了两张卡的 ID，这次改成声明，活化铠甲 `LOE_119` 一起搬过来（`engine-ids` 少两处）。引擎原先让伤害转移者（博尔夫·碎盾）先接走整击，规则书的例子是「If you have Animated Armor and Bolf Ramshield, regardless of order of play, your Bolf Ramshield will intercept 1 damage.」，这次改掉：上限先压，转移者接走压过的那一下。`damage-cap`、`card-REV_504`。读法在第 9 节。
- [x] **E28 奥秘不会被揭示**：无语的证人 `MAW_032`「奥秘不会被揭示。」（2026-12-13 夜完成）。规则出处（Hearthstone Wiki 的 Secret 页，2026-12-13 下载原页读过）：「…which only takes place when a specific event occurs.」「In such cases, the Secret will simply remain in place without taking effect, revealing itself, or giving any indication that its trigger condition was met.」机制在 `Actions/SecretRevealRules.cs`：卡侧 `card.SecretsCantBeRevealed = true`，两处问 `RevealBlocked`（`Triggers/Trigger.cs` 派发奥秘的触发之前、`Actions/CounterRules.cs` 的 `First`）。卡表把它标成光环，沉默了就不算。`secret-reveal`、`card-MAW_032`。读法在第 9 节。
- [x] **E29 配药（potion craft）**：混调师 `VAC_523`「战吼：制造一张法力值消耗为（1）的自定义药水牌。」（2026-12-13 夜完成）。规则出处（Hearthstone Wiki 的 Mixologist 页和 Kazakus 页的 Notes，2026-12-13 下载原页读过）：「Mixologist works exactly like Kazakus, but instead of picking between a 1, 5, and 10-Cost spell, you always craft a 1-Cost spell.」「The player is then presented with 3 of 9 or 10 possible spell effects, and must choose one.」机制在 `Actions/PotionCraftRules.cs`：`PotionCraftRules.Craft("<药水的 ID>")`，两次选成分（卡扎库斯 1 费的成分池，每步三张，第二步的池里没有第一步选中的），拼定义走 `GeneratedDefinitionRules.Potion`。`potion-craft`、`card-VAC_523`。
- [x] **E30 交易之后（after trade）**：铁匠锤 `DED_527`「可交易。在你交易此牌后，获得+2耐久度。」（2026-12-13 夜完成）。规则出处（Hearthstone Wiki 的 Tradeable 页的备注，2026-12-13 下载原页读过）：「After trading, the player will draw the top card of their deck. This counts as a normal draw action. After drawing, the Tradeable card is placed into a random spot in the deck. Unlike most moving between zones effects, the card does not lose any enchantments when traded.」机制在 `Actions/TradeRules.cs`：卡侧 `card.AfterTradeTask = <任务>`，`Tasks/PlayerTasks/TradeCardTask.cs` 在交易全部走完之后调。同一批把黑水弯刀 `DED_004` 和狗狗饼干 `CORE_DED_009` 的「交易之后」从近似改到这个触发上。`after-trade`、`card-DED_527`。读法在第 9 节。
- [x] **E31 发现之后（after discover）**：游侠斥候 `GDB_841`「在你发现一张牌后，获取一张它的复制。」（2026-12-13 夜完成）。规则出处（Hearthstone Wiki 的 Discover 页和卡页的 Notes，2026-12-13 下载原页读过）：「Players cannot choose not to take one of the cards offered by a Discover effect. They must choose one of the options.」「Essentially, if a card says "Discover" and the player picks a card, Rangari Scout generates a copy of that card.」机制在 `Actions/DiscoverRules.cs`：新触发 `TriggerType.AFTER_DISCOVER`，卡侧 `DiscoverRules.AfterDiscover(<任务>)`，事件在 `Actions/DiscoverRealRules.cs` 的 `Completed` 发；宝库闯入者 `TLC_483` 原来由引擎扫全场点名，这次改成卡自己声明（`engine-ids` 少一处）。`after-discover`、`card-GDB_841`。缺口在 2026-12-13 深夜补上了（负责人定「要按照真实实现」）：在引擎进程里量，卡面写「发现」的联赛卡 50 张，17 张的发现配方原先没有按发现记——Func 配方没带准备步骤的（`BT_021`、`REV_253`、`ETC_532`、`ETC_080`、`TTN_302` 和熔锻版、`TTN_430` 和熔锻版）、在卡自己的任务里开选择的（`GIFT_07`、`GIFT_11`、`VAC_304`、`DS1_184`）、固定选项没有挂钩的（`GIFT_02`、`GIFT_06`、`CORE_GIFT_06`）、在现有实体里选而没记的（`TOY_054`、`GDB_451`、`GDB_479`、`VAC_408`、`VAC_959`）。做法：`DiscoverThenContinueTask` 的固定选项构造多一个准备步骤参数；在现有实体里选的卡在自己的文件里声明 `LeagueChoices.DiscoverPick(card)`；事件的「你」改成按发现的人判（`TriggerSource.FRIENDLY_EVENT_SOURCE`，西塔尔换牌时选对面手牌的那一段也是你的发现）；追踪术 `DS1_184` 的校正版（卡表文本是「发现一张你牌库中的牌」）有了自己的行为文件和 `card-DS1_184`。卡面不是「发现」的不发：经理马林（选一件神奇的宝藏）、酒保鲍勃（选一个动作）。完整性由 `league-discover-event` 守：扫 50 张，没有不带记号的配方；每张改过的卡在自己的 proof 里有一段「选完发一次、带着选中的那张」。历史事实流里，新记的那十几张配方所在的对局会多出一条发现完成的事实。
- [x] **E32 任务线的下一段直接进任务位（questline step）**：三条任务线——恶魔之种 `SW_091`、一决胜负 `SW_039`、寻求指引 `SW_433`——的中间段（2026-12-13 深夜完成，见第 2 节）。负责人定「要按照真实实现」。规则出处（Hearthstone Wiki 的 Questline 页、The Demon Seed 页、Final Showdown 页，2026-12-13 下载原页读过）：Questline 页导语「Right after the player completes a condition, the Questline immediately puts the next step into play. This process repeats until it reaches the final step, which rewards an uncollectible elite card.」；同页 Notes「Over-achieved progressions are not carried to the next questline's steps.」「Only one Questline can be in play per hero at a time. Any Questline currently in play must be completed before a second Questline can be played.」「If you try to use a Quest card while a Questline card is active, you will get a "You already have a quest active!" error, and vice versa.」；The Demon Seed 页 Notes「Once the taken action is resolved, this advances to the next Questline part.」；Final Showdown 页 Notes「The Questline steps will complete only after the draw event is fully resolved.」做法：奖励多一种 `QuestRewardKind.NextStepIntoPlay`（`Model/QuestDefinition.cs`，奖励牌是下一段的 ID）；一段凑满，`QuestRules.Advance` 把完成的收进坟场，`QuestRules.InstallNextStep` 把下一段装进任务位（进度从 0 起、触发器激活，不进手牌、不花费用、不等手位）；末段的奖励牌照旧进手牌、手满等空位。完成的那一下不数进下一段（事件总线按派发前的订阅快照送，当场挂上的触发器收不到；伤害记账的事实先送完），一次报告里的超额不结转。引擎原先的走法都不是线上的：恶魔之种和寻求指引是下一段进手牌、再花 1 费打出，一决胜负是把下一段洗进牌库。同一次修了 `QuestRules.CanInstall` 的独占：原先只拒同一条的复制，现在任务线在位时另一条任务线和普通任务都拒，任务在位时任务线也拒。其余 13 处「一张牌进手牌」的任务登记是普通任务的奖励牌，没有动。`questline-step`（六个直接场景）、`card-SW_433`，术士和恶魔猎手两个职业 proof 里的任务线场景跟着改了期望值。读法和没有可对的在第 9 节。
- 剩下的单卡缺口按用量（2026-12-13 傍晚重量，按牌表版本数，共 13 张；类 F 五张和类 A 九张当天傍晚做完，类 B 五张当天夜里做完，类 D、E、C 的八张当天深夜做完，13 张清零）：凯瑞甘 `SC_004` 14、寻求指引 `SW_433` 8、公诉人梅尔特拉尼克斯 `MAW_014` 7，其余在 5 个版本以下。用量最多的那几张（雷诺、感知宝珠、无界空宇、剑圣奥卡尼、锋鳞、古夫）各先碰到的机制 2026-12-13 都做完了（E14 到 E19；异议 `MAW_006` 一并补上），设计和出处写在上面。用量最多的雷诺 `WW_0700`（59 个版本）2026-12-13 做完（E14）；近似原型 XL HL Leoroxx Hunter 里的三张核心系列牌（`CORE_LOE_011`、`CORE_FP1_030`、`CORE_REV_018`）同一天补上，各一个 `card-<ID>` proof。还有几张单卡踩到的缺口：交易之后的触发（`DED_527`、`CORE_DED_009`）、发现完成后的挂钩（`GDB_841`）、「英雄每次只受 1 点伤害」的上限（`REV_504`）。探底现在是逐张卡写的，要不要并成通用机制一起定。（2026-12-13 夜：这三处都做成了机制，E30、E31、E27。）
- 接下来几张先碰到的东西（2026-12-13 查到）：感知宝珠 `SCH_259` 的「回合开始、抽牌之前的选择会等」和无界空宇 `GDB_142` 的本局计数当天做完了（E15、E18）。剑圣奥卡尼 `TSC_032` 的反制（E16，连异议 `MAW_006`）当天夜里做完了。锋鳞 `TTN_924` 的费用下限（E17）和古夫 `AV_205` 的上限设为 20、抉择的英雄技能（E19）当天深夜也做完了。到这里「接下来几张先碰到的东西」都做完了；再后面几张各先碰到什么，按用量做到它们时再查（交接写在第 2 节最后一条）。

### G 引擎不认卡牌 ID（负责人 2026-12-13 定：可以机制唯一、卡唯一，但不允许写死 `if id == xxx`，不要补丁式的实现；审查做完，闸已加，清理没开始）

- 规则：卡牌定义（`CardSets/`）之外，引擎代码不点名卡牌 ID。一张卡通过自己文件里的声明告诉引擎它是什么（`card.<属性>`、一个标签、`Rules.Declare(card, …)`，照 `card.TitanAbilities`、`card.ForgeTarget`、`ObjectiveRules.Declare` 的样子）。一个特例是机制还是概括错了，看它缺的是哪一样：缺的是卡的一个属性、或效果给的一个状态，就是概括错了，补上那个维度；是引擎里没有的规则，就是机制，照 E 组的做法做成声明的机制。两种情况 ID 都只留在卡自己的文件里。
- 现状（2026-12-13 量；清单在 `private/audit/`，不入库；重量的办法写在 `tests/league/EngineIdsProof.cs` 里）：1181 行里 1456 次。按目录：Actions 630、Loader 482、Model 148、Presentation 72、Tasks 60、Kettle 34、Config 22、Effects 5、Conditions 3。其中「`==` / `case` 分支」形态的 256 行逐行看了，分五类：

| 类 | 形态 | 行数 | 判定 | 正解 |
|---|---|---|---|---|
| 1 | 机制文件里按 ID 查表、分派，回答「哪张卡是某类」：抉择的选项牌表 `Loader/ChooseOneOptions.cs`（17；2026-12-13 起卡可以先声明 `card.ChooseOneOptions`，E19 古夫的技能第一个用，表只留给还没搬的上游卡）、黑暗恩赐 `Model/DarkGifts.cs`（16）、克苏恩的技能牌 `Actions/CthunRules.cs`（13）、拼装 `Actions/AssembleRules.cs`（8）、经典格式的两张表 `Loader/ClassicCardRules.cs`（23）和 `Loader/ClassicMatchCatalog.cs`（11）、`Tasks/SpecificTask.cs` 里的老卡逻辑（13）等 | 122 | 多数是真实的机制，声明的方式错了；经典格式两张表和 SpecificTask 那部分是定义放错了地方 | 卡侧声明；定义搬回卡的文件；别名表进数据 |
| 2 | 用附魔牌的 ID 找「身上挂着某个效果」再读数值（`AppliedEnchantments.FirstOrDefault(e => e.Card.Id == "XXXe")`） | 45 | 概括错了：引擎对「持续效果」的概括是「一张附魔牌」，读的一方只能认牌的 ID | 效果声明它给的状态（带名字和数值的标签），读的一方问状态。`BonusEffects.HasState` 已经有标签式的一半，`|| Card.Id == "CATA_206"` 是没写标签那张卡的补丁 |
| 3 | 扫全场找某张牌，代替光环、关键字（`CombatRules` 里 `BoardZone.AnyInteractable(m => m.Card.Id == "LOE_119" && …)`） | 12 | 概括错了：光环系统本来有通用机制 | 卡上的光环写进控制者的效果总量，读总量 |
| 4 | 通用步骤里的单卡例外（`CastSpell.cs` 排除六张法术、`CostRules.Memory` 的 case 清单、`DiscoverThenContinueTask` 里的 `TLC_464` 和写死的「刷新」反伤、`ObjectiveRules.CopyComposition` 的 `CAP_405tb` 前缀等） | 69 | 逐条看：缺一个维度的补维度（卡属性）；确实是独特规则的做成声明的机制 | 逐条 |
| 5 | 快照、重放、表现层按 ID 认续接种类（`Model/Rewind/RewindRules.cs`、`Kettle/PowerHistory.cs`） | 8 | 概括错了 | 按声明的续接种类 |

- 联赛自己的代码里也有同一形态的：`DeckbuildingRules` 里「哪些卡改构筑」是一张 ID 表（乐队经理、奇利亚斯、雷纳索尔、核心版雷纳索尔、阿扎莉娜），照规则该改成卡侧声明。
- 闸：`engine-ids` proof，基线 1456（按目录的数写在 proof 里）。多一处就不过；清理之后把基线改小，在提交说明里说。改小过两次：1455（猛虎之灵的虎带着数值）；1452（2026-12-13 夜，类 D、E、C 那一批，Actions 630 → 627——`CombatRules` 里写死的活化铠甲和博尔夫·碎盾、`DiscoverRealRules` 里扫全场找宝库闯入者，三处扫全场都改成了卡侧的声明，E27 和 E31）。
- 顺序（建议，等负责人定，见第 9 节）：① 联赛对局会走到的——`DiscoverThenContinueTask`（联赛的发现续接都走它）、`CastSpell.cs` 那六张、`CostRules.Memory`、`BonusEffects`；② 第 2 类改成状态标签，最机械、收益最大：现在读的是附魔实体，History 关着的时候普通的属性附魔不生成实体；③ 第 1 类里接着要用的先做：抉择的选项牌表（古夫的技能要用）；④ 第 3 类；⑤ 第 4 类逐条；⑥ 经典格式两张表、SpecificTask（定义搬回去）和第 5 类最后。不在对手池里的上游卡（经典格式的表、泽瑞斯的牌库）不碰，闸看着就行。
- 真实机制的例子（做成声明的机制，不是删掉）：萨弗拉斯的英雄技能用完换回原来的（`BasicHeroPowerRules.AfterUse`）、`JAIL_398` 的抽牌替换（`DrawReplacementRules`）、`CATA_470t1` 这类拼装体的生成规则（`GeneratedDefinitionRules`）。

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

### M2 野猪术本体与全链路（进行中：2026-12-14 样本文件、行为克隆、导出 ONNX 和推理都有了，整条链路跑了一遍；PPO 加 V-trace 没做）

- [x] 实现第 3 节列的 9 张卡和 2 个衍生（`Story_09_RitualofDoom`、`SW_075`、`TSC_908`、`WW_092`、`WON_103`、`WW_441`、`MIS_027`、`TTN_463`、`BT_300`、`CS3_002t`、`SW_075t`），每张配 proof。T2 任务 3 到 6，2026-12-09 完成；液压压裂的结算 2026-12-10 按真实对局日志改过（第 2 节）。proof 在 `tests/league/` 的 `LeagueCardsProof`、`LeagueViscidusProof`、`LeagueFinleyDominoProof`、`LeagueElwynnBoarProof`；`CS3_002t` 没有自己的效果，由末日仪式的 proof 盖住。
- [x] 这套牌里效果也变了的旧卡要在联赛对局里用新行为（T2 任务 2、3）：`LOOT_017` 黑暗契约（回血 8）、`LOOT_417` 灾祸（5 费，只弃 2 张）、`BOT_568` 灵魂档案（抽到的牌是临时的；上游脚本已经是对的，只补 proof）。
- [x] 联赛跑法 `sim/league`：野猪术镜像自对弈，每一步之后可以查不变量（T2 任务 7，2026-12-09）。`league-selfplay` proof 钉着底线：牌表整套进对局、90 局内战都打完、同一个种子重放是同一局。接口见第 6 节。
- [x] 把每步的局面、合法动作、选的动作和胜负写成轨迹文件。（2026-12-14：样本文件 `solostone-samples/1`，`sim/league/Samples.cs`，每个决定一段，见第 6 节；`--log-dir` 仍是每局一行的结果。）
- [ ] 训练管线（行为克隆、PPO 加 V-trace、导出 ONNX）。（2026-12-14：行为克隆和导出 ONNX 有了，`tools/league/train`，第一代的数字在第 3 节；PPO 加 V-trace 没做，等负责人定第二段怎么做。）
- [x] 推理接回。（2026-12-14：插件已经不在了，接的是模拟器自己的接口，`NeuralPolicy` 读 ONNX，是一个 `IPolicy`。）
- [x] 在野猪术镜像上把“自对弈、轨迹、训练、ONNX、推理”整条链路跑通。（2026-12-14 跑了一遍：老师打、记样本、训练、对拍、网络自己打；数字和没过的线在第 3 节。）

### M3 补齐 32 个对手原型（进行中：16 个批次已合入，2026-12-12；工作流由负责人停掉）

负责人 2026-12-09 定了本轮的最终目标是多卡组模拟对抗（野猪术和其他主流狂野卡组的模拟对战都要能正确打完），所以这一节提到训练的前面，对应第 10 节的 T6。第一批（9 张有定义没行为的卡）2026-12-10 完成，见第 2 节。2026-12-12：工作流跑的 16 个批次全部合进 `main` 并推送，工作流在验收这一步由负责人停掉，验收的数字和文档这一步没有做；还剩 74 张卡没有行为（批次 01 到 03 的 61 张，多数缺引擎级机制；各批跳过的 13 张）。卡牌这一块改成先做上面的 C 组；2026-12-12 下午负责人定：这些卡不丢下，走卡牌管道逐个补（下面的 C8、C9 和 E 组），法术迸发试点做完后是 71 张；原来的补卡工作流没有叫恢复。开工前先用 `tools/league/coverage/` 重新量一次缺口：第 3 节的数字是补卡之前量的。

- [x] 给有定义没行为的 9 张卡补行为：`ULD_726`、`DRG_056`、`DRG_024`、`DRG_204`、`ULD_286`、`ULD_717`、`DRG_071`，以及副牌组里的 `DRG_082`、`ULD_156`（后两张是 T0 复测新发现的）。（2026-12-10 完成，见第 2 节）
- [ ] 每个原型最常见版本的缺卡（约 300 张）。
- [ ] 其余版本、副牌组和近似卡池里的卡（累计 356 张牌表缺卡，最多到 413 张）。
- [ ] 牌表用到的引擎级机制：通用副牌组（`TOY_330` 奇利亚斯、`ETC_080` 乐队经理）、雷纳索尔王子（`REV_018`，40 张牌组和 40 血）、灌注、锻造、挖掘、法术迸发、狂乱、终场、快枪、荣誉击杀、星舰、迷你化、法力饥渴、通用泰坦技能。（2026-12-12 夜：法术迸发、注能、熔锻、腐化、微型化、巨型化、压轴、快枪、法力饥渴、绽放已经有通用支持，见 E1–E9；清单里还剩通用副牌组、雷纳索尔王子、灌注、挖掘、狂乱、荣誉击杀、星舰、通用泰坦技能；同夜 E10 副牌组、E11 雷纳索尔王子、E12a 泰坦技能做完以后，还剩灌注、挖掘、狂乱、荣誉击杀、星舰；2026-12-13 E13 星舰做完以后，还剩灌注、挖掘、狂乱、荣誉击杀。）
- [ ] 复核剩下 29 张效果文本变了的校正卡的脚本。
- [ ] 高方差的橙卡可以先写近似版，登记在 `docs/CARD_FIDELITY.md`，之后补精确版。
- [ ] 出口条件：所有牌表都能加载；AI 互打的循环赛跑完没有崩溃；各原型胜率与 HSMonk 相差超过 5 个百分点的要查原因。

### M4 多卡组对抗联赛训练（没开始；训练路线 2026-12-15 已定，设计见 `docs/superpowers/specs/2026-12-15-advisor-league-ppo-design.md`；它的阶段 0.3 自 2026-12-16 起是价值网络 V2，设计见 `docs/superpowers/specs/2026-12-16-value-network-v2-design.md`，V2 达标之前不开 PPO；行为克隆的冷启动 2026-12-14 先做了第一代）

- [ ] 前提（2026-12-13，分支 `exp/exact-matchups` 上量的，见第 3 节「完全可模拟的对战实测」）：清单里 101 局的 95 局当晚修掉了（6 类），结果错的那一条也修了，`league-boarlock-sword-loop` 通过；重打整张矩阵剩下的 15 局、7 类（第 3 节）2026-12-13 夜也修完了（E22 一并做了），再打一遍 39,060 局全部打完；六个对手原型各有会攒组件的策略，并各有一条主线的直接场景证明。
- [ ] 野猪术专用网络和共享对手网络。
- [x] 行为克隆冷启动（第一代，2026-12-14：老师是线策略，不是搜索机器人，第 3 节）。它只是把老师学了个大概：同种子胜率比老师低 3.6 个点，空转要靠护栏挡住，对手还是贪心，谁也没有「一起成长」。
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
- 2026-12-14 已定：要记录赢法和输法；对快攻、控制、组合技三类对手的权重不一样；某些卡在特定对局里特别好用的程度、先后手的差别，也都是权重（原话在第 1 节；量出来的两张表在第 3 节「先后手和单卡的权重」）。
- 2026-12-14 晚已定：以后改已有卡牌的行为，都要改成现在规范的「两个指纹」形式的卡牌（原话：“后续已有卡牌的修改都要修改为现在规范的两个指纹形式的卡牌”）。我的读法（写在 `AGENTS.md` 的 Cards 一节，等负责人确认）：先把卡改成单独文件 `Sets/League/<ID>.cs`、挂 `[LeagueCard("ID", dbfId, Version = "指纹", Corrected = …)]`、带自己的 `tests/league/Cards/<ID>.cs`，不在旧的批量登记、多卡文件或上游 `*CardsGen.cs` 里就地打补丁；引擎层面的错照旧修在 `Actions/<Mechanic>Rules.cs`，不动卡文件。两个指纹的拆分（行为的、数值的）本身还没有做（上面 12-12 那一条），要不要在做第一次这样的修改之前先把它做了，等负责人定。
- 2026-12-14 晚（等负责人定的三条，也记在 2.1 的「等负责人定」一行）：① 上面那个拆分先不先做；② 「接着比」模式跳过一张抽牌的卡之后，对手手里抽上来的牌和费用补不回来（`league-replay` 里故意弄坏古尔丹之手那一步，后面连锁 33 行），要不要让重演器照记录重建手牌；③ 贪心策略的循环保护改变了贪心的对局，要不要量一下它多久触发一次、要不要重打第一代的胜率表。
- 2026-12-15 已定（负责人：测试开发、多 agent 开发浪费 token，流程慢，要优化）：用量变成一条命令（`tools/league/cost_report.py`，读本地用量库的只读副本；最近 7 天 46.3 亿 token、20,348 次请求，99.6% 是重复发送的上下文，其中 98.7% 走缓存——大头是上下文总量乘回合数，不是缓存失效）。两个实测锚点进了 `AGENTS.md`（新节 "Dispatching agents"）和 `docs/PITFALLS.md`：① 一个 workflow 环节的 9 条并行写 lane 共 11.4 亿；② 「添加术士五费以上亡语卡」（sess_c37d8aff）一个会话不换、上下文滚到约 39 万 token，396 次请求花 1.55 亿（输出只占 0.3%），同类工作设计定稿后交给新子代理（E11）是 57 次请求 470 万。落地的规则：一组卡一个会话然后换新、写路径串行优先、整文件一次写、数字交给确定性闸门、修 2-3 轮不上就停下报告、子代理报完即停（TaskStop）、agent 运行中不动它已加载的文件（改一个字节就重算整个缓存）。外部方案查过（Cognition 的「别建多代理」、按任务类型分层选模型、按「每完成一个任务的总开销」计量），方向一致，没有引入新工具。等负责人定：① workflow 的并行写 lane 改不改成串行单车道（最大单一浪费源，要改的是 workflow 脚本本身）；② AGENTS.md 的 Pitfalls 段压缩成一行索引（12-13 下午那条 D2；现在每轮提示词约 1 万 token、98.7% 走缓存，压缩收益比当时估的小，但不为 0）；③ workflow 模板要不要强制两个参数：每环节 lane 数上限、每条 lane 的 token 预算（现在的脚本里没有预算这个概念）。
- 2026-12-09 已定（T2 的三个口径）：埃尔文野猪的计数只算自己一方的，对面死掉的不算；芬利换牌时手牌最后抽到的那张（最右边）放到牌库最底，牌库最底那张进手牌最右边（后半句是按同一个对应关系推的，负责人没有单独确认）；多米诺效应整条链打完后统一结算死亡。
- 2026-12-10 已定（M3 第一批，死亡之影）：抽牌烧牌路径（手牌满）不结算 TopdeckTask（`Actions/Draw.cs` 的 CompleteDraw 只在卡进了手牌时结算），被烧掉的暗影/地雷/炸弹都不施放。零售规则里「抽到时施放」被烧也会触发，负责人拍板不改：引擎口径就是烧掉的不施放，所有 casts-when-drawn 卡一律如此。
- 2026-12-12 已定（卡牌这一块的新任务）：① 卡牌按卡牌版本、一张卡一个 `.cs` 维护，不是都堆在一个文件里；② 建一个能更新的卡牌数据库，每次有补丁或新版本都能发现哪些卡改了、哪些是新增的；③ 现在的测试有问题，补丁上线以后之前的测试怎么办、随机发现和随机释放怎么判断、测试怎么保证正确性。补卡的工作流当天 10:37 在验收时由负责人停掉，没有叫恢复就不要恢复。任务在第 8 节 C 组。
- 2026-12-12 已定：卡牌编译器优先级最高——“简单卡牌，修改等，可以使用编译器，自动生成，只有复杂效果，才需要手动生成完成”。
- 2026-12-12 已定：编译器的入口是卡牌 ID，输入一批、批量生成，并和已经实现的卡牌对表，看这一批是否完毕。
- 2026-12-12 已定：编译器和现在的引擎结合，执行走卡牌行为。两个做法（生成器放进引擎解决方案的 C# 小程序，或者留在主机的 Python）里，负责人选了前者。
- 2026-12-12 已定：“所有卡都是一个规则，一张卡一个 .cs，带版本指纹。”编译出来的简单卡也是单独的 `.cs`；它们只有一份数据、没有 `.cs` 的做法被否掉。
- 2026-12-12 已定：16 个按批写的 proof 现在就拆成每张卡一个；引擎里加一个只给测试用的随机开关（指定取第几个结果）；主会话带几个子代理做，不用工作流。
- 2026-12-12 已定：让 GitHub 连得上的小程序用便宜的子代理做，只改和 GitHub 有关的设置，其他网络配置不动。
- 2026-12-12 下午已定（卡牌这一块的做法，接着上面几条）：
  - 覆盖率按管道口径算：规则直接编出来的、代理照管道的工单写的都算自动化，目标 80% 以上。
  - 缺引擎机制的卡不丢下，纳入管道逐个做；每个机制先出设计给负责人定，再做引擎，再做卡（第 8 节 E 组）。
  - 版本指纹拆成两个：行为指纹由卡文件钉住；数值指纹单列，只改费用、改身材的补丁由生成器重新生成，不用动手写的文件。
  - 顺序：先做引擎机制，从法术迸发试点开始。
  - 完成标准：proof 加冒烟；真实对局重放只抽查。验证靠真实对局日志加对战模拟。
  - 文本清洗：先用现成的 8B 模型量（300 句话当考题、约束解码、量出准确率），不够再考虑微调，不先训练。
  - 规则有疑问就去网上找明文（卡牌维基、规则书），不猜。法术迸发的两处（效果施放的法术算不算、被奥秘打死算不算）就是这样定的，出处记在第 2 节。
  - 用沉默法术沉默带法术迸发的随从，沉默不触发它的法术迸发（那一张法术自己也不触发）。
  - 把引擎机制做完（E 组）：按对手池里的用量从多的做起，规则有疑问就搜索确认，不用每个机制停下来等设计确认。
- 2026-12-12 夜已定（看乐队经理的做法时）：按纸面——多带三张，战吼选一张进手牌；再发动是二选一，然后是最后一张，乐队空了再发动不起效果。实现就是这个流程。
- 2026-12-12 夜已定：单个引擎机制可以交给便宜的子代理实现（省主会话的上下文）；子代理要用省 token 的 MCP，并且带上踩过的坑和经验。从 E11 起照这个做。
- 未建模（2026-12-12 夜，雷纳索尔王子，E11；主会话定的做法，不是负责人的决定）：40 张的牌组数量引擎不检查——引擎对狂野的任何牌组都不查张数，只管开局 40 血、双卡拒开和乐队黑名单；查张数是构筑端和工具的事。
- 等负责人定（2026-12-12 夜提出，副牌组的几处读法，不影响现在的对局）：① 乐队里同一张牌放两张时，发现里只列一次（照上游 `JAIL_831` 的写法，Wiki 没写；环境统计里 87 副乐队都没有重复）；② 外观件只记不用（Wiki：纯粹是外观）；③ 乐队按职业卡和中立卡校验，死骑的符文限制没有建模（Wiki 说死骑要守符文；环境里的乐队都过）；④ 合成后的奇利亚斯在快照续接（换进程重放）那条路上没有试。
- 等负责人定：C2 的生成器是现在接着收尾，还是等标注管道（C8）做出来一起做。（E 组不用一个一个问了：2026-12-12 已定把引擎机制做完。）
- 等负责人定（2026-12-12 夜提出，泰坦的几处读法，E12a；不影响现在的对局）：① 三个技能在卡面上的顺序——维基的表按字母排，看不出顺序，引擎照卡表的衍生编号（`t2` 送入虚空、`t3` 地狱火、`t4` 军团入侵），暴雪给泰坦技能牌编号照卡面顺序发，这是子代理的读法；② 军团入侵在先后用「地狱火！」时，地狱火算不算「从扭曲虚空召唤的恶魔」——卡面自己写着 from the Twisting Nether，算（+2 生命和嘲讽）；③ 多个传送门时军团入侵给谁——Wiki 的优先级规则（各找各开的门、没有门共享）只在一扇门（常态）时等价，引擎取最左边一个友方传送门，代码里有「近似：」注释；④ 冻结的读法——Wiki 说「Frozen Titan skips its next action」，引擎冻结时技能和攻击都不给、解冻后照旧，与「跳过一次行动」一致。
- 等负责人定（2026-12-12 夜提出，E12b 的几处读法；不影响现在的对局）：① 扫出历史（阿曼苏尔 `TTN_429t2`）对手只有一个随从时给不给用——Aman'Thul 的页面没有写，引擎照简报的读法：少于两个就不给用（目标的可用性谓词）；② 阿曼苏尔「随从用了泰坦技能之后」的发现进手牌——现成的 `DiscoverType.LEGENDARY_MINIONS` 是寻宝宝藏王冠的效果、选项动作是召唤，阿曼苏尔用发现任务的 Criteria 构造配 HAND；③ （2026-12-12 夜审查时撤掉，不再是读法）塑造星辰（`TTN_429t`，非泰坦随从）和天空之王（`TTN_800t2`，另一个随从）的技能目标里不列泰坦：子代理原先让泰坦自己留在候选里、选了没效果，并把它记成了读法；现在 `Controller.Options` 的泰坦段判技能牌的 `SourceTargetingPredicate`（同手里打出的牌的那一条），两张技能牌各写一条——`REQ_NONSELF_TARGET` 对技能牌只是「要有目标」，不排除自己；④ 混乱触须（`YOG_514`）「Improve your future Chaotic Tendrils」的成长数值——Wiki 的页面没有写怎么长，上游 `ChaoticTendril` 的实现（施放法术的费用随触须等级 1 到 10 长、身材不变）照用，引擎里没有另写；⑤ 扫出历史的第二个目标是续接的选择，选项是牌不是实体，同名随从只列一次、移走场上第一个同名的（同名的除了这一局攒下的状态没有分别）——选择机制的形状；⑥ E12b 的发现类池子：阿曼苏尔的传说随从发现的池子按发现任务的口径 493 张（3 是一次给出的选项数，不是池子的大小——审查时更正并让 proof 印出池子的大小；它不是薄的池子），6 费随机随从池 201 只、随机法术池 1085 张；⑦ 沙加恩之怒（`TTN_800t3`）「抽三张过载牌」抽的是牌库顺序里最先的三张（投资良机的 `LeagueDraw.First`），不是从过载牌里随机挑三张——近似（代码里有 `// 近似：` 注释），游戏里是否随机没有查到出处。
- 读法和没建模的（2026-12-13 提出，星舰，E13；都不影响现在的对局）：① 等待发射的星舰不建实体、不占战场格——Wiki 说它在配件死时就被召唤、「functioning similarly to Dormant minions」，引擎里账就是那艘船，发射时才召唤合体后的随从；② 同回合就能发射——Wiki 写的是「At any point in the player's following turns」，引擎在配件死去的那个回合也给出发射，没有加「下一回合起」的限制；③ 发射之后才进手的恶火（抽到、生成）在手里不变身，打出去进战场时才换成恶蝠，这一步不带手牌里的附魔——近似；④ 账上只有十二个槽记配件的卡牌 ID，超过十二张时数值照加、发射效果只认前十二张——近似；⑤ 其余六个职业（死亡骑士、恶魔猎手、德鲁伊、猎人、潜行者、术士）自己那艘只是外观不同的船没有建模，都发中立的流亡者的希望（联赛里没有这几个职业的配件）——近似；⑥ 没建模：TITANS 时期带亡语的旧配件（星舰带着它们的亡语），联赛的牌表里没有这样的配件；发射减费的卡（「你的下一次发射星舰费用减少（2）」那一类）也不在联赛里，`StarshipRules.LaunchCost` 固定 5。
- 等负责人定（2026-12-13 提出，雷诺的英雄技能，E14；读法，对局已经能打完）：① 七种子弹「每回合切换」的三条规则——只在己方回合结束时换、对手的回合不换、不连续两次是同一颗——是爆炸博士页面对同一句话的说明，雷诺子弹的页面没有写，引擎照套；② 打出雷诺时手枪马上换成本回合的子弹（先上膛后战吼），依据是雷诺页面上的一条修正记录，页面上没有明写第一次换在哪一刻；另一种读法是手枪留到那个回合结束才换（上游爆炸博士在这个引擎里就是这样做）。真实对局日志能定这两处。
- 等负责人定（2026-12-13 提出，感知宝珠，E15；读法，对局已经能打完）：① 页面备注里「The card that the player draws from A New Fate is the second card to be drawn normally」标着要出处，引擎照卡面做：牌库顶那张放到牌库底之后，这个回合照常抽到的是下一张；② 牌库是空的时候不出选择（卡面没有写，页面上也没有）。贪心策略答这个二选一是随机的，要不要让它看局面（比如剩几张牌、牌库顶是什么）是训练新设计的事。
- 等负责人定（2026-12-13 提出，战吼留下的选择，E20；读法，对局已经能打完）：战吼触发两次、第一次选中的效果自己带一个选择时，第二次运行排在那个选择答完之后。战吼页和鲍勃页都没有写这种情况；引擎一次只开一个选择，没有别的排法。真实对局日志能定。
- 两个旧的潜在缺陷是冒烟局翻出来的（2026-12-13，见第 2 节）：经理马林选中的宝藏没有先从旁区拿出来（已修，有直接场景）；酒保鲍勃战吼触发两次时的等待（E20，已修）。新卡进牌表，同一副牌表同一个种子就换一局，这类问题以后还会被翻出来——每次都按「定位、修、加直接场景」处理，不改种子、不改期望值。
- 等负责人定（2026-12-13 提出，无界空宇，E18；读法）：卡面「Costs (1) less for each time a card was drawn, played, or destroyed」没有写 by you，也没有写 either player，页面上只注明牌库里被消灭的也算。读法：双方的抽牌、打出、被消灭都算。真实对局日志能定。
- 等负责人定（2026-12-13 提出，引擎审查，G 组）：① 范围——建议只清联赛对局会走到的和接着要用的，不在对手池里的上游卡不碰；② 顺序（G 组里的建议）；③ 联赛自己的 `DeckbuildingRules` ID 表也照规则改成卡侧声明，还是先放着。
- 等负责人定（2026-12-13 提出，反制，E16；一条近似、两条读法，对局已经能打完）：① 近似——被反制的随从不触发任何「打出随从」的触发。异议页的补丁记录 36.4.0.250339：「Fixed a bug where Objection! could trigger before Double Cross, preventing Double Cross from resolving correctly.」，说的是被反制时对面别的秘密（Double Cross）照常结算；引擎里随从没进战场，就没有触发。真实对局里一边有奥卡尼或异议、另一边有「对手打出随从后」的触发时能看出来。② 读法——沉默后的奥卡尼还挂着反制：反制页、奥卡尼页、沉默页都没有写，卡面只说「while this is alive」。③ 读法——战吼触发两次时两种反制都挂着、各用掉一次：页面只说了第二次只给没选的那个选项。
- 等负责人定（2026-12-13 提出，费用下限，E17；一条近似、一个范围）：① 近似——锋鳞的下限只挂在双方手牌里的牌上：卡面说的是「卡牌」，英雄技能和牌库里的牌不挂；上限和下限同时存在时下限赢（页面没有写）。② 范围——蓝贴「Patch 22.0 Card Effect Priority Update」的三类优先级（自身属性 > 持续改别的牌 > 一次性改别的牌，同类按打出先后）要不要整套做进引擎的费用算法：锋鳞按它的页面不走那三类（它是特例），所以这张卡不需要；引擎现在的顺序是「牌自己身上的附魔 → 光环按挂上的先后 → 牌自己算的费用 → 上限」。建议先用真实对局日志看有没有对不上的地方再定，不先动。
- 等负责人定（2026-12-13 提出，古夫，E19；一条读法、两件没做的）：① 读法——法力上限被「设为 20」时，原来高于 20 的水晶跟着丢掉（古夫页 30.2.0 的修正只说了上限设回 20，没说多出来的水晶；引擎里 `Generic.SetMaxMana` 把水晶数压到新上限）。② 没做——`Loader/ChooseOneOptions.cs` 里那 17 处 ID（上游卡的抉择选项牌）搬到卡侧声明上：那是 G 组 ③ 的范围，动的是上游文件；现在声明在先、旧表在后，旧卡的顺序有证明守着。③ 没钉——「同时选两样」（范达尔）对抉择的英雄技能生不生效：引擎的英雄技能选项里有一条「同时选两样」时合成一个动作的走法，抉择页没有写英雄技能的情况，所以没有写证明；要钉的话用真实对局或补一条直接场景。
- 等负责人定（2026-12-13 傍晚提出，牌族，E21；两条读法、一条近似、两件没做的，对局已经能打完）：① 读法——「抽两张随从牌」（明澈圣契）和「抽两张异虫牌」（坑道虫）是从牌库里随机取两张（`EffectContext.DrawWhere`），不是从牌库顶翻到够数为止；两张卡页都没有备注，依据是卡页的分类（Put into hand、Random）；真实对局记录能定。② 读法——卡表里坑道虫的附魔 `SC_015e` 的文本是「Gives your hero +2 Attack this turn if played this turn.」，卡面和卡页都没写这一条，引擎没有做；有对局记录时核一下抽到的牌打出来英雄有没有 +2 攻击。③ 近似——光子炮台「星灵随从牌减 1」的那一半，牌表里今天没有星灵随从牌，proof 只查到附魔挂在玩家身上、星灵法术和别的随从不减。④ 没做——Faction 页和卡页的提示框写星灵、异虫、人族的牌不进任何随机和发现池，除非牌表一开始就有这一族的牌、或者英雄就是这一族的；这九张用不到它，现在的发现池把它们当普通的牌。⑤ 等核——场所不是最后一次启动之后，引擎按上游钉住的规则跳过拥有者的下一个回合（`Actions/LocationRules.Complete` 的注释「Every non-final use skips the owner's next turn」）；wiki 的 Location 页只写「Each activation costs 1 durability and has a cooldown of 1 turn where it cannot be used.」，没写是哪一个回合。孵化池的 proof 没有钉这一条（第二次启动用 `LocationRules.Reopen`）；如果真实对局里场所每个回合都能用，改的是引擎这一处，影响所有场所。
- 牌族那五条的查证（2026-12-13 夜，接上一条；①③⑤ 不用负责人核了，② 引擎照旧不做，④ 规则有明文、只差负责人定什么时候做）：① 有出处，引擎的做法是对的。「抽两张随从牌」（明澈圣契）和「抽两张异虫牌」（坑道虫）是从牌库里随机取。wiki 的 Put into hand 页：「Put into hand and put into battlefield effects select eligible cards randomly, not based on their order in the deck.」，出处是 Ben Brode 2015-01-19 的回帖「random, though there isn't really a difference in practice」（推文经 fxtwitter 的接口读到原文）。「Put into hand/Wild format」的清单里有坑道虫、明澈圣契、时空提速 `SC_750`、闪现 `SC_761`、困窘的机械师 `GDB_463`、虚灵神谕者 `GDB_310`、星际研究员 `GDB_728`；同一措辞的升空 `SC_410` 那页标的是 Draw cards——卡页的机制是编辑手标的，不全一致，以规则页为准。真实日志帮不上：牌库里没翻开的实体 `zonePos` 都是 0，看不出从哪个位置取的（库里有一局虚灵神谕者「抽两张法术牌」）。② 引擎照旧不做，有对局再核。卡表里坑道虫有两张附魔：`SC_015e` 坑道网络「Gives your hero +2 Attack this turn if played this turn.」（「如果在本回合中使用，使你的英雄获得+2攻击力。」）和 `SC_015e2` 坑道巨口「+2 Attack this turn.」。中英文卡面都只写抽两张异虫牌、减费（1）；卡页的机制只有 Decrement cost、Put into hand，补丁记录只有「Added.」；wiki 的「The Great Dark Beyond/Enchantment list」把它们列在 Regular play 下，但那一栏的关联卡看起来是照 ID 前缀对的（`SC_755e` 光子炮台的附魔对在建造水晶塔名下），说明不了在不在用。库里没有打过坑道虫的局；牌表里 XL HL Rainbow DK 带它，有对局的时候看抽到的牌当回合打出去之后英雄的 `ATK`。③ 属实。星灵随从（黑暗圣堂武士 `SC_752`、航母 `SC_756`、巨像 `SC_758`、不朽者 `SC_763`、机械哨兵 `SC_764`、高阶圣堂武士 `SC_765`、虚空辉光舰 `SC_783`、衍生牌狂热者 `SC_751t`）在 `data/league/`、`facts/league/wild.json`、`tokens.txt`、`Sets/League/` 里一张都没有；哪一张有了行为，给光子炮台的 proof 补一段。④ 规则有明文，等负责人定什么时候做。每张星灵、异虫、人族卡页的 Ban lists 一节：「Heroes of StarCraft faction cards are banned from all types of card generation in constructed unless the player's deck started with at least one card from that faction or they are actively the hero for that faction.」。现在池子里有行为的牌族牌：跳虫 `SC_010`、坑道虫 `SC_015`（死骑、恶魔猎手、猎人、术士四职业）、光子炮台 `SC_753`、建造水晶塔 `SC_755`、护盾充能器 `SC_759`、超级电容器 `SC_405`、恶火 `SC_412`。牌表里带牌族牌的原型：XL Highlander Warlock（刀锋女王凯瑞甘 `SC_004`）、XL HL Blood DK、XL HL Rainbow DK、XL Highlander Hunter、XL Highlander DH（异虫），Miracle Druid、Hostage Mage（星灵），Clone Mech Paladin（人族）；其余的（野猪术在内）都不该生成。做法：池子按清单共用（`Model/MatchRandomPools.cs`），按玩家过滤要加在取牌的地方，引擎里 `Cards.RandomPool(` 有 22 个调用点；池子变小会翻出随机结果的旧断言，同新卡进池。⑤ 已核，引擎不用改。傍晚说「wiki 没写是哪一个回合」是错的：Location 页的导语只有那句 cooldown，Notes 的第一条写着「When a location's ability is used, it cannot be used in the following turn.」（出处 Songbird 2022-06-27 的推文；原页今天重下载核对过）。负责人自己的三局（12-11 的 `08_46_21-06`、`22_11_40-02`、`22_11_40-03`，维希度斯的窟穴 `WON_103`）都一样：启动后 `LOCATION_ACTION_COOLDOWN=1`、`EXHAUSTED=1`；拥有者下一个回合开始只有 `LOCATION_ACTION_COOLDOWN` 回 0，那一回合的选项里它报 `REQ_NOT_EXHAUSTED_LOCATION`。12-08 那一局的潮汐之池 `VAC_522`（「施放法术后重开」）是旁证：对面下个回合开始时它也是「已用」，打了一张记录里没有 ID 的牌之后才又能用；那一局没留日志。`card-SC_000` 加了跨回合的场景 `SkipsTheOwnersNextTurn` 钉住这一条（启动一次，拥有者下一个回合没有启动这个动作，隔一个回合才有），已跑过；此前 `LeagueHunterProof`、`LeagueMageProof` 只钉了冷却标签被写上、被「重开」清掉。这轮的新坑（等 AGENTS.md 的 Pitfalls 一节解冻再写进去，见下一条 ①）：规则页只读了导语就写下「wiki 没写」。导语不是整页，Notes、补丁记录、References 都读过再说没有。
- 等负责人定（2026-12-13 夜提出，类 B 英雄牌五张，E23 起；读法和近似，都不挡对局，五张的冒烟都打得完）：① 读法——凯瑞甘的技能毁灭跳击 `SC_004hp`「造成$3点伤害，随机分配到所有敌人身上。（你每控制一个异虫随从都会提升！）」：每控制一只异虫随从 +1，总伤害 = 3 + 异虫随从数，再随机分到所有敌人。页面没有备注，依据是负责人 2026-12-10 那一局（用了四次，总伤害 5、3、3、4，当时场上的异虫随从是 2、0、0、1 只，非异虫的不加）；文本里的 `$3` 按英雄技能伤害算（加上英雄的英雄技能伤害，「英雄技能伤害翻倍」时翻倍），不吃法术伤害。② 近似——巢群虫后给的幼虫 `SC_003t`「随机变成一张异虫随从牌」：池子只收有行为的卡，今天只有跳虫 `SC_010` 一张（巢群虫后按页面备注去掉）。异虫随从有了行为，池子自己会大；proof 只断言「都是异虫随从、没有巢群虫后」，池子的大小印出来。③ 读法——幼虫只在拥有者回合开始时变身（Shifter Zerus `OG_123` 页的备注，同一句「Each turn this is in your hand」），对手的回合不变、对手看不见；打出去的就是手里变成的那张（负责人那一局第 23 回合打出去的是一只异虫随从）。④ 读法——晨拥的「你施放过的」只数本玩家亲手打出并结算完成的法术，效果施放、抽到即施放、重放的不算（晨拥页没有备注，和诺甘农的智慧 `TTN_085` 同一个口径）；每个法术派系随机重放一个当年施放过的定义，目标先挑敌方角色，挑不到就在这张法术的合法目标里挑，一个都没有就落空。⑤ 读法——荣誉击杀的「正好打死」：比关键词先跑的治疗把目标拉回 0 以上就不算；已经在 0 的角色再挨一下（打到负值）不触发。页面只说了过度击杀不触发，这两条按引擎里 Overkill 的既有口径。⑥ 读法——塔维什：第二次发现里没有第一次选中的那张（卡页没写）；「控制着两个随从」按至少两个读；强化集群战术「召唤两个该随从的3/3的复制」是被攻击的那只随从的两份，不继承它别的效果；「当你的对手施放一个法术」只认从手里打出的法术（效果施放的不算）；强化冰霜陷阱同时是一个法术反制，对面有更早挂上的反制时那个反制先生效（法术移出对局，不回手）、强化冰霜陷阱留着；「移回拥有者的手牌」不退费。⑦ 读法——布鲁坎：战吼之后换上的技能是没选的两个里随机一个（页面写「one of the other 2」，没写怎么选，照 Dr. Boom 页的「otherwise chosen at random」）；「每回合切换」的时机照引擎的共用规则（拥有者回合结束换、不连续两次同一个），布鲁坎页写的是回合开始；两个祈咒是英雄技能的效果当场跑一遍，不施放那四张同文本的法术衍生牌（`AV_258t` 到 `t4` 只是衍生牌）。⑧ 读法——库尔特鲁斯的「在本局对战中，你的英雄每攻击一次都会提升」：英雄每攻击过一次，召唤的恶魔 +1 攻击（生命不变）。库尔特鲁斯页没有备注；依据是卡表的脚本数值（`TAG_SCRIPT_DATA_NUM_1=1`）和页外的两处文字（TV Tropes 英雄牌条目的「+1 Attack for each time your hero attacked this game」、Hearthpwn 卡页经搜索摘录读到的同值）。没造成伤害的攻击也算、被攻击不算，是卡页补丁记录的明文；引擎取消了的攻击（奥秘把攻击挪开）不计数。
- 等负责人定（2026-12-13 夜提出，类 D、E、C 的八张，E26 起；读法和近似，都不挡对局，八张的冒烟都打得完）：① 读法——公诉人梅尔特拉尼克斯 `MAW_014`「你的对手在其下回合中只能使用最左边和最右边的牌」：左和右在打出那一刻算（打出一张以后新的边上的牌就能打；手里只剩一两张时都在边上；限制期间抽到的牌落在最右，能打）；被效果强行放进战场的牌不受影响（Lock in hand 页的备注）；到期是被限制的玩家自己的回合结束，对手拿额外回合时照到点撤。卡页没有 Notes。近似：历史记录里不给中间的牌逐张发 CANT_PLAY 标记（限制记在玩家身上），对局结果不受影响。② 读法——脱罪力证 `REV_504`「你的英雄每次只会受到1点伤害」：几个上限同时在场取最小的一个；每一发伤害各自是一个事件（一发 5 点掉 1，三发各 1 点掉 3）；只挡伤害，摧毁、失去生命值一类不进伤害路径（Damage 页）；「直到你的下个回合」到自己的下个回合开始撤掉。上限先于护甲、先于冰块一类的受击前触发、先于伤害转移者，是规则书 DH7 的明文，引擎原先让转移者先接走整击，这次改了。③ 读法——无语的证人 `MAW_032`「奥秘不会被揭示」：卡面没有写「你的」，双方的奥秘都拦；反制型的奥秘（强化冰霜陷阱那种）一样被拦；判定在激活那一刻，打出随从的序列中途进场的也拦、中途离场的就不拦；沉默了就不算（卡表把它标成光环）。卡页没有 Notes，依据是 Secret 页导语和备注。④ 读法——混调师 `VAC_523`「制造一张法力值消耗为（1）的自定义药水牌」：照卡扎库斯 1 费那一路，两次选成分、每步三张，第二步的池里没有第一步选中的（卡页备注）；两个效果的先后和药水文本按成分的排序标记（邪能花→召唤→金棘草，Kazakus 页备注）；目标要求跟着成分走（带目标的成分造出来的药水要选目标）；满手时造出来的药水烧掉（两个页面都没有写）。⑤ 读法——治疗石 `GDB_125`「复原你的英雄在本回合受到的所有伤害」：被护甲吸收的不算，治疗回去的照算；「本回合」是当前这个回合，不管是谁的——引擎原先只给当前玩家的英雄清零，这次改成两边的英雄每个回合结束都清零（引擎的修正，不是读法）。⑥ 读法——铁匠锤 `DED_527`「在你交易此牌后，获得+2耐久度」：效果跟着被交易的实体走，进牌库再抽回来还在（Tradeable 页的备注：被交易的牌不丢附魔）；交易抽到的替代牌恰好是同一张卡的另一份时不触发。同一批挪到这个触发上的两张，卡面没有写怎么选，引擎随机：黑水弯刀 `DED_004`「使你手牌中的一张法术牌的法力值消耗减少（1）点」、狗狗饼干 `CORE_DED_009`「使一个友方随从获得突袭」。贪心策略在冒烟里不交易，这两张的直接场景在 `after-trade` 里，不在冒烟里。⑦ 读法——游侠斥候 `GDB_841`「在你发现一张牌后，获取一张它的复制」：三种发现都算（选完进手、选完施放、选完上战场；卡页的备注）；对面的发现不算；事件在选定那一刻发，复制先于选中的那张进手（Discover 页的备注：选中的牌到结算段末尾才进手），手牌在这一段里满了的时候烧掉的是后进手的那张；发现把它自己召出来时不给自己复制（补丁 31.6.0.216423 的修正记录）。⑧ 读法——寻求指引 `SW_433`：按打出那一刻的实付费用数（卡页的备注和补丁 21.0.3.91040 的修正记录），一个费用只数一张，只认本方从手里打出的牌（效果施放的不算）；被反制的牌算不算进度页面没有写，引擎按「打出的动作发生了」算；「从你的牌库中发现一张牌」是一张复制进手牌、牌库不动；奖励的次序是下一段先进手牌、再开发现（页面没有写次序）。⑨ 近似和一件要定的——任务线的下一段：线上是「Right after the player completes a condition, the Questline immediately puts the next step into play.」（Questline 页的导语），恶魔之种页的备注说的是「then immediately casts Establish the Link」；引擎的任务线都走「下一段进手牌、花 1 费再打出」（`QuestRewardKind.CardToHand`，引擎里 16 处任务奖励这么登记，恶魔之种、终场决战、寻求指引和失落之城的那一批都在内），所以多花一次出牌、1 费和一个手牌位，任务线整体慢一拍。要改是 `Actions/QuestRules.cs` 一处、20 张一起改，各卡的 proof 跟着改；负责人定了再动。⑩ 缺口（已排进下一个单元）——E31 的事件只从带 `DiscoverRealRules.PrepareDiscover` 的发现配方发出。静态扫 `Sets/League/`（卡面写「发现」、用的是 `DiscoverThenContinueTask` 的别的构造）命中的是 `ETC_080` 乐队经理精英牛头人酋长、`ETC_206` 巅峰无限、`TTN_302` 泰坦锻造陷阱（和熔锻版）、`TTN_429` 阿曼苏尔、`TTN_430` 造物协议（和熔锻版）、`WW_411` 持枪要挟；批次文件里还有几张走的是别的发现任务（`SCH_158` 恶魔研习、`TOY_037` 寻物解谜、`RLK_547` 棱光元素、`VAC_522` 潮汐之池、`RLK_546` 广阔智慧）。哪些真不发，要在引擎进程里逐张量；写死 ID 的构造要补一个挂钩。今天场上只有游侠斥候和宝库闯入者听这个事件，缺口只在它们和这些卡同场时才看得出（持枪要挟 `WW_411` 是猎人牌，可能和游侠斥候同场）。（2026-12-13 深夜负责人定「要按照真实实现」，已补，见 E31。）⑪ 清理项——`Sets/League/` 的注释里按「名字（ID）」对卡表，86 处和官方中文名不一样，分布在 61 个文件：`Hunter.cs` 17 处最多（观鸟、鹦鹉圣地、蛇之绽放、伤袭、太阳之望、吞噬虫群、神话观察者、苏醒的震颤、鬼祟蛇群、迷失的瑟尔杜林、甩卖货架、拼凑伙伴、强化的尸蜂大军、野兽之王莱洛克斯、哈特之森、小饰品追踪者、`REV_360t4` 的巨弓，官方名依次是观赏鸟类、鹦鹉乐园、毒蛇花、击伤猎物、奎尔萨拉斯的希望、集群撕咬、神话观测者、颤地觉醒、潜踪群蛇、迷失者塞尔杜林、折价篓、拼布好朋友、强化僵尸蜂群、兽王莱欧洛克斯、荆棘谷之心、坠饰追踪者、鹿角灵弓），`Felosophy.cs`、`TheDemonSeed.cs` 各 3 处，其余每个文件 1 到 2 处。这 86 处不是简称（简称是官方名的一部分，脚本不挑），是译错的（观鸟、蛇之绽放这一类）和写在 ID 前面的描述性短语（「孵化池的附魔」「回手的载体」这一类）。负责人 2026-12-13 深夜定「要统一」，已做：逐处换成卡表的官方名，描述性短语改成「官方名（ID，说明）」，同一张卡段落里同名的 21 处一起换，共 106 处、61 个文件，全是注释行，不改行为；做完复查 `Sets/League/` 的 560 处「名字（ID）」和卡表全部一致（脚本按「中文名（ID）」对 `cards.zh.json`，不在卡表里的 7 处是 `TURN_START` 这类标签名，不是卡）。
- 已做、带读法的（2026-12-13 深夜，任务线换段，E32；负责人定「要按照真实实现」）：① 读法——换段算不算「施放法术」：Questline 页 Notes 的例子写「then immediately casts Establish the Link」，但没有一页说这算不算为「施放法术之后」的触发器施放（当天读过 Questline、Quest 两页和 Advanced rulebook，又搜过一轮）。引擎换段时不产生打出/施放事件，`questline-step` 挂了「打出牌之后」「施放法术之后」两个监听器钉住，再用打出一张法术做对照。对手池里带任务线的牌表（大哥任务线牧师、宇宙种子术、恶魔猎手的几张）今天没有依赖这一条的牌，对局结果不受影响；有带任务线的真实对局日志时能定。② 没有可对的——换段时历史记录（Power History）的块形状：引擎照完成块的形状写（下一段在完成块里出 FULL_ENTITY/SHOW_ENTITY），本机 22 局记录里没有一局带任务线，线上实际怎么发没有对过；重放一带任务线的真实日志时核。③ 近似（原有的，没动）——一决胜负前两段的奖励：线上的减费只给那一段抽到的牌，引擎是手牌光环（凡进手的牌都便宜），两段各一份。
- 等负责人定（2026-12-13 下午提出，卡牌提速剩下的三件；流程这一半已经做完，见第 2 节 2.1）：① AGENTS.md 的 Pitfalls 改成按任务类型的一行索引，全文留在 `docs/PITFALLS.md`：重放一线在那一节里的 29 行提交之后再做，现在改会碰到它的草稿。② 规则在主会话查完、设计定稿写进工单以后，机制的代码交不交便宜的子代理写：雷纳索尔王子那次子代理 13 分钟、57 次请求、470 万 token（上下文中位数 7.9 万），主会话自己做一张是 38–52 分钟、2,180 万到 4,010 万 token；交的话要定模型档位。③ 剩下的卡做到哪算完（按 2026-12-13 13:55 的量具，当时 31 张）：挡 2 个牌表以上的做完是 24 张，其余 7 张各只挡 1 个牌表；五个圣契牌表要五张圣契一起做完才解锁。实测和全部选项（A 到 F）在负责人本机的 `private/plan-2026-12-13-card-work-speedup.md`，不入库。
- 雷诺技能一回合多次用（2026-12-13 查完，不用改）：来源是刷新类效果（猎人任务线的塔维什 `SW_322t4`、法师的寒光智者），不是场上的随从；同一个回合里始终是同一颗子弹，回合结束才换。这两张牌不在对手池里，引擎里也没有它们的行为；要做的时候是「刷新英雄技能」一个机制（卡侧声明；引擎里现在只有零散的 `IsExhausted = false`），`card-WW_0700` 已经钉住「刷新之后」的样子。（2026-12-13 夜补：机制有了，E25 `Actions/HeroPowerRefreshRules.cs` 的 `Refresh`，库尔特鲁斯的技能陨烬之怒先用上；这两张牌不在对手池里，没有做。）
- 等负责人定（2026-12-12 夜提出）：发现池的大小取决于有行为的卡——持枪要挟（`WW_411`）的池现在只有 1 张。要不要给发现类卡定一个候选数的下限，低于下限时是先补池里的卡，还是把这张卡记成近似。另外贪心策略在冒烟里不熔锻，策略要不要学会手牌动作，等训练设计一起定。
- 【负责人 2026-12-14 定了「剩下的都做」，2026-12-15 做完，见 2.3】恩佐斯的召唤的池补到哪一步。（原问：恩佐斯的召唤的池补到哪一步。量法：卡表里可收集、5 费及以上、带亡语的随从，重印版并进原版，在引擎进程里逐张问（`sim --cards`）；术士加中立 111 张，补之前 69 张有行为，第一类 14 张做完后 83 张，还缺 28 张。① 第二类 19 张做不做（随机池、手牌和牌库效果，引擎零件都有）：积木魔像 `MIS_314`、积雷母舰 `TSC_645`、魔药始祖龙 `SCH_711`、羁押装置 `TTN_700`、过气明星 `ETC_349`、铁锈特使拉斯维克斯 `YOP_004`、星系远征军 `GDB_862`、瓦斯坦恩·鹿盔 `WON_345`、血肉巨兽 `RLK_830`、游戏主持奈姆希 `TOY_524`、浮夸的大四学长 `SCH_709`、艾萨拉的哨兵 `TSC_919`、战争之骑士瑞文戴尔 `NX2_034`、军团士兵 `AV_130`、阿努比萨斯战争使者 `ULD_183`、娃娃机 `DMF_069`、塞拉赞恩 `DEEP_036`、侏儒飞行员诺莉亚 `TOY_100`、无敌 `RLK_592`；② 第三类 9 张（新机制或要对局历史，先出设计）：白骨领主霜语 `RLK_591`、维伦，流亡者领袖 `GDB_131`、科隆加恩 `TTN_330`、奥 `BT_735`、多彩龙卵 `DRG_086`、感染的食尸鬼 `RLK_653`、艾雅·黑掌 `WON_136`、显眼的诱饵 `ULD_706`、流形泥浆怪 `RLK_540`；③ 全职业范围还缺 77 张（N'Zoth 盗贼等对手的恩佐斯也用这个技能），管不管；④ 读法——本体还在场上时被触发亡语（恩佐斯的操纵 `BE_017t4`），召唤物落在哪：卡页和亡语页都没有写；引擎这次照上游的写法用 `SummonSide.DEATHRATTLE`，照 `SummonTask` 的代码读，活着时落在 0 号位（没有量）；⑤ 对照——废料场巨像（`BT_155`）的亡语召唤用的是 `SummonSide.DEFAULT`（落在最右），不是它死掉的位置，和这次 14 张的写法不同；没改，等出处；⑥ 流程上的缺口——定义在引擎自带文件里、数值和卡表一致的卡（卡塔图防御者 `ULD_208`、八爪巨怪 `ULD_177`）没有带指纹的联赛行，挂不了 `[LeagueCard]`，这次登记在 `LeagueCards.cs`；要不要让生成器给这类卡也出一行。负责人 2026-12-14 定了「先仅做第一类，做完提交」。——第二类、第三类全部做完，术士加中立 111 张全齐；全职业还缺 49 张管不管，仍等负责人定。
**2026-12-15：恩佐斯的召唤池剩下的 28 张全部做完，术士加中立的池 111 张全齐**：负责人定了「剩下的都做」（含中立）。① **做的**：随机池六张（积木魔像 `MIS_314`、积雷母舰 `TSC_645`、魔药始祖龙 `SCH_711`、羁押装置 `TTN_700`——磁力走引擎的 `MagneticTask`，合并附魔 `TTN_700e1`、过气明星 `ETC_349`——池是 `PoolScope.Past` 的现成过滤、铁锈特使拉斯维克斯 `YOP_004`——九张外域 Prime 也全部配了行为，Prime 是固定九张、直接随机不走离线池——离线池的清单只收可收集的卡）；手牌和牌库 buff 四张（军团士兵 `AV_130`、阿努比萨斯战争使者 `ULD_183`、塞拉赞恩 `DEEP_036`、无敌 `RLK_592`）；抽牌和置手三张（娃娃机 `DMF_069`、血肉巨兽 `RLK_830`、浮夸的大四学长 `SCH_709`）；牌库动作五张（艾萨拉的哨兵 `TSC_919`、战争之骑士瑞文戴尔 `NX2_034`——三位骑士各带「四位骑士都死过就消灭敌方英雄」的亡语（补丁记录：检查含它自己），死亡计数是玩家身上的 bit 标签、瓦斯坦恩·鹿盔 `WON_345`、显眼的诱饵 `ULD_706`、星系远征军 `GDB_862`——神圣法术学派的数字是 hearthstone 包的 SpellSchool，HOLY=5）；挂载效果十张（侏儒飞行员诺莉亚 `TOY_100`——飞溅的数额卡面没写，按本随从攻击力打，近似写在注释里；科隆加恩 `TTN_330`——抢来的随从带 bit 标签跟着实体走（页面 Notes）；多彩龙卵 `DRG_086`——秘密发现走 DecisionBattlecry，选中的龙留在搁置区；奥 `BT_735`——灰烬在下个自己的回合开始变身；流形泥浆怪 `RLK_540`——弃掉的亡灵记在私有标签上；感染的食尸鬼 `RLK_653`；白骨领主霜语 `RLK_591`——负责人定了「只数自己的回合」，减费整局有效（补丁记录 34.4），费用走 CostRules 的覆盖层（SET 0，按 e1 的 dbf 记账，第一张打出后一次摘净）；维伦 `GDB_131`——从对局历史重触发用过的其他德莱尼（页面 Notes：战吼的「这个随从」指维伦、亡语的指原随从；需要目标的战吼不选目标直接触发，近似）；艾雅·黑掌 `WON_136`、游戏主持奈姆希 `TOY_524`——换了牌也认得那张牌（页面 Notes）。② **新机制**：青玉魔像（`Actions/JadeRules.cs`，负责人点头建的；计数在玩家身上，第一只 1/1 之后每只 +1/+1，数值在入场前写进实体标签——卡表只有 t01 等四行；衍生物的 ID 由每张青玉卡自己传）。③ **登记**：25 张单卡文件带指纹（双指纹的 `Version`），九张 Prime 的 `[LeagueCard]` 都在 `YOP_004.cs`；`ULD_183`、`ULD_183e`、`ULD_706`、`DRG_086` 定义在自带文件里，登记在 `LeagueCards.cs`；55 个 ID 进 `tokens.txt`，`wild.json` 716 → 770 行，校正行 44 → 45（`DRG_086e` 是第一张校正的附魔，`league-facts` 的校正比对因此改成「附魔不进牌库、在对局里 Resolve」）。④ **碰到的坑**（详单在 PITFALLS）：衍生物的 dbfId 猜不得（姆希凡 Prime 四张猜错了号，整张卡表加载不了）；AFTER_ATTACK 的事件只有攻击者，被打目标走 `AfterAttackRules.Register`（`stack.Number1`）；离线池的清单只收可收集的卡，固定九张 Prime 直接随机；手牌里的随从读攻血用标签；复生是 1 点血回来；Choose One 的打出每个选项一条打法；proof 的 Mana 封顶 10。负责人 2026-12-14 定了这批在分支上做（`exp/nzoth-pool-2`），做完并进 main。
⑤ **一条红的**：`league-replay`（写记录的合成局）在本批之后重演不过：第 81 步（20 回合）引擎召唤 `JAIL_851`、记录里是 `CORE_ULD_280`——本批 25 张可收集卡进了随机池，池变大了，同一种子下的全池随机召唤换了个落点，重演器的候选压制（盖住隐藏抽牌和牌库牌）没盖住全池召唤。诊断交重演线（重演机制是 2026-12-14 那次的新件）；其余 191 条全绿。
- 等负责人定（2026-12-12 夜提出，2026-12-13 用场景量过；出处和结果见第 2 节「查了暴雪官方对结算先后的说法」那条）：四处里真有分别的只有两处，奥秘逐个检查和死亡创建步后的光环更新不是问题（已从这份清单里拿掉）。① 死亡监听者与亡语的先后：引擎默认监听者在先，规则是按打出顺序混排、Redemption 排最后；对手池里牵涉的只有 Redemption（`EX1_136`）和 Glugg the Gulper（`TSC_639`），各约 0.1% 的对局，看得见的后果是救赎救回来的自爆绵羊（`GVG_076`）会被它自己的亡语打死。要不要做成一个引擎机制（`TaskProcessor.OrderDeathResponses` 改成默认按打出顺序排，给 Redemption 一个「排最后」的标记，让所有死亡监听者都带 `deathTrigger` 复查）：先写直接场景钉住现状再改；改了以后凡是有死亡监听者的结算顺序都会变，全套 proof 要重跑。② 先手玩家的触发先结算：引擎按出场先后、不分玩家。要先在真实对局里确认两件事再定——PLAYER_ID 1 是不是先出牌的人，以及这条规则现在还成不成立（好友对战，两边各下一个 Flesheating Ghoul（`tt_004`）、二号玩家的先下场，杀一个随从，看日志里谁的触发块在前）。③ Baron Rivendare（`FP1_031`）在死亡阶段中途到场时后面的亡语翻不翻倍：维基两页说法相反，引擎照「不翻倍」。场景：给 Rivendare 挂 Ancestral Spirit（`CS2_038`），和 Haunted Creeper（`FP1_002`）一起用 Whirlwind（`EX1_400`）打死，看蜘蛛是 2 只还是 4 只。④ 被反制的法术触不触发「每当你施放法术」：引擎照官方 11.2 的说法（不触发），和规则书不同。场景：Mana Wyrm（`NEW1_012`）在场时对着 Counterspell（`EX1_287`）打一张法术，看攻击力涨不涨。
- 等负责人定：批次 01 到 03 剩下的 61 张（多数缺引擎级机制）和各批跳过的 13 张卡要不要接着补、怎么补；合并各批时留下的工作树、分支和数据卷要不要清。
- M5 的交付形态。
- 仓库现在是公开的，里面有暴雪卡牌数据（和上游的做法一样），从另一个工程迁来的脚本也随本仓库按 AGPL 发布。想改成私有，在 GitHub 的仓库设置里改。
- 等负责人定（2026-12-13 夜提出）：贪心策略不选目标，增益打在对手身上。无穷香蕉（`TIME_042t`）那一局里（第 3 节第二张清单的第 6 类），出牌的人自己场上有七个随从，香蕉每一张都打在对面的博学者普克尔特（`SCH_428`）身上，因为那个目标排在候选的第一个；先手那边第 20 回合也是这样打的。现在只加了「回手的牌一回合最多三次」的上限，方向没有改。两个做法：让它从一张牌第一次打出的效果里学正负（目标变大就只打自己的），十来行、不读牌面；或者不动，留给训练的新设计里每个原型自己的策略。
- 等负责人定（2026-12-13 夜提出）：邪魂狱卒（`CS3_003`）「亡语：移回弃掉的牌」在一种情形下该怎么走，没有出处（卡页、Discard effect 页、Deathrattle 页都没有备注）：它的亡语被恩佐斯的操纵在活着的时候触发过一次、牌回了手，之后那张牌打出去死了，狱卒自己再死的时候。现在是什么也不移回（沿用这张卡原来写下的读法：那张还得是「弃掉时的那张」，并且一张牌只移回一次，`20695a4`）；以前是把死了的那个实体原样移回手牌，再打出来是 -1 血（第 3 节）。另一种读法是再给一张新的（牌面只说「移回弃掉的牌」）。记录库里如果有出现这条线的真实对局，能定。
- 等负责人定（2026-12-14，训练流水线跑了一遍之后，数字在第 3 节「野猪术军师的第一代」）：
  1. **第二段怎么走。** 第一代只是把线策略学了个大概（同样的种子上 34.4%，老师 38.0%），对手是贪心，谁也没有一起变强。三条路：给组合技原型各写一条线（恩佐斯贼、德鲁伊那几个），先让对手会攒组件；网络互相当对手（先给每个原型克隆一个贪心加留牌表的策略）；直接上 PPO。我的建议是先做第一条：野猪术对贪心 38% 的胜率里，有一大半是对手不会打。
  2. **循环什么时候停。** 老师靠「这一回合转了几轮」的计数决定停，这个数不在编码里，网络学不到，只能靠护栏（一个回合里同一种动作至多 24 次）。要么把「这一回合激活过几次恩佐斯」写进编码，重采、重训；要么就接受护栏。老师「野猪没死过就只转两轮」偏保守：网络不受这个限制，出剑的局 24%，老师 14%。
  3. **价值头现在不能用**（Brier 0.27，比恒猜一个数还差），自己的洗牌只有 25 种。多采（按种子），还是先不管它。
  4. **问题清单（第 3 节）里两类引擎异常和一处工具问题**，修不修、先修哪个。
  5. **对快攻的留牌和要不要提前铺场**（2026-12-13 提出的那三条还没定）：对海盗战 8% 到 11%。
  6. **28 个原型各归哪一类**（快攻、控制、组合技）。定了以后线策略按三类各写一套：对快攻只走「复活恩佐斯、召唤随从」当终端，不攒整套；对控制和慢速攒 OTK；对组合技全力找组件，或者用恩佐斯站场压死。我的草案（只是我的读法，等负责人定）：快攻是 Pirate Warrior、Shadow Priest、Token DH、Highlander DH、Igneous Warrior、XL HL Igneous Warrior；组合技是 Miracle Rogue、Illusionist Rogue、N'Zoth Rogue、Miracle Druid、XL Deios Druid、XL Seedlock、XL HL Exodia Mage、Hostage Mage；其余算控制和慢速。第 3 节「赢法和输法」那张表支持这样分：对快攻输在恩佐斯上场之前，对组合技赢得最多的是恩佐斯站场。换牌的时候看不见对手的牌表，只有职业：要么按这个职业在池子里各类型占多少给一个先验，要么换牌按职业的多数类型走，也要定。

- 2026-12-15 已定（训练路线与通用范围，设计文档 `docs/superpowers/specs/2026-12-15-advisor-league-ppo-design.md`）：训练路线走 A（行为克隆冷启动 → PPO + V-trace 联赛自博弈）；价值头的 MC 冷启动（按对局胜负重标、200 种子、Brier ≤ 0.20 验收）是 PPO 的前置；第 3 节问题清单 4 条修完才开联赛；通用范围定「底座通用、交付逐个开放」——双网络照旧（野猪术专网 + 带原型条件的共享对手网），联赛采样两座位都记、标签各归各的胜负，逐原型设开放线、过关一个顾问开放一个。同日未拍板的仍挂：对手池三选一（建议第一条：组合技原型各写线）、28 原型三分类（草案在第 1 节）、占机档位与预算（开跑时定）。
- 2026-12-15 夜里已定：路线 A 的设计文档批准（`docs/superpowers/specs/2026-12-15-advisor-league-ppo-design.md`）。同日第二份调研（本机 `private/research/2026-12-hs-advisor-methods/`，不入库：搜索式前端只有单源薄证据——LoCM 上不知对手牌表 51.35%、置信区间下界 50.37，知道牌表 60.4% 但只有 500 局；大语言模型当玩家不如当搭建者，且都不是炉石构筑）支持把「采样对手可能世界 + 搜索」的小实验并入阶段 0 作 0.6（量每决定耗时、动作排序与老师判断的一致率、用它打的局对不用它的胜率差）；通过则顾问交付改两段式（前期训练先验，中后期先认对手牌表再做配对模拟），不通过保持「落一步 + 价值头」。0.5 的两条（对手池三选一、28 原型三分类）仍未拍板。
- 2026-12-16 已定并做完（0.6 搜索式前端探针第一版落地并实测；负责人从外部会话拿到第一版 MCTS 与观察截断诊断，当轮指令：把修改写入本地、运行脚本先识别机器、拉最新代码、本地跑一轮模拟看效果）：**做的**——外部 7 个文件进树（`MctsPolicy.cs` 新增，`Policies.cs`、`CommandLine.cs`、`Program.cs`、`NeuralPolicy.cs`、`Observation.cs`、`ObservationProof.cs`）；两处修正——`Overflow` 的门控语义恢复旧口径（只有动作截断才门：`NeuralPolicy` 退回、`Samples` 跳过、dump-model 跳过；计数与行数的截断只记诊断，proofs pin 的行为不动，否则 `league-neural-policy` 的同种子确定性检查与 `league-samples` 都红；分歧的确切通路没有追到底，实证结论是门控回到被 pin 的行为两条就绿），`container.sh` 加机器识别（macOS 没有 GNU timeout，退到 perl alarm 等价物）；探针计数——`MctsPolicy` 的 Decisions/Fallbacks/SearchBuilt/SumRootVisits/TotalMs、`Sampling.cs` 的 `LabelAgreement`、`Program.cs` 两行汇总。**实测**（Boarlock 镜像、25 种子 × 2 座位、先手交替、64 模拟）：mcts 对贪心 **50 胜 0 负**（线策略老师对贪心 38.0%）；1,008 个可搜索决定回退 **0**、树 100% 选出、64/64 次模拟跑满，**293–295 ms 每决定**（每局 5.9–6.1 秒）；与线策略判票一致率 26.5%（131/494）/ 28.6%（147/514）。全套 proof 191/192 绿（`league-replay` 是 2.3 那条已知的红）。**等负责人定**：0.6 的通过线（三个数都在上一条与 2.1 的探针行里）；rollout 的隐藏信息要不要隔离（现在贪心 rollout 在克隆里看得见双方全牌面——「浅 determinization」的近似，搜索优势有一部分来自它）；要不要给 mcts 补一条 proof（同种子打同局 + 零回退）；`--mcts-simulations` 的档位与更大规模的对照。

- 2026-12-16 已定（价值网络 V2，设计文档 `docs/superpowers/specs/2026-12-16-value-network-v2-design.md`；负责人当轮的定法：辅助头的标签走"往后模拟的结局"，对手信念不加原型标记行，先做可靠的价值网络，PPO 和搜索等它达标后再接）。**还等负责人的三条**：① 设计第 1 节的 proof 如果查出不在我方输入里的牌（变了形的、被移出对局的），是补一段编码还是接受；② 五条验收线的数值（现在是 builder 的初值）；③ 往后模拟的标注预算要不要比"不超过生成对局的耗时"更宽，以及对战测试的算力档位（开跑时选）。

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

**2026-12-12 修订**：负责人把卡牌这一块换成第 8 节的 C 组，排在 T6 前面，C2 卡牌编译器最优先。T6 的 16 个批次已经合入，还剩 74 张卡没有行为，下一步等负责人定（第 9 节）。同一天下午：顺序改成先做 E 组的引擎机制（法术迸发试点已完成），还剩 71 张卡没有行为，走卡牌管道逐个补。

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
