# V2 路径第 3 步实施计划：评估器接口、搜索对象化（不留 rollout）、指针式策略头、S/M/L 量耗时

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 搜索接上按批的评估器、树里不再有贪心 rollout；策略头改成指针式的（价值不读动作行）；网络分 S/M/L 三档；量出每档叶子的单条和批量耗时、搜索接上之后每个决定的耗时和每 1,000 局要多久。

**Architecture:** C# 一边立 `IEvaluator`（一批观察一次推理，`OnnxEvaluator` 实现，会话和词表核对从 `NeuralPolicy` 移进去），`NeuralPolicy` 和新的 `Search` 对象都只走它；`MctsPolicy` 变成 `Search` 的驱动器，保留对局日志读的那一组读数。Python 一边把 `Net` 重写成「状态行过主干、动作行当查询对主干输出做交叉注意力」的指针结构，加齐七个头的结构（价值、策略、换牌、终结、威胁、路线、信念），导出的 ONNX 换到新接口；`fixture.py` 照新接口重造。`train.py` 的损失索引跟着动作对齐改，新增 `bench` 子命令量耗时。

**Tech Stack:** .NET 10（容器里编译）、Microsoft.ML.OnnxRuntime、Python 3.11 + torch + onnx + onnxruntime（`private/` 下的虚拟环境）。

**Spec:** `docs/superpowers/specs/2026-12-17-value-network-evaluator-design.md`（§3 网络、§4 规模与耗时、§5 推理接口、§7 测试）+ `docs/superpowers/specs/2026-12-17-value-network-v2-revision-design.md`（§8 搜索、§9 测试）+ 基础 `2026-12-16-value-network-v2-design.md`（§5 头）。本计划只写它们没定的实现决定；冲突以 spec 为准。

## Global Constraints（每个任务都隐含这些）

**编码常量（`Observation`，都不改）**：`MaxRows=171`、`FixedRows=18`（全局 0、资源 1–2、英雄 3–8、我的卡组 9、候选 10–17）、`MaxHand=10`、`MaxBoard=7`、`MaxCounts=128`、`MaxActions=512`、`Width=16`、`ProfileLen=52`、`MaxCandidates=8`。

**ONNX 接口（torch 导出和 fixture 一致；C# 按这些名字取）**：
- 输入 13 个，名字不变：`card`、`card2`、`deck`、`kind` int64 `[批,171]`；`num` float `[批,171,16]`；`valid` float `[批,171]`；`a_card`、`a_card2` int64 `[批,512]`；`a_num` float `[批,512,16]`；`a_valid`、`is_action` float `[批,512]`；`deck_num` float `[批,9,52]`；`deck_valid` float `[批,9]`。
- 输出 8 个：`logits` float `[批,512]`（与动作张量对齐；`is_action` 为 0 的位置是 −1e9）；`value`、`win_now`、`lose_soon` float `[批]`；`keep` float `[批,10]`；`belief` float `[批,8]`（不是候选的行是 0，其余是合法候选行上的 softmax）；`route` float `[批,8]`；`unseen` int64 `[批]`。
- logits 的行数是补空的 512（设计表里的「[批, 动作数]」在 C# 定长打包下就是它）；C# 只读前 `ActionCount` 个。
- `deck_profile_len=52`、`card_vocab`、`arch_vocab` 元数据照旧写，装载时照旧核对。

**规模三档**（`SIZES`，(宽, 层数, 注意力头数)）：`S=(96,3,4)`、`M=(128,4,4)`、`L=(192,6,8)`；指针层恒 1 层 4 头；`route` 类数恒 8（builder 补定，step 7 聚类时可改，是模型的一个常数）；初值 M 档，负责人看表定档。

**C# 评估器接口（Task C 定义，Task D/E 消费；签名照抄）**：

```csharp
// sim/league/Evaluator.cs
public interface IEvaluator : IDisposable
{
    /// <summary>一批观察（状态行、动作行、画像都在观察里）一次推理；返回与批一一对应。</summary>
    EvaluatorResult[] Evaluate(IReadOnlyList<Observation> batch);
}

public sealed class EvaluatorResult
{
    public float[] Logits;        // min(ActionCount, MaxActions) 个，与观察的动作一一对应
    public float Value;           // 编码时行动方的胜率 0..1
    public float WinNow, LoseSoon;
    public float[] Keep;          // 10
    public float[] Belief;        // 8
    public float[] Route;         // 8
    public long Unseen;
}

public sealed class OnnxEvaluator : IEvaluator
{
    public OnnxEvaluator(string model);   // 一个模型文件一个会话（进程级缓存，装载核对词表；对不上抛 InvalidOperationException 并说出第一处不同）
    public EvaluatorResult[] Evaluate(IReadOnlyList<Observation> batch);
    public static void CheckVocabulary(string[] cardVocab, string[] archVocab);  // 从 NeuralPolicy 移来（proof 直接调它）
}
```

**Search 接口（Task D 定义，Task E 消费）**：

