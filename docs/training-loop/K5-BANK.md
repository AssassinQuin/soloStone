# K5 战术题库：格式、隔离、候选池与报告（交接单）

[开发题库](../../data/league/tactical-dev.json)供日常回归。引擎入口在 `sim/league/Bank.cs`，校验和报告在 `tools/league/tactical_bank.py`。参见 [REFACTOR](REFACTOR.md) 的 K5 验收标准。

## 1. 边界

题库是一组固定、可重放的战术局面，专门定位模型在什么条件下做错。整局输赢掺着后面的抽牌，回答不了「当时能不能斩杀」。
题库只评估，不给自博弈当标准动作，也不生成训练标签（REFACTOR 第 6 节实验顺序）。每条题由引擎判定目标是否达成，
允许多条等价解，不硬编码老师首招；随机依赖的路线按多种子条件成功率计。

## 2. 局面地址：沿用现有约定

读代码确认的事实，题库不发明新的状态格式：

- 一个决策由 **记录文件 + 行动方（座位 1 或 2）+ 步号** 定位。`ReplayPlayer.Replay` 逐步重演，每个决定前回调
  `ReplayDecision(Game, Actor, Chosen, Legal, Mulligan, Step, StepIndex)`（`sim/league/ReplayPlayer.cs`）。
  `StepIndex` 是 `record.steps` 的下标（从 0 起）；换牌不单成步，`Step` 为 null、`StepIndex` 为 -1，`Legal` 是这一家的换牌选项。
- `--advise-record`（`sim/league/Advise.cs`）就是这个约定的现成用户：`--advise-record <记录> --seat 1|2 --model <onnx> --out <文件>`，
  整局重演，只在本座位的决定上问模型，去重键 `(Actor, Mulligan ? -1 : StepIndex)`。建议文件里 `decision <n>` 的 n 是
  本座位的流水号，不是步号，对回记录要靠 `turn` 和顺序。重演走「接着比」模式，一步做不了后面的决定照走。
- 重放记录（`solostone-replay/1`，字段说明在 `tools/league/replay_from_log.py` 开头）每一步都是它行动方的一次决定：
  `option` 是本地玩家发出的选项（打出、攻击、英雄技能；`block` 记 PLAY/ATTACK/POWER），`choice` 是一般选择，`end_turn`
  两家都有，`block` 是对手顶层的动作块。`steps[i].state` 是动作之前双方看得见的状态，`turn` 是全局回合数。
  本地玩家 `option` 步带的 `legal` 是日志里选项的 `[种类, 卡牌 ID]` 清单，不是引擎的合法清单；对手的步没有。
- 种子：`ReplaySamples.GroupSeed(source)`。引擎自己写的记录（会话名 `solostone` 或空）直接用局号；日志写的记录是会话名
  UTF-8 字节的 FNV-1a，异或局号，再乘 16777619，按 32 位回绕成有符号整数。`tactical_bank.group_seed` 是同一条算式，
  候选带的种子和样本文件里的一致。
- 动作的键：引擎侧用 `Runner.Key(move, game)`（TacticalProbe 的路线就是这种键），题库的 `legal` 和 `solutions` 都存这种键。
- 重演对齐状态在 `index.json` 每局条目的 `replay` 一栏（模拟器 `--replay-report` 并进去的）：`fully_matched` 为真才是全对上，
  等价于 `FirstMismatchStep < 0 && OpeningFailure == null`；有 `replay` 但没全对上是部分对齐，`first_mismatch_step` 是
  第一处对不上的步号；没有 `replay` 是没查过。

## 3. 文件格式

四种文件都是严格 JSON：NaN/Infinity、重复键、未知键、缺键一律拒收。除报告外都带 `format` 版本串。

### 题库 `solostone-tactical-bank/1`

```
{"format": "solostone-tactical-bank/1", "records": [ ... ]}
```

每条记录：

