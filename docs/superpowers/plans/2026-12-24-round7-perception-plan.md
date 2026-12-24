# round-7 感知增强实施计划（2026-12-24）

> **执行方式**：按任务逐个执行，推荐 superpowers:subagent-driven-development 或 executing-plans；
> 步骤用 checkbox（`- [ ]`）跟踪。前置：round-6 链收口（采样→影子 fit→fit→A/B）之后才动训练侧；
> P0 三件不依赖新采样数据，round-6 收口的等待期就可以做。

**目标**：让网络感知「时机」（哪一回合危险、迟一回合打会怎样）、「卡 × 对阵」（哪张卡在对阵里值钱）、
以及对未见卡组的容错（belief 熵门控 + 身份 dropout）。全部改动走「搜索当真值、网络做蒸馏」的既定路线。

**架构**：样本侧新记 `search_value`（搜索根值，C# 已算好只差写入）→ 危险软标签与树内值蒸馏都从它派生；
fit 侧加关键度加权（visits 熵）；模型侧最后才加头（关键卡头 v2.1）。C# 侧只动采样写入与抽世界门控两处。

**技术栈**：Python 3.11 + torch/onnx（训练 venv）、C# .NET 10.0.402（sim/league）、样本格式 solostone-samples/4 不升级
（新字段走 `roll_*` 的可选字段模式）。

**规格来源**：本计划即规格（2026-12-24 会话定稿的感知增强设计：危险软蒸馏、关键度加权、树内值蒸馏、
卡 × 对阵归因、关键卡辅助头、belief 熵门控、identity dropout 实证）。

## 全局约束

- 样本格式 **solostone-samples/4 不升级**：新字段全部走可选字段模式（`roll_*` 样板，`samples.py:148-152`），
  旧文件读出来是缺省值；`.ls4` 已写文件不改。
- 训练侧只动 `tools/league/train/` 与 `tools/league/`，引擎（`engine/`）本计划零改动；sim 侧只动
  `sim/league/MctsPolicy.cs`、`Program.cs`（写入）、抽世界采样点。
- 构建与测试在容器：`bash tools/league/rc.sh '<command>'`；Python 工具测试
  `python -I -B -m unittest discover -s tests/league-tools -p "test_*.py"`（现 320 OK，基线不减）。
- 模型语义变动的闸门：parity（`tools/train_league.py parity`）+ ab 镜像线不红（`private/train-run/loop/ab.sh`）。
- 每件一 commit，格式 `<type>: <change>; <change>`；数字由 `numbers.py --gauge` 出，不手抄。
- 判定线沿用自训练循环锚：A/B ≥55%、ECE <0.05（memory: self-training-loop，2026-12-23 锚）。

---

# 0. 总览与顺序

| # | 任务 | 改哪侧 | 依赖 | 批次 |
|---|---|---|---|---|
| 1 | 卡 × 对阵归因脚本（离线，纯读样本） | Python 工具 | 无 | **P0**（等待期可做） |
| 2 | 关键度加权（visits 熵 → fit 样本权重） | Python 训练侧 | 无（吃现有 visits） | **P0** |
| 3 | identity dropout 0.1 实证（A/B） | 无代码（跑实验） | round-6 样本 | **P0**（round-6 fit 落地后） |
| 4 | `search_value` 入样本（C# 写入 + Python 读） | C# sim + Python | 无 | **P1（优先级上调，见任务 5 的实测备注）**（round-7 采样前必须落） |
| 5 | 危险软蒸馏（lose_soon 标签掺 Δsearch_value） | Python 训练侧 | 任务 4 的数据 | **P1** |
| 6 | belief 熵门控（抽世界采样用模型 belief） | C# sim | 无 | **P1**（与 4 同批，文件相邻） |
| 7 | 树内值蒸馏（value 辅助目标 = search_value） | Python 训练侧 | 任务 4 的数据 | **P2** |
| 8 | 关键卡辅助头（v2.1 头集） | Python 训练侧 + ONNX | 任务 1 的归因表验证 | **P2**（最后） |
| 9 | 权重 EMA（留出评估与导出走 EMA 权重） | Python 训练侧 | 无 | **必做批**（调研 §2 病灶②直接对症，round-6 推迟的 rider 回排） |
| 10 | policy 标签平滑（visits 掺 ε·均匀） | Python 训练侧 | 无 | **必做批**（病灶①快赢） |
| 11 | fp16 采样隔离实验（fp32 vs fp16 各 60 局比金丝雀） | 无代码 | round-6 模型 | **必做批、先做**（病灶④，定 round-7 采样精度） |
| 12 | 树内均值成对排序损失（RankNet 式） | Python 训练侧 + 样本侧 | 任务 4 的数据 | **影子批**（病灶①最大潜在收益，与 1c 优势加权二选一） |