```csharp
// sim/league/Search.cs
public sealed class Search
{
    /// <summary>一次搜索是一个对象。game/player/legal 是真实的决定点；evaluator 供叶子的先验和值。</summary>
    public Search(Game game, Controller player, IReadOnlyList<PlayerTask> legal, IEvaluator evaluator, int seed, int simulations);
    /// <summary>做一次模拟：克隆 → 树内下行到叶子 → 叶子交评估器 → 回传。克隆失败作废并计数。</summary>
    public void Step();
    public bool Done { get; }              // 完成的模拟数达到 simulations
    public int Completed { get; }          // 实际完成的模拟数（作废的不算）
    public int Voided { get; }             // 克隆失败作废的
    public int[] VisitCounts { get; }      // 与 legal 同序（树外动作 0）
    public int ChosenIndex { get; }        // 访问最多的第一个；没有产出 -1
    public float RootValue { get; }        // 根的均值；没有产出 NaN
    public float[] MeanValues { get; }     // 与 legal 同序，0 次访问 NaN
    public long CloneMs { get; } TreeMs { get; } EvalMs { get; }   // 分相计时（墙钟累计，Stopwatch）
}
```

**RepeatGuard 接口（Task E 定义，Task C/D 消费）**：

```csharp
// sim/league/RepeatGuard.cs —— NeuralPolicy 和 Search 共用的防空转护栏（12-17 §8：和 NeuralPolicy 同一条规则）
public static class RepeatGuard
{
    /// <summary>这一回合同一种动作（Runner.Key 认）挑满 limit 次的先拿走；一个不剩时照原样给。
    /// counts 是调用方按回合保存的计数表；game/turn 变了调用方先清。dropped 带回这次有没有拿走动作。</summary>
    public static IReadOnlyList<PlayerTask> Filter(Game game, IReadOnlyList<PlayerTask> legal,
        Dictionary<string, int> counts, int limit, out bool dropped);
    /// <summary>做完一个决定记一笔（同一回合内）。</summary>
    public static void Count(Game game, PlayerTask task, Dictionary<string, int> counts);
}
```

**策略行为（12-17 已定第 3 条 + §8 兜底，builder 落实成如下，负责人可改）**：
- `NeuralPolicy` 和 `MctsPolicy`/`Search` 里**不留贪心、不留随机**：不引用 `GreedyPolicy`、`RandomPolicy`（12-17 §9 的代码审查项；主代理集成时 grep 验证）。
- NeuralPolicy 的不硬答（`RefuseUnseenCards` 开着且 unseen>0、换牌合成不出、动作清单空）：取合法清单第一项，照旧计 `Fallbacks`；换牌的兜底是「全留」（选项数最多的那个 ChooseTask，MctsPolicy 现在的换牌路径就是这么写的）。
- Search 的兜底：叶子拒答记 0.5 并计数（拒答数可读）；克隆失败这一次模拟作废并计数；整个决定没有产出取合法清单第一项并计一次回退。
- `mcts` 策略从现在起要 `--model`（`Policies.Create` 里 settings.Model 为空抛 ArgumentException，和 neural 一样）；proof 用 `tests/league-tools/data/tiny-policy.onnx`。
- `MctsPolicy` 的公开读数全部保留：`LastVisitCounts`、`LastRootVisits`、`LastValue`、`LastMeanValues`、`LastChosen`、`LastFallback`、`LastMs`、`Decisions`、`Fallbacks`、`SearchBuilt`、`SumRootVisits`、`TotalMs`，另加分相 `CloneMs`/`TreeMs`/`EvalMs` 和作废模拟数 `VoidSimulations`、拒答叶子数。`Simulations`、`Exploration` 属性保留；`MaxDepth`、`GreedyPolicy rollout` 字段删除。

**搜索树语义（12-17 §8）**：一次模拟 = 派生种子克隆（`CloneForSimulation`，种子派生式子照旧）→ 树内下行（未展开的节点：叶子交评估器，一次调用拿先验+值，建子节点再回传；已展开的节点：PUCT 选子，先验 = 策略头 softmax，探索常数沿用 1.4）→ 终局用真实结果（根方视角 1/0.5/0）；行动方不是根方取 `1 − v`。同一节点的动作在新世界里对不上（MatchTask 找不到）时这一次不选它；一个子都选不上就当叶子问网络。没有 rollout，`MaxDepth` 没了。

**Python 检查点**：结构变了，2b 拟合的模型不再可读（那次拟合只为验链路，本来就不留）；`load` 的按 ID 对齐逻辑不动，缺的键照实报 KeyError。旧检查点不写迁移。

**仓库规矩**：容器里编译和跑 proof（`bash tools/league/container.sh --fast '<命令>'`，一次一个构建）；警告是错误；检查信息用英文；proof 期望值按权威源修、不猜；子代理只写自己那组文件、整文件一次 Write、不碰容器、不提交、不动 tracker/AGENTS.md/PITFALLS.md；报静态自检结果和要主代理集成的事项；预算约 80 次工具调用，报告前结束自己的后台等待。

---

### Task A：Python 网络（指针式 + 七头 + 三档）和 fixture

**Files:**
- Modify: `tools/league/train/model.py`（整文件重写）
- Modify: `tools/league/train/fixture.py`（整文件重写）

**Interfaces:**
- Consumes: `Observation` 的常量（上面 Global Constraints 的数字）。
- Produces: `Net(vocab, width=16, dim=64, heads=4, layers=2, kinds=17, decks=1, profiles=52, route_classes=8)`；`forward(13 个输入) -> (logits, value, win_now, lose_soon, keep, belief, route, unseen)`；`SIZES = {"S": (96,3,4), "M": (128,4,4), "L": (192,6,8)}`；`export(model, path, card_vocab, arch_vocab)` 输出 8 个；`fixture.build()` 造同接口的常量图。这些名字 Task B 和主代理用。