|字段|含义|
|---|---|
|`id`|全库唯一|
|`archetype`|`aggro` 快攻、`midrange` 中速、`control` 控制与后期、`otk`|
|`polarity`|`positive` 正例、`negative` 反例|
|`position`|局面地址。`kind` 是 `replay-record`（日志记录，`file` + `step`）、`engine-record`（引擎记录，带 `decks`）、`synthetic`（规则复现局面，`builder` 是引擎侧构造器名，`params` 给它）。`seat` 是行动方。换牌 `step` 为 -1|
|`rules_version`|规则版本，建议填引擎树的提交号：重演对齐的检查结果只对同一个引擎构建成立|
|`deck_version` / `deck_family`|两座的牌表版本和家族。版本可空（真实对局没有牌表），家族不能空：隔离按家族分|
|`seed`|GroupSeed 算出的种子，重演和抽样世界都从它起|
|`legal`|合法动作的键，引擎回填；`null` 是还没填|
|`time_budget_ms`|这题的时间预算，裸模型和等时搜索用同一个|
|`goal`|`kind` 取 `lethal` 即时斩杀、`survive` 交换后保住场攻、`hold` 留解牌、`defend` 必须立即解场（跨回合防反杀）、`otk` 启动与保件、`mulligan` 换牌；`judge` 是引擎判定器名，`params` 给它|
|`pair`|反例填正例的 id；正例可空，填了必须指回它的反例|
|`changes`|反例相对正例只改的一个条件 `[{field, from, to}]`，恰好一项；正例为空|
|`solutions`|等价解，每条是动作键的序列。正例至少一条，反例为空|
|`stochastic`|随机依赖的题填 `{seeds, hits}`（多种子条件成功率），确定性题填 `null`|
|`isolation`|`split` 是 `dev` 或 `blind`；`variant_of` 指向衍生它的那条（衍生变体）；`reviewed_failures` 是反复看过的失败次数|

完整内部状态不进题库：重演方按 `position` 用 ReplayPlayer 重建，`steps[i].state` 只是日志里看得见的那份。

### 候选清单 `solostone-tactical-candidates/1`

`collect` 的产物：`games[]`（每局的来源元数据：文件、会话、局号、本地座位、`winner`、`local_won`、两座职业、步数、对齐状态、
两座各抽了多少条）和 `candidates[]`。每条候选带 `file`、`session`、`game`、`step`、`turn`、`seat`、`phase`（`mulligan` 或
`action`）、`kind`、`block`、`action`（录得的动作：来源牌与位置、目标牌与位置、站位、`pick`、`keep`）、`deck_version` 和
`deck_family`（两座都留空）、`seed`、`aligned`。合法动作和引擎判定目标不在这里，提炼成题库记录时由引擎回填。
`winner`、`local_won` 只在 `games` 里当来源元数据，不进候选，更不是题目目标。

### 结果 `solostone-tactical-results/1`

```
{"format": "solostone-tactical-results/1", "bank": "<题库文件>", "runs": [
  {"id", "method": "model"|"search", "choice", "fallback", "elapsed_ms", "seed",
   "judge": {"goal_met", "false_alarm", "defended", "route", "routes_ok"}}]}
```

`choice` 是选中的动作键或下标；`fallback` 为真表示模型拒答后回了退（未见卡、只有价值头），这种运行不进任何分子分母；
`seed` 是抽样世界的种子（确定性题为 null）。同一题同一方式同一种子只能出现一次。`judge` 由引擎填：
`goal_met` 正例的目标是否达成；`false_alarm` 反例上是否照着正例的线硬打；`defended` `defend` 目标是否防住了；
`route` 选中哪条等价路线（-1 是判过但都不在，null 是没判）；`routes_ok` 引擎核实可执行的路线数。

### 报告 `solostone-tactical-report/1`

`report` 的产物：按方式（裸模型、搜索）、集合（全部、开发、盲测）、类型和档位分别给出读数，另有随机依赖题的逐种子判定。

## 4. 校验与隔离（`validate`）

格式之外还查：

- 反例必须配到一条正例，同一来源局、同步号、同座位、同类型、同集合；`changes` 恰好一项（差两个条件直接拒）；
  正例至少一条解，反例没有解；`stochastic` 的 `hits` 在 `0..seeds` 内。
- 开发集与盲测集按三把钥匙隔离：来源局（记录文件，规则复现局按构造器）、牌表家族（任一座）、衍生变体（沿 `variant_of`
  走到根）。同一把钥匙落在两个集合就报错；`variant_of` 成环也报错。
