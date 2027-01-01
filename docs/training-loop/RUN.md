# 训练与换座评估

[重构交接与 CPU 实测](REFACTOR.md)列出已知问题和待开发接口。[历史结果](README.md)仅供复盘。在仓库根目录执行 `./solo` 查看帮助。模拟、换座和矩阵对战自动使用挂载容器，产物放在 `private/`。不需要手动启动 resident 或拼接 DLL 路径。

## 回归耗时

`./solo check` 覆盖引擎、真实 SDK 构建检查和 Python 工具。工作树全量测试只编译一次快照，按容器 CPU 和可用内存自动选 1–4 个独立引擎进程。用 `SOLOSTONE_TEST_JOBS=1 ./solo check` 串行复核，手动范围 1–8。点名测试和 `--head` 保持串行。引擎单项超过 180 秒会报出名称并让分片失败。

已有 Linux 训练环境时用 `SOLOSTONE_TRAIN_PYTHON=docker:/src/private/train-venv/bin/python ./solo check`。这条路径只读挂载环境，构建检查只跑一次。自动容量达到 4 且选用多个引擎进程时，学习验证和其他工具测试在两个 Python 进程中与引擎并行。宿主解释器和其他路径仍分阶段执行。回归限制 Python 数值库线程，不改变训练任务。

终端打印日志路径、总墙钟时间、分片耗时和最慢项。打开 `private/logs/container/` 下对应日志，按 `proof START` 或 `tool START` 找开始记录，按同名的结果行查耗时和状态。并行时记录会交错，卡住时查没有结束记录的项目。各分片时间不能相加当作总耗时。

共享断言只注册一次，例如 `[GroupProof("card-TTN_726", "audit-tar")]`。单卡、专项或同时点名都执行一次。新增独立场景仍须独立断言。

## 训练一轮

测单卡批量、搜索波宽和训练批量用 `./solo gpu-batch private/gpu-01`，详见[实验步骤和判定](GPU-BATCH.md)。已有的 `bench` 固定使用 ONNX Runtime CPU，不能作为 CUDA 基线。

已有搜索样本时执行下面的命令。输出目录必须是新目录。

```bash
./solo train --samples private/train-run/clean --out private/run-01
```

默认使用 plan 四头和严格准入。可加 `--epochs 2` 做短跑。一次调用依次生成 corpus.json、model.pt、model.onnx、model.json、evaluation.json 和 parity.json。对拍覆盖固定随机批，并从冻结清单准入的训练与验证决定中等距抽取至多 2,048 条，排除盲测。检查 parity.json 的 `real files`、`real decisions`、`ok` 和最终退出码。失败时文件保留供排查。

训练环境按 `SOLOSTONE_TRAIN_PYTHON`、宿主的 `private/train-venv/bin/python` 或 `private/venv-train/Scripts/python.exe`、容器的 `/cache/venv-train-linux/bin/python` 依次选择。显式路径失效会直接报错。指定 `--device cuda` 可要求训练使用 GPU。模拟器使用独立的 ONNX 运行环境，检查其启动日志确认设备。

如果 `private/train-venv` 是在 Linux 容器内创建的，先执行 `export SOLOSTONE_TRAIN_PYTHON=docker:/src/private/train-venv/bin/python`。训练命令在挂载容器运行，路径不存在时直接失败。Mac 上的 `./solo check` 在没有显式配置时也会识别该目录中的 Linux 版 torch。

**采样要求** 同一版本的模拟器和训练器配套使用。可以同时传 `--samples-dir` 和 `--log-dir`。严格准入检查 `.ls5` 的搜索审计位，旧搜索记录若报 `search_unaudited`，用新模拟器重采，不能手填标记。任一座搜索拒答、回退、作废、故障或动作溢出都会隔离该局双方记录。多选搜索决定缺有效根值也会使记录被拒。冻结后核对准入量、先手和候选位置分布，不能用过滤前的局数估算训练量。

`inference rows` 统计同批完全相同的输入复用，不能据此推算 GPU 提速。评估报告中若出现 `constant_belief_position`，请对照 `always first accuracy`，先检查候选构造。已完的平局计半分，不中止 arena；胜率和符号检验的分母分开记，缺证的种子不出正式结论。失败目录仍保留。训练不要求脚本老师。示例中的镜像只用于排错。

