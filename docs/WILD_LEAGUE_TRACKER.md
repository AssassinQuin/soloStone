# 狂野联赛 / 野猪术军师：任务跟踪与交接

> 这是整个工作的唯一进度记录。换机器、换会话都从这里接手，每次收工先更新第 2 节“现状”，再提交推送。
> 本文件只写换一台机器也成立的内容，不带任何本机路径。最后更新：2026-12-10。

## 0. 接手须知

**范围（负责人 2026-12-09 定，当天两次修订）**

- 仓库在 `main` 上直接删减：只留引擎、卡牌数据、联赛数据和工具、联赛测试。插件、安装器、上游的 48 个套件、golden、CI、发布扫描和上游文档都删了，一个提交，内容都在历史里。本仓库和上游切割，只借用了它的引擎。
- 训练和指导重新设计，不用上游插件里的搜索 AI（它随插件一起删了）。第 1 节“方案要点”里训练的几条不再作为约束，新设计等负责人给出。
- 所有修改、脚本、数据和执行都在本仓库里做。
- 另一个 Python 工程 `hs_game_bot` 目前只读。负责人问过把引擎重写进去：不重写（规则核心 6.3 万行、卡牌脚本 11 万行都已在跑），负责人 2026-12-09 定：先不合并，引擎在这个仓库里单独先做好。
- 负责人没有明确说“开始”之前，不要执行第 8 节的任务。可以读、核对、提问。

**新机器上手**

1. `git clone https://github.com/AssassinQuin/soloStone.git`，进入目录，确认 `git log` 里能看到本文件。
2. .NET SDK：`global.json` 锁定 10.0.402，并且不许换到别的版本，所以要用同版本；`dotnet --version` 要报 10.0.402。宿主机不装也行，用下面容器。
3. Python 3.11，再装 `pip install -r tools/league/requirements.txt`（`hearthstone` 和 `hslog` 两个依赖）。
4. 自检：`python -I -B -m unittest discover -s tests/league-tools -p "test_*.py"`，应报 `Ran 42 tests ... OK`；`dotnet run -c Release --project tests/league/LeagueProof.csproj`，应报 `PASS 3 league proofs`。
5. 读本文件，再读根目录 `AGENTS.md`。本仓库直接在 `main` 上做。

**远程与同步**

- `origin` 是本仓库（GitHub 上 `AssassinQuin/soloStone`，公开）。`upstream` 是上游 `KeyStarr/SoloStone`，2026-12-09 起不再同步，只留着查历史。
- 多机器同步只有一个机制：提交并推送到 `origin main`。没推送的改动等于没有保存。
- 提交格式沿用上游的 `<type>: <change>; <change>`。不提交暴雪客户端文件、凭据、个人路径和机器名。真实对局日志里有玩家名，永远不入库。

**常用命令**（都在仓库根目录执行）

| 做什么 | 命令 |
|---|---|
| 引擎编译（Release，警告当错误） | `dotnet build engine/SabberStoneCore/SabberStoneCore.csproj -c Release` |
| 联赛工具的单测 | `python -I -B -m unittest discover -s tests/league-tools -p "test_*.py"` |
| 覆盖量具（先编译引擎，输出目录自己建，别放进仓库） | `dotnet run -c Release --project tools/league/coverage/cardcov.csproj -- data/league/wild-meta-2026-12.json <目录>/cards.tsv <目录>/decks.tsv`，然后 `python -I -B tools/league/coverage/analyze.py <目录>`、`python -I -B tools/league/coverage/batches.py <目录>` |
| 宿主机不装 SDK：在容器里编译（镜像 `solostone-dev` 自带 SDK 10.0.402、Python、mono，和 CI 同一套） | 建一次：`docker build --build-arg REGISTRY=mcr.dockerproxy.net -t solostone-dev .`。跑：仓库只读挂到 `/src`，拷进容器再编译，宿主机上不留任何产物<br>`docker run --rm -i -v "$PWD":/src:ro solostone-dev bash -c 'cd /work && tar -C /src -cf - engine tools data facts global.json | tar -xf - && dotnet build engine/SabberStoneCore/SabberStoneCore.csproj -c Release'`。要留输出（量具的表格）再挂一个可写目录，比如 `-v "$OUT":/out`，把输出路径写成 `/out/...` |
| 生成联赛卡牌定义 | `python tools/gen_league_facts.py` |
| 宿主机不装 SDK：在容器里跑联赛 proof | `docker run --rm -v "$PWD":/src:ro -v solostone-work:/work solostone-dev bash -c 'cd /work && git -c safe.directory=* -C /src ls-files -co --exclude-standard -z | tar -C /src --null -T - -cf - | tar -xf - && dotnet run -c Release --project tests/league/LeagueProof.csproj'`。命名的卷 `solostone-work` 留着编译产物，下次是增量编译 |
| 刷新卡表（联网） | `python tools/league/fetch_cards.py` |
| 重建对手池（联网，抓 HSMonk） | `python tools/league/fetch_pool.py` |