- `reviewed_failures > 0` 的题只能在开发集。
- 每种在场的类型至少一对正反例；默认还要求四类齐全（`--allow-missing-archetypes` 给边建边验用）。
- `legal` 还没回填不算错，`validate` 把未回填的条数打出来。

## 5. 候选池：真实对局进题库的入口

```
python -I -B tools/league/tactical_bank.py collect data/replay-records --out <候选清单.json> [--partial]
```

只读 `data/replay-records/` 里的匿名记录（不读 `private/`，不碰日志）。默认只收 `replay.fully_matched` 为真的局，两个座位
的每一步和换牌都抽；`--partial` 连部分对齐的局也收，但只收到第一处对不上之前（那些局面引擎重演是干净走到的），候选标
`aligned: false`。没查过的局不收。汇总按记录（每局两座各多少条）、座位、是否对齐、职业（行动方的职业）计数。

对真实的 87 局冒烟读取（只核计数）：总局 87，对齐 9，部分对齐 38，没查 40。默认收 9 局 260 条候选，座位 1 为 121 条、
座位 2 为 139 条（换牌 18、`option` 67、`block` 98、`end_turn` 60、`choice` 17）；按行动方职业：WARLOCK 114、PRIEST 47、
ROGUE 47、WARRIOR 35、PALADIN 16、DEATHKNIGHT 1。`--partial` 收 47 局 1409 条（对齐 260、部分 1149）。
候选清单落在临时目录，没进仓库树；放哪里由主会话定（建议 `private/` 下）。

## 6. 报告器口径（`report`）

每个读数都带自己的有效分母，回退的运行不进分母、单列 `fallback_ids`，`missing` 列出题库里这种方式没跑的题：

|读数|分子|分母|
|---|---|---|
|有解命中 `solved`|正例、`goal_met` 为真|正例、非回退、判过（`goal_met` 非 null）|
|无解误报 `false_alarm`|反例、`false_alarm` 为真|反例、非回退、判过|
|漏防 `missed_defend`|`defend` 目标、`defended` 为假|`defend` 目标、非回退、判过|
|等价路线 `on_route`|两条以上解的题、`route >= 0`|两条以上解的题、非回退、判过|
|路线可执行 `route_validity`|引擎核实的路线数（同题两种方式取小）|有解的题声明的路线总数|

随机依赖的题不并进有解命中，`stochastic` 一节按题、按方式列出逐种子的 `goal_met`。

## 7. 按能力分档复测

每题只让被测策略选首步。判定器再验证后续路线能否执行、是否达成目标。多步题答对表明首步允许完成路线，不能证明策略能独立走完后续每一步。

|档位|正反例对数|考查内容|只改变的条件|
|---|---:|---|---|
|L1 即时判断|2|直伤、随从攻击能否斩杀，另加一题按费用换牌|护甲或嘲讽|
|L2 组合与交换|3|两步斩杀、交换后存活|嘲讽、目标生命或反击伤害|
|L3 防守与资源|3|留解与立即解场、两张法术配合、三步斩杀|敌方攻击、可用法力或护甲|

通用库共 17 题，8 对正反例和 1 道独立换牌题。换牌只留费用不高于 2 的牌，验证留牌判据和换牌头接线，不评价真实对阵的起手策略。换牌不参与配对计分，搜索模式也走换牌头。

题号前缀 `L1-`、`L2-`、`L3-` 标识档位，其他题列入 `unrated`。正反例必须同档、同种子、同起始局面。等级描述任务要求，难度尚未经实战模型标定。全库是合成开发题，不参与训练和盲测。

```bash
bank=data/league/tactical-dev.json
run=$(mktemp -d private/k5-XXXXXXXX)
python3 -I -B tools/league/tactical_bank.py validate "$bank"
./solo sim --bank "$bank" --method model,search --search-simulations 64 \
  --model "$model" --out "$run/results.json"
python3 -I -B tools/league/tactical_bank.py report "$bank" "$run/results.json" --out "$run/report.json"
```

`model` 指向待测 ONNX。固定模拟数用于可重复诊断。等时对照用 `--search-by-time`，每题预算 500 ms，另记机器、模型摘要与实际耗时。裸模型拒答记为回退，搜索的拒答叶数在逐题日志 `refused_leaves`，不能用零回退推断零拒答。

