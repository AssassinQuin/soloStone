# 优化第 0 步：基准量具与两个反例搜索 Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 把搜索的分段耗时和进程内存量成可复现的数字（S0 / M0），并用两条 proof 去撞不变值 ①（评估器输出与批组成无关）
和 ②（同种子跨进程可复现）。

**Architecture:** 只加读数，不改任何决定。搜索的波循环里把叶子编码单列成一段、让 clone / world / tree / encode / eval
五段互不重叠；进程内存由一个只读的小类打一行；一个在容器里跑的脚本打固定的 20 局、并发扫描和内存映射分区。两条 proof
各是一个新文件。

**Tech Stack:** C#（.NET 10，`sim/league`、`tests/league`）、bash（`tools/league/bench.sh`，在常驻容器里跑）、Python
（`tools/league/numbers.py` 加行数一栏）。

**Spec:** `docs/superpowers/specs/2026-12-19-optimization-slimming-invariants-design.md`（第 1.2 节 S0、第 1.4 节 M0、第 3.2 节 ①②、第 2 节末尾的行数量具）

## Global Constraints

- .NET SDK 10.0.402；引擎和模拟器 warnings are errors。
- 宿主机没有 SDK：编译、proof、模拟器都在容器里跑。**要看得见 `private/` 的模型和 GPU，用 `SOLOSTONE_GPU=1 bash tools/league/resident.sh start` 起的常驻容器**，每个命令再带 `SOLOSTONE_GPU=1 SOLOSTONE_ORT_DEVICE=cuda`。
- proof 的期望值不许为了让它变绿而改；红了查原因。契约类的 proof 红了就是反例，按 spec 第 3.3 节报，不放宽容差。
- 容器里跑的每个命令都要留日志（`resident.sh exec` 自动落到 `private/container-logs/exec-<时刻>.log`）。
- 一卡一 proof 的规矩不动；引擎代码不认卡牌 ID。这个计划不碰引擎。
- 提交在 `main` 上，说明一行 `<type>: <change>; <change>`。
- 检查信息用英文（有些 Windows 终端把中文显示成乱码）；代码注释用中文。

---

### Task 1: 计时分段互不重叠，叶子编码单列

**Files:**
- Modify: `sim/league/Search.cs:50`（字段）、`Search.cs:125` 后（属性）、`Search.cs:256-374`（`RunWave`）
- Modify: `sim/league/MctsPolicy.cs:84-90`（属性）、`MctsPolicy.cs:188-193`（累加）
- Modify: `sim/league/Program.cs:196-231`（汇总块挪成方法）、`Program.cs:412` 后（矩阵模式调用）
- Create: `tests/league/BenchProof.cs`
- Test: `league-bench` proof

**Interfaces:**
- Produces: `Search.EncodeMs`（`long`）、`MctsPolicy.EncodeMs`（`long`）、`Program` 的 `static void MctsSummary(SeatPolicies seats, TextWriter writer)`、proof 名 `league-bench`。Task 2、3 往同一个方法里加行。

- [ ] **Step 1: 写失败的 proof**

新建 `tests/league/BenchProof.cs`：

```csharp
using System;
using System.IO;
using System.Linq;
using LeagueSim;

// 基准量具口径的 proof（2026-12-19）：搜索的分段计时互不重叠——clone、world、tree、encode、eval 五段的和不超过这个座位
// 搜索的总耗时（每毫秒向下取整，放一个决定 1 毫秒的余量）；评估过叶子的座位 encode 段不为 0；树复用候选的读数在 0 到
// 可搜索的决定数之间（Task 3 接上）。用 tiny-evaluator.onnx、暗影牧对野猪术的主版本牌表打一局。检查信息用英文。
internal static class BenchProof
{
    private const string MetaFile = "data/league/wild-meta-2026-12.json";
    private const int Simulations = 8;

    private static void Check(bool value, string message) => Proof.Check(value, message);

    private static string Root() => Path.GetDirectoryName(Path.GetDirectoryName(Path.GetDirectoryName(DeckList.FindFile(MetaFile))));

    private static string Model() => Path.Combine(Root(), "tests", "league-tools", "data", "tiny-evaluator.onnx");

    [GroupProof("league-bench")]
    internal static void Run()
    {
        string meta = DeckList.FindFile(MetaFile);
        Archetypes.Load(meta);
        var decks = DeckList.AllFromMetaFile(meta);
        DeckList mine = decks.First(deck => deck.Id == "953d43b55ac7"), theirs = decks.First(deck => deck.Id == "067cbecd0b99");
        var first = new MctsPolicy(new OnnxEvaluator(Model()), 60001 * 7919 + 1, Simulations);
        var second = new MctsPolicy(new OnnxEvaluator(Model()), 60001 * 7919 + 2, Simulations);
        Runner.Play(new GameSpec(mine, theirs, 60001, 1), first, second);

        foreach (MctsPolicy seat in new[] { first, second })
        {
            Check(seat.Decisions > 0, "the seat searched at least one decision");
            long segments = seat.CloneMs + seat.WorldMs + seat.TreeMs + seat.EncodeMs + seat.EvalMs;
            Check(segments <= seat.TotalMs + seat.Decisions,
                $"the five segments ({segments} ms) do not exceed the time searched ({seat.TotalMs} ms)");
        }
        Check(first.EncodeMs > 0 || second.EncodeMs > 0, "leaves were encoded (the encode segment is not 0)");
        Console.WriteLine("PASS league bench: clone, world, tree, encode and eval are disjoint segments of the time searched; the encode segment is measured");
    }
}
```

- [ ] **Step 2: 跑它，确认编译不过**

Run: `bash tools/league/container.sh --fast 'dotnet run -c Release --project tests/league/LeagueProof.csproj -- --league-bench-only 2>&1 | tail -15'`
Expected: 编译错误 `『Search』未定义『EncodeMs』` / `『MctsPolicy』未定义『EncodeMs』`。