编译出来的 net10 程序如果直接运行报缺运行库，改用 `dotnet <路径>.dll` 运行。

## 1. 目标与已定方案

**目标**：给狂野「野猪术」做起手留牌建议和每回合出牌建议。训练数据来自模拟器里的多卡组对抗自对弈。先在对话或命令行里交付，再接悬浮窗。训练一次练到位，占机档位在开跑时由负责人选。

方案 v3 于 2026-12-08 批准。v1、v2 因为理解错了负责人的意图被否。

**2026-12-09 修订**：负责人定训练和模型重新设计，下面“方案要点”里从“两个网络”到“训练分两步”的几条不再作为约束；行为克隆要用的搜索机器人在上游插件里，已随插件删除。其余几条（对手池、输入只给看得见的信息、奖励只看胜负、不起服务器）没有被推翻，新设计出来时一起复核。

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

**2026-12-09 删减仓库**：入库文件从 5032 个减到 1964 个。留下 `engine/`、`facts/violet-hold-2026-09.json`、`facts/league/`、`data/league/`、`tools/league/` 和 `tools/gen_league_facts.py`、`tests/league-tools/`、本文件和三份计划。三个联赛 proof 搬进只引用引擎的 `tests/league/`（`LeagueProof` 工程）。没有上游套件、golden、CI 和发布扫描了：改引擎只有联赛 proof 把关，仓库的硬规则靠人守。下面的记录里凡是提到 `tests/run.py`、`engine-proof` 整套、仓库扫描的，都是删减之前的做法。

**T2 进度**：任务 1 完成（两个衍生进定义，415 张）；任务 2 完成（联赛行为在 `LeagueFacts.Bind` 之后登记，黑暗契约联赛对局回 8、普通对局回 4）；任务 3 完成（末日仪式、古尔丹之手、飞翼焊装、炉底燃料、联赛灾祸；炉底燃料弃掉或被销毁也抽 2，抽牌烧牌走 CARD_DESTROYED 触发）；任务 4 完成（液压压裂、粘液虚空之室经 `LeagueChoices.PickExisting` 在现有实体里选一张：选项是原实体、引擎自己的 GENERAL 选择，挂起的选择存快照读回还能作答；液压压裂没选中的走 `Generic.DestroyCardBlock` 进墓地并触发“被销毁”，粘液虚空之室弃牌走 `Generic.DiscardBlock` 再抽 2）；任务 6 完成（埃尔文野猪、锯齿符文剑）。任务 5、7 没开始。新流程是一个人直接做，不再每个任务派两个评审。