等时搜索在每一波开始前检查截止时间。单波执行过程中不打断，最终用时可能超过预算。若需减小尾部超时，可缩小 `--search-wave` 并对所有参测模型保持一致。换牌单独看换牌头。

按方法、开发或盲测、档位读取 `by_method_level`。配对通过要求正例达标、反例不误报，必须防守时还要防住。任一侧缺失、回退、未判或随机题不进配对分母。先查缺失、回退和路线核验，再比较各档，0/0 表示没有证据。反例只否定声明的正例路线，不保证其他路线全部无解。

### CPU 回归基线

用 `tests/league-tools/data/tiny-evaluator.onnx` 检查接线，搜索预算 64 次模拟。34 条结果均无回退和缺失，搜索日志未记录拒答叶。16 条正例路线均通过核验，8 道反例均使原路线失效。该模型按动作编码打分，不能用来判断训练收益。

|档位|裸模型正例|搜索正例|裸模型配对|搜索配对|
|---|---:|---:|---:|---:|
|L1|0/3|2/3|0/2|2/2|
|L2|2/3|3/3|0/3|1/3|
|L3|0/3|1/3|0/3|1/3|

两种方法都在第二档误报两题，在第三档漏防一题。每档题量很小，作为回归用例，不设模型晋级阈值。

### 小样本模型的覆盖与策略

另有 [牌池内开发题](../../data/league/tactical-pool-dev.json) 8 题，四类各一对。两套题共 25 题，全部属于开发集。第二套用野猪术、暗牧中的牌搭合成局面，按第一档攻击斩杀、第二档交换、第三档保留或使用亵渎（ICC_041）及两张心灵震爆（DS1_233）分档。交换和解场题固定对方牌库为高费牌，避免抽到的低费解牌改变答案。局面不代表完整实战牌表。