⑨-⑫ 的细节与验证闸在调研文档 `docs/superpowers/specs/2026-12-24-round7-optimization-research.md`
第 2 节；⑨-⑫ 与任务 1-8 的写侧不重叠时可并行，训练侧（⑨⑩⑫）串行。

依赖线：4 是 5、7 的数据前提；1 是 8 的标签源与验证器；2、3、6 与谁都独立。
批内可并行的只有「读侧/独立文件」的组合，写侧串行（AGENTS.md 派工规则）。

---

# 1. 任务 1：卡 × 对阵归因脚本 `tools/league/attribution.py`

现状：样本库（`private/train-run/selfplay/round*/games-*.ls4`）有海量真实轨迹，但「哪张卡在对阵 Z 里值钱」
只有 e8 侧手工分析（奇迹贼超展开/恩佐斯贼洗牌那批）没有常备工具。本任务把它脚本化，产物同时是任务 8 的
标签源与验证器。

**Files:**
- Create: `tools/league/attribution.py`
- Test: `tests/league-tools/test_attribution.py`

**Interfaces:**
- Consumes: `tools/league/train/samples.py` 的 `S.Samples`（字段：`visits` 变长 int32、`outcome`、
  `theirs/counts/actions`、`roll_k`；逐局决策有序）。
- Produces: 两个子命令的 TSV/JSON 输出，任务 8 与诊断直接读：
  - `python -I -B tools/league/attribution.py card --samples <目录...> --turn 6 --out <tsv>`
    → 列：`own_arch, opp_arch, card_id, n_with, n_without, win_with, win_without, delta`
    （`delta` = win_with − win_without；条件 = 前 `--turn` 回合内该卡被打出）。
  - `python -I -B tools/league/attribution.py route --samples <目录...> --out <json>`
    → 按 route 归属分组（`route_class` 字段），每条路线内逐卡出场率与胜率差。

- [ ] **Step 1: 写失败测试**——fixture 走 `tools/league/train/fixture.py` 的造样机（工具测试现用它），
  造 2 个原型 × 2 张卡 × 有/无打出的小样本表，断言 `delta` 列的算术（win_with=0.8, win_without=0.4 → delta=0.4）
  和 `n_with + n_without = 总局数`。
- [ ] **Step 2: 跑测试确认红**：`python -I -B -m unittest tests.league-tools.test_attribution -v`
  （预期 ImportError）。注意 unittest discover 用 `-s tests/league-tools`；直接跑单文件用模块路径 `tests.league_tools`?
  ——以现有工具测试的跑法为准（照抄 tests/league-tools 里任一测试的运行方式）。
- [ ] **Step 3: 实现**。核心逻辑纯函数化便于测试：
  ```python
  def card_delta(games) -> list[dict]:
      # 逐局：own/opp 原型从 deck 行读（belief_row/theirs，与 diagnostics.py 的读法一致——先读它再写）；
      # 「前 turn 回合内打出」= 该局自己座位的动作行里首次出现该卡的决定序号 ≤ turn；
      # 胜负 = outcome()。返回逐 (own, opp, card) 的 (n_with, win_with, n_without, win_without)。
  ```
  route 子命令：`route_class` 已在样本里（`batches.py:85` 字段清单），逐 (route, card) 聚合同样的条件计数。
  输出文件写 `private/analysis/`（不 committed），打印表头到 stdout。
- [ ] **Step 4: 测试转绿** + 全量 `python -I -B -m unittest discover -s tests/league-tools -p "test_*.py"` 320 不减。
- [ ] **Step 5: 对 round-5 样本跑一次真实读数**（树模式容器，样本在 `private/`），人眼核对一个已知结论：
  野猪术对局里循环组件的 delta 应显著为正（e8 手工分析的对账）。
- [ ] **Step 6: Commit** `feat: 卡×对阵归因工具 attribution.py（card/route 两个子命令，条件胜率差）`

---

# 2. 任务 2：关键度加权（visits 熵 → fit 样本权重）

现状：`batches.py:318` `sample_weights(s, weight, dump)` 已有权重钩子（现在只做未实现残差的降权，
`cli.py:167` 调）；每个决策的根访问分布 `visits`（变长 int32）已在样本里——关键度不用新数据。