- [ ] **Step 3: Search.cs——加字段、属性，改 `RunWave` 的三处记账**

字段行（`Search.cs:50`）：

```csharp
    private long _cloneMs, _treeMs, _evalMs, _worldMs, _encodeMs;
```

`public long WorldMs => _worldMs;` 后面加属性，并把上面几个属性的说明改成互斥的口径：

```csharp
    /// <summary>叶子编码的毫秒（波里的 Observation.Build）。五段互不重叠：clone 只算克隆本身，world 是抽世界加装世界，
    /// tree 是下行加收尾，encode 是叶子的编码，eval 是批评估。</summary>
    public long EncodeMs => _encodeMs;
```

`RunWave` 里，`long cloneStartAll = Stopwatch.GetTimestamp();` 的下一行加：

```csharp
        long worldBefore = _worldMs;
```

`_cloneMs += Math.Max(0, Ms(cloneStartAll));` 改成：

```csharp
        _cloneMs += Math.Max(0, Ms(cloneStartAll) - (_worldMs - worldBefore));   // 只算克隆本身：这一波里抽世界、装世界的毫秒记在 world 段
```

`long evalBefore = _evalMs;` 的下一行加：

```csharp
        long encodeBefore = _encodeMs;
```

`observations.Add(Observation.Build(slot.State, actor, slot.Moves));` 改成：

```csharp
                long encodeStart = Stopwatch.GetTimestamp();
                observations.Add(Observation.Build(slot.State, actor, slot.Moves));
                _encodeMs += Ms(encodeStart);
```

`_treeMs += Math.Max(0, Ms(treeStart) - evalMs);   // 下行纯耗时：波墙钟减掉这次批评估的墙钟` 改成：

```csharp
        _treeMs += Math.Max(0, Ms(treeStart) - evalMs - (_encodeMs - encodeBefore));   // 下行与收尾：波墙钟减掉这次批评估和叶子编码
```

- [ ] **Step 4: MctsPolicy.cs——属性和累加**

`public long TreeMs { get; private set; }` 后面加：

```csharp
    /// <summary>叶子编码的分相耗时累计（Search.EncodeMs）。</summary>
    public long EncodeMs { get; private set; }
```

`TreeMs += search.TreeMs;` 后面加：

```csharp
        EncodeMs += search.EncodeMs;
```

- [ ] **Step 5: Program.cs——汇总块挪成方法，两种模式都打**

把 `long dec = seats.MctsSeats.Sum(m => m.Decisions), fb = …` 到 `foreach (KeyValuePair<string, int> fault in faultKinds…)` 循环结束（`Program.cs:198–227`）整块剪出来，放进一个顶层静态方法；原处改成一行调用。方法接一个 `TextWriter`——矩阵模式把 `--out` 设成标准输出时汇总是走标准错误的，往里直接 `Console.WriteLine` 会把 tsv 弄脏；块里每个 `Console.WriteLine` 换成 `writer.WriteLine`。方法里多算一个 `encodeMs`，分段那一行换成五段：

```csharp
// mcts 的汇总（--policy mcts 的普通对局和 --matrix 共用）：决定数、回退、根访问、每决定的毫秒、互不重叠的五段耗时、
// 世界和作废的读数、故障种类。写到 writer：普通对局是 Console.Out，矩阵是它自己的汇总流。
static void MctsSummary(SeatPolicies seats, TextWriter writer)
{
    // ……（原 198–209 行照搬）……
    long encodeMs = seats.MctsSeats.Sum(m => m.EncodeMs);
    // ……
        + $"; segments clone {cloneMs} / world {worldMs} / tree {treeMs} / encode {encodeMs} / eval {evalMs} ms (disjoint)"
    // ……（其余照搬，Console.WriteLine 都换成 writer.WriteLine；末尾的「at this rate」两行留在普通对局那一侧，它们要 results 和 clock）……
}
```

普通对局那一侧的调用是 `MctsSummary(seats, Console.Out);`。「at this rate 1,000 games」那两行用到 `results` 和 `clock`，留在原处不动（挪走的是它上面那一段）。`Program.cs` 文件头第 21 行的说明补上 `encode` 和 `memory` 两个词。

矩阵模式：`if (NeuralPolicy.Summary() != "") summary.WriteLine("  " + NeuralPolicy.Summary());` 后面加：

```csharp
    if (seats.MctsSeats.Count != 0) MctsSummary(seats, summary);
```

- [ ] **Step 6: 编译，跑 proof 到绿**

Run: `bash tools/league/container.sh --fast 'dotnet run -c Release --project tests/league/LeagueProof.csproj -- --league-bench-only --league-search-only 2>&1 | tail -12'`
Expected: `PASS league bench: …` 和 `PASS league search: …`，没有 FAIL。

- [ ] **Step 7: 提交**

```bash
git add sim/league/Search.cs sim/league/MctsPolicy.cs sim/league/Program.cs tests/league/BenchProof.cs
git commit -m "feat: the search's timing segments are disjoint and the leaf encoding is its own segment (Search.EncodeMs, clone no longer includes the world sampling, tree no longer includes the encoding); the mcts summary is one method printed by both game mode and matrix mode; proof league-bench"
```

### Task 2: 进程内存读数

**Files:**
- Create: `sim/league/MemoryReport.cs`
- Modify: `sim/league/Evaluator.cs:162`、`Evaluator.cs:185` 后
- Modify: `sim/league/Program.cs`（`MctsSummary` 末尾）
- Test: `tests/league/BenchProof.cs` 加一条断言

**Interfaces:**
- Produces: `public static string MemoryReport.Read(string label)`——形如 `memory [<label>]: working set 490 MB, private 480 MB, managed heap 95 MB`。

