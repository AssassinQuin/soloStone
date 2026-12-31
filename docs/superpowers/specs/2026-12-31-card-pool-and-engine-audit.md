# 卡池、卡牌生成与引擎实现普查（2026-12-31）

负责人的四个问题：卡牌生成有哪些问题、按标准和狂野该有哪些卡池、引擎实现有哪些问题、重演为什么到不了 100%。
本文只记实测数字和读到的代码位置，不改代码。重演那部分在 tracker 2.1「全量复核」行，这里不重复。
数字全部出自下面的命令，没有手抄的。

## 1. 复现

```bash
# 实现表：引擎运行时 Card.Implemented 的权威输出，HEAD 7283a9be
bash tools/league/container.sh 'cd /src && SOLOSTONE_DUMP_IMPLEMENTED=private/audit/implemented-dump.tsv dotnet run -c Release --project tests/league/LeagueProof.csproj -- --implemented-dump-only'
python -I -B tools/league/pool_audit.py --dump private/audit/implemented-dump.tsv
# 卡表再生与卡文件生成器，在一次性快照里跑，写不到宿主树
bash tools/league/container.sh --fast 'cp facts/league/wild.json /tmp/w.orig; python3 -I -B tools/gen_league_facts.py --out /tmp/w.json --alias-out /tmp/a.json; cmp /tmp/w.orig /tmp/w.json && echo WILD_IDENTICAL'
```

标注：**实测** 是在容器或宿主跑出来的，**静态核实** 是读代码确认的，**车道** 是子代理报的、主会话没复核。

普查工具的输出（HEAD 7283a9be）：

```
source rows=36803 collectible=8342 sets=58
files base_ids=10714 wild_ids=1011 base_wild_overlap=0 base_number_mismatch_collectible=125 base_number_mismatch_all=278 wild_number_mismatch_collectible=0 wild_number_mismatch_all=0
channels cardsgen_files=22 cardsgen_ids=3709 standardcard_ids=911 standardcard_fingerprinted=0 leaguecard_ids=1029 leaguecard_fingerprinted=973 league_and_cardsgen=60 standard_and_cardsgen=46 league_and_standard=0
league_dir league_dir_files=651 league_dir_with_attribute=634 league_dir_multi_card=177 league_dir_helper=17 league_dir_not_named_by_own_id=79
table cards=11670 implemented=6858 ids_not_in_source=146
standard total=1301 in_table=1301 implemented=1301
wild total=6507 in_table=4202 implemented=3951 missing_by_set=[('SPACE', 160), ('RETURN_OF_THE_LICH_KING', 147), ('THE_BARRENS', 147), ('TITANS', 147), ('BATTLE_OF_THE_BANDS', 145), ('WHIZBANGS_WORKSHOP', 144), ('ALTERAC_VALLEY', 143), ('DARKMOON_FAIRE', 139), ('WONDERS', 134), ('REVENDRETH', 132), ('WILD_WEST', 131), ('THE_SUNKEN_CITY', 130)] unimplemented_in_table_by_set=[('DRAGONS', 118), ('ULDUM', 105), ('DALARAN', 7), ('GVG', 6), ('TROLL', 5), ('LEGACY', 3), ('BOOMSDAY', 2), ('LOE', 2), ('REVENDRETH', 2), ('GILNEAS', 1)]
```

## 2. 卡池现状（实测）

| 口径 | 源表可收集 | 引擎在表 | 标记已实现 |
|---|---|---|---|
| 标准池：`sets.json` 的 6 个系列（2025、2026 两年）加核心 | 1,301 | 1,301 | 1,301 |
| 狂野口径：源表可收集去掉皮肤、隐藏核心、怀旧经典 | 6,507 | 4,202 | 3,951（60.7%） |
| 源表全部可收集 | 8,342 | 4,232 | 3,976 |