设计：关键度 `crit_d = 1 − H(visits_d)/log(len(visits_d))`（归一化熵的补，0=均匀、1=全部压一个动作）；
权重 `w_d = 1 + α·crit_d`，再整批归一到均值 1。α 缺省 1.0，fit 记录。与现有 `sample_weights`
（残差降权）**相乘**合成，两条语义都不丢。

**Files:**
- Modify: `tools/league/train/batches.py`（`sample_weights` 或并列新函数）
- Modify: `tools/league/train/cli.py`（新旗标 `--criticality-weight ALPHA`，缺省 0=关）
- Test: `tests/league-tools/test_criticality_weight.py`

- [ ] **Step 1: 失败测试**：构造 3 决策小样本（visits 分别 [1,1,1,1]、[10,0,0,0]、[6,2,1,1]），
  断言 crit 序列 ≈ [0, 1, ~0.19]（log2 归一；实现选定一种对数底后在测试里写死同一底），
  α=1 时权重序 = crit 序，均值归一后 mean≈1；α=0 时权重全 1（关）。
- [ ] **Step 2: 跑红**（同任务 1 的跑法）。
- [ ] **Step 3: 实现**：`batches.py` 加 `criticality_weights(s, alpha) -> np.ndarray [D]`；
  `cli.py` 旗标与 `sample_weights` 结果相乘（`cli.py:167` 附近），fit_record 记 `criticality_alpha`。
  visits 空决策（缓存来源可能没有）crit=0。熵公式只在「访问和 >0」的决策上算。
- [ ] **Step 4: 测试转绿** + 全量工具测试不减。
- [ ] **Step 5: 影子 fit 一轮**（round-6 样本，α=1 vs α=0 各一次，树模式）：held-out Brier 不劣化
  （±0.002 内）、agreement 变化记录进报告。劣化就 α 减半再试，仍劣化则该任务降级为「只记录 crit 列不参与损失」。
- [ ] **Step 6: Commit** `feat: fit 关键度加权——visits 熵补做逐决策权重，--criticality-weight 缺省关`

---

# 3. 任务 3：identity dropout 0.1 实证（无代码，跑实验）

现状：`--identity-dropout` 旗标已有（`cli.py:188-190`），缺省 0 关着；设计动机在 `model.py:34-37`
（逼 value 从局面出值、拆对阵先验捷径）——这正是未见卡组容错的训练侧手段，但从未实证过。

- [ ] **Step 1: round-6 样本上双臂 fit**（树模式，同种子同超参，只差 `--identity-dropout 0.1`），
  两臂各记 held-out Brier/agreement + **去身份消融读数**（evaluation 里已有的 drop_identity 消融，
  「去掉身份的 Brier」——0.1 臂的这个数应显著更小）。
- [ ] **Step 2: 两臂 ab 镜像对打**（`private/train-run/loop/ab.sh` 改两臂模型路径跑一次）：
  胜率差在种子噪声内（±3.4% 参考 round-6 fp16 线）即视为不伤镜像。
- [ ] **Step 3: 判定**：消融读数改善 ≥0.01 且镜像不红 → round-7 fit 采 0.1 缺省；否则记录数据、维持 0。
  结果（含数字）写 tracker 2.1 一行。
- [ ] **Step 4: Commit**（若有结论变更）`docs: identity dropout 0.1 实证结果入 tracker`

---

# 4. 任务 4：`search_value` 入样本（P1 的数据前提）

现状：`MctsPolicy.cs:63` `LastValue`（= `search.RootValue`，`:287`）与 `:66` `LastMeanValues`（逐动作均值）
**搜索后已经有了**，但 `Program.cs` 的样本写入（`:390-424`，按 metadata outputs 逐名写）只写模型输出，
搜索值没进 `.ls4`。本任务补写入 + Python 读取，任务 5、7 都吃它。

**Files:**
- Modify: `sim/league/Program.cs`（样本写入处，`:390` 注释块附近的 record 组装）
- Modify: `tools/league/train/samples.py`（读取端可选字段）
- Test: `tests/league-tools/test_samples_search_value.py`

**Interfaces:**
- Produces: 样本字段 `search_value: np.ndarray [D] float32`，NaN = 该决策没跑搜索（缓存来源、greedy/随机
  策略）。格式 **solostone-samples/4 不变**——走 `roll_*` 的可选字段模式（`samples.py:102` dtype 尾部追加 +
  旧文件读缺省 NaN 的装载分支，`:147-152` 的字段文档照格式补）。

- [ ] **Step 1: Python 读端失败测试**：fixture 造样机加 `search_value` 写入路径，断言：新样本读出逐决策值；
  用旧造样参数（不写该字段）读出全 NaN；`fixture.py` 的造样入口签名不改（其他测试不受扰）。
