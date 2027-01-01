using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Config;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Model.Zones;
using System.Reflection;
using System.Text.RegularExpressions;
using SabberStoneCore.Tasks.PlayerTasks;
using static LeagueSim.ReplayOpening;
using static LeagueSim.ReplayMulligans;
using static LeagueSim.ReplayDriver;

namespace LeagueSim;

/// <summary>一局记录的回放结果：比了哪些步、第一处对不上的地方（含全部差异）、合法动作清单的出入、重放时的发现。</summary>
public sealed class ReplayReport
{
    public string OpeningFailure { get; internal set; }
    public string Stage { get; internal set; } = "step";        // setup / mulligan / step / final
    public int StepsCompared { get; internal set; }
    public int StepsMatched { get; internal set; }
    public int FirstMismatchStep { get; internal set; } = -1;   // 0 基步骤号；Steps.Count = final/winner
    public int FirstMismatchTurn { get; internal set; }
    public List<string> Details { get; } = new();               // 第一个对不上的步骤的全部差异
    public List<string> LegalFindings { get; } = new();         // E5 的出入：是发现，不算对不上
    public List<string> Notes { get; } = new();                 // 重放时照记录补的东西（隐藏信息、随机结果）：是发现，不算对不上
    public List<string> Retries { get; } = new();               // 每次重试成功的行
    // 记录点名的卡里引擎没有的（MissingCards）、有卡没有行为的（BlankCards）：这一局里碰见过的都记上，按卡牌 ID 排好。
    /// <summary>按匿名记录和占位成员补全的备牌来源。</summary>
    public SortedSet<string> InferredSideboards { get; } = new(StringComparer.Ordinal);
    public SortedSet<string> MissingCards { get; } = new(StringComparer.Ordinal);
    public SortedSet<string> BlankCards { get; } = new(StringComparer.Ordinal);
    // 接着比（--replay-continue）：对不上不停，一处记一行，之后照记录把引擎的可见状态校正过来，后面的每一步都从
    // 记录里的状态出发（之后还对不上就是那一步自己的事）。Mismatches 是每一处（第几步、之前那一步做的什么、差在哪），
    // StepsClean 是之前的状态对上、这一步也做了的步数，Continued 是记录的步骤走完了。
    public List<string> Mismatches { get; } = new();
    /// <summary>命中 data/replay-exemptions.json 的差异行（记录侧对照盲区，行尾带豁免原因）；不算差异，也不挡全对齐。</summary>
    public List<string> Exempted { get; } = new();
    /// <summary>原记录的步数，开局失败时也保留。</summary>
    public int RecordedSteps { get; internal set; }
    /// <summary>发生状态校正的记录步号，从 1 开始，同一步只列一次。</summary>
    public SortedSet<int> ResyncedSteps { get; } = new();
    /// <summary>首次执行失败后通过重试的步号，不含换牌。</summary>
    public SortedSet<int> RetriedSteps { get; } = new();
    /// <summary>未完成动作的步号，含回合追不上和缺失结算块。</summary>
    public SortedSet<int> SkippedSteps { get; } = new();
    /// <summary>已随前一步技能提交并通过合法目标校验的记录目标步骤。</summary>
    public SortedSet<int> BoundTargetSteps { get; } = new();
    /// <summary>依赖相邻手牌快照确认的回溯动作，不可用作训练答案。</summary>
    public SortedSet<int> InferredRewindSteps { get; } = new();
    /// <summary>由战场变化推断的磁力落位，不用作严格训练答案。</summary>
    public SortedSet<int> InferredMagneticSteps { get; } = new();
    /// <summary>由匿名记录后续状态验证的兼容药水配方，不代表原始成分已知。</summary>
    public SortedSet<int> InferredPotionSteps { get; } = new();
    /// <summary>因选择尚在结算或目标已合并而未独立比较状态的步号。</summary>
    public SortedSet<int> DeferredSteps { get; } = new();
    /// <summary>正常执行且没有重试或校正的动作数，仍可能使用隐藏区的记录信息。</summary>
    public int FirstPassActions { get; internal set; }
    public int StepsClean { get; internal set; }
    // RedoneSteps 是「这一步之前的状态对不上、回到上一步之前换一条随机数流重做才对上」的步数：这些步不算干净
    // （TryRetry）。账是：走过的每一步要么干净、要么在 Mismatches 里有一行、要么重做过。
    public int RedoneSteps { get; internal set; }
    public bool Continued { get; internal set; }
    internal readonly HashSet<string> Noted = new();            // 记过一次的发现（同一条每一步都会再碰见）
    internal readonly HashSet<string> Ignored = new();          // 接着比时照记录补不上的那一项（如奥秘张数）：记过一处之后不再比
    public bool FullyMatched => FirstMismatchStep < 0 && OpeningFailure == null;
    internal bool HasRecordedDecks { get; init; }
    internal bool UsedRetry => Retries.Count > 0 || RetriedSteps.Count > 0 || RedoneSteps > 0;