- [ ] **Step 1: 重写 `Net`**

保留：`squashed`（sign·log1p）、卡牌/原型嵌入小初值 N(0,0.02²)（padding 行 0）、`seen` 缓冲和 `unseen_count`、`mark_seen`。改：

```python
ROUTE_CLASSES = 8
SIZES = {"S": (96, 3, 4), "M": (128, 4, 4), "L": (192, 6, 8)}   # (dim, layers, heads)

class Pointer(nn.Module):
    """指针层：动作行当查询，对主干算好的状态行做一层交叉注意力（4 头），每个动作一个分。没有 动作数² 那一项。"""
    def __init__(self, dim: int, heads: int = 4):
        super().__init__()
        self.heads = heads
        self.norm_q, self.norm_kv = nn.LayerNorm(dim), nn.LayerNorm(dim)
        self.q = nn.Linear(dim, dim)
        self.kv = nn.Linear(dim, 2 * dim)
        self.proj = nn.Linear(dim, dim)
        self.score = nn.Linear(dim, 1)

    def forward(self, q, kv, kv_valid):
        b, n, d = q.shape
        r = kv.shape[1]
        h = d // self.heads
        qq = self.q(self.norm_q(q)).view(b, n, self.heads, h).transpose(1, 2)
        k, v = self.kv(self.norm_kv(kv)).chunk(2, dim=-1)
        k = k.view(b, r, self.heads, h).transpose(1, 2)
        v = v.view(b, r, self.heads, h).transpose(1, 2)
        scores = qq @ k.transpose(-2, -1) / math.sqrt(h)
        scores = scores.masked_fill(kv_valid[:, None, None, :] == 0, -1e9)
        attn = (scores.softmax(dim=-1) @ v).transpose(1, 2).reshape(b, n, d)
        return self.score(attn + self.proj(attn))       # [批, 动作数, 1]
```

`Net.__init__`：主干块照旧（`Block`）；头改七个：

```python
self.pointer = Pointer(dim, 4)
self.policy = None                      # 打分进 Pointer，旧的逐行 policy 线性层删掉
self.value = nn.Sequential(nn.Linear(dim, dim), nn.GELU(), nn.Linear(dim, 1))
self.win_now = nn.Sequential(nn.Linear(dim, dim), nn.GELU(), nn.Linear(dim, 1))
self.lose_soon = nn.Sequential(nn.Linear(dim, dim), nn.GELU(), nn.Linear(dim, 1))
self.keep = nn.Linear(dim, 1)
self.belief = nn.Linear(dim, 1)
self.route = nn.Linear(dim, route_classes)
```

`forward`：状态行嵌入照旧（含画像投影加到第 9 行和候选行），**只把 171 行状态行过主干**；动作行单独嵌（`ACTION_KIND=11` 的种类嵌入 + 卡牌 + 数），进 `Pointer` 当查询；主干输出当 key/value，`valid` 当掩码。返回：

```python
value = torch.sigmoid(self.value(h[:, 0])).squeeze(-1)
win_now = torch.sigmoid(self.win_now(h[:, 0])).squeeze(-1)
lose_soon = torch.sigmoid(self.lose_soon(h[:, 0])).squeeze(-1)
keep = self.keep(h[:, HAND_OFFSET:HAND_OFFSET + HAND_ROWS]).squeeze(-1)
cand = self.belief(h[:, CANDIDATE_START:CANDIDATE_START + MaxCandidates]).squeeze(-1)      # [批,8]
mask = deck_valid[:, 1:]                                                                     # 候选 8 行的有效位
belief = softmax(cand.masked_fill(mask == 0, -1e9), dim=1) * mask                           # 不是候选的是 0
route = self.route(h[:, 0])
logits = self.pointer(actions, h, valid).squeeze(-1)                                        # [批,512]
logits = logits * is_action + (is_action - 1) * 1e9
unseen = ...（照旧：状态两列 + 动作两列）
return logits, value, win_now, lose_soon, keep, belief, route, unseen
```

`kinds` 嵌入：状态行种类 17 个（0–10、12–16），动作行用 11 —— `kinds=17` 不够（缺 11），改 `kinds=18`，文档注明「种类嵌入 18 行：状态行的 17 种 + 动作行的 11」。

- [ ] **Step 2: 改 `export`**

`OUTPUTS = ("logits", "value", "win_now", "lose_soon", "keep", "belief", "route", "unseen")`；sample 张量加 `route=torch.zeros(1, ROUTE_CLASSES)` 只为导出形状（forward 不收它，dynamic_axes 用 OUTPUTS 的名字表）；元数据照旧。文档字符串改成新接口（8 个输出、logits 是动作段）。

- [ ] **Step 3: 重写 `fixture.py`**