- [ ] **Step 1: proof 加一条断言（先红）**

`BenchProof.Run` 里 `Console.WriteLine("PASS league bench: …` 之前加：

```csharp
        string memory = MemoryReport.Read("proof");
        Check(memory.Contains("working set") && memory.Contains("private") && memory.Contains("managed heap"),
            "the memory line carries the working set, the private bytes and the managed heap: " + memory);
```

Run: `bash tools/league/container.sh --fast 'dotnet run -c Release --project tests/league/LeagueProof.csproj -- --league-bench-only 2>&1 | tail -8'`
Expected: 编译错误 `『MemoryReport』未定义`。

- [ ] **Step 2: 新建 `sim/league/MemoryReport.cs`**

```csharp
using System;
using System.Diagnostics;

namespace LeagueSim;

/// <summary>
/// 进程内存的一行读数（基准量具，2026-12-19）：工作集、私有字节、托管堆，单位 MB（向下取整）。只读，不改任何状态。
/// <see cref="OnnxEvaluator.Session"/> 在建会话前后各打一行——两行的差就是这个模型的会话（CUDA 提供者连着 CUDA 上下文）
/// 占掉的内存；对局汇总的末尾再打一行。
/// </summary>
public static class MemoryReport
{
    public static string Read(string label)
    {
        using Process process = Process.GetCurrentProcess();
        long workingSet = process.WorkingSet64, privateBytes = process.PrivateMemorySize64, managed = GC.GetTotalMemory(false);
        return $"memory [{label}]: working set {workingSet >> 20} MB, private {privateBytes >> 20} MB, managed heap {managed >> 20} MB";
    }
}
```

- [ ] **Step 3: 挂三处**

`Evaluator.Session`：`session = new InferenceSession(path, options);` 前一行加 `Console.WriteLine(MemoryReport.Read("before the evaluator session"));`；`Sessions.Add(path, session);` 后一行加 `Console.WriteLine(MemoryReport.Read("after the evaluator session"));`。

`Program.MctsSummary` 的最后（故障种类循环之后）加：

```csharp
    writer.WriteLine(MemoryReport.Read("at the end of the run"));
```

- [ ] **Step 4: 编译并跑 proof 到绿**

Run: `bash tools/league/container.sh --fast 'dotnet run -c Release --project tests/league/LeagueProof.csproj -- --league-bench-only --league-evaluator-only 2>&1 | tail -10'`
Expected: 两个 PASS，输出里能看到三行 `memory […]`。

- [ ] **Step 5: 提交**

```bash
git add sim/league/MemoryReport.cs sim/league/Evaluator.cs sim/league/Program.cs tests/league/BenchProof.cs
git commit -m "feat: a process memory reading (MemoryReport: working set, private bytes, managed heap) printed before and after an evaluator session is built and at the end of the mcts summary"
```

### Task 3: 树复用候选的读数（S3 建不建看它）

**Files:**
- Modify: `sim/league/MctsPolicy.cs`（属性、`Choose`、一个私有静态方法）
- Modify: `sim/league/Program.cs`（`MctsSummary`）
- Test: `tests/league/BenchProof.cs` 加一条断言

**Interfaces:**
- Produces: `MctsPolicy.ReuseCandidates`（`int`）；汇总行末尾多一段 `; tree reuse candidates {n} ({p}%)`。

- [ ] **Step 1: proof 加断言（先红）**

`BenchProof` 的 `foreach (MctsPolicy seat …)` 循环里加：

```csharp
            Check(seat.ReuseCandidates >= 0 && seat.ReuseCandidates <= seat.Decisions,
                $"tree reuse candidates ({seat.ReuseCandidates}) sit between 0 and the decisions searched ({seat.Decisions})");
```

Run: `bash tools/league/container.sh --fast 'dotnet run -c Release --project tests/league/LeagueProof.csproj -- --league-bench-only 2>&1 | tail -8'`
Expected: 编译错误 `『MctsPolicy』未定义『ReuseCandidates』`。

- [ ] **Step 2: 实现**

`MctsPolicy` 加三个成员（放在 `EncodeMs` 属性后面）：

```csharp
    /// <summary>树复用的候选（基准读数）：这个座位上一次搜索到这一次搜索之间，自己的回合号和对手看得见的信息（手牌的实体、
    /// 牌库张数、奥秘、双方打出的牌数、对手的墓地）都没变的可搜索决定数。世界采样器读的就是这些，没变子树就能接着用
    /// （设计文档第 1.2 节的 S3；占比不到 30% 不建）。分母是 <see cref="Decisions"/>。</summary>
    public int ReuseCandidates { get; private set; }
    private string _lastVisibleInfo;
    private int _lastTurn = -1;
```

`Choose` 里 `Decisions++;` 后面加：

```csharp
        string visible = VisibleInfo(game, player);   // 树复用的候选：同一个回合、对手看得见的信息自上一次搜索以来没变
        if (game.Turn == _lastTurn && visible == _lastVisibleInfo) ReuseCandidates++;
        _lastTurn = game.Turn;
        _lastVisibleInfo = visible;
```

类里加私有静态方法（文件头的 `using` 里要有 `System.Text` 和 `SabberStoneCore.Model.Entities`，没有就加）：

```csharp
    // 对手看得见的信息的指纹：世界采样器读的那几样（WorldSampler.Sample 读对手的手牌、牌库、奥秘、打出过的牌和墓地）。
    private static string VisibleInfo(Game game, Controller player)
    {
        Controller them = player.Opponent;
        var text = new StringBuilder();
        foreach (IPlayable card in them.HandZone) text.Append(card.Id).Append('h');
        text.Append('|').Append(them.DeckZone.Count).Append('|');
        foreach (IPlayable secret in them.SecretZone) text.Append(secret.Id).Append('s');
        text.Append('|').Append(them.PlayHistory.Count).Append('|').Append(player.PlayHistory.Count).Append('|');
        foreach (IPlayable dead in them.GraveyardZone) text.Append(dead.Id).Append('g');
        return text.ToString();
    }
```