- [ ] **Step 2: 跑红**。
- [ ] **Step 3: 实现读端**：`samples.py` dtype/装载/文档三处（对齐 `roll_*` 的写法），`S.Samples` 加字段。
- [ ] **Step 4: C# 写入**：`Program.cs` 采样路径（MctsPolicy 在用的那条）record 加
  `record["search_value"] = policy.LastValue`（NaN 照 float.NaN 写，写入器对 NaN 用缺省标记——
  先读 `Program.cs:390` 注释块确认写入器对可选字段的约定再动手）；非搜索策略不写该键。
- [ ] **Step 5: 两端对拍**：容器里跑一次 20 局小采样（`dotnet run --project sim/league` 带 MctsPolicy），
  Python 读回逐决策比对非 NaN 且 ∈[0,1]；greedy 跑一次确认全 NaN。
- [ ] **Step 6: proofs 不涉引擎，跑工具测试全量；Commit**
  `feat: 样本记搜索根值 search_value（MctsPolicy.LastValue 入 .ls4，可选字段，格式 4 不变）`

---

# 5. 任务 5：危险软蒸馏（lose_soon 标签掺 Δsearch_value）

现状：`lose_soon` 标签 = `roll_threat/roll_k`（`batches.py:61-62`），二值、每局只有一个自然死亡时刻，
是七个头里 Brier 最差的（0.33）。搜索根值落盘后，「本回合 value 相比上一回合的跌幅」逐决策可算，
标签密度多两个量级。

设计：`Δ_d = clamp(prev_own_value_d − value_d, 0, 1)`（同一局同一座位的上一个带搜索值的决策；
没有前驱或任一侧 NaN → 退回纯 roll 标签）。混合标签
`lose_soon_target = (1−β)·roll_threat/roll_k + β·Δ_d`，β=0.3 起步（fit_record 记 `danger_beta`）。
`win_now` 不动（它学的是自己的终结，语义没这个问题）。

**Files:**
- Modify: `tools/league/train/batches.py`（`:61-62` 标签构造处 + `_terminal_loss` 掩码逻辑核对）
- Modify: `tools/league/train/cli.py`（`--danger-beta`，缺省 0=旧行为）
- Test: `tests/league-tools/test_danger_beta.py`

- [ ] **Step 1: 失败测试**：fixture 造 4 决策一局（search_value = [0.7, 0.7, 0.4, 0.3]，同座位），
  β=0.3、roll 标签全 0 时断言逐决策 lose_soon = [0, 0, 0.09, 0.03]；第二决策无前驱差
  （第一个是座内首个 → 用自身 old 标签）；NaN 一侧退回旧标签；β=0 全等旧标签。
- [ ] **Step 2: 跑红**。
- [ ] **Step 3: 实现**：`batches.py` 标签段加座内前驱回看（决策已按局有序，S.Samples 有局边界——
  读 `samples.py` 的局索引字段确认取法再写）；掩码：只有 `has_roll` 或 Δ 可用的决策进损失。
- [ ] **Step 4: 转绿** + 全量工具测试。
- [ ] **Step 5: 影子 fit**（round-6 样本，β=0.3 vs 0）：lose_soon held-out Brier 应降
  （闸：≥0.02 改善才进 round-7 缺省；不达就 β=0.15 再试一次，仍不达记录数据维持 0）。
- [ ] **Step 6: Commit** `feat: lose_soon 危险软蒸馏——座内 Δsearch_value 掺标签，--danger-beta 缺省关`

**实测备注（2026-12-24，round-6 fit 观测）：round-6 样本没有前推标签**——round-6 采样未跑
RolloutLabeler（sample.log 零提及），fit 里 win_now/lose_soon 损失恒 0.0000，两个危险头本轮靠 `--init`
冻结在 round-5 状态。三个后果：① 本任务的「退回纯 roll 标签」回退路在 round-6 数据上是**空集**——
掩码后危险头无任何决策可训，`--danger-beta` 的影子 fit 双臂在 round-6 样本上无效，
**影子验证要等 round-7 采样（带 search_value 或恢复前推标签）**；② round-6 的 A/B 判定里
win_now/lose_soon 的读数只是 round-5 权重的余温，不判这轮的优劣；③ 任务④ search_value 因此从
「蒸馏增强」升格为「危险头唯一的新信号源」，round-7 采样前必须落（总览表已同步上调）。
若 round-7 想同时恢复前推标签，采样命令带 `--rollout-every`（round-0 实证 1040 档 0.44× 开销）即可，
两条标签源并存后本任务的混合公式两边都有货。