同一个接口，里面没有网络（opset 18，`ir_version=9`），CLI 照旧（输出路径、`--card-vocab`、`--arch-vocab`，`deck_profile_len=52` 总写）：
- `logits`：`a_num` 第 0 格（动作种类码）× `is_action`，动作段 `[批,512]`（不再拼状态段）。
- `value`/`win_now`/`lose_soon`：**读状态行**，让「价值不读动作」的 proof 有意义——`num[:, :171, 0:4]` 全体求均值（ReduceMean over axes 1、2），各乘一个固定小系数（0.05/0.03/0.02）过 `Sigmoid`，三个输出数值不同但都由状态行决定、与动作无关。
- `keep`：`valid[:, 18:28] + 1`（照旧，全留）。
- `belief`：`deck_valid[:, 1:9] / max(ReduceSum(deck_valid[:,1:9]), 1)`（全 0 时 `max` 兜底成 1/8 均匀；合法行上和为 1）。
- `route`：状态均值过固定的 8 个常数权重（`MatMul` 一个 `[4,8]` 常数）。
- `unseen`：`card == -2` 的行数（照旧恒 0）。
- 输出声明：`logits [batch,512]`、`value/win_now/lose_soon [batch]`、`keep [batch,10]`、`belief [batch,8]`、`route [batch,8]`、`unseen [batch]`；`onnx.checker.check_model` 照旧。
- 文档字符串写明每个输出由什么决定（主代理会用它给 proof 引）。

- [ ] **Step 4: 静态自检并报告**

`python -c "import ast; ast.parse(open('tools/league/train/model.py').read())"` 之类做语法检查（本机没有 torch 也能查 fixture.py 的 onnx 导入用不用得到——不 import 运行）。报告：改动清单、`kinds=18` 的理由、fixture 每个输出的常数、要主代理集成的事项（重生成 tiny-policy.onnx 的命令）。

### Task B：Python 训练器（损失对齐、parity 读新输出、bench 子命令）

**Files:**
- Modify: `tools/league/train/train.py`
- Modify: `tests/league-tools/test_train.py`（只在引用了被改符号处跟着改）

**Interfaces:**
- Consumes: Task A 的 `Net` 签名、8 输出、`SIZES`。
- Produces: `fit`/`evaluate`/`parity`/`winloss` 照旧可用；新 `bench` 子命令；对拍 dump 的 JSON 键（见 Step 3，Task E 的 DumpModel 照它写）。

- [ ] **Step 1: 损失和打分对齐到动作段**

`loss_of`：解包 8 个输出；`action_mask` 从 `[批,171+512]` 缩成 `[批,512]`（`Batch` 里只拼动作段）；策略分的 gather 去掉 `batch.start` 偏移（logits 已与动作对齐，直接 `gather(1, label)`）；`label<0`/换牌掩码照旧。价值、换牌两项照旧。`win_now`/`lose_soon`/`belief`/`route` 在第 3 步**不训练**（第 7 步才接标签）——损失函数不出现它们。`score()` 里凡用 `start` 的地方同步改。

- [ ] **Step 2: `load`/`save` 跟新结构**

`saved` 增存 `route_classes`（读旧文件缺键时报 KeyError 可接受，Global Constraints 有言在先）；`Net(...)` 构造处补新参数。按 ID 对齐的逻辑不动。

- [ ] **Step 3: parity 读新 dump**

对拍 JSON 的键定为（Task E 的 `--dump-model` 照此写）：观察字段照旧（`Card/Card2/Deck/Num/Hand/Mine/Theirs/Counts/ActionCard/ActionCard2/ActionNum/DeckProfiles/DeckValid`），模型输出改成：`logits`（**动作段前 `count` 个**，不再有 171 偏移）、`value`、`win_now`、`lose_soon`、`keep`、`belief`、`route`。`parity` 子命令逐个输出对拍，容差照旧（1e-5 量级报告最大差）。

- [ ] **Step 4: 新 `bench` 子命令**

`python tools/train_league.py bench --sizes S,M,L --card-vocab <文件> --arch-vocab <文件> --out <目录> [--device cpu] [--batch 32,64] [--runs 200]`：
- 每档 `Net(len(card_ids), decks=len(arch_names), dim=…, layers=…, heads=…)` 随机初值（`torch.manual_seed(0)` 固定），`export` 到 `<out>/<size>.onnx`（带元数据）。
- 用 onnxruntime 建会话（`IntraOpNumThreads=1`，和调研口径一致）：`logits` 用随机输入量 **单条（批 1）** 和 **批 32、64 的平均每条** 耗时（预热 10 次、量 `--runs` 次取中位和均值）；每档一行表打出来。
- 量的是 171 行的满形状（调研已另量过实际行数）。
- 不读样本文件；`test_train.py` 给 `SIZES` 的键和 `route_classes=8` 默认值各补一条小测试。

- [ ] **Step 5: 静态自检并报告**

改动清单、损失移动作段后的索引式、bench 的输出样例、要主代理跑的命令（fit→parity 链、bench 全命令）。

### Task C：C# 评估器 + NeuralPolicy 走评估器 + 两个 proof

**Files:**
- Create: `sim/league/Evaluator.cs`
- Modify: `sim/league/NeuralPolicy.cs`
- Create: `tests/league/EvaluatorProof.cs`（`league-evaluator`）
- Modify: `tests/league/NeuralPolicyProof.cs`

**Interfaces:**
- Consumes: Global Constraints 的 `IEvaluator`/`EvaluatorResult`/`OnnxEvaluator`、`RepeatGuard`（Task E 的文件，签名照抄用）、fixture 的新输出语义。
- Produces: `NeuralPolicy` 公开面不变（构造、`Choose`、`RefuseUnseenCards`、`Fallbacks`/`Decisions`/`LastValue`/`LastWasFallback`/`LastOverflowReasons`/`RepeatLimit`/`Guarded`/`Summary()`/`AllDecisions` 等静态计数、`LastDeckNum`/`LastDeckValid`）；`OnOutput` 改成 `Action<Observation, EvaluatorResult>`（Task E 的 DumpModel 照此读）；会话缓存和 `CheckVocabulary` 移到 `OnnxEvaluator`（`NeuralPolicy.Session`/`CheckVocabulary` 删除）；新 proof `league-evaluator`。