- 狂野缺的两块：不在表 2,305 张，在表没实现 251 张。
- 不在表的 2,305 张按系列：SPACE 160、RETURN_OF_THE_LICH_KING 147、TITANS 147、THE_BARRENS 147、BATTLE_OF_THE_BANDS 145、
  WHIZBANGS_WORKSHOP 144、ALTERAC_VALLEY 143、DARKMOON_FAIRE 139、WONDERS 134、REVENDRETH 132、WILD_WEST 131、THE_SUNKEN_CITY 130、
  STORMWIND 129、ISLAND_VACATION 126、BLACK_TEMPLE 113、SCHOLOMANCE 111，LEGACY、YEAR_OF_THE_DRAGON、PATH_OF_ARTHUS、
  DEMON_HUNTER_INITIATE、EVENT 5 个系列共 127 张。
- 在表没实现的 251 张：DRAGONS 118、ULDUM 105，其余 28 张散在 DALARAN、GVG、TROLL、LEGACY、REVENDRETH 等老系列。
- 引擎表 11,670 张里已实现 6,858 张。按类型（已实现/总数）：随从 3,270/4,327、法术 1,817/3,333、武器 176/244、英雄 84/704、
  英雄技能 136/796、地标 47/47。
- 卡数据分两份文件，交集为 0，都不带「可收集」标签（tag 185），可收集与否靠对照源表：
  - `facts/violet-hold-2026-09.json`（基文件）10,714 个 id，2019 及以前的系列为主，overlay 补了 7 个新系列；
  - `facts/league/wild.json` 1,011 行，只收对手池牌表用到的卡（`tools/gen_league_facts.py` 从池的 `card_ids` 取 id）。
- 基文件有 125 张可收集卡的费、攻、血和源表不同（连衍生卡 278 行），全在引擎表里，122 张标了已实现。例：AT_011 神圣勇士
  引擎 4 费 3/5，源表 2 费 1/4。`wild.json` 0 张不同。再生 `wild.json` 和 `aliases.json` 与入库文件逐字节一致。
- 源表有 58 个系列 36,803 行。引擎 `CardSet` 枚举只有 43 个成员，缺 CATACLYSM、EMERALD_DREAM 等（`Enums/Native.cs`）。

## 3. 卡牌生成与登记的问题