`Program.MctsSummary`：`int worlds = …` 那一组里加 `reuse = seats.MctsSeats.Sum(m => m.ReuseCandidates)`，分段那一行的后面加：

```csharp
        + $"; tree reuse candidates {reuse} ({Rate(reuse):F1}%)"
```

- [ ] **Step 3: 编译并跑 proof 到绿**

Run: `bash tools/league/container.sh --fast 'dotnet run -c Release --project tests/league/LeagueProof.csproj -- --league-bench-only --league-search-only --league-game-log-only 2>&1 | tail -10'`
Expected: 三个 PASS。

- [ ] **Step 4: 提交**

```bash
git add sim/league/MctsPolicy.cs sim/league/Program.cs tests/league/BenchProof.cs
git commit -m "feat: the mcts summary counts tree reuse candidates (decisions in the same turn whose opponent-visible information is unchanged since the previous search) - the reading that decides whether S3 is built"
```

### Task 4: 基准脚本 `tools/league/bench.sh`

**Files:**
- Create: `tools/league/bench.sh`
- Modify: `AGENTS.md`（「Build and test」清单加一行）

**Interfaces:**
- Produces: `private/bench/<UTC 时刻>/{summary.txt,solo-20.log,smaps.txt,conc-K-i.log}`；stdout 每个阶段一行。

- [ ] **Step 1: 写脚本**

```bash
#!/usr/bin/env bash
# 基准量具(设计 docs/superpowers/specs/2026-12-19-optimization-slimming-invariants-design.md 的 S0 / M0):
# 固定的 20 局(单独占 GPU)+ 1、3、5、6 个进程并发各打一轮 + 一局跑到一半时的内存映射分区。
# 在常驻容器里跑(要看得见 private/ 里的模型; 容器得是 SOLOSTONE_GPU=1 bash tools/league/resident.sh start 起的):
#   bash tools/league/resident.sh exec 'bash tools/league/bench.sh [模型文件]'
# 默认模型是第 1 轮的对齐导出。每个阶段的输出都落在 private/bench/<时刻>/ 下(这里只打摘要行)。
# 局集固定: 暗影牧对野猪术各自主版本牌表, mcts 64 模拟、波 32, 种子 60001 起, 先手逐局交替。局集和参数不改, 改了就不是同一把尺子。
set -euo pipefail
cd "$(dirname "$0")/../.."
MODEL=${1:-/src/private/train-run/selfplay/round1/aligned.onnx}
export SOLOSTONE_GPU=1 SOLOSTONE_ORT_DEVICE=cuda
STAMP=$(date -u +%Y%m%dT%H%M%SZ)
OUT=private/bench/$STAMP
mkdir -p "$OUT"
SIM=(dotnet run -c Release --project sim/league/LeagueSim.csproj --no-build --)
COMMON=(--deck 953d43b55ac7 --opponent 067cbecd0b99 --policy mcts --opponent-policy mcts
        --model "$MODEL" --model2 "$MODEL" --mcts-simulations 64 --mcts-wave 32)
echo "bench $STAMP: model $MODEL" | tee "$OUT/summary.txt"

# 阶段 1: 固定 20 局, 单独占 GPU。开跑 45 秒后看一眼 /proc/<pid>/smaps(按映射类型汇总常驻内存)。
echo "stage 1: 20 games alone" | tee -a "$OUT/summary.txt"
"${SIM[@]}" "${COMMON[@]}" --games 20 --seed 60001 > "$OUT/solo-20.log" 2>&1 &
pid=$!
sleep 45
{
  echo "pid $pid"
  grep -E '^(Rss|Pss|Private_Dirty|Swap):' "/proc/$pid/smaps_rollup" 2>/dev/null || echo "(no smaps_rollup)"
  echo "-- resident memory by mapping (MB) --"
  awk '/^[0-9a-f]+-[0-9a-f]+ /{p=$6; if(p=="")k="[anon]"; else if(p ~ /nvidia|cuda/)k="[nvidia/cuda]"; else if(p ~ /^\[heap\]/)k="[heap]"; else if(p ~ /^\[/)k="[other named]"; else k="[files]"} /^Rss:/{rss[k]+=$2} END{for(k in rss) printf "%8.1f  %s\n", rss[k]/1024, k}' "/proc/$pid/smaps" 2>/dev/null | sort -rn | head -12
} > "$OUT/smaps.txt" 2>&1
wait "$pid" || echo "(the solo run exited non-zero: some game did not finish)" | tee -a "$OUT/summary.txt"
grep -E '^(finished|time |mcts:|memory|at this rate)' "$OUT/solo-20.log" | tee -a "$OUT/summary.txt"
echo "memory by mapping: $OUT/smaps.txt" | tee -a "$OUT/summary.txt"

# 阶段 2: 并发扫描。K 个进程各打 12 局(同一个对阵、种子错开), 量墙钟 -> 每分钟多少局。
for K in 1 3 5 6; do
  start=$(date +%s)
  for i in $(seq 1 "$K"); do
    "${SIM[@]}" "${COMMON[@]}" --games 12 --seed $((61000 + i * 100)) > "$OUT/conc-$K-$i.log" 2>&1 &
  done
  wait
  took=$(( $(date +%s) - start ))
  echo "stage 2: concurrency $K: $((K * 12)) games in $took s = $(awk -v g=$((K * 12)) -v s="$took" 'BEGIN{printf "%.1f", g * 60 / s}') games per minute" | tee -a "$OUT/summary.txt"
done
echo "logs: $OUT" | tee -a "$OUT/summary.txt"
```