- [ ] **Step 1: 写 `sim/league/Evaluator.cs`**

`IEvaluator`/`EvaluatorResult`/`OnnxEvaluator` 照 Global Constraints。`OnnxEvaluator`：
- 会话缓存（`Dictionary<string, InferenceSession>` 静态，锁）、`SessionOptions` 照旧（`IntraOpNumThreads=1`）、装载时 `CheckVocabulary` + `deck_profile_len` 核对（把 `NeuralPolicy.Session` 的这段移进来，`MetaCardVocab`/`MetaArchVocab`/`MetaDeckProfileLen` 常量跟着搬；对不上的会话 Dispose 不进缓存）。
- `Evaluate(batch)`：按 `batch.Count` 造张量。逐观察填：状态 171 行（不够补空行，候选行 `deck<0` 时 `valid=0`，规则照 `NeuralPolicy.Pack`）；动作 512 行（`a_valid`/`is_action` 同步，观察已按 512 截断）；`deck_num/deck_valid`（第 0 份 `MineProfile`，1–8 份按候选行原型取 `Archetypes.Table` 画像——用 `Observation.FixedRows - Observation.MaxCandidates + i` 的候选行索引，这个错位 2b 修过，注释里说明）。一次 `_session.Run`。
- 读输出 8 个，填 `EvaluatorResult[]`：每个元素的 `Logits` 取前 `min(ActionCount, MaxActions)` 个；`Keep`/`Belief`/`Route` 拷贝。
- 评分元素的数据结构够批用就行：内部缓冲按 `n` 分配（`new long[n * Rows]` 一类），不要每观察一个数组再拼。
- `Dispose()` 空实现（会话进程级共享），注释说明。

- [ ] **Step 2: 改 `NeuralPolicy.cs`**

- 删 `Session`/`CheckVocabulary`/词表常量/`Inputs()`/`Pack`/张量缓冲（都进评估器）；构造器存 `IEvaluator`（`new OnnxEvaluator(model)`）。
- `Choose`：`Observation.Build` 后调 `_evaluator.Evaluate(new[]{ observation })`（一次一个）；`RefuseUnseenCards && result.Unseen != 0` → `Fallback`（新语义，见 Step 3）；`LastValue = result.Value`。
- 换牌：`Keep(observation, result.Keep, legal)` 照旧；合不成 → 全留（选项数最多的 ChooseTask）；再不行 → `Fallback`。
- **退回不再是贪心**：删 `_fallback` 字段；`Fallback` 取 `legal[0]`，计 `Fallbacks`/`AllFallbacks`、`LastWasFallback = true`（非换牌时照旧 `RepeatGuard.Count`）。
- 护栏改走 `RepeatGuard.Filter/Count`（`RepeatLimit` 常量留在 NeuralPolicy，RepeatGuard 只收数字——注释指回它）。
- `OnOutput` 改 `Action<Observation, EvaluatorResult>`，在拒答检查之前调（和现在一样，拒答时也喂过对拍）。
- `Rows > Rows` 的门删掉（状态行不会再溢出——设计 §5 的话写进注释）；`LastOverflowReasons` 照旧报诊断位。
- 文档字符串整个改写：13 输入走评估器、8 输出、退回语义（第一项）、护栏、`OnOutput` 新签名。

- [ ] **Step 3: 改 `NeuralPolicyProof.cs`**

- `NeuralPolicy.CheckVocabulary(...)` → `OnnxEvaluator.CheckVocabulary(...)`（三处场景照搬，断言文本照旧）。
- 所有「退回贪心」的措辞和断言改成「退回第一项」（`Fallback` 现在返回 `legal[0]`：`Checking` 包装里 `legal.Contains(task)` 照旧过；`fallbacks == 0` 的断言照旧）。
- `SameModelPlaysTheSameGame`/`UnseenSwitch`/`RepeatGuard`/`TooManyActionsAreTruncated` 场景照搬（行为不变，fixture 的 value 恒接近 0.5 附近——**注意**：fixture 的 value 现在随状态微变，`Checking` 里 `LastValue == 0.5f` 的断言改成 `> 0f && < 1f`）。
- 新增**一批等于逐条**：一局里收 8 个不同局面（`OnOutput` 里存观察的拷贝——`Observation` 没有拷贝构造就存要比较的数组），两个 `EvaluatorResult` 途径比较：逐条 `Evaluate(one)` vs 一批 `Evaluate(eight)`，每个输出（logits 前 count 个、value、win_now、lose_soon、keep、belief、route）最大差 ≤ 1e-5。
- PASS 行措辞更新。

- [ ] **Step 4: 写 `tests/league/EvaluatorProof.cs`（`league-evaluator`）**