| # | 问题 | 证据 | 标注 |
|---|---|---|---|
| 1 | 同一张卡有两处行为定义 | 上游 `*CardsGen.cs` 22 个文件 3,709 条 CardDef（1,833 条在 `CardSets/`，1,876 条在 `CardSets/Standard/`）；`[StandardCard]` 911 张（16 个系列目录）；`[LeagueCard]` 1,029 个 id。League 与 Gen 重叠 60 个 id，Standard 与 Gen 重叠 46 个。AT_063 在 `CardSets/TgtCardsGen.cs:581` 和 `Sets/League/AT_063.cs:14` 各一份 | 实测 |
| 2 | 一卡一文件只做到一部分 | `Sets/League/` 651 个文件：634 个有登记，其中 177 个含多张卡；79 个文件名不是自己的卡 id；17 个是没有登记的辅助文件 | 实测 |
| 3 | 三个东西都叫「标准」 | `Model/Cards.cs:37` 写死的 `StandardSets` 数组是 2019 年的标准池；`Loader/StandardSets.cs` 读 `sets.json`；`CardSets/Client/StandardSets.cs` 只是 `[StandardCard]` 的登记簿。`Cards.cs:130` 另有冻结的 `AllStandard` | 静态核实 |
| 4 | 赛制枚举有第三个赛制 | `Enums/Native.cs`：`FT_WILD`、`FT_STANDARD`、`FT_CLASSIC`；`Cards.cs:276` 有 Classic 分支 | 静态核实 |
| 5 | 指纹只盖一部分 | `[StandardCard]` 911 张没有指纹；`[LeagueCard]` 1,029 个 id 里 973 个带指纹，另有 22 处登记的 id 是常量、数不到；`facts/league/legacy-fingerprints.json` 是 `{}`；`tests/league/LeagueFactsProof.cs:102` 写死 `1008 + generated.Length` | 实测、静态核实 |
| 6 | `Implemented` 是自报的布尔值 | `Card.cs:861` 是自动属性；`CardContainer.cs:63-71` 里 CardDef 带任意 Power、Task、Aura、Trigger、Enchant 就算 true，一个都不带也算 true；卡文件自己写 `card.Implemented = true`。`Sets/League/` 里 48 个文件注释写着「近似」，`Implemented` 仍是 true | 静态核实、实测 |
| 7 | 半实现的例子 | TIME_064 时空领主戴欧斯，源表文本「你的战吼，亡语，英雄技能和回合结束效果会触发两次」，卡文件只给了战吼和亡语各加一（`Sets/TIME_TRAVEL/ChronoLordDeios.cs:15-22`） | 静态核实 |
| 8 | 每卡 proof 覆盖不到一半 | `tests/league/Cards/` 344 个文件，对 1,030 + 911 张登记卡。全量（普查工具 proof 行，2026-12-31）：源表可收集、在引擎表、已实现的 3,976 张里，有专属 proof 的 295（7.4%），被任意 proof 文件提及的再 655，什么都没有的 3,026（76.2%）。从池卡里抽 30 张的小样本同向：5 张有专属 proof，11 张没有任何 proof 提到 | 实测、车道 |
| 9 | `wild.json` 跟着对手池走 | 池里没用的狂野卡永远进不了表，也拿不到定义行和指纹；46 行在表却没有卡文件（29 张靠上游 CardDef 算已实现） | 实测、静态核实 |
| 10 | 生成器不对照卡表 | `cardgen/generate.py` 按「文件已存在」判幂等；first-batch 规格写 2 张（REV_845、CORE_REV_845）跳 1 张（GDB_331 缺 token 参数），native-minions 规格全跳 | 实测 |

## 4. 引擎实现的问题

| # | 问题 | 证据 | 标注 |
|---|---|---|---|
| 1 | 触发按订阅顺序结算，不按出场顺序 | `Model/Events/GameEventBus.cs:53-58` 订阅追加到通道数组尾，`:126-138` 按这个顺序调用；只有 TIME_876 在手时才按阶段、出场序、序号排。常见局面订阅序等于出场序，磁力合并和后加的触发会排到后面 | 静态核实，反例没构造 |
| 2 | 「已实现」不等于验证过 | 见第 3 节第 6、8 条 | |
| 3 | 规则文件没有测试引用 | `Actions/*Rules.cs` 94 个，类名在 `tests/league` 里一次都没出现的有 34 个（AfterAttack、Assemble、Boss、CardLifecycle、Colossal、CompositeLocation、DeathContext、DeathCreation、Deathrattle、EffectPlay、EitherSide、Forgetful、HandTimeline、HealthLoss、Infinity、Jade、Kindred、Leyline、Lifecycle、LookoutPreview、Magnetic、NativeTail、PermanentStealth、PlayLock、Repeat、RunDeck、RunProgress、Sigil、SpellDamage、StartOfGame、StatDamage、StatGain、Transform、TurnQueue）。`SpellDamageRules` 在引擎别处有 25 处调用。间接覆盖核查（2026-12-31 车道，卡文件含 Sets/Client 的 DbfId-only 文件，提及＝带引号卡 id 出现在 tests/league）：12 个只被引擎核心和其他规则文件调用，没有任何卡经过它们（Boss、CardLifecycle、DeathCreation、Deathrattle、EffectPlay、EitherSide、LookoutPreview、PermanentStealth、RunDeck、RunProgress、Sigil、StatDamage）；15 个有卡调用且至少一卡被 proof 提到；7 个有卡调用但调用卡零 proof 提及——CompositeLocation 5 张、HandTimeline 2、Infinity 3、Leyline 7、Lifecycle 3、PlayLock 9、Transform 2，全表在 `private/audit/rule-coverage.txt` | 实测 |
| 4 | `Game.Clone()` 默认换随机种子 | `Model/Game.cs:1990-1994`，已标 Obsolete；新种子取线程局部随机（`Model/Utils.cs:709-716`）。模拟器只用 `CloneForSimulation` 和 `CloneExact`，所以对局可复现（车道 5 次运行日志逐行一致） | 静态核实、车道 |
| 5 | 拒答、死路、截断都按 0.5 回传 | `sim/league/Search.cs:683`、`:770`、`:821`（REFACTOR A3） | 静态核实 |
| 6 | 尸体只给死亡骑士座位记账 | `Actions/CorpseRules.cs:19-21`；`GameConfig.cs:177` 默认关，`sim/league` 里没有一处打开 | 静态核实 |
| 7 | 磁力宿主只认机械 | `Actions/MagneticRules.cs:30-32`，其余种族靠 `AllowHost` 逐卡声明 | 静态核实 |
| 8 | 引擎点名卡 id 489 处 | 等于 `engine-ids` 基线，闸只挡新增 | 车道 |
| 9 | proof 重名 | `audit-legal` 在 `AuditLegalProof.cs:9` 和 `Cards/VAC_457.cs:20` 各一个，按名单跑时两个一起跑 | 静态核实 |