冻结报告的 `unpaired first` 按分区、两座牌表和种子列出缺少的先手。采样前对同一批种子分别传 `--first 1` 和 `--first 2`，输出到不同目录。按准入后的报告检查缺口，不按输赢挑局。独立评估会核对检查点分区摘要，带信念头时还会重排有效候选，比较按原型还原后的预测与恒选首行基线。

模型的分档测试见 [K5 开发题库](K5-BANK.md#7-按能力分档复测)。自伤、亡语、斩杀和交换的逐目标比较见[动作专项与搜索对照](K5-BANK.md#动作专项与搜索对照)。

### 核对未见卡与搜索拒答

使用本地可信的同名前缀 `.pt` 和 `.onnx`，以及拟合时冻结的清单。只想检查 ONNX 并追踪题库时，省略 `--corpus` 和 `--meta`。输出用新目录。

```bash
prefix=private/run-01/model
run=$(mktemp -d private/exposure-XXXXXXXX)
./solo trainer exposure --model "$prefix" --corpus private/run-01/corpus.json \
  --meta data/league/wild-meta-2026-12.json --out "$run/exposure.json"
./solo sim --bank data/league/tactical-actions-dev.json --method model,search \
  --model "$prefix.onnx" --search-coverage "$run/exposure.json" --search-tie prior \
  --search-simulations 64 --search-wave 32 --out "$run/actions.json"
```

`exposure.json` 从 ONNX 的词表和 seen 取已见 ID。指定清单时校验检查点、切分与语料摘要，重新统计准入后的训练和验证决定，跳过盲测。四类行按出现次数计数，同卡在同一个决定里只计一次 decisions。原始牌表行也会产生暴露，不能当成出牌。验证集的 unseen_by_deck 按卡、决定核对双方起始牌表，缺任一牌表记 unknown。outside 只说明双方牌表都没有，不能由此认定生成来源。

`actions.json.search.json` 每题的 coverage 分开统计根和叶。仅限固定预算、严格牌池，换牌不统计。先匹配 ONNX 摘要，再对每个输入核对未见行数。by_card 统计含该卡的输入数，by_field 统计各输入列出现次数。词表外行单列，ID 列表受观察器截断限制。叶输入含缓存命中，不含直接终局或被剪枝的槽。不能把叶输入数当成模拟尝试数。

## 先测已有的两个模型

已有同词表的 ONNX 可以直接运行。只跑竞技场时，容器的 python3 标准库足够。把两个路径换成本机模型。每次使用新输出目录。

```bash
candidate=private/train-run/candidate.onnx
champion=private/train-run/champion.onnx
./solo arena --candidate "$candidate" --champion "$champion" --games 2 --seed 8100001 --sims 0 --out private/screen-neural
./solo arena --candidate "$candidate" --champion "$champion" --games 2 --seed 8100001 --sims 64 --wave 8 --out private/screen-search
```

两次各 60 局，检查 `result.json` 的 health 和 decks。先看是否存在回退和单副牌退化，再决定是否扩大样本。默认五副牌是已知对照组，不能证明未见卡组泛化。正式复测换独立种子和事先留出的牌表，用 `--decks` 传入引擎 `--list` 第二列的键，至少五个，覆盖不同原型。下例为默认池的完整复测。

```bash
./solo arena --candidate "$candidate" --champion "$champion" --games 20 --seed 8200001 --sims 64 --wave 8 --out private/confirm-search
./solo trainer review --run private/confirm-search
```

- 五副牌含镜像共 15 种对阵。每种 20 个独立种子，每个种子两局，交换模型，牌表位置和先手不变。种子之间先后手轮换。每个预算独立成表。
- 计划、两侧模型与模拟器 DLL 的 SHA-256 写在 `plan.json`。各对阵保留 TSV 和日志。缺局、异常、空白卡实际打出、运行中输入指纹变化都会阻止生成正式结果，已完的平局计半分。先确认使用同一次构建和词表，DLL 摘要不能代表所有依赖。
- 同种子双胜和双负做双侧精确符号检验，平分计入胜率。初始筛选建议为至少 300 对、五副牌、胜率 ≥53%、p < 0.05。任一牌表比基准低超过 10 个百分点或发现回退、作废模拟、内部故障时保留结果待复核。阈值未经正式模型校准。退出码 0 只表示完成，`eligible` 是复核建议，程序不会替换冠军。
- `--sims 0` 双方裸模型，正数双方同预算 MCTS。评测关闭根噪声、终选温度和 Gumbel。评测时切换噪声无法检验采样收益。测试探索策略要从同一权重分别采样、分别训练，然后在相同设置下对打。

### 从换座中断处恢复

沿用原命令的模型、牌表、种子、局数、搜索参数，追加 `--resume-from 旧目录` 并把 `--out` 指向旧目录之外的全新目录。只有双方矩阵和日志齐全、校验通过的对阵才复用。任一座缺失或损坏就重跑整个对阵，不改原目录。赛程、模型或模拟器摘要不一致时拒绝续跑。运行中检测到输入变化会留下 `invalid-inputs`，重判也拒绝该目录。

## 采样与复盘

下面用已对齐词表的模型跑一组镜像。每个实验使用独立的样本目录和种子范围。跨卡组时替换两副牌表，分别安排快攻、中速、控制和组合技对局。保留没参加训练的版本作泛化测试。只用镜像无法检验对手识别。

```bash
champion=private/train-run/champion.onnx
./solo sim --deck db69f7397791 --opponent db69f7397791 --seed 9100001 --games 100 \
    --policy mcts --model "$champion" --strict-pool --mcts-simulations 64 --mcts-wave 8 \
    --samples-dir private/train-run/clean
./solo sim --games 2 --seed 9200001 --policy mcts --model "$champion" --strict-pool --mcts-simulations 64 --mcts-wave 8 \
    --combo-budget 32 --log-dir private/combo-check
```

- 观察保留己方开局画像。计数区放得下完整牌表时，区域 8 按卡牌序号和张数编码，无抽牌顺序。缺原表的记录按可见信息估算画像。搜索只继承己方绑定，对方从公开证据和候选版本抽样。候选装不满会重抽，全部不可用仍作废。
- 对局日志的 `combo candidate` 给出同一抽样世界里获胜的动作顺序、尝试数和实际首步是否一致。预算按每次普通选择尝试的动作计，深度上限 8。只用它挑局复盘，随机效果、抽牌和暗区都可能改变结果。探测不改出牌也不写标签。
- 搜索汇总的 `turn+1/2/4` 是至少跨过相应全局回合数的完成模拟次数。竞技场 `depth.turn1/turn2/turn4` 是对应比例，`depth.steps` 为平均动作数。改变模拟预算或波次时一起看，额外回合会影响谁在行动。
- `refused_share` 是因未见卡而用 0.5 回传的次数占全部完成模拟的比例，双方合计。部分拒答仍需逐座查看原始日志，全部拒答或动作溢出会阻止晋级。裸模型遇到未见卡会回退，优先补全对局和牌表覆盖。

## 单独执行训练阶段

冷启动候选分区用 `data/league/deck-partition-candidate.json`。用 `python3 -I -B tools/league/deck_partition_audit.py --partition data/league/deck-partition-candidate.json` 核查主牌重印和跨区相似度。旧草案留给首轮复现。正式盲测前仍须核对实际对战清单和模型谱系。带家族分区的检查点使用 `evaluate --corpus`，不能直接用裸样本评估。

只放入核过搜索版本和生成来源的新样本。保留采样时的提交号、模型摘要、搜索参数与种子范围。内容锁能检测换文件，无法从旧样本反推出搜索版本或证明初始化模型从未见过留出局。首次建议冷启动。`freeze --partition <分区文件>` 先按牌表家族留出验证和盲测集，再按种子切；评估表只读验证家族，盲测家族的局不进表也不进基线胜率。传 `--init` 时，锁定训练会拒绝切分规则、切分版本或分区摘要不一致的检查点。

```bash
data=private/train-run/clean
lock=private/clean-v1.json
./solo trainer freeze --samples "$data" --out "$lock"
./solo trainer fit --corpus "$lock" --heads plan --select visits --value-lambda 1 --out private/candidate
# 搜索训练建议加 --also pooled：按访问分布选模之外再落一份按值校准（brier）挑轮的 <out>-pooled.{pt,onnx,json}
# ——两个指标的最佳轮不重合是常态（round-1 实测 visits 选 9、brier 选 2，brier 差 30%），第二份是白拿的。
./solo trainer evaluate --corpus "$lock" --models private/candidate.pt --out private/candidate.table.json
./solo trainer parity --model private/candidate --corpus "$lock" --out private/candidate.parity.json
```

对拍报告写入新文件。`--samples` 只适合单目录排错，不执行清单分区。引擎对拍另用 `--dump` 传模拟器的完整记录。空记录、缺少输出或画像、维度不符、非有限偏差都会失败。

`freeze` 预检数据并报告两侧可用的搜索决定数。多个来源一次写成 `--samples dirA dirB`。清单使用相对路径，跨机复制时保留清单和样本的相对位置。训练核对文件名、目录分组、文件内容、座位、切分与准入方式。默认严格准入拒收质量未知、未完、崩溃、实际打出空白卡、搜索回退或重演未对齐的局。检查 admission 拒收比例，避免整批旧数据意外退出训练。

`visits` 按搜索访问分布交叉熵选最低的 epoch，只统计至少两个合法动作且访问量非零的搜索决定。训练集或留出集没有这样的决定就停止。它不改变损失函数。普通动作一致率留给示范学习，Brier 留给价值校准。训练策略头且训练集有搜索标签时默认 visits，其余默认 pooled。指定 visits 后缺搜索信号直接报错。

### 训练目标和对照

看 `evaluation.json` 的 `policy → 模型名 → visits by exposure`。每组给出多选搜索决定数、模型交叉熵 `visit_ce` 与在该决定合法动作上均匀选择的 `uniform_ce`。越低越好。分母为零时两者为 null。先看全为已见卡的 `seen`，再单列带未见卡的 `unseen`。后者是离线预测，模拟器可能拒答。与开发题回退率、换座结果分别核对，见[主路径实测](FLOW-AUDIT.md)。

`--heads plan` 用价值、策略、对手原型信念和终局窗口四个头，默认窗口权重 0.25。窗口来自已结束轨迹，依次预测当前回合胜、到下一全局回合结束前负、两回合内胜、六回合内胜。包含当前回合，行动方按先手和奇偶估计。评估 JSON 的 `horizon` 按此顺序报告四个 Brier 分数和有效决定数。该辅助目标共享主干，搜索仍以价值头回传。以同一清单的 `--heads value+policy+belief` 为对照，另存前缀并换座对打。

`plan` 没有换牌头，策略按全留处理。有独立示范换牌时可用 `--heads value+policy+keep+belief+horizon`。同座记录有搜索标签时排除阶段 0 自选换牌，只有换牌的旧记录无法识别来源。训练侧没有监督换牌时省略该头。未启用路线头时跳过聚类。新版检查点含窗口层参数，旧版 .pt 不直接续训，使用新采样冷启动。旧 ONNX 可在词表匹配时作为对照。

## 对齐词表

通过模拟器导出当前词表，双方都从各自的可信检查点重导，使用新前缀。训练直接导出的 ONNX 使用样本词表。

```bash
./solo sim --dump-vocab private/arena-vocab
for name in candidate champion; do
    ./solo trainer export --model "private/$name.pt" --card-vocab private/arena-vocab-cards.txt --arch-vocab private/arena-vocab-archs.txt --out "private/$name-aligned" || exit 1
done
candidate=private/candidate-aligned.onnx
champion=private/champion-aligned.onnx
```

## 接口与迁移

- 旧的 `fit --samples`、`--extra` 和 `--unfinished-weight` 已退出训练入口。旧自动化必须迁移，不能直接重启。样本来源、`--seats`、`--holdout-frac` 和严格准入归 `freeze`。原始样本的独立评估继续用 `evaluate --samples`。
- `train/corpus.py` 负责数据校验与切分，`train/selection.py` 的 Metric 定义依赖的训练头、读数和优化方向，`train/fitting.py` 消费它们完成训练。
- `arena_rules.assess(schedule, results)` 只接收赛程和结果读取函数。接入新模拟器时实现 `Results` 调用约定。现有 `matrix_runner.Simulator` 负责发车，`Records` 只读落盘证据。修改判定规则后执行 `review --run`，输出新结论，保留原报告。

## 退出主流程的步骤

| 旧步骤 | 处理 |
|---|---|
| 严格准入后再给未完局降权 | 已无对应样本，省略该参数 |
| 每项实验复制一套发车、收表、判定脚本 | 统一用 arena，旧实验只保留结果 |
| 单老师镜像、裸模型对带搜索对手 | 作为专项诊断，退出晋级判定 |
| agreement 选择搜索模型、持平即晋级 | 分别由 visits 和独立换座对战取代 |
| 根噪声、温度、混合价值、空费降权 | 留给单变量实验，不自动进入基础配方 |
| 采样、引擎重演、词表对齐、ONNX 一致性检查 | 保留，各自验证不同问题 |

### 换牌表前先看覆盖

同一条 `trainer exposure` 命令同时给出原始冻结清单和环境统计后，带家族分区的报告会增加 `deck_gaps`。先核对训练、验证各自的 `matched` 和 `unmatched`。没有 deck_id 的版本按模拟器的卡组代码指纹匹配。只统计匹配到的主牌表，按卡 ID 去重，不含备牌、英雄和衍生牌。

- `model` 对照模型实际见过的 ID。`training_lists` 对照所有匹配的训练主牌表并集，不代表模型已学会这些卡。
- `complete` 是无缺口的牌表数，`median_missing` 是每副缺少的 ID 数的中位数，`distinct_missing` 是整个分区缺少的不同 ID 数。盲测不出表。
- 以现行候选分区和 2026-12 环境统计为例，130 副训练主牌表合计 590 个 ID。77 副验证主牌表中仅 18 副完全落在这个并集内，缺口中位数 4，共缺 52 个 ID。其他训练来源可能补足部分缺口。是否能正确操作还要对照新对阵、同机制新卡和换座胜率。

### CPU 机制与回采对照

先用同一份严格准入语料分别跑原模型、共享特征、共享特征加遮蔽。下面的 `initial` 是已有的开发样本目录，`work` 是新的输出根目录。

```bash
partition=data/league/deck-partition-candidate.json
fit_cpu() {
  ./solo train --partition "$partition" --size S --epochs 3 --batch 128 \
    --seed 9931000 --device cpu --no-tf32 "$@"
}
fit_cpu --samples "$initial" --out "$work/base"
fit_cpu --samples "$initial" --out "$work/shared" --card-features
fit_cpu --samples "$initial" --out "$work/masked" --card-features --card-mask 0.35
```

共享分支把卡表的类型、基础费用和身材、独立关键词、可完整匹配的简单效果投影到身份向量空间。目标和时限随效果模板区分，复杂脚本留作未知，当前身材与动态费用仍取引擎观察。每轮按对局种子和卡索引遮蔽身份残差，状态与动作同步。检查点保存来源和特征矩阵摘要，续训继承特征投影，遮蔽概率仍由本轮参数指定。ONNX 导出时融合查表，保留原有 unseen 输出。未见卡的离线得分只供诊断。

`SOLOSTONE_SEARCH_SAFETY=1 ./solo sim ...` 对按模拟次数运行的 MCTS 开启公开伤害检查，默认关。没有搜索结果时优先可见斩杀、能存活的交换和敌方目标。没有攻击机会时优先打出无需目标的随从，再考虑结束回合。拒答后若有直接斩杀，或原动作有明显致死自伤，允许改选。覆盖一律计回退，保留原始访问，训练目标清零。随机效果、伤害转移、复杂免死与反击不在此规则保证范围。按时间搜题、裸模型不经过该入口。

回采全部隔离时先查模型暴露和逐局拒答。带分区和环境统计的 `trainer exposure` 报告里，`sampling_pool` 按职业列出已覆盖的训练牌表、训练主牌缺口、是否另有未进入训练的版本。`all_lists_covered_by_train` 只说明有完整卡表的版本全部属于训练且主牌均已见，不包括衍生牌和近似清单。只在训练家族里补采，重训首轮，换新种子重新采样。示例中的 `parent` 指向通过对拍的首轮模型前缀，`extra` 是已有补采目录。下面两组各四局，前一组按种子哈希进训练，后一组进验证。两次模拟仅用于小规模流程复测。每次使用新的输出目录。

```bash
fit_cpu --samples "$initial" "$extra" --out "$work/parent" --card-features --card-mask 0.35 || exit 1
parent="$work/parent/model"
collect_mirror() {
  SOLOSTONE_ORT_DEVICE=cpu SOLOSTONE_GPU=0 SOLOSTONE_SEARCH_SAFETY=1 ./solo sim \
    --deck 336854631692 --opponent 336854631692 --seed "$1" --games 4 --strict-pool \
    --policy mcts --mcts-simulations 2 --mcts-wave 2 --model "$parent.onnx" \
    --samples-dir "$work/fresh" --log-dir "$work/games"
}
collect_mirror 9982005 &&
collect_mirror 9982050 &&
fit_cpu --init "$parent.pt" --samples "$work/fresh" --card-mask 0.35 --out "$work/new" &&
fit_cpu --init "$parent.pt" --samples "$initial" "$extra" "$work/fresh" --card-mask 0.35 --out "$work/mixed"
```

新样本单独冻结后，训练和验证两边都要有合格搜索目标。任何一边为空，停止这次续训。新旧混合前排除重复局，比较时对三个检查点使用同一份未参与训练的固定语料。流程跑通不代表棋力提升。