- [ ] **Step 2: AGENTS.md 加一行**（「Build and test」清单里，`Simulator:` 那一条后面）

```markdown
- Benchmark (the gauge for the speed and memory steps, `docs/superpowers/specs/2026-12-19-optimization-slimming-invariants-design.md`): `SOLOSTONE_GPU=1 bash tools/league/resident.sh start` first (the container needs the GPU at creation), then `bash tools/league/resident.sh exec 'bash tools/league/bench.sh'` — a fixed 20-game set, a 1/3/5/6-process concurrency sweep and a memory-map breakdown; logs under `private/bench/<stamp>/`, about 12 minutes.
```

- [ ] **Step 3: 跑一遍**（单独占 GPU；先 `dotnet build sim/league/LeagueSim.csproj -c Release`）

Run: `bash tools/league/resident.sh exec 'dotnet build sim/league/LeagueSim.csproj -c Release 2>&1 | tail -2 && bash tools/league/bench.sh'`
Expected: stdout 依次出现 `stage 1: 20 games alone`、几行 `mcts: …` / `memory […]`、四行 `stage 2: concurrency K: … games per minute`、`logs: private/bench/<时刻>`。摘要和 `smaps.txt` 留给 Task 8 记进 tracker。

- [ ] **Step 4: 提交**

```bash
git add tools/league/bench.sh AGENTS.md
git commit -m "feat: tools/league/bench.sh - the speed and memory gauge (a fixed 20-game set alone on the GPU, a 1/3/5/6-process concurrency sweep, a memory-map breakdown of a running simulator)"
```

### Task 5: 不变值 ①——评估器输出与批组成无关

**Files:**
- Create: `tests/league/EvalBatchProof.cs`
- Test: `league-eval-batch` proof

**Interfaces:**
- Consumes: `OnnxEvaluator.Evaluate(IReadOnlyList<Observation>)`、`EvaluatorResult` 的 `Logits/Value/WinNow/LoseSoon/Keep/Belief/Route/Unseen`、`IPolicy`、`Runner.Play(GameSpec, IPolicy, IPolicy, …)`。
- Produces: 环境变量约定 `SOLOSTONE_PROOF_MODEL`（指到别的模型文件就用它，不给用 fixture）。

- [ ] **Step 1: 写 proof**