**2026-12-09 T2 任务 5 验证过的（单元 t5，都在 `solostone-dev` 容器里）**：海中向导芬利爵士（`TSC_908`，战吼用手牌换牌库底：n = 手牌和牌库张数取小，牌库最底那张落到手牌最右边、手牌最右那张落到牌库最底下，实体原样搬，手多于牌库只换牌库里有的那些）和多米诺效应（`MIS_027`，目标先吃 2 点吃法强，两侧都有可选邻居时经引擎的挂起选择问玩家方向——`DecisionSpellTask` + `SelectEntityThenContinueTask`，配方键 `league/mis-027-domino/v1`，对局外面用 `Game.GetPendingDecisions`/`Game.TryAnswer` 回答；单侧邻居不弹选择直接连，孤零零只吃 2 点，死亡等整条链后统一结算）已实现并登记（`Sets/League/SirFinleySeaGuide.cs`、`DominoEffect.cs`、`LeagueCards.cs` 各加两行 register）。`--league-finley-domino-only` 通过：换 2 张前后牌库都是 5 张、实体号不变；手 4 牌库 2 时只换 2 张、手牌加牌库守恒 6；链伤 0,0,2,3,4 和 4,3,2,0,0；单随从只吃 2 且无挂起，双随从无提示直接连。`league-cards`、`league-facts`、`league-pool`（2023 past members、1915 implemented，加的是这两张）全部通过。写 proof 时踩到的：开局第一回合引擎必发 5 张抽牌（开场 3 + 回合开始 2，GameConfig 关不掉），proof 先把抽牌打出去再摆出战吼那一刻的盘面；`tests/league/GroupProofs.cs` 的 `--<名字>-only` 解析少减一个字符留了尾横线（2026-12-09 主干已修，proof 不带名字跑全量）。

**2026-12-10 重放记录生成器验证过的**：`tools/league/replay_from_log.py` 用 hslog 1.20.0 读 Power.log，每局出一份匿名记录（`solostone-replay/1`，格式写在文件头）：一局按决定点切成步，每步记动作、这一步进手牌的牌、动作之前双方看得见的状态，给引擎照着重放、下一步之前比状态用。15 个单测在 `tests/league-tools/test_replay_from_log.py`，喂的是测试里拼出来的合成 Power.log（假名，写进临时目录）：记录的字段和匿名、按 CREATE_GAME 分局、换牌、不成记录的对局、枚举表外的标签行、步骤、HIDE_ENTITY、牌库底（`TSC_908` 交换、`WW_092` 挑选）、从牌库中间挑、手牌次序、`--game` 和 `--out`、受伤后的血量和耐久、解析不了的 BLOCK_START、一次动作带出的第二个顶层块。联赛工具 42 个单测通过。另拿 HearthSim 公开的两局样例读过：176014 那局出 88 步、0 行跳过，受伤和武器掉耐久都只改 DAMAGE（81 行，没有一行改 HEALTH），先手第一回合开局抽的那张记在换牌的 draws 里；88998 那局不成记录（换牌清单里 `Player=` 写的是 UNKNOWN HUMAN PLAYER，hslog 认不出是谁的清单）。**没有验证的**：真实对局日志一局都没读（带玩家名，只有负责人自己能跑）；现在的客户端在换牌清单里写名字还是写 UNKNOWN 不清楚，写 UNKNOWN 的整局不出记录；挑选时牌库底那几张哪一头朝着牌库底日志不记，记录里存的是选择提供的次序；引擎那边的重放、比对还没有代码。

**基线**：本仓库从上游 `61b2a42`（SoloStone 0.6.0）开始。改动之前跑过上游测试，23 个核心套件全部通过（从 `classic-cards` 到 `fuzz`），`launcher` 及其后的套件没有跑完。上游 `main` 在 2026-12-09 已经前进到 `369ea43`，没有合并；负责人当天定了以后不合（见第 9 节）。

**已经保存进仓库的**