    /// <summary>按最强干预区分匹配结果，匿名局即使首遍通过也依赖隐藏区补全。</summary>
    public string MatchKind
    {
        get
        {
            if (OpeningFailure != null) return "opening-failure";
            if (!FullyMatched) return "mismatch";
            if (RecordedSteps == 0) return "empty";
            if (SkippedSteps.Count > 0) return "skipped";
            if (Exempted.Count > 0) return "exempted";
            if (ResyncedSteps.Count > 0) return "resynced";
            if (UsedRetry) return "retried";
            if (!HasRecordedDecks || StepsCompared != RecordedSteps || FirstPassActions != RecordedSteps
                || DeferredSteps.Count > 0 || Notes.Count > 0 || InferredSideboards.Count > 0
                || LegalFindings.Count > 0 || MissingCards.Count > 0 || BlankCards.Count > 0) return "assisted";
            return "native";
        }
    }
    public string WinnerLine { get; internal set; }

    public override string ToString() => FullyMatched
        ? $"{StepsCompared} steps compared, {StepsMatched} matched{WinnerLine}"
        : Continued
            ? $"walked all {StepsCompared} steps, {StepsClean} clean, {Mismatches.Count} place(s) differ{WinnerLine}"
        : Stage is "setup" or "mulligan"
            ? $"{Stage} mismatch: {Details.FirstOrDefault()}"
            : $"first mismatch at {(Stage == "final" ? "final" : $"step {FirstMismatchStep + 1} (turn {FirstMismatchTurn})")}";
}

/// <summary>
/// 读一份回放记录，在引擎里把这一局重演一遍，每一步之前比可见状态（E4），按记录执行动作（E3）。
/// 重放路上的一次决定：局面已照记录校齐、动作已找到、还没执行。记录→样本转换在这上面取观察和答案
/// （ReplaySamples）；换牌的 Step 是 null、StepIndex 是 -1（换牌不单成步），Legal 是这一家自己的换牌选项。
public sealed record ReplayDecision(Game Game, int Actor, PlayerTask Chosen, IReadOnlyList<PlayerTask> Legal, bool Mulligan, StepInfo Step, int StepIndex)
{
    /// <summary>动作前认出的白板出牌，决定只在动作执行成功后发布。</summary>
    public bool BlankPlay { get; init; }
}

/// 只经 Runner.Legal / Runner.Act 行动；牌库按记录摆（DeckScripting）。
/// 记录有两种来路，走的是同一条路：
///   引擎自己写的（RecordedGame）：两边都不洗牌、同一个 RandomSeed，随机数和写记录的那一局同流，不用重试；
///   日志生成的（tools/league/replay_from_log.py，格式见它开头的 RECORD FORMAT）：牌表、对手的手牌和洗回牌库的
///   位置这些记录里没有，靠记录点到哪张、就照着摆到哪；带着随机的步骤对不上时回到那一步之前换一条随机数流重做。
/// </summary>
public static class ReplayPlayer
{
    public static ReplayReport Replay(ReplayRecord record, bool verbose, bool continueOnMismatch = false, Action<ReplayDecision> onDecision = null)
    {
        // 装载边界的一次性翻译：画/装饰变体 ID 折回引擎的权威 ID（ReplayCapture.Cosmetic），之后牌表、手牌、
        // 打出、状态的比较全部只见权威 ID，下游不再各自折。
        TranslateCosmetics(record);
        var report = new ReplayReport
        {
            RecordedSteps = record.Steps?.Count ?? 0,
            HasRecordedDecks = ReplayCommon.IsEngineRecord(record)
                && record.DeckOf(1)?.Cards is { Count: > 0 } && record.DeckOf(2)?.Cards is { Count: > 0 },
        };
        string setupError = Setup(record, report, out Game game);
        if (setupError != null)
        {
            report.Stage = "setup";
            report.FirstMismatchStep = 0;
            report.OpeningFailure = setupError;
            report.Details.Add(setupError);
            return report;
        }
        // 回调收到的是独立的决定前快照，重试还可能替换整局。只给当事座位恢复记录明确提供的牌表。
        if (onDecision is { } consume)
            onDecision = point =>
            {
                if (record.DeckOf(point.Actor)?.Cards is { } cards)
                {
                    var actor = point.Game.Player1.PlayerId == point.Actor ? point.Game.Player1 : point.Game.Player2;
                    Archetypes.BindOriginalDeck(actor, cards);
                }
                consume(point);
            };
        string mulliganError = ReplayMulligan(game, record, report, out game, onDecision, continueOnMismatch);
        if (mulliganError != null)
        {
            report.Stage = "mulligan";
            report.FirstMismatchStep = 0;
            report.OpeningFailure = mulliganError;
            report.Details.Add(mulliganError);
            return report;
        }
        ReplaySteps(game, record, report, verbose, continueOnMismatch, onDecision);
        return report;
    }
}