```csharp
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using LeagueSim;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks.PlayerTasks;

// 不变值 ①（设计 docs/superpowers/specs/2026-12-19-optimization-slimming-invariants-design.md 第 3.2 节）：评估器的输出
// 与批的组成无关。同一批观察，单件各评一次、并成一整批评一次、按随机分组评若干次，逐个观察比输出：每个输出向量的最大差
// 不超过 Tolerance；单件结果里最大项比第二大项高出 Tolerance 以上时，批评结果的最大项必须是同一个下标（打平的不比下标）。
// 证明末行打出量到的最大差。契约红了就是反例，按第 3.3 节报，不放宽 Tolerance。
// 观察取自真实对局：贪心打三局（暗影牧对野猪术的主版本牌表），每个决定留一份观察。默认用 tiny-evaluator.onnx；
// 环境变量 SOLOSTONE_PROOF_MODEL 指到别的模型就用它（真模型的数字要带 GPU、在常驻容器里跑）。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class EvalBatchProof
{
    private const string MetaFile = "data/league/wild-meta-2026-12.json";
    private const int Taken = 256;
    private const float Tolerance = 1e-3f;

    private static void Check(bool value, string message) => Proof.Check(value, message);

    private static string Root() => Path.GetDirectoryName(Path.GetDirectoryName(Path.GetDirectoryName(DeckList.FindFile(MetaFile))));

    private static string Model()
    {
        string chosen = Environment.GetEnvironmentVariable("SOLOSTONE_PROOF_MODEL");
        return string.IsNullOrEmpty(chosen) ? Path.Combine(Root(), "tests", "league-tools", "data", "tiny-evaluator.onnx") : chosen;
    }

    // 包着贪心的策略：每个决定先留一份观察再让贪心选。换牌不留（不是搜索的决定）。
    private sealed class Capture : IPolicy
    {
        private readonly GreedyPolicy _inner;
        public readonly List<Observation> Seen = new();
        public string Name => "capture";
        public Capture(int seed) => _inner = new GreedyPolicy(seed);
        public PlayerTask Choose(Game game, Controller player, IReadOnlyList<PlayerTask> legal)
        {
            if (player.Choice?.ChoiceType != ChoiceType.MULLIGAN) Seen.Add(Observation.Build(game, player, legal));
            return _inner.Choose(game, player, legal);
        }
    }

    [GroupProof("league-eval-batch")]
    internal static void Run()
    {
        string meta = DeckList.FindFile(MetaFile);
        Archetypes.Load(meta);
        var decks = DeckList.AllFromMetaFile(meta);
        DeckList mine = decks.First(deck => deck.Id == "953d43b55ac7"), theirs = decks.First(deck => deck.Id == "067cbecd0b99");
        var seen = new List<Observation>();
        for (int game = 0; game < 3; game++)
        {
            var first = new Capture(80001 + game * 2);
            var second = new Capture(80002 + game * 2);
            Runner.Play(new GameSpec(mine, theirs, 80001 + game, game % 2 + 1), first, second);
            seen.AddRange(first.Seen);
            seen.AddRange(second.Seen);
        }
        Check(seen.Count >= Taken, $"three greedy games leave at least {Taken} observations ({seen.Count})");
        List<Observation> sample = seen.Where((_, index) => index % (seen.Count / Taken) == 0).Take(Taken).ToList();
        using var evaluator = new OnnxEvaluator(Model());

        var alone = new EvaluatorResult[sample.Count];
        for (int i = 0; i < sample.Count; i++) alone[i] = evaluator.Evaluate(new[] { sample[i] })[0];
        Compare(alone, evaluator.Evaluate(sample), "the whole set in one batch");
        var random = new Random(7);
        int batches = 0;
        for (int at = 0; at < sample.Count;)
        {
            int size = Math.Min(sample.Count - at, random.Next(1, 33));
            EvaluatorResult[] part = evaluator.Evaluate(sample.GetRange(at, size));
            Compare(alone.Skip(at).Take(size).ToArray(), part, "random batch " + batches + " of " + size);
            at += size;
            batches++;
        }
        Console.WriteLine($"PASS league eval batch: {sample.Count} observations from three greedy games, each evaluated alone, then in one batch of"
            + $" {sample.Count} and in {batches} random batches, give the same outputs within {Tolerance}; largest differences logits {_maxLogits:e2},"
            + $" value {_maxValue:e2}, win_now {_maxWin:e2}, lose_now {_maxLose:e2}, keep {_maxKeep:e2}, belief {_maxBelief:e2}, route {_maxRoute:e2};"
            + $" model {Path.GetFileName(Model())}");
    }

    private static float _maxLogits, _maxValue, _maxWin, _maxLose, _maxKeep, _maxBelief, _maxRoute;

    // 逐个观察比对两份结果（下标一一对应）：向量差不过 Tolerance；单件结果的最大项独占时批评结果的最大项是同一个下标。
    private static void Compare(EvaluatorResult[] expected, EvaluatorResult[] got, string what)
    {
        for (int i = 0; i < expected.Length; i++)
        {
            EvaluatorResult a = expected[i], b = got[i];
            string where = $"observation {i}: {what}";
            _maxLogits = Math.Max(_maxLogits, MaxDiff(a.Logits, b.Logits));
            _maxKeep = Math.Max(_maxKeep, MaxDiff(a.Keep, b.Keep));
            _maxBelief = Math.Max(_maxBelief, MaxDiff(a.Belief, b.Belief));
            _maxRoute = Math.Max(_maxRoute, MaxDiff(a.Route, b.Route));
            _maxValue = Math.Max(_maxValue, Math.Abs(a.Value - b.Value));
            _maxWin = Math.Max(_maxWin, Math.Abs(a.WinNow - b.WinNow));
            _maxLose = Math.Max(_maxLose, Math.Abs(a.LoseSoon - b.LoseSoon));
            Check(_maxLogits <= Tolerance && _maxKeep <= Tolerance && _maxBelief <= Tolerance && _maxRoute <= Tolerance,
                where + " moves a vector (largest difference so far logits " + _maxLogits + ")");
            Check(Math.Abs(a.Value - b.Value) <= Tolerance && Math.Abs(a.WinNow - b.WinNow) <= Tolerance && Math.Abs(a.LoseSoon - b.LoseSoon) <= Tolerance,
                where + " moves a state output (value " + a.Value + " vs " + b.Value + ")");
            Check(a.Unseen == b.Unseen, where + " changes the unseen count");
            foreach (float[] vector in new[] { a.Logits, a.Keep, a.Belief, a.Route })
            {
                if (vector == null) continue;
                float[] copy = (float[])vector.Clone();
                Array.Sort(copy);
                float top = copy[copy.Length - 1], second = copy.Length > 1 ? copy[copy.Length - 2] : float.NegativeInfinity;
                if (top - second > Tolerance)
                {
                    float[] other = vector == a.Logits ? b.Logits : vector == a.Keep ? b.Keep : vector == a.Belief ? b.Belief : b.Route;
                    Check(Array.IndexOf(vector, top) == Array.IndexOf(other, other.Max()), where + " moves the top entry");
                }
            }
        }
    }

    // 两个向量逐项差的最大值；长度不同或出现 NaN 记正无穷。
    private static float MaxDiff(float[] a, float[] b)
    {
        if (a == null || b == null || a.Length != b.Length) return a == b ? 0f : float.PositiveInfinity;
        float worst = 0f;
        for (int i = 0; i < a.Length; i++)
        {
            float diff = Math.Abs(a[i] - b[i]);
            if (float.IsNaN(diff)) return float.PositiveInfinity;
            worst = Math.Max(worst, diff);
        }
        return worst;
    }
}
```

- [ ] **Step 2: 跑它**

Run: `bash tools/league/container.sh --fast 'dotnet run -c Release --project tests/league/LeagueProof.csproj -- --league-eval-batch-only 2>&1 | tail -8'`
Expected: `PASS league eval batch: 256 observations … largest differences …`。**如果是 FAIL**：不改 `Tolerance`，把 FAIL 那几行原样记下来，按 spec 第 3.3 节报给负责人（这就是反例），proof 留着红着不提交。

- [ ] **Step 3: 用真模型在 GPU 和 CPU 上各跑一遍**（只记录数字，不进 proof 套件）

Run: `bash tools/league/resident.sh exec 'cd /src && dotnet build tests/league/LeagueProof.csproj -c Release 2>&1 | tail -1 && for dev in cuda cpu; do echo "== $dev"; SOLOSTONE_GPU=1 SOLOSTONE_ORT_DEVICE=$dev SOLOSTONE_PROOF_MODEL=/src/private/train-run/selfplay/round1/aligned.onnx dotnet run -c Release --no-build --project tests/league/LeagueProof.csproj -- --league-eval-batch-only 2>&1 | grep -E "^PASS|^FAIL|^  " | tail -6; done'`
Expected: 两行 `PASS league eval batch: … largest differences …`（`cuda` 和 `cpu`）。数字记给 Task 8。`cpu` 那一遍 `SOLOSTONE_ORT_DEVICE=cpu` 不会挂 CUDA 提供者（只认 `cuda`）。

- [ ] **Step 4: 提交**