现状：`EvaluatorResult.Belief` 已导出（`Evaluator.cs:31`），但注释自己说「没有信念头时抽世界的采样器
自己退占比」——即搜索侧的对手世界采样目前**只用占比先验**，模型 belief 从未被搜索消费；
观测里的第五格贝叶斯后验（`Observation.cs:254-284`、`Archetypes.cs:335`）是另一条启发式线。
门控目标：belief 可识别（熵低）→ 对手世界按 belief 集中采样（搜索更准）；belief 高熵（未见/难识别对手）
→ 温度升高向占比先验回退（容错）。

**Files:**
- Modify: `sim/league/` 抽世界采样点（从 `Evaluator.cs:31` 的注释锚 grep「抽世界」定位，预计 Search.cs 或
  WorldRules 侧；动手前先读该文件顶部文档确认世界采样入口签名）
- Test: 采样冒烟 + ab 快照线（sim 侧无单测框架，闸门走对局）

设计（写死参数，不引入新配置面）：
- `H = −Σ p·ln p`（belief 非零候选上）；`H* = ln(非零候选数)`；
- 采样分布 = `softmax((ln belief + λ·(1 − H/H*))·1)` 的近似实现：直接
  `p' ∝ belief^(γ)`，`γ = 1 + (1 − H/H*)`（熵越低越尖，均匀时 γ=1 即占比原样）。
- belief 头缺失（`HasBelief == false`）路径完全不变（现状即占比）。

- [ ] **Step 1: 读入口**：定位抽世界代码，确认候选架构列表与 belief 候选行一一对应
  （`Observation.MaxCandidates=8`， belief 是 8 维非候选即 0——对不齐就按非零项索引映射）。
- [ ] **Step 2: 实现 γ 幂采样**（约 10 行），`HasBelief==false` 早退。
- [ ] **Step 3: 冒烟**：`rc.sh` 里 20 局 Boarlock 镜像（neural vs line-boarlock）无 stall/无 fault 新种；
  诊断里抽世界的对手分布打印前后对比各一次（确认 γ 生效：可识别对局分布变尖）。
- [ ] **Step 4: ab 快照线不红**（`ab.sh` 现行钉快照跑一轮）。
- [ ] **Step 5: Commit** `feat: 抽世界采样按 belief 熵门控——可识别变尖、高熵退占比（γ 幂）`

---

# 7. 任务 7：树内值蒸馏（value 辅助目标 = search_value）

现状：value 头只对终局 outcome 学（round-6 起 two-hot CE）；相邻回合的 value 差被终局方差淹没。
搜索根值落盘后（任务 4），树内值就是去噪过的中间目标——把长程因果（第 3 回合留牌 → 第 8 回合 combo）
写进 value 头的通道。

设计：fit 损失加辅助项 `L_aux = MSE(value_pred, search_value)`，掩码 = search_value 非 NaN，
权重 `--tree-value-weight` 缺省 0.2（fit_record 记）；主 CE 不动。one-hot 标签与树内标签可能冲突
（搜索值是策略值不是真值）——权重压在 0.2 就是为此；闸门看 Brier 不劣化。

**Files:**
- Modify: `tools/league/train/batches.py`（损失表 `:442` 附近加 aux 项；`loss_mode` 打开时才回
  value_logits 的路径不受影响——aux 读的是期望输出）
- Modify: `tools/league/train/cli.py`（`--tree-value-weight`）
- Test: `tests/league-tools/test_tree_value_aux.py`

- [ ] **Step 1: 失败测试**：fixture 小样本（一半决策有 search_value）断言：权重 0 时损失与基线逐位一致；
  权重 0.2 时损失 = 基线 + 0.2·MSE（手算一个可解析的例子，比如 value_pred 与 search_value 都是常数）；
  全 NaN 样本该 aux 项恰为 0。
- [ ] **Step 2: 跑红**。
- [ ] **Step 3: 实现**（batches 损失表加一项，掩码求均值复用 `_masked_mean`，`:357-363` 的写法）。
  掩码双重门控（§9.1 护栏 1、2）：`search_value` 非 NaN **且** `roll_k ≥ 8` 且 所属原型校准达标
  （逐原型 ECE ≤ 0.08 的原型集合，fit 开跑时算一次并记进 fit_record；首版实现允许「先只做 roll_k 门，
  校准门第二影子轮补」——两道门在 fit_record 里分开记命中数，避免一次做两道门时无法归因）。