照 `MechanicProof`/`NeuralPolicyProof` 的骨架（`[GroupProof("league-evaluator")]`，检查信息英文）：
- **价值不读动作**：搭一个局面（`LeagueCardsProof.NewGame(true, "CS2_200")` 一类），`Observation.Build(game, p, legal)` 与 `Observation.Build(game, p, 300×EndTurnTask)` 各评一次（同一个 `OnnxEvaluator`，fixture 模型，路径取法照 `NeuralPolicyProof.Model()`）：五个状态输出（value、win_now、lose_soon、belief、route）逐一相等（float 精确相等——同一输入必然同值），logits 长度分别是两份清单的动作数。
- **动作过了 96 照样打分**：200 个交替的 `EndTurnTask`/`ConcedeTask`：200 个有限分，分数随动作种类交替（fixture 的分是种类码，END_TURN/CONCEDE 两种值交替出现），次序对上。
- **五个状态输出都在**：`EvaluatorResult` 的 `Keep` 长 10、`Belief`/`Route` 长 8。
- PASS 行一句英文总结。

- [ ] **Step 5: 静态自检并报告**

改动清单、`Evaluate` 的张量排法、proof 场景清单、要主代理集成的事项（fixture 重生成之前 proof 编不过是预期的）。

### Task D：搜索对象化（不留 rollout）+ SearchProof + GameLogProof 跟改

**Files:**
- Create: `sim/league/Search.cs`
- Modify: `sim/league/MctsPolicy.cs`
- Create: `tests/league/SearchProof.cs`（`league-search`）
- Modify: `tests/league/GameLogProof.cs`

**Interfaces:**
- Consumes: `IEvaluator`/`EvaluatorResult`、`RepeatGuard`（Task C/E 的文件，签名照抄用）、fixture 语义（logits=种类码、keep 全留、value 随状态微变、unseen 恒 0）。
- Produces: `Search`（Global Constraints 的签名）；`MctsPolicy` 保留全部公开读数、构造改 `MctsPolicy(IEvaluator evaluator, int seed, int simulations = 64)`；新 proof `league-search`。

- [ ] **Step 1: 写 `sim/league/Search.cs`**

一次搜索一个对象（Global Constraints 签名）。内部：

```csharp
private sealed class Node
{
    public Node Parent; public PlayerTask Task; public int ActionIndex;   // Task 是创建它那个世界的原型动作
    public int ActorId;                    // 这步做完轮到谁（Task.Controller.PlayerId）
    public readonly List<Node> Children = new();
    public float Prior;                    // 策略头的 softmax
    public int Visits; public double ValueSum;   // 值是根方视角的累计
    public bool Expanded;                  // 问过网络、挂了子
}
```

`Step()`（一次模拟）：
1. `Stopwatch` 分段：`CloneForSimulation(derived)`（派生式子照旧 `_seedBase * 6364136223846793005L + simIndex * 1442695040888963407L`，`simIndex` 用**尝试次数**编号——作废的也占号，保证可复现）；失败 → `Voided++`、return。
2. 树内下行（TreeMs 段）：`state` 从副本开始，`node` 从根开始。循环：`Runner.Legal(state)`；`State == COMPLETE` → 终局值（真实结果，根方视角）回传，break；`!node.Expanded` → 叶子：EvalMs 段里 `Observation.Build(copy, actor, moves)` + `_evaluator.Evaluate(...)`，拿到先验（对合法清单 softmax，`Logits` 已有 −1e9 掩码——再在 C# 里只对前 count 个做 softmax）和 `Value`（若 `Unseen != 0 && NeuralPolicy.RefuseUnseenCards` → 值取 0.5 并 `_refused++`），建子节点（`ActorId = moves[i].Controller.PlayerId`）标 `Expanded`，回传（沿 path 把根方视角的值累进 `ValueSum`、`Visits++`），break；已展开 → 在**这个世界**的合法清单里能对上的子中按 PUCT 选（`Q = 均值`，子行动方 ≠ 根方取 `1 − Q`；`U = Exploration * Prior * sqrt(ln(parent.Visits)) / (1 + child.Visits)`），一个都对不上（MatchTask 全空）→ 当叶子问网络（同上，不建新子），回传 break；`Runner.Act(state, MatchTask(moves, child.Task))` 失败 → 这一次模拟作废（`Voided++`），break。
3. `Completed++`。
- `TaskKey`/`MatchTask` 从现在的 `MctsPolicy` 原样搬来。
- 根节点不预挂子：第一次模拟在根上问网络建子（先验来自策略头）。`VisitCounts`/`MeanValues`/`ChosenIndex`/`RootValue` 按根的子节点读，`ActionIndex` 对回 legal（`ChosenIndex` = 访问最多的第一个，全 0 → −1）。
- 所有数值路径确定性：同一 seed + 同一模拟数 → 同样的树（不读墙钟进任何决策）。

- [ ] **Step 2: 改 `sim/league/MctsPolicy.cs`**