```bash
git add tests/league/EvalBatchProof.cs
git commit -m "test: proof league-eval-batch - the evaluator's output does not depend on the batch it travels in (each observation alone, the whole set, random batches; vectors within 1e-3, the top entry stays where it is clear of the runner-up); SOLOSTONE_PROOF_MODEL runs it on another model"
```

### Task 6: 不变值 ②——同种子跨进程可复现

**Files:**
- Create: `tests/league/DeterminismProof.cs`
- Test: `league-determinism` proof

**Interfaces:**
- Consumes: 模拟器的 `--log-dir`（每局一个 `game-<种子>-first<先手>.log`）。

- [ ] **Step 1: 写 proof**

```csharp
using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using LeagueSim;

// 不变值 ②（设计 docs/superpowers/specs/2026-12-19-optimization-slimming-invariants-design.md 第 3.2 节）：同一个种子跨进程可复现。
// 模拟器起两个进程打同样三局（mcts、tiny-evaluator.onnx、16 模拟、波 8、全日志），第二个进程换成服务器 GC 并压内存档位；
// 两个进程是两个哈希种子（.NET 每个进程随机化字符串的哈希），引用序或哈希序要是渗进了结果，日志就会不一样。
// 每一局的日志逐行相同才算过（「# rerun:」那一行带着这次运行自己的日志目录，不比）。检查信息用英文。
internal static class DeterminismProof
{
    private const string MetaFile = "data/league/wild-meta-2026-12.json";

    private static void Check(bool value, string message) => Proof.Check(value, message);

    private static string Root() => Path.GetDirectoryName(Path.GetDirectoryName(Path.GetDirectoryName(DeckList.FindFile(MetaFile))));

    private static void Run(string root, string logDir, (string Key, string Value)[] environment)
    {
        Directory.CreateDirectory(logDir);
        string model = Path.Combine(root, "tests", "league-tools", "data", "tiny-evaluator.onnx");
        var start = new ProcessStartInfo("dotnet")
        {
            WorkingDirectory = root,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
        };
        foreach ((string key, string value) in environment) start.Environment[key] = value;
        start.ArgumentList.Add("run");
        start.ArgumentList.Add("-c");
        start.ArgumentList.Add("Release");
        start.ArgumentList.Add("--no-build");
        start.ArgumentList.Add("--project");
        start.ArgumentList.Add(Path.Combine(root, "sim", "league", "LeagueSim.csproj"));
        start.ArgumentList.Add("--");
        foreach (string argument in new[]
                 {
                     "--deck", "953d43b55ac7", "--opponent", "067cbecd0b99", "--games", "3", "--seed", "70001",
                     "--policy", "mcts", "--opponent-policy", "mcts", "--model", model, "--model2", model,
                     "--mcts-simulations", "16", "--mcts-wave", "8", "--log-dir", logDir,
                 })
            start.ArgumentList.Add(argument);
        using Process process = Process.Start(start);
        string output = process.StandardOutput.ReadToEnd() + process.StandardError.ReadToEnd();
        process.WaitForExit();
        Check(process.ExitCode == 0, "the simulator run finished its games (exit " + process.ExitCode + ")\n" + output);
    }

    // 日志的行，去掉「# rerun:」那一行（它带着这次运行自己的日志目录）。
    private static string[] Lines(string scratch, string run, string name) =>
        File.ReadAllLines(Path.Combine(scratch, run, name))
            .Where(line => !line.StartsWith("# rerun:", StringComparison.Ordinal)).ToArray();

    [GroupProof("league-determinism")]
    internal static void Run()
    {
        string root = Root();
        string scratch = Path.Combine(Path.GetTempPath(), "solostone-determinism-" + Guid.NewGuid().ToString("N"));
        Run(root, Path.Combine(scratch, "a"), Array.Empty<(string Key, string Value)>());
        Run(root, Path.Combine(scratch, "b"), new[]
        {
            ("DOTNET_gcServer", "1"), ("DOTNET_GCConserveMemory", "9"), ("DOTNET_TieredPGO", "0"),
        });
        string[] files = Directory.GetFiles(Path.Combine(scratch, "a")).Select(Path.GetFileName).OrderBy(name => name, StringComparer.Ordinal).ToArray();
        Check(files.Length == 3, "three game logs were written (" + files.Length + ")");
        foreach (string name in files)
            Check(Lines(scratch, "a", name).SequenceEqual(Lines(scratch, "b", name)), "the game log " + name + " differs across two processes");
        Directory.Delete(scratch, true);
        Console.WriteLine("PASS league determinism: the same three games played in two processes (the second on server GC) write identical game logs");
    }
}
```

- [ ] **Step 2: 跑它**

Run: `bash tools/league/container.sh --fast 'dotnet run -c Release --project tests/league/LeagueProof.csproj -- --league-determinism-only 2>&1 | tail -8'`
Expected: `PASS league determinism: …`。**如果是 FAIL**：不提交，把第一个不同的行号和两边的行记下来报给负责人（反例）。

- [ ] **Step 3: 提交**

```bash
git add tests/league/DeterminismProof.cs
git commit -m "test: proof league-determinism - the same three games played by two simulator processes (the second on server GC, a fresh hash seed) write identical game logs"
```

### Task 7: 量具加行数一栏

**Files:**
- Modify: `tools/league/numbers.py`（`main` 里定义数那一行后面）
- Test: `tests/league-tools/test_numbers.py`

**Interfaces:**
- Produces: `numbers.count_lines(folder: Path, suffixes=(".cs", ".py")) -> int`；`numbers.py` 的一行 `lines\tsim/league N; tools/league N; …`。

- [ ] **Step 1: 写失败的测试**（加进 `tests/league-tools/test_numbers.py` 的 `Definitions` 类）