| 内容 | 位置 | 状态 |
|---|---|---|
| 联赛卡牌定义：413 张新卡、41 张校正卡 | `facts/league/wild.json`、`wild-patch.json` | 用仓库里的卡表重新生成，逐字节一致 |
| 生成器 | `tools/gen_league_facts.py` | 全部路径有默认值，直接运行即可 |
| 卡表（中文取数值，英文取名字和文本） | `facts/league/source/` | 2026-12-08 下载的那一份 |
| 对手池（32 个原型、205 套牌表） | `data/league/wild-meta-2026-12.json` | schema 2，0 个未映射的 dbfId |
| 卡表加载与下载、卡组代码解码、HSMonk 抓取 | `tools/league/`（`cards.py`、`deckcode.py`、`metapool.py`、`fetch_cards.py`、`fetch_pool.py`） | 从另一个工程迁入并改成独立运行 |
| 上面这些的单测，加量具汇总脚本的回归用例 | `tests/league-tools/` | 42 个用例通过：原有的 27 个，加重放记录生成器的 15 个 |
| 引擎加载联赛卡 | `engine/SabberStoneCore/src/Loader/LeagueFacts.cs`、`Loader/MatchDefinitions.cs`、`GameConfig.WildLeague`、`tests/league/LeagueFactsProof.cs` | 完成（T1，2026-12-09）：413 张新卡在注册表里，不进任何池；41 张校正卡只在 `WildLeague = true` 的对局里生效。行为登记挪到 T2（见 M1 第 4 项） |
| 狂野随机池和发现池 | `engine/SabberStoneCore/src/Loader/LeaguePools.cs`、`OfflinePoolManifest.League`、`tests/league/LeaguePoolProof.cs` | 完成（T1b，2026-12-09）：联赛对局里随机和发现出整个狂野池，补了 1913 张有行为的狂野卡；不开开关的对局不变 |
| 覆盖量具（查对手池每张卡引擎有没有实现） | `tools/league/coverage/` | 能用了（T0，2026-12-09）：读 schema 2 的 `hero_ids`、`sideboard` 和近似原型的 `card_ids`，缺卡清单按卡牌 ID。在本仓库的对手池上复测，数字与第 3 节一致 |
| 重放记录生成器：读 Power.log，出匿名的重放记录，给引擎照着重放、逐步比对 | `tools/league/replay_from_log.py`、`tests/league-tools/test_replay_from_log.py` | 能用（2026-12-10）：合成日志上 15 个用例通过；引擎那边的重放、比对还没有代码，负责人的对局日志没有对过账（带玩家名，代理不读） |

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

**没有验证的**：要客户端文件或本机数据的 9 个套件没跑（`native-match`、`transport-invariants`、`native-bindings`、`engine-proof-client`、`standard-native-client`、`classic-cards-client`、`classic-legacy-client`、`classic-profile-client`、`progression-standard-batches`），容器里跳过并计数。GitHub Actions 会在每次推送到 `main` 后自动跑上游的全量测试和扫描，结果看仓库的 Actions 页面。`fetch_cards.py` 和 `fetch_pool.py` 这两个命令行入口没有联网跑过，它们调用的函数有单测。

**T2 的细计划（任务 1、2 已完成，见上面）**：`docs/superpowers/plans/2026-12-09-t2-boarlock-playable.md`，7 个任务。查代码时查明的：`BOT_568` The Soularium 的上游脚本已经是临时的（`CardSets/Standard/BoomsdayCardsGen.cs`），只补 proof；`LOOT_417`、`BOT_568` 不在牌表 `db69f7397791` 里，效果变了的旧卡只有 `LOOT_017`，另外两张照 M2 的条目一起做；两个衍生（`CS3_002t`、`SW_075t`）不可收集，不在对手池的牌表里，要给生成器一份补充清单；抽牌时手牌满烧牌的那条路（`Actions/Generic.cs`）不触发任何效果，炉底燃料的“被销毁”要在这里加一个触发；引擎里没有“牌库底”和“选方向”的先例，芬利、Fracking、多米诺效应是计划里风险最大的三张。