整文件重写成 `Search` 的驱动器 + 读数壳：
- 构造 `MctsPolicy(IEvaluator evaluator, int seed, int simulations = 64)`；删 `_rollout`、`MaxDepth`、`IndexOf`、`Rollout`、`SelectChild`、`SearchNode`（都进 Search 或删）。
- 换牌：观察 + 评估器的 `Keep`（合成「留下的哪几张」，照 NeuralPolicy.Keep 的路子）；合不成 → 全留（选项数最多的 ChooseTask）；计不搜索、不退回。
- 唯一合法动作：照旧直答。
- 其余决定：回合内护栏（`RepeatGuard.Filter`，自己的 `counts` 表，`_game`/`_turn` 换了先清）→ 过滤后的清单进 `Search`；`while (!search.Done) search.Step()`；`LastVisitCounts = search.VisitCounts`（注意护栏拿走过动作时与原 legal 不再同长——**在原 legal 长度上摆**：被拿走的动作 0 次）；`LastMeanValues`/`LastValue`/`LastRootVisits` 同步；`ChosenIndex == -1` → `Fallback`（取**原 legal** 第一项、`Fallbacks++`、`LastFallback = "the search produced nothing"`），否则 `SearchBuilt++`、`LastChosen`、返回 `legal[idx]`；做完 `RepeatGuard.Count`。
- `LastFallback` 的可能值：`"game clone failed"`（全部模拟作废）、`"the search produced nothing"`；`LastMs` 照旧记录并进 `TotalMs`；新读数 `CloneMs`/`TreeMs`/`EvalMs`/`VoidSimulations`/`RefusedLeaves` 从 Search 累计。
- 头注释改写：树、先验、值、兜底、不留 rollout；文档里点名 12-17 §8。

- [ ] **Step 3: 写 `tests/league/SearchProof.cs`（`league-search`）**

- **同种子同决定**：一局 mcts 内战（fixture 模型，两边都是 mcts，`--mcts-simulations` 一类的构造参数 16）打两遍，赢家、回合数、动作数相同。
- **先验生效**：`Search` 直接构造（真对局、fixture）：跑满后 `VisitCounts` 的和 = 根访问数；fixture 的分是种类码 → 访问数向种类码大的动作倾斜（END_TURN 码大）——断言选中的动作种类码 ≥ 合法清单里种类码的最大值的动作之一，且 `MeanValues` 全在 [0,1] 或 NaN。
- **值域**：`RootValue` ∈ [0,1]。
- **拒答叶子记 0.5 并计数**：一个恒抛异常的 `IEvaluator` 桩 → `Completed == 0 && Voided == simulations`，`MctsPolicy` 包一层后 `LastFallback == "game clone failed"`、退回第一项；一个恒报 `Unseen=1` 的桩 → `Search.RootValue` 按 0.5 回传路径走出值、`RefusedLeaves > 0`（桩直接配 Search 测）。
- **没有产出退回第一项**：上面的全作废场景里 `MctsPolicy` 返回 `legal[0]`、`Fallbacks == 1`。
- **换牌走换牌头**：fixture 全留 → mcts 换牌决定留整手（照 NeuralPolicyProof 的 mulligan 断言）。
- **护栏**：一回合里同一种动作挑满 `RepeatLimit` 次后不再给它挑（照 NeuralPolicyProof.RepeatGuard 场景，用 mcts + fixture）。
- PASS 行一句英文。

- [ ] **Step 4: 改 `tests/league/GameLogProof.cs`**

- mcts 策略的构造处补 fixture 模型（照它现在建座位的方式传 `PolicySettings.Model`，或直接 `new MctsPolicy(new OnnxEvaluator(model), seed, sims)`——取它现有的路径改最小）。
- 决定块断言照旧（块数=Decisions、访问和=根访问、选中=访问最多第一个、值域、零退回、逐字节相同）；「fell back」行检查照旧（新措辞里仍含 "fell back"）。
- fixture 的 `MeanValues` 不再恒 NaN（有值就走值域断言——它的断言本来就允许 NaN 或 [0,1]，核对一遍即可）。

- [ ] **Step 5: 静态自检并报告**

改动清单、PUCT 式子、兜底语义清单、要主代理集成的事项。

### Task E：接线（Policies/Program/SeatPolicies/Sampling）+ RepeatGuard + 耗时汇总

**Files:**
- Create: `sim/league/RepeatGuard.cs`
- Modify: `sim/league/Policies.cs`、`sim/league/Program.cs`、`sim/league/SeatPolicies.cs`、`sim/league/Sampling.cs`、`sim/league/CommandLine.cs`（只在选项文档需要时）

**Interfaces:**
- Consumes: `Search`（Task D）、`NeuralPolicy` 新 `OnOutput`（Task C）、dump JSON 键（Task B Step 3）。
- Produces: `RepeatGuard`（Global Constraints 签名）；`Policies.Create("mcts", …)` 要 `settings.Model`；Program 的 mcts 汇总行带分相计时和「每 1,000 局」；DumpModel 的新 JSON。

- [ ] **Step 1: 写 `sim/league/RepeatGuard.cs`**

Global Constraints 的两个静态方法，逻辑从 `NeuralPolicy.Allowed/Count` 抽出来（`Runner.Key` 认动作）。注释写明两个消费方和「一回合里同一种动作有上限」的出处（12-17 §8）。

- [ ] **Step 2: 改 `Policies.cs` / `SeatPolicies.cs`**

- `Policies.Create`：`"mcts" => new MctsPolicy(new OnnxEvaluator(Model必需), seed, sims)`——`settings?.Model` 为空抛 `ArgumentException`，消息指 `--model`（和 neural 一致的措辞）。文档字符串更新（mcts 的 rollout 描述删掉，写「网络先验 + 价值截断的蒙卡树，要 --model」）。
- `SeatPolicies` 不需要改结构（它经 `Policies.Create` 建，`_options.Settings` 已带 Model）；核对 `LabelAgreement`/`LoggedPolicy` 引用的 `MctsPolicy` 读数都还在（Task D 保留了），`_options.Model` 进 `PolicySettings` 的路已通。
- `PolicySettings` 文档更新（MctsSimulations 之外补 Model 也被 mcts 用）。

