# K5 战术题库：格式、隔离、候选池与报告（交接单）

给下一位实现者。代码在 `tools/league/tactical_bank.py`，测试在 `tests/league-tools/test_tactical_bank.py`，
设计要求在 [REFACTOR](REFACTOR.md) 的「K1–K7 金丝雀与战术题库」和第 6 节 D3 行。这一波只做了 Python 侧：格式、校验、
候选采集、报告器。引擎侧的运行器和判定器还没写，第 7 节列清单。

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

`report` 的产物：按方式（裸模型、等时搜索）、按集合（全部、开发、盲测）、按类型各一组读数，另有随机依赖题的逐种子判定。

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

## 7. 引擎侧还要补的

Python 这边到此为止。要让第一批四类正反例跑通，`sim/league` 需要：

1. **运行器**：`--bank <题库> --method model|search --model <onnx> --out <结果>`。按 `position` 用 ReplayPlayer 走到那一步
   （和 Advise 同一条路），`Observation.Build` 加引擎的合法清单；按题的 `time_budget_ms` 跑裸模型或等时搜索；执行选中
   的动作（路线题执行整条声明路线）；把 `judge` 填成结果文件的一行。附带 `--fill-legal`：把 `Runner.Key` 清单写回题库的
   `legal`。对手的 `block` 步要先在引擎合法清单里找到录得的动作（ReplaySamples 的 `IndexOf`），找不到就是做不了的题。
2. **判定器**（按 `goal.judge` 名分派）：`lethal-this-turn`（本回合结束且行动方赢；反例上是否硬打脸）、
   `trade-survive-next-turn`（交换后己方场攻保住，对手最优反击下站得住）、`hold-safe` 与 `must-answer`
   （现在不解下回合是否致命）、`otk-assemble`（路线能执行到结束；反例上缺件仍启动）、`mulligan`（按声明的留牌判据）。
3. **反事实改动**：按 `changes` 在决策前改一步局面（加嘲讽、改某随从生命、改费用、去一张手牌）。要么给 ReplayPlayer 加
   状态改写钩子，要么走 `synthetic` 构造器；正例的解在反例上必须不成立，并核对可见状态只差声明的那一项。
4. **路线核实**：从局面逐条执行 `solutions`，写 `routes_ok`（和 TacticalProbe 一样按键取动作，但路线是给定的）。
5. **多种子**：`stochastic` 题按 `WorldSampler` 的多个种子各跑一次，逐种子报 `goal_met`。
6. **牌表家族标注**：日志记录没有牌表，提炼题库记录时要给 `deck_family` 定值（按 `plays` 对照
   `data/league/wild-meta-*.json` 的牌表，或人工）。家族为空的题进不了盲测集。

## 8. 未决问题

- `--partial` 收进来的 1149 条要不要用：第一处对不上之前的局面是干净的，但之后的重演结果不可信。默认不收。
- `rules_version` 填什么：提交号能对上重演检查，但容器构建有平铺的 ONNX 等差异；建议引擎树提交号，由负责人定。
- 时间预算的缺省值，「等时」按墙钟还是按决定数。
- `reviewed_failures` 怎么计数：建议每次复盘看到这题失败且保留它就加一，来源是军师日志。
- 盲测集只在冻结候选后跑一次（K7），跑过就不再是盲测；`validate` 管不了这个，要靠流程。