**还没做的**：T2 的任务 3 到 7；M3 到 M5 没开始，见第 8 节。还没有任何地方会开一局联赛对局（`WildLeague = true`），模拟器的入口是 T2 任务 7 和 T3 的事。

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
- **引擎的机制支持**：已有规则类的有可交易、潜探、基尔丹、流放、注能、任务线、地标、秘密、巨型、转生、死骑符文和尸体、40 张牌组。灌注有通用的规则类 `Actions/ImbueRules.cs`（2026-12-09 更正，之前写的是“还没有”；它覆盖到哪一步没有核实）。还没有的有锻造、挖掘、法术迸发、狂乱、终场、快枪、荣誉击杀、星舰、迷你化、法力饥渴、通用泰坦技能（只有 `BE_784` 一张专用实现）、通用副牌组（只有 `JAIL_397` 一格和 `JAIL_831` 三格）。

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
- **联赛卡的登记（T2 任务 2 已做）**：`Sets/League/LeagueCards.cs`，一张卡一个文件，由 `Loader/CardContainer.cs` 在 `LeagueFacts.Bind` 之后调用，因为校正卡到那时才存在。新卡和衍生用 `register(dbfId, id, Configure)`。校正卡用 `RegisterId(id, Configure)`：取校正版再配置，并且必须赋一个新的 `Power` 对象（校正版和注册表那张共用同一个 `Power`，就地改会连普通对局一起改）。
- **`Power` 的槽位**：`PowerTask`（打出时）、`DeathrattleTask`、`Trigger`、`Aura`、`Enchant`、`ComboTask`、`TopdeckTask`、`HandEntryTask`、`OverkillTask`、`LocationActivation`（地标）。
- **常用的积木**：`DamageTask`、`DrawTask`、`SummonTask`、`DiscardTask`、`DestroyTask`、`WeaponTask`、`AddEnchantmentTask`、`HealTask`、`SilenceTask`、`TransformTask`、`ArmorTask`、`CustomTask`、`ConditionTask`、`ComplexTask.Create`、`AddCardTo`、`DiscoverThenContinueTask`。需要目标的卡用 `card.SetPlayRequirements(...)`。
- **弃牌触发**：`new Trigger(TriggerType.DISCARD) { TriggerActivation = TriggerActivation.HAND, TriggerSource = TriggerSource.SELF, SingleTask = ... }`。
- **“本局死了几只”**：`card.ConsumesHistory = true;` 之后查 `source.Game.HistoryFacts.Query.Deaths()`。
- **看牌库底几张选一张**：照 `Actions/DredgeRules.cs` 的写法（`DeckZone.Take(3)`、`DiscoverThenContinueTask`、`DeckZone.PutOnTop`）。
- **英雄牌**：定义里的标签 380 是英雄技能的编号，用 `Cards.GetHeroPower(assetId)` 取；英雄技能（类型 10）要单独登记。
- **哪些随从算数**：用引擎的共用方法 `BoardZone.Interactable` 及其 `Any`、`Count`、`First`、`LastInteractable`，不要每张卡自己写循环。
- **测试**：放 `tests/league/`，写 `[GroupProof("<短横线名字>")] internal static void Run()`，断言用 `Proof.Check(条件, 说明)`。`dotnet run -c Release --project tests/league/LeagueProof.csproj` 跑全部，加 `-- --<名字>-only` 跑一个。

## 6. 模拟器接口（已查明）

- **AI 入口**：`BotDriver.Decide(...)` 配 `GoldenPilot`，任意牌表用 `AutoDeckPlan.Derive(deck)` 生成计划。搜索是确定性的束搜索加斩杀解算，不是 MCTS。
- **一局怎么跑**：填 `GameConfig`（英雄、双方牌表 `List<Card>`、`FormatType`、`RandomSeed`、副牌组），`new Game(config)` 后 `StartGame()`。留牌用 `ChooseTask.Mulligan(controller, keepEntityIds)`，双方定完调用 `game.MainBegin()`。之后每步先看 `game.GetPendingDecisions()`（有就 `game.TryAnswer(answer, out error)`），没有就取 `controller.Options()`，选一个动作交给 `game.Process(task)`。
- **并行**：每局由随机种子决定，关掉 `History` 就能多线程同时跑很多局。`game.CloneForSimulation()` 复制局面用于搜索。
- **牌表准入**：`Game` 构造时什么卡都能装进去，狂野格式不检查扩展包；`Cards.IsFormatLegal` 要求 `Collectible && Implemented`。
- **还没有的**：联赛跑法和胜率汇总（现在只有 `tests/npc-world/ClassicBench.cs` 能连跑多局）、神经网络推理、通用副牌组。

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

### M2 野猪术本体与全链路（进行中：T2 的任务 1、2 完成）