- [ ] **Step 3: 改 `Program.cs`**

- `DumpModel`：`OnOutput` 新签名 `Action<Observation, EvaluatorResult>`；JSON 键按 Task B Step 3（`logits` 取 `result.Logits` 全长——B 侧只读前 `count` 个，或两边约定取 `observation.ActionCount` 个，**取后者**，键名不变）；加 `win_now`、`lose_soon`、`belief`、`route`；`value`/`keep` 照旧。尾行「fell back to greedy」措辞改「fell back to the first legal action」。
- 顶部命令行文档注释：`--policy` 列里 mcts 的说明补「要 --model」；`--model` 说明补「mcts 也要它」。
- games 尾部的 mcts 汇总行：`fell back to the rollout` 措辞改 `fell back to the first legal action`；追加 `; segments clone X / tree Y / eval Z ms; void simulations N; refused leaves R`；再追加一行 `at this rate 1,000 games ≈ <分钟> min (based on N games, U unfinished)`（`ms/game × 1000`，分钟一位小数；N=0 不打）。
- `Rerun`：`--model` 已带，核对 mcts 座位的复跑命令因此完整，不改逻辑。

- [ ] **Step 4: 改 `Sampling.cs`**

`LoggedPolicy` 的退回行措辞：`"search fell back ({reason}), rollout chose ..."` → `"search fell back ({reason}), first legal action chosen ..."`；决定块其余格式不动（块数、访问、值、耗时行注释照旧）。`LabelAgreement` 不动。

- [ ] **Step 5: 静态自检并报告**

改动清单、`RepeatGuard` 与 NeuralPolicy 原逻辑的等价性说明、汇总行的新样子、要主代理集成的事项。

### Task F：主代理集成单元（不派子代理）

- [ ] **Step 1: 收齐五组，容器里编译一次**（`bash tools/league/container.sh --fast 'dotnet build sim/league/LeagueSim.csproj -c Release && dotnet build tests/league/LeagueProof.csproj -c Release'`）；每个子代理的编译错误清单发回去改（原代理带着上下文，便宜）。
- [ ] **Step 2: 重生成 fixture**：容器 `--fast` 跑 `sim --dump-vocab private/vocab`（或树内临时路径），宿主 `private/venv-train` 的 python 跑 `fixture.py`（带两个词表文件），提交更新后的 `tests/league-tools/data/tiny-policy.onnx`。
- [ ] **Step 3: 全套 proof**（`--fast`）+ 工具测试（`python -I -B -m unittest discover -s tests/league-tools`）；红点按权威源修，不发回的集成错自己修。
- [ ] **Step 4: parity 链**：模拟器 fresh 镜像样本（`--samples-dir`，20 局野猪术内战）→ `fit`（dim 32 小网、3 轮，只为验链路）→ `--dump-model` → `parity`：ok:true、logits 最大差 1e-5 量级。
- [ ] **Step 5: 耗时**：`bench` 出 S/M/L 的单条和批 32/64 表（容器 venv）；`--fast` 下按档跑 25 种子（50 局，先后手各半）的 mcts 内战 × 模拟数 {16, 64}：每决定耗时、每局耗时、每 1,000 局、没打完的局数、分相计时——表格记进 tracker 2.1 的新行。GPU/DirectML 的批量数（venv 里 `onnxruntime-directml` 装得上就量，装不上如实报）只报数不落地。
- [ ] **Step 6: grep 验证**「搜索里没有 rollout」「策略里不留贪心」：`MctsPolicy.cs`/`Search.cs`/`NeuralPolicy.cs` 不引用 `GreedyPolicy|RandomPolicy`。
- [ ] **Step 7: 量具** `python -I -B tools/league/numbers.py --gauge`；tracker 2.1 更新（新行「评估器与搜索（V2 路径第 3 步）」+ 耗时表 + 第 9 节「等负责人：规模档位」）；AGENTS.md 的 current-round 段改一句（0–2b 完、3 完，下一步第 4/5 步抽世界设计等负责人）；有新坑进 PITFALLS.md。
- [ ] **Step 8: 一次提交**：`feat: value-network V2 step 3 - <一句话>`，消息一行写齐评估器、搜索、指针头、耗时表；推送等可达再推（负责人规矩：fixes-merge-to-main，先不推也行，报告里说明）。

## Self-Review（写计划时已过一遍）

- **覆盖**：evaluator §5（接口、词表核对、批量、拒答开关）→ C；搜索 §8（树、先验、值、兜底、空转、换牌）→ D；指针头 + 三档 + ONNX 接口 §3/§4 → A；耗时 §4 → B(bench) + E(汇总行) + F(跑表)；§7 的四个 proof（价值不读动作、动作过 96、批量、词表、开关）→ C；12-17 §9 的「无 rollout」→ F 的 grep + D 的实现；头结构 §3 全七头 → A（损失只在第 7 步接标签，第 3 步结构到位）。
- **占位**：无 TBD；所有跨组接口都给了签名和文件。
- **类型一致**：`EvaluatorResult` 字段、`Search` 方法、`RepeatGuard` 签名、dump JSON 键、ONNX 8 输出名——各 Task 引用的名字与 Global Constraints 逐字一致。