- [ ] **Step 4: 转绿** + 全量。
- [ ] **Step 5: 影子 fit**（round-6 样本，0.2 vs 0）：held-out Brier 不劣化（±0.002）且
  **相邻决策 value 曲线的平滑度**（诊断新读数：同局座内 value 一阶差分的均值）应降。
  劣化 → 权重 0.1；再劣化 → 记录维持 0。
- [ ] **Step 6: Commit** `feat: value 树内值蒸馏——search_value 作 MSE 辅助目标，--tree-value-weight 缺省 0.2`

---

# 8. 任务 8：关键卡辅助头（v2.1 头集）

现状：七个头（`heads.py:16-35` HEAD_TABLE，v2 全集）没有逐卡读数；keep 头只在换牌决定上读手牌 10 行。
本任务加第 8 个头 `keycard`：对状态行逐行出一个「我方胜线关键度」分，让「对阵 Y 手里握着 X」直接读成高
value 关联——一卡致胜对局的感知头。

**Files:**
- Modify: `tools/league/train/heads.py`（HEAD_TABLE 加 `v21` 头集 = v2 + keycard；v2 原样保留）
- Modify: `tools/league/train/model.py`（`self.keycard = nn.Linear(dim, 1)`，读主干状态行 `h` [批,171,dim]
  → [批,171]；forward 与导出只在新头集激活时带它；对照 `:286-289` belief 的写法）
- Modify: `tools/league/train/batches.py`（标签构造 + `_keycard_loss`）
- Test: `tests/league-tools/test_keycard_head.py`

**标签（不用人标、不用归因表直接当标签——归因表是任务 1 的验证器）**：
逐决策、自己手牌 10 行（keep 头读的同一行段）：行上卡的 id 在**本局后续**自己的动作行里出现过 →
正例，软标签 = 该局 outcome（赢了 1、输了 0.3）；未再出现 → 0。掩码 = 手牌行 valid。
（「后续动作行含该 id」的跨决策回看与任务 5 的座内回看共用同一段局边界代码。）

**Interfaces:**
- Consumes: 任务 5 引入的座内决策回看辅助；任务 1 的归因 TSV（只做对账，不进训练）。
- Produces: ONNX 输出 `keycard` float [批,171]（`OUTPUTS` 追加，metadata `outputs` 随头集变）；
  C# 侧**零改动**——Evaluator 按名取（`Evaluator.cs:89` 常量表），缺名即 `Has()==false`，
  v2 头集检查点与现行 C# 完全不受扰。

- [ ] **Step 1: 失败测试**：fixture 造 1 局 3 决策（手牌行 id=5 在第 3 决策被打出，outcome=1）：
  断言第 1、2 决策的 id=5 行标签=1、第 3 决策=0.3?（不——第 3 决策打出后行上已不在手牌；断言其手牌行
  全 0）；v21 头集导出的 outputs 列表含 keycard、v2 头集不含；`--heads v2` 装载 v21 检查点不炸
  （张量齐全是模型既定行为，`model.py` 头集文档）。
- [ ] **Step 2: 跑红**。
- [ ] **Step 3: 实现**：heads/model/batches 三处；损失 = BCEWithLogits（行掩码均值）。
- [ ] **Step 4: 转绿** + 全量；**parity**：v21 导出 ONNX 与 .pt 推理对拍（新输出名比对逐位）。
- [ ] **Step 5: 影子 fit + 对账**：round-6 样本 fit v21；对任务 1 的归因表取 top-10 delta 卡 × 对阵，
  比对 keycard 头在这些局的行分——方向一致率作诊断读数（不设硬闸，首版只记录）。
- [ ] **Step 6: Commit** `feat: keycard 逐卡关键度头（v2.1 头集，行级 BCE，「后续打出」软标签）`

---

# 9. 批次与闸门汇总

| 批次 | 任务 | 进入条件 | 出口闸门 |
|---|---|---|---|
| P0（round-6 收口等待期） | 1、2、3 | 无 | 工具测试 320 不减；影子 fit Brier ±0.002；消融读数入 tracker |
| P1（round-7 采样前） | 4、6 | round-6 收口 | 工具测试；采样冒烟无 fault 新种；ab 快照线不红 |
| P1（round-7 fit 前） | 5 | 4 的数据落盘 | 影子 fit lose_soon Brier 改善 ≥0.02 |
| P2（round-7 fit 内） | 7、8 | 5 过闸 | 影子 fit Brier 不劣化 + 平滑度读数；parity 逐位；对账首版记录 |