- [ ] 实现第 3 节列的 9 张卡和 2 个衍生（`Story_09_RitualofDoom`、`SW_075`、`TSC_908`、`WW_092`、`WON_103`、`WW_441`、`MIS_027`、`TTN_463`、`BT_300`、`CS3_002t`、`SW_075t`），每张配 proof。
- [ ] 这套牌里效果也变了的旧卡要在联赛对局里用新行为（`LOOT_017` 已完成，T2 任务 2）：`LOOT_017` Dark Pact（回血 8）、`LOOT_417` Cataclysm（5 费，只弃 2 张）、`BOT_568` The Soularium（抽到的牌是临时的；上游脚本已经是对的，只补 proof）。
- [ ] 新建联赛跑法（建议 `sim/League`）：野猪术镜像自对弈，把每步的局面、合法动作、选的动作和胜负写成轨迹文件。
- [ ] 训练管线（建议放仓库内的 `trainer/league/`）：行为克隆、PPO 加 V-trace、导出 ONNX。（2026-12-09：训练重新设计，这条等新设计。）
- [ ] 推理接回。原来写的是接 `plugin/Npc/BrainOptions.cs` 的 `Value` 槽；插件已删除，训练重新设计时一并定。
- [ ] 在野猪术镜像上把“自对弈、轨迹、训练、ONNX、推理”整条链路跑通。

### M3 补齐 32 个对手原型（没开始）

- [ ] 给有定义没行为的 9 张卡补行为：`ULD_726`、`DRG_056`、`DRG_024`、`DRG_204`、`ULD_286`、`ULD_717`、`DRG_071`，以及副牌组里的 `DRG_082`、`ULD_156`（后两张是 T0 复测新发现的）。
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

- 2026-12-09 已定：仓库在 `main` 上删减到引擎加联赛数据和工具；和上游切割，只借引擎。
- 2026-12-09 已定：训练和模型重新设计，不用上游的搜索 AI。
- 2026-12-09 已定：先不并进 `hs_game_bot`，两边分开，引擎在这个仓库里先做好。以后要用就加一层桥，不重写。

- 2026-12-09 已定：子任务分解见第 10 节；T0、T1、T1b 已完成，下一步是 T2 野猪术可玩。
- 2026-12-09 已定：不合并上游的新提交，这个分支以后全是负责人自己的开发。
- 2026-12-09 已定：狂野随机池和发现池收全部已实现的狂野卡（标准池之外，2014–2019 的旧狂野卡和 2020–2024 的联赛新卡，只要可收集且已有行为就进池）。已知代价：旧卡的实现质量参差，发现出来可能有错，边打边修。
- 2026-12-09 已定（T2 的三个口径）：埃尔文野猪的计数只算自己一方的，对面死掉的不算；芬利换牌时手牌最后抽到的那张（最右边）放到牌库最底，牌库最底那张进手牌最右边（后半句是按同一个对应关系推的，负责人没有单独确认）；多米诺效应整条链打完后统一结算死亡。
- M5 的交付形态。
- 仓库现在是公开的，里面有暴雪卡牌数据（和上游的做法一样），从另一个工程迁来的脚本也随本仓库按 AGPL 发布。想改成私有，在 GitHub 的仓库设置里改。

## 10. 子任务分解（2026-12-09 负责人点头）

完成只有一种判法：本节的验证命令跑出本节写的数字，并记进第 2 节。没有“看起来好了”。

