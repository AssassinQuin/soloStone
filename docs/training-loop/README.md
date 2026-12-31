# 训练循环状态快照（2026-12-31）

供外部会话/用户分析后续训练问题的冻结快照（负责人指令入库）。活状态以 `docs/WILD_LEAGUE_TRACKER.md` 2.1/2.3 与 `private/train-run/loop/RESUME-round8.md`（不入库）为准；本目录 evidence/scripts/binding 是 `private/train-run/` 对应文件的 2026-12-31 镜像，训练口径变动时不跟随更新。

## 目标与现行口径

- 目标（AGENTS.md）：通用 Wild 卡组模型，对抗训练收尾——自博弈+池子采样进 MCTS，policy 学根访问、value 学真胜负，交付形态=模型+搜索（搜索在交付时仍是可选放大器）。
- 判定线：可用=镜像 A/B ≥55%、对老师 ≥40%；新线过闸=同基 v1+5pp 且真实对阵不塌方；停机=连续 3 轮无提升，当前计数 **1/3**（对抗轮②根噪声不过线 +1）。
- 现行配方：λ=0.5 混合价值目标；GUMBEL=0；UNFINISHED_WEIGHT=0.5；SELECT=agreement；seed 1；fit INIT=base-v1-lambda05（现基）。根噪声不采纳；终选温度（SOLOSTONE_PICK_TEMP 族）=对抗轮下一项，未入队。
- 现行冻结词表 vocab-20261230；引擎卡表一变，所有冻结 onnx 必须对它重导（词表闸拦忘重导的发车）。
- 量具（快照时点）：proofs 449 绿、工具测试 397 绿、卡表 1008 行；12-31 合并 macOS 重演批次（45 提交）后，合并树实测 proofs 479 绿、工具测试 401 绿——现行值以 tracker 2.1 数字行为准。

## 判定时间线（2026-12-28 → 12-31）

| 日期 | 格 | 结果 | 关键数字 | 证据 |
|---|---|---|---|---|
| 12-29 | fitagr 首测 A | 过线，base-v1-agr 立新基 | Δ=+9.5pp（对 r5 参考）、分歧 33/9、McNemar p=0.0003 | tracker 2.3 |
| 12-29 | searchfix-ab | 过线，停机计数解冻（保持 2） | 修后 63.5% vs 修前 59.6%（对老师线各 600 局配对）、Δ+3.9pp、p=0.052 | evidence/searchfix-result.txt |
| 12-29 | gate-dh / gate-bdk 两新线快筛 | 均过闸 | dh 64.5%、bdk 58.3%；bdk 对影牧/海盗战各 25% 塌方=线改进挂账 | private（tracker 2.3） |
| 12-30 | sample-r8 → r8 链（fit/export/首测/判读） | 过线，base-v1-r8 立新基、计数清零 | 首测 Δ=+11.0pp 超 agr 基准 +9.5pp、分歧 36/8、p=2.5e-05、OTK 探针 +30pp；**实测=同语料续训效应，见事故①** | evidence/firsttest-r8-result.txt |
| 12-31 | 对抗轮① adv-lambda-ab | 过线，λ=0.5 进配方、λ05 立新基 | λ05 59.3% vs λ0 55.3%（对老师线各 600 局）、Δ+4.0pp、分歧 83/107、p=0.0949；holdout Brier 0.1116<0.1188、agreement 0.9098 | evidence/lambda-result.txt |
| 12-31 | λ05 首测 | 提升确认 | 17.0% vs r5 10.0%、Δ+7.0pp、OTK 探针 +15pp | evidence/firsttest-l05-result.txt |
| 12-31 | 对抗轮② adv-root-noise | **不过线**，噪声不采纳、计数 0→1 | on 59.0% vs off 59.3%、Δ−0.3pp、分歧 72/70、p=0.9332；两臂逐局一致 458/600=机制生效但不增益 | evidence/rootnoise-result.txt |
| 12-31 | p41-clock-impl | 落码，缺省关未验收 | SOLOSTONE_OPP_CLOCK 引擎格；观测宽 16/18 固定、样本格式/词表不动；钉关=逐位不变 | git 1b1a3bee |
| 12-31 | corpses-gate-call | 口径定案 | 真残骸局重演 2/87；共享 Runner 缺省不开 EnableCorpses；观察项挂账 | git 4d6fcb41 |
| 12-31 | bdk-line-fix 复筛 | 过闸 | 影牧塌方=升档分类盲区已修（proof 钉两分支）；复筛 35%/35% 不再 <30%；修复对海盗战同种子逐位 no-op | evidence/gate-blood-dk-refix-result.txt |