## 5. 重构方向（不兼容）

和 tracker 第 9 节已定的做法对齐：「所有卡都是一个规则，一张卡一个 `.cs`，带版本指纹」，指纹分行为和数值两个。

1. 卡数据：缺的狂野卡按需要增量加，不批量补（负责人 2026-12-31 已定）。要改的是基文件 125 张数值过期的卡刷成
   卡表值，`wild.json` 里没有定义行的补上定义。没写行为的卡 `Implemented` 为假。
2. 登记：一个属性。`*CardsGen.cs` 的 3,709 条 CardDef 和 `[StandardCard]` 911 张用 Roslyn 工具迁成单卡文件，
   106 个双定义 id 各留一个；177 个多卡文件拆开，79 个改名。
3. 赛制：只有标准和狂野，`sets.json` 是唯一来源。Classic 已定退役（第 6 节第 5 条）。删 `Cards.cs:37` 的写死数组、
   冻结的 `AllStandard`，登记簿 `CardSets/Client/StandardSets` 换个名字。
4. 判定：实现表加「专属 proof」列。`Implemented` 要求有行为文件且有专属 proof；34 个零引用规则文件各补断言，
   法术伤害、亡语、变形三个先做。
5. 引擎修复与卡池无关，排在重构前面：多触发排序的 proof、`Clone()` 默认不改种子、拒答不计有效票、尸体按座位记账。

代价：卡表变了，词表和 ONNX 要重新冻结，现有样本和模型不能接着用（车道的静态结论，主会话没复核）。

## 6. 等负责人定

1. 狂野口径：皮肤、隐藏核心、怀旧经典之外，EVENT、LEGACY 两个系列算不算狂野。
2. 已定（负责人 2026-12-31）：狂野卡增量添加，缺的 2,305 张不批量补。
3. 重构的时间：现在停训练线做，还是先把重演差异修完再切。切了以后词表和模型重来。
4. 基文件里源表没有的 146 个 id 留不留。
5. 已定（负责人 2026-12-31）：Classic 赛制退役，删掉。现状：`FT_CLASSIC` 在引擎里有约 20 处分支（`DeckbuildingRules.cs`、
   `MatchRandomPools.cs`、`OfflinePoolManifest.cs`、`SpecificTask.cs` 等），`sim/` 和 `tools/` 没有一处使用，4 条 proof 在验它。

## 7. 没核实的

- 触发排序的实测反例（磁力合并后两个回合结束触发的先后）。
- 默认 `Clone()` 换种子对训练搜索的实际影响：模拟器不走这条路，只有一条 proof 用了。
- 词表和 ONNX 随卡表重冻结的具体范围。