round-7 全量 fit 的验收沿用现行链（ab.sh 镜像 + hsmonk 逐原型主锚 + ECE<0.05），
另加两条新读数（不设闸，先记录）：lose_soon Brier 分对阵明细、keycard-归因方向一致率。

## 9.1 信号三角定位（护栏的总原则）

蒸馏类信号（visits 关键度、search_value、keycard 头）全部是**模型的产物**，只在搜索诚实的地方可信；
搜索恰在最难的线上最不诚实（超展开、深回合计）。三个来源只有两个独立：

| 来源 | 独立性 | 用途 |
|---|---|---|
| 真实对局结果（任务 1 归因） | 不经过模型 | **主锚**；蒸馏信号逐对阵与它对账 |
| 老师线金丝雀（line-boarlock + 钉快照） | 脚本化不漂移 | 固定探针局 |
| 搜索（visits、search_value） | 模型产物 | 对账过的对阵才可用 |

由此四条硬护栏，散布在任务 5/7/8 与本节：

1. **方差门控**（任务 7）：search_value 只在 `roll_k ≥ 8` 的决策上进蒸馏掩码；
2. **逐原型校准闸**（任务 7/8）：value ECE 按原型分开算（hsmonk 表接），任一原型 ECE > 0.08
   → 该原型的决策不进蒸馏掩码；pooled 指标降级为参考读数；
3. **对账硬闸**（任务 2/8）：search 派生与任务 1 结果派生归因的方向一致率 < 0.6 的对阵，
   该对阵不进关键度加权与 keycard 标签；
4. **线覆盖率监测**（见 11）：route 访问份额逐轮统计，塌方即警报。

## 9.2 「能用」三能力验收（负责人 2026-12-24 定）

负责人对「至少能用」的定义是三条能力；各配落地任务与数字化验收闸，全过才算可用：

| 能力 | 现状 | 落地 | 验收闸 |
|---|---|---|---|
| 感知重要回合（时机） | win_now/lose_soon 两轮零数据（损失恒 0.0000，权重靠 --init 冻结） | 采样恢复 rollout 标签（`--rollout-every 1040`，round-0 实测开销 0.44×）+ 任务⑤危险软蒸馏 | 留出 lose_soon Brier 有值且 <0.15；20 个金丝雀探针局面（§11）上危险回合读数显著抬升（阈值首轮跑完定） |
| 读对手手牌 | belief 头自博弈留出 top-1 0.974——训练读数强，但搜索抽世界没用它 | 任务⑥ belief 熵门控（`SOLOSTONE_BELIEF_GATE=0` 回退） | 门控开/关同模型配对 A/B ≥55%；对组合技/OTK 对手（最依赖读牌场景）单独读数不退 |
| 留住重要牌 | keep 头 mulligan exact 0.906-0.918 可用；局内留牌（捏组合技件、留解牌）是 policy 头——64 sims 下学不动（损失 6 epoch 仅动 1.1%） | 选择性加深（争议决定 64→256）+ 任务⑧关键卡头 + 任务①归因表 | 归因表点名的留/打关键卡与手工分析同向；组合技对局（矩阵最弱象限）读数改善 ≥5pp |
| 总线 | HSMonk 逐原型表 5 个原型 <30%（幻觉贼 5.0%、奇迹德 10.4%、种子术 16.7%、奇迹贼 21.2%、野猪术 18.3%） | 上三条 + 采样配额向组合技族倾斜 | 逐原型表不再有 <30% 的原型 |

## 11. 回环检测（逐轮跑，不进 fit）

自我强化回路的形态：搜索在某对阵模拟不好 → visits 集中在错误关键点 → 加权/蒸馏把错误写进网络 →
策略更自信地绕开/锁死该线 → 该线样本更少 → value 更差，逐轮加强。三个探针，每轮收口时跑：

- **route 份额表**：逐轮逐 route 的访问份额（`tools/league/attribution.py route` 的输出累积存档）；
  某线份额较上轮跌 >50% → 警报，下轮采样任务表给该线保底配对（FLOOR 机制已有，只加触发条件）；
- **逐原型校准表**：value ECE / Brier 按原型（不 pooled）；某原型恶化两轮 → 该原型退出蒸馏掩码；
- **金丝雀局**：现行老师金丝雀照跑；蒸馏轮次额外钉 20 个「组合技感知分析」标记过的关键局面
  （奇迹贼超展开、恩佐斯洗牌、野猪术循环）作为固定探针——蒸馏前后在这些局面上的 value/首动作
  变化超过阈值即人审。

# 10. 风险登记