数字口径警示：searchfix 的 63.5% 与 λ 系的 59.3% 是不同模型×不同尺子，不可比；首测（对 r5-mcts 参考，每阵 20 局×10 对手+OTK 探针）与镜像 A/B（对老师线 600 局）也是两把尺。第三把尺（搜索尺）已立案未跑，见下。

## 队列实况与停机现场（12-31）

停机时（负责人指令「暂停所有操作，关闭机器」）：树干净、HEAD=e45a9992 已推送；λ 链无在飞 fit（两臂已收口）；驱动器停+STOP 在位；resident 停；pool-roundrobin 被强杀（矩阵 TSV 部分在盘）；r8b 同引擎重测被打断（TSV 部分在盘）。本 run 驱动器累计：36 格中 33 格 done、尝试 64/80、复盘 3 次、agent 会话 3.78M 输入/1.03M 输出 token。

剩余三格：

| 格 | 状态 | 内容 |
|---|---|---|
| pool-roundrobin | running 残留 | 池内前 10 卡组×20 局强度矩阵（池校准，低频），恢复时改回 pending+attempts 归零 |
| refill-5 | pending | 补格驱动格 |
| firsttest-search-scale | pending，brief 带全部参数 | **第三把尺（搜索尺）**：λ05/r8 我方座位带 mcts 64/32（被测模型引导），对手侧照旧 r5 标尺，打首测对局池（种子基 201000、每阵 20 局），量化搜索放大与 0% 病灶；两侧都搜索约慢 3-5 倍，预计 2-4 小时 |

开机恢复顺序：resident 起 → 队列三格复位 → 删 private/train-run/loop/autoloop/STOP 发驱动器 → r8b 重测续跑（不 --force 续片）→ 待负责人定：终选温度格入队+泛化探针（第二老师线）要不要带上。

## 已坐实的问题与事故（分析输入）

1. **三项混同未拆**：base-v1-r8 交付权重不含 r8 的 738 份新样本（staging fit 死于 epoch 5 中途被硬杀；队列格重发时 EXTRA_DIRS 回落缺省旧语料）——r8 首测 Δ+11.0pp 实测=同语料续训+hash 切分效应。r8 样本效应与 unfinished 闸效应**至今未单独测**；r8 样本自 λ 双臂起才进语料（2,430 份/1,664,571 决定）。
2. **绝对胜率低**：镜像口径 r8 首测 21.5%、λ05 首测 17.0%（判读线 40%）。病灶样本：λ05 对 XL HL Igneous Warrior 0/20——对手 40 血奶满打不动、裸 policy 把 27 张 OTK 牌库 T15 烧剩 2 张、价值读数全程 0.13-0.24。组合卡组的赢法最依赖搜索，裸 policy 尺测不出真实棋力 → 第三把尺立案待跑。
3. **自博弈信号剪刀差**（round-7 形态判读，tracker 2.3）：内部校准全面向好（Brier 历轮最优）、外部对弈锚三连降（r5 56.7→r6 44.3→r7 41.3）——自博弈信号耗尽假说成立中；第 2 段知识注入（最弱原型专家线蒸馏）押后中，是否提前待分析。
4. **fit --weights 覆写 bug（已修）**：`[ -n "$WEIGHTS" ] && W=(--weights …)` 整组覆写 W 数组，静默吞掉刚追加的 `--unfinished-weight`——两发 r8 fit 的 unfinished 闸实际失效。修复后 UNFINISHED_WEIGHT 真生效（λ 双臂起，命令头实证）。此前的 fit 读数都带这个混杂。
5. **holdout 先手单边污染（已修）**：连号种子×奇偶先手使 seed mod 切分把留出撞在同侧；fit 显式传 splitmix64 hash 切分。base-v1-agr 的 holdout brier 0.1617 是污染读数、r8 的 0.0703 是 init 已背过同语料的泄漏读数——两者都不进任何对比。
6. **词表漂移三形态**（PITFALLS）：引擎卡表一变，冻结 onnx 必须对新词表重导（忘重导=对打全崩或闸拦截）。r5 标尺 aligned-20261222 已重导 20261230 词表（备份 .pre-l05fix.onnx.bak 在）。双宿主合并（4c8e8c57）后引擎卡表 +11 张，下一轮采样前所有将用的冻结 onnx 重导。本快照写就当晚，macOS 侧重演批次（45 提交，泰坦/磁力/冲锋/换牌修复＋缺卡与原生随从新卡批＋训练器严格准入）又并入卡表/词表夹具改动——重导规则不变，以下一轮采样时的最新词表为准。
7. **搜索尺子修复**（b1535ea4，12-29）：波内三缺陷（根 Visits 波末回传→第一波探索项恒 0、波末才展开→同叶重复到达、虚损失 Q 被 FPU 掩掉）修复并过线（league-search-invariants 断言重复展开=0）。**推论：历史轮（r5-r8）的 mcts 访问分布不得再进 policy 损失；终局胜负标签可用但来自弱对局。**
8. 引擎正确性批次（外审第二轮 P0-P2，均已收口，细节在 tracker 2.3）：卡池判定统一 Card.PoolMode 单入口、MCTS 对象生命周期审计（无缺陷零修复）、Runner/RecordedGame 双循环收敛 GameWalk、WorldSampler 隐藏信息泄漏修复、快照 phase 编号错位修正（3→2，纯诊断错位、训练无损）、重演缺卡 22 张补齐（卡表 985→1008）。