```python
    def test_count_lines_counts_source_files_only(self):
        """各处行数(瘦身量具): 只数 .cs 和 .py, 不数 obj/ 和 bin/ 里的生成文件; 末尾没有换行的最后一行也算。"""
        folder = self.tmp_path / "sim"
        (folder / "obj").mkdir(parents=True)
        (folder / "a.cs").write_text("x\ny\n", encoding="utf-8")
        (folder / "b.py").write_text("z", encoding="utf-8")
        (folder / "notes.txt").write_text("not code\n", encoding="utf-8")
        (folder / "obj" / "g.cs").write_text("generated\n", encoding="utf-8")
        assert numbers.count_lines(folder) == 3
```

Run: `python -I -B -m unittest discover -s tests/league-tools -p "test_numbers.py"`
Expected: `ERROR: AttributeError: module 'league.numbers' has no attribute 'count_lines'`。

- [ ] **Step 2: 实现**

`numbers.py` 的 `FACTS = …` / `META = …` 那一组常量后面加：

```python
# 各处的源码行数(瘦身量具, 2026-12-19 起): .cs 和 .py, 不算 obj/ 和 bin/ 里的。
LINE_AREAS = {"sim/league": "sim/league", "tools/league": "tools/league", "tests/league": "tests/league",
              "tests/league-tools": "tests/league-tools", "engine": "engine/SabberStoneCore/src"}
```

`count_definitions` 后面加：

```python
def count_lines(folder: Path, suffixes=(".cs", ".py")) -> int:
    """一个目录下的源码总行数; 末尾没有换行的最后一行也算。"""
    total = 0
    for path in folder.rglob("*"):
        if not path.is_file() or path.suffix not in suffixes or {"obj", "bin"} & set(path.parts):
            continue
        with path.open(encoding="utf-8", errors="replace") as fh:
            total += sum(1 for _ in fh)
    return total
```

`main` 里 `print(f"definitions\t{got['definitions']}")` 后面加：

```python
    got["lines"] = {name: count_lines(ROOT / rel) for name, rel in LINE_AREAS.items()}
    print("lines\t" + "; ".join(f"{name} {n}" for name, n in got["lines"].items()))
```

- [ ] **Step 3: 跑工具测试到绿**

Run: `python -I -B -m unittest discover -s tests/league-tools -p "test_*.py" 2>&1 | tail -4`
Expected: `Ran 210 tests` / `OK`（比原来多 1）。

Run: `python -I -B tools/league/numbers.py --no-container`
Expected: 多出一行 `lines\tsim/league 10xxx; tools/league 7xxx; tests/league 42xxx; tests/league-tools 5xxx; engine 202xxx`。

- [ ] **Step 4: 提交**

```bash
git add tools/league/numbers.py tests/league-tools/test_numbers.py
git commit -m "feat: numbers.py prints the source line count of each area (sim/league, tools/league, tests/league, tests/league-tools, engine) - the gauge for the slimming steps"
```

### Task 8: 跑出底数，记进 tracker

**Files:**
- Modify: `docs/WILD_LEAGUE_TRACKER.md`（2.1 表加一行）、`docs/PITFALLS.md`（「Building and proving on this machine」一节）

- [ ] **Step 1: 全套闸门**

Run: `python -I -B tools/league/numbers.py --gauge`
Expected: 和上一次一样的口径下 proof 多 3 个（243 → 246）、工具测试多 1 个（209 → 210）、量具三样不变（0 张、205/209、28/32）；末尾多一行 `lines`。整套 proof 几十分钟，后台跑、留日志（`private/container-logs/numbers-<时刻>/`）。

- [ ] **Step 2: 记录**

tracker 2.1 加一行「优化第 0 步（2026-12-19）」：S0 的五段耗时和每决定毫秒（单进程 20 局）、并发 1/3/5/6 的每分钟局数、三行内存和 smaps 的分区、树复用候选的占比、①在 fixture / 真模型 CUDA / 真模型 CPU 上的最大差、②的结果、行数那一行；写明每一步（S1–S5）按这些数能到多少（阿姆达尔）。数字从 `private/bench/<时刻>/summary.txt` 和 proof 的输出里抄，不手算。

PITFALLS 加一条（有证据的这次就写）：`resident.sh` 只在**建容器时**认 `SOLOSTONE_GPU=1`，之后每个 `exec` 还要再带一次两个环境变量；不带的那次 mcts 对局 62 秒/局、单线程，带上是 9 秒/局。

- [ ] **Step 3: 提交**

```bash
git add docs/WILD_LEAGUE_TRACKER.md docs/PITFALLS.md
git commit -m "docs: optimization step 0 - the measured baselines (search segments, concurrency sweep, process memory and its mapping breakdown, tree reuse candidates, the two invariant proofs' readings) and the ceiling they give each speed step"
```

---

## Self-Review

**Spec coverage（第 0 步这份计划覆盖的）：** 1.2 的 S0（Task 1、3、4）、1.4 的 M0（Task 2、4）、3.2 的 ①（Task 5）、②（Task 6）、第 2 节末尾的行数量具（Task 7）、第 4 节的闸门与长跑日志规矩（Task 4 的脚本逐阶段打行并落 `private/bench/`，Task 8 记数）。
S1–S5、M1–M3、瘦身各项、不变值 ③–⑫ 另写计划：它们的细节取决于这里量出来的数（S3 建不建、S1 混批的容差、M1 的口径）。

**Placeholder scan：** Task 1 Step 5 的方法体写的是「原 198–209 行照搬」——那是搬运现有代码不是待填内容；其余步骤都是完整代码或精确到行的改动。

**Type consistency：** `Search.EncodeMs` → `MctsPolicy.EncodeMs` → `Program.MctsSummary` 一路同名；`MctsPolicy.ReuseCandidates` 在 Task 3 定义、Task 1 的 proof 断言在 Task 3 才接上（Task 1 先提交时 proof 里没有那一条）；`MemoryReport.Read(string label)` 在 Task 2 定义并立即被 proof 用。