- **search_value 与 outcome 的目标冲突**（任务 7）：搜索值是策略自估值，全权重蒸馏会把 value 变成
  自我陶醉回路；0.2 权重 + Brier 闸 + 早停兜底。若影子 fit 出现 Brier 与平滑度同涨（坏信号），停用并记录。
- **关键度加权放大头部对阵偏差**（任务 2）：visits 熵低的对阵（数据多、模型熟）会被加权，弱对阵反而
  相对降权——影子 fit 必须分原型看 agreement，不只看 pooled。且 §9.1 护栏 3：对账一致率 <0.6 的对阵
  不进加权（对账表来自任务 1 的结果派生归因，是唯一不经模型的锚）。
- **蒸馏信号的自我强化回路**（任务 5/7/8 共有）：模拟不好的线上 visits 集中在错误关键点、search_value
  系统性偏 → 加权/蒸馏写进网络 → 采样更少覆盖该线 → 逐轮加强。护栏是 §9.1 四条 + §11 三个探针；
  pooled Brier 对逐对阵系统性错误**不敏感**，一切闸门以逐原型读数为准。
- **belief 门控反馈回路**（任务 6）：采样分布变尖 → 训练见到的对手更多是模型「以为的」对手 → belief
  更自信（自我强化）。缓释：γ 幂在均匀时退占比（不下死手）；P1 批先旗标化（环境变量
  `SOLOSTONE_BELIEF_GATE=0` 回退），round-7 采样跑完看 hsmonk 逐原型覆盖不塌方再摘旗标。
- **keycard 标签的平凡解**（任务 8）：「后续会打出」大半是「打得起就打」的低信息信号；归因表对账是
  识别平凡解的探针——首版方向一致率低于 0.6 就不进缺省头集，留在 v21 实验。

# 12. 参数登记表（起点值 ≠ 永久值）

三类常量三种通道；每个数的当前值以 fit_record 与本表为准，改锚理由进 tracker 2.3。

| 参数 | 起点 | 类 | 调整触发 |
|---|---|---|---|
| `--criticality-weight` α | 1.0（关） | 旗标 | 影子 fit 分原型 agreement 劣化→减半；两轮不行维持 0 |
| `--danger-beta` β | 0.3（关） | 旗标 | lose_soon Brier 改善 <0.02→0.15 再试；仍不达维持 0 |
| `--tree-value-weight` | 0.2 | 旗标 | Brier 与平滑度同涨（坏信号）→0.1；再劣化→0 |
| `--identity-dropout` | 0（实证 0.1） | 旗标 | 任务 ③ 双臂数据定；进缺省后每轮监控去身份消融读数 |
| policy 标签平滑 ε | 0.1 | 旗标 | 任务 ⑩ 影子 fit policy 损失降幅 ≥2× 才进缺省（调研 §2 病灶①） |
| EMA decay | 0.999 | 旗标 | 任务 ⑨；best 不再卡 epoch 1 或留出 Brier 改善 ≥0.005 即收 |
| 蒸馏门 `roll_k≥` | 8 | 闸门 | 蒸馏命中数过低（<30% 决策）→降 4；掩码内校准仍差→升 16 |
| 逐原型 ECE 闸 | 0.08 | 判定线 | 攒 3 轮逐原型 ECE 分布后按分位数改锚（tracker） |
| 对账硬闸 | 0.6 | 判定线 | 归因表累积两轮后按方向一致率的实测分布改锚 |
| 塌方警报 | 份额跌 >50% | 判定线 | 误报/漏报实例各攒几个后调；route 总数变时同步复核 |
| 金丝雀探针局面 | 20 个 | 判定线 | 组合技分析出新结论时增补，不删旧的 |
| belief γ 幂 | `γ=1+(1−H/H*)` | 公式 | 无自由度；只有门控开关旗标 |
| value_bins B | 17 | 结构 | 动要迁移手术；round-6 已定，非必要不动 |
| 停机规则 | 连续 3 轮无提升停 | 大盘 | 沿用自训练循环既定锚 |
| 采样 sims 档位 | 64（争议决定 256，选择性加深） | 判定线 | 64 vs 256 标定实验（对老师+矩阵子集 ~100 局）读数定；负责人 2026-12-24 定方向 |
| 宿主负载上限 | CPU、GPU 都 ≤80% | 大盘 | 负责人 2026-12-24 定；lib.sh admit/load_guard（脚本侧）+ fit 侧 GPU 节拍 |

调整节奏：每轮收口的诊断→分析→优化链出建议值 → 影子 fit 双臂验证 → 进缺省并更新本表；
判定线类由负责人改锚（与 2026-12-23 判定线改锚同一通道）。