## 供分析的问题清单

1. r8 样本效应与 unfinished 闸效应的解耦实验设计（同语料/新语料 × 闸开关的 2×2？GPU 独占、fit 两臂串行的成本约束下怎么排）。
2. 绝对胜率低的主因排序：搜索放大不足（等第三把尺数字）？价值头对组合卡组终局读数失真（0.13-0.24 病灶）？观测特征缺失（对手时钟曲线 SOLOSTONE_OPP_CLOCK 已落码缺省关、验收 A/B 未跑）？知识注入不足？
3. 对抗轮下一项=终选温度（SOLOSTONE_PICK_TEMP 族）的设计建议：温度档位、判定线、与 λ05 基的对照口径（λ/根噪声两个先例数据点在 evidence/）。
4. 泛化探针（第二老师线）要不要进首测口径——现在对老师只有野猪术镜像一把尺。
5. 波大小权衡：单树 <8（外审建议）vs 现 --mcts-wave 32，等修后 A/B 数据再定。
6. 三把尺的分工口径：镜像判定线（对抗轮判定，不动）/首测（裸 policy 对 r5 参考）/搜索尺（立案）各自回答什么问题，哪些数字可进趋势结论。
7. 停机计数 1/3 下的排产预案：连续两格不过线即停机——终选温度格若失败，下一项排什么。

## 方法学与复现

管线（采样→fit→导出→首测/gate→判定）与各阶段闸门见 binding.md §2。A/B 协议=同模型两臂、配对种子+先手逐局交替、每臂 ≥600 局（10 片×60）、配对分歧+McNemar 精确 p、零平局零未完检查、行为证据用两臂逐局一致率排除 no-op；判读手法见 scripts/r8-judge-paired.py。

复现条件分两层：引擎/工具层任何宿主可复现（proofs、工具测试、模拟器、重演记录 `data/replay-records/` 已入库）；训练层需要 docker 容器组+GPU+`private/train-run/` 的权重/词表/样本（**不入库**，其他宿主拿不到），本目录 scripts/ 仅为形态与口径参考。

## 本目录文件索引

| 文件 | 是什么 | 活本（private/，不入库） |
|---|---|---|
| README.md | 本快照报告 | — |
| binding.md | autoloop 驱动器绑定口径：全绿定义、管线×闸门、判定线、排产路线、权限（宿主绝对路径已脱敏） | train-run/loop/autoloop-binding.md |
| evidence/*.txt | 六份判定证据文件，判定行在尾 | train-run/expert-lines/ |
| scripts/lib.sh sample.sh ab.sh | 采样/fit/A-B 基础设施 | train-run/loop/ |
| scripts/fit-base-v1.sh first-test.sh | fit 与首测发车脚本 | train-run/basesample/ |
| scripts/lambda.sh rootnoise.sh searchfix.sh | 三个 A/B 编排（配对对打口径的实例） | train-run/expert-lines/ |
| scripts/r8-judge-paired.py | 配对判读（seed+first 配对键、McNemar、OTK 探针） | train-run/expert-lines/ |