| 子任务 | 对应 | 内容 | 达成条件 | 怎么判断 |
|---|---|---|---|---|
| T0 修好覆盖量具 | M0 | `tools/league/coverage/` 的 `Program.cs`、`analyze.py`、`batches.py` 改读 schema 2（`hero_ids`、`sideboard`、近似原型的 `card_ids`），缺卡清单按卡牌 ID | 在 `wild-meta-2026-12.json` 上跑通，数字与第 3 节一致：205 套牌表共 579 张卡，223 已实现、7 张有定义没行为、349 张没有；全池 690 个 ID，缺 413；4 个近似原型计入 | 量具输出逐项对数；`tests/league-tools` 全过，含新增的回归用例 |
| T1 引擎加载联赛卡 | M1 | 第 8 节 M1 原样（行为登记挪到 T2） | 第 8 节 M1 的验证全部通过 | proof、套件、编译、仓库扫描 |
| T1b 狂野随机池和发现池 | 无（T1 做完时发现的缺口） | 联赛对局里“随机”“发现”“生成”的候选池从只有标准卡变成整个狂野池：新建联赛清单（标准清单加自动生成的狂野卡），`Game.StartGame` 在 `WildLeague` 对局里用它，补上空着的 `WildExtra`，`OfflineCardPools` 按狂野范围取候选，快照校验认这个清单。已完成，见第 8 节“狂野随机池和发现池” | 联赛对局里发现亡语、战吼、海盗等能发现到旧狂野卡和已有行为的联赛卡，衍生牌仍然不进池；不开开关的对局候选与现在逐张相同；钉着池成员的 proof 全过 | 每种池各一条 proof（按卡牌 ID 断言）；现有套件 |
| T2 野猪术可玩 | M2 前两项 | 9 张卡和 2 个衍生，加 3 张效果变了的旧卡 | 牌表 `db69f7397791` 能加载；固定种子镜像自对弈 100 局 0 异常 | 每张卡的 proof；跑局的退出码。细计划（任务 1、2 完成）：`docs/superpowers/plans/2026-12-09-t2-boarlock-playable.md` |
| T3 轨迹采集 | M2 第三项 | `sim/League`：每步的可见局面、合法动作、选的动作、胜负，写成带版本号的轨迹文件 | 1000 局的文件全部被训练侧解析器接受 | 解析校验报告 0 错误，坏文件必须报出来 |
| T4 训练管线 | M2 第四项、M4 | 行为克隆，然后 PPO 加 V-trace；快照池、剥削者、晋升门、可续跑 | 崩溃后能从落盘状态恢复；晋升门是换边配对胜率超过 55% 并且留出的种子复测通过 | 晋升门写成代码阈值；评估脚本出胜率表 |
| T5 ONNX 接回引擎 | M2 后两项 | 导出 ONNX，C# 推理，接 `plugin/Npc/BrainOptions.cs` 的 `Value` 槽 | Python 与 C# 对同一局面推理结果一致；每回合 1.5 秒内 | 双端对拍测试；延迟基准 |
| T6 补齐 32 个原型 | M3 | 第 8 节 M3 原样 | 第 8 节 M3 的出口条件 | 量具报告；循环赛汇总 |
| T7 交付军师 | M5 | 第 8 节 M5 原样 | 真实对局日志回放对账通过；1.5 秒内 | 对账脚本的偏差输出；延迟基准 |

顺序：T0、T1、T1b、T2、T3、T4、T5、T7 依次做；T6 和 T3、T4 的行为克隆段并行，T4 的联赛段要等 T6。每个子任务开工前先把本节展开成带测试的细计划。

**2026-12-09 修订**：T2 的验证里凡是上游套件（`engine-proof` 整套、`goldens`、`cards`、`ai`、`classic-cards`、完整套件）一律不跑，它们已经删了。T2 的出口条件不变：每张卡的 proof、牌表能加载、固定种子镜像自对弈 100 局 0 异常。T4、T5 的训练部分等新设计。

**定下的做法**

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
- 自对弈的吞吐从没量过，T3 之前加一个 10 分钟的基准。
- 对手池只覆盖环境的 74.6%，只有一个来源；4 个原型只有近似卡池，胜率对账时对它们的预期要放宽。
- 卡表是 2026-12-08 的快照，平衡补丁后会过期，用 `fetch_cards.py` 刷新。
- `batches.py` 的“覆盖够了就停”没有生效：它拿覆盖比例去比 9.0，永远不成立，所以 B 档总是做满 3 个版本。本意可能是 90%（0.9），没有改，等负责人定；改成 0.9 后 B、C 两档的张数会变少。
- 狂野池已经补上（T1b）。没开 `WildLeague` 的对局仍然是标准池，这是有意的：goldens 和上游的 proof 都钉着它。
- 补一张联赛卡的行为，这张卡就自动成为发现候选。所以实现错了的卡不只自己错，还会被别的卡发现出来。
- `WildLeague` 和 `FormatType` 之间没有约束（比如 `FT_STANDARD` 加 `WildLeague = true` 也能开局），现在靠调用方自己配对。
- 校正卡只改数值和文本，不改效果；而且按精确 ID 解析，同一张卡的重印版本不会被校正。