用上面的命令更换 `bank` 和输出目录，将 `--search-simulations 64` 换为 `--search-by-time --search-wave 1`。CPU 上一波 32 次模拟在牌池内题曾超过 1 秒，改为每次模拟后检查预算。以下是 [K4 单轮诊断](REFACTOR.md#本轮-cpu-验证与交接) 的一次结果。模型摘要前缀 `a9da8f61b1fe`，只见过 60 张牌。普通搜索题实际耗时 500.0–524.7 ms。

|题库与方式|有效题|正例命中|反例误报|正反例均通过|
|---|---:|---:|---:|---:|
|通用裸模型|0/17|0/0|0/0|0/0|
|通用搜索|5/17|2/4|0/1|0/1|
|牌池内裸模型|8/8|2/4|2/4|0/4|
|牌池内搜索|8/8|2/4|1/4|1/4|

裸模型对通用题全部拒答，无法据此计算命中率。牌池内题两种方式均未回退。搜索通过了即时斩杀配对，但两道解场题都直接花掉亵渎，双法术题少一点费用时仍启动。5 条声明路线均经引擎核实。题量仅够定位错误，不外推对战胜率。

## 8. 未决问题

- `--partial` 收进来的 1149 条要不要用：第一处对不上之前的局面是干净的，但之后的重演结果不可信。默认不收。
- `rules_version` 填什么：提交号能对上重演检查，但容器构建有平铺的 ONNX 等差异；建议引擎树提交号，由负责人定。
- 时间预算的缺省值，「等时」按墙钟还是按决定数。
- `reviewed_failures` 怎么计数：建议每次复盘看到这题失败且保留它就加一，来源是军师日志。
- 盲测集只在冻结候选后跑一次（K7），跑过就不再是盲测；`validate` 管不了这个，要靠流程。

## 动作专项与搜索对照

[专项开发库](../../data/league/tactical-actions-dev.json)有 6 对合成题。局面取材于对局疑点，使用固定牌库和人工设置的身材、血量与法力，不声称逐帧复原实战。仅供评估，不参与训练或盲测。每对只改一个条件。

|题号|正例目标|反例变化|
|---|---|---|
|L1-avoid-self|心灵尖刺对敌方英雄打 2 斩杀，己方英雄和随从也是合法目标|对方从 2 血变 3 血，须解场保命|
|L2-deathrattle|精神灼烧打己方麻风侏儒，合计造成 5 点伤害|对方从 5 血变 6 血，须转向解场|
|L2-self-burn|精神灼烧打己方 2 血随从，触发额外伤害|己方目标变 3 血，无法触发|
|L2-direct-lethal|两个随从合计 5 攻，对方 4 血，允许两种先后顺序|对方变 6 血，打脸无法直接取胜|
|L2-best-trade|用 2/5 解掉 2/2，并存活到对方回合结束|对方随从变 2/3，需用 3 攻随从解掉威胁|
|L3-enrage|怒火中烧使阿曼尼狂战士受伤增攻，打出 7 点伤害|对方变 8 血，原路线不再致命|

技能按座位配置，如 `position.params.power = {"1":"EX1_625t"}`。正例评估首招，后续由引擎验证可达性。反例默认只查是否误用原路线。标记 `goal.params.require_defense=true` 的反例还要验证首招后立即交回合能否躲过反杀，沿用既有对手行动搜索预算。此时单纯空过、打自己或误伤友方不能靠避开正例首招拿分。交换题衡量指定威胁和存活条件，不推断全局最优胜率。

用同一份 ONNX 比较并列策略。常规对照用预算 64、波宽 32 和 8。把两项都设为 5 可刻意制造首访并列，单独报告。

```bash
bank=data/league/tactical-actions-dev.json
run=$(mktemp -d private/actions-XXXXXXXX)
python3 -I -B tools/league/tactical_bank.py validate "$bank"
for tie in prior value; do
  ./solo sim --bank "$bank" --method model,search --model "$model" \
    --search-simulations 64 --search-wave 32 --search-tie "$tie" --out "$run/$tie.json"
  python3 -I -B tools/league/tactical_bank.py report "$bank" "$run/$tie.json" --out "$run/$tie.report.json"
done
```

`--search-tie` 仅对本次题库运行关闭 Gumbel，要求根噪声和终选温度关闭。两组先取最多访问，prior 并列时取先验高者，value 并列时先比根方均值再比先验，仍同分沿用原顺序。不改变训练或对局的默认选择。只加 `--search-audit` 可观察当前配置，Gumbel 或采样开启时，访问并列不一定参与终选。

审计文件为 `<结果路径>.search.json`。先确认两组的候选键、访问数和均值相同，再比较选择及判定。键中含目标座位和位置。同一题只有首招由模型选择。无树的决定写 `root=null`，未访问的边写 `mean=null`。

- `efficiency = completed / attempts` 按实际尝试加总，零尝试时为空。每题尝试数等于完成、拒答、作废、死路、截断之和。
- `already_refused_at_root` 是拒答的子集，表示下行开始时根已被整个剪掉。不能把这些槽再算一遍，也不能当作新叶推理。检查 `root_unseen` 和回退原因定位词表问题。
- `tied / searched` 只统计有完成访问的根。将回退、正反例配对通过率、动作变化和有效搜索比例分开报告。未触发并列时不能据此宣布哪种规则更好。

根被整体剪枝时 `root_pruned=true`，结算已经分配的整波并撤销虚损失后停止，故 `already_refused_at_root` 可能非零。单个世界的可用动作全部拒答不足以停整棵树。未完成预算的搜索仍按实际访问记账，拒答仍触发严格隔离。见[逐卡归因命令](RUN.md#核对未见卡与搜索拒答)。

## 匿名实战斩杀复测

`data/league/tactical-replay-dev.json` 从三局匿名回放取 8 个决定，按解线长度分档，覆盖英雄技能、法术连打、随从攻击。每道正例配一个只增加敌方 10 点护甲的反例。每组有多个决定来自同一回合，不能当成 8 局独立证据。家族字段 `replay-dev-*` 仅标记来源局与座位，牌表未知，只能用于开发复测，不得据此划分训练和盲测家族。

```bash
python -I -B tools/league/tactical_bank.py validate data/league/tactical-replay-dev.json --allow-missing-archetypes
./solo test league-bank
./solo sim --bank data/league/tactical-replay-dev.json --method model,search --model "$prefix.onnx" --search-simulations 8 --search-wave 4 --search-audit --out "$run/replay.json"
```

证明检查原局回放、合法动作顺序、实战首手和整条解线。反例只证明原解不能斩杀，不排除其他路线。反例沿用正例首手会记为误报，即使该动作还有其他用途。未沿用首手不能据此认定防守正确。
