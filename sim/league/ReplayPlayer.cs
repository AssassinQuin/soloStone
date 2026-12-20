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

namespace LeagueSim;

/// <summary>一局记录的回放结果：比了哪些步、第一处对不上的地方（含全部差异）、合法动作清单的出入、重放时的发现。</summary>
public sealed class ReplayReport
{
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
    public SortedSet<string> MissingCards { get; } = new(StringComparer.Ordinal);
    public SortedSet<string> BlankCards { get; } = new(StringComparer.Ordinal);
    // 接着比（--replay-continue）：对不上不停，一处记一行，之后照记录把引擎的可见状态校正过来，后面的每一步都从
    // 记录里的状态出发（之后还对不上就是那一步自己的事）。Mismatches 是每一处（第几步、之前那一步做的什么、差在哪），
    // StepsClean 是之前的状态对上、这一步也做了的步数，Continued 是记录的步骤走完了。
    public List<string> Mismatches { get; } = new();
    public int StepsClean { get; internal set; }
    // RedoneSteps 是「这一步之前的状态对不上、回到上一步之前换一条随机数流重做才对上」的步数：这些步不算干净
    // （TryRetry）。账是：走过的每一步要么干净、要么在 Mismatches 里有一行、要么重做过。
    public int RedoneSteps { get; internal set; }
    public bool Continued { get; internal set; }
    internal readonly HashSet<string> Noted = new();            // 记过一次的发现（同一条每一步都会再碰见）
    internal readonly HashSet<string> Ignored = new();          // 接着比时照记录补不上的那一项（如奥秘张数）：记过一处之后不再比
    public bool FullyMatched => FirstMismatchStep < 0;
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
public sealed record ReplayDecision(Game Game, int Actor, PlayerTask Chosen, IReadOnlyList<PlayerTask> Legal, bool Mulligan, StepInfo Step, int StepIndex);

/// 只经 Runner.Legal / Runner.Act 行动；牌库按记录摆（DeckScripting）。
/// 记录有两种来路，走的是同一条路：
///   引擎自己写的（RecordedGame）：两边都不洗牌、同一个 RandomSeed，随机数和写记录的那一局同流，不用重试；
///   日志生成的（tools/league/replay_from_log.py，格式见它开头的 RECORD FORMAT）：牌表、对手的手牌和洗回牌库的
///   位置这些记录里没有，靠记录点到哪张、就照着摆到哪；带着随机的步骤对不上时回到那一步之前换一条随机数流重做。
/// </summary>
public static class ReplayPlayer
{
    // 换牌重来时最多取走多少个随机数
    private const int MaxMulliganBurns = 255;
    // 手牌清单里没揭晓的牌（null）计数时用的名字
    private const string Unknown = "(unknown)";

    public static ReplayReport Replay(ReplayRecord record, bool verbose, bool continueOnMismatch = false, Action<ReplayDecision> onDecision = null)
    {
        // 装载边界的一次性翻译：画/装饰变体 ID 折回引擎的权威 ID（ReplayCapture.Cosmetic），之后牌表、手牌、
        // 打出、状态的比较全部只见权威 ID，下游不再各自折。
        TranslateCosmetics(record);
        var report = new ReplayReport();
        string setupError = Setup(record, report, out Game game);
        if (setupError != null)
        {
            report.Stage = "setup";
            report.FirstMismatchStep = 0;
            report.Details.Add(setupError);
            return report;
        }
        string mulliganError = ReplayMulligan(game, record, report, out game, onDecision);
        if (mulliganError != null)
        {
            report.Stage = "mulligan";
            report.FirstMismatchStep = 0;
            report.Details.Add(mulliganError);
            return report;
        }
        ReplaySteps(game, record, report, verbose, continueOnMismatch, onDecision);
        return report;
    }

    // —— 开局 ——

    private static string Setup(ReplayRecord record, ReplayReport report, out Game game)
    {
        game = null;
        if (record.FirstPlayer is not (1 or 2)) return $"first_player must be 1 or 2, record says {record.FirstPlayer}";
        if (record.MulliganOf(1)?.Opening == null || record.MulliganOf(2)?.Opening == null)
            return "the record has no opening hands";
        Card filler = DeckScripting.FillerCard();
        string hero1 = StartingHero(record, 1);
        string hero2 = StartingHero(record, 2);
        if (hero1 == null || hero2 == null) return "the record names a hero the engine does not have";
        long seed = IsEngineRecord(record) ? record.Source.Game : 1;
        // 记录带着牌表（引擎自己写的记录）：照单建牌，同种子同顺序，重演是确定性的——没有占位卡、没有补种。
        // 日志写的记录没有牌表，还是开局手牌加占位卡重建。
        List<Card> deck1 = record.DeckOf(1)?.Cards.Select(Cards.FromId).ToList()
            ?? DeckScripting.OpeningDeck(record.MulliganOf(1).Opening, filler);
        List<Card> deck2 = record.DeckOf(2)?.Cards.Select(Cards.FromId).ToList()
            ?? DeckScripting.OpeningDeck(record.MulliganOf(2).Opening, filler);
        var sideboards1 = record.DeckOf(1)?.Sideboards ?? DefaultSideboards(deck1, Cards.FromId(hero1).Class, 1, report);
        var sideboards2 = record.DeckOf(2)?.Sideboards ?? DefaultSideboards(deck2, Cards.FromId(hero2).Class, 2, report);
        var config = new GameConfig {
            Player1Name = "Player 1", Player2Name = "Player 2",
            Player1HeroCard = Cards.FromId(hero1), Player1HeroClass = Cards.FromId(hero1).Class,
            Player1Deck = deck1,
            Player2HeroCard = Cards.FromId(hero2), Player2HeroClass = Cards.FromId(hero2).Class,
            Player2Deck = deck2,
            Player1Sideboards = sideboards1,
            Player2Sideboards = sideboards2,
            FormatType = FormatType.FT_WILD, WildLeague = true,
            StartPlayer = record.FirstPlayer, Shuffle = false, RandomSeed = seed,
            SkipMulligan = false, History = false, Logging = false
        };
        game = new Game(config);
        game.StartGame();
        foreach (int player in new[] { 1, 2 })
        {
            var zone = (player == 1 ? game.Player1 : game.Player2).HandZone;
            var expected = record.MulliganOf(player).Opening;
            // 开局手牌的次序照记录换过来：引擎发牌的次序和真实对局不一样的地方（带任务的牌，引擎先把任务抽到
            // 手上、排在最前；日志里它可能排在起手牌中间），只换位置、不换牌。
            if (!IsEngineRecord(record)) ReorderOpening(zone, expected, player, report);
            var engine = zone.Select(card => card.Card.Id).ToList();
            for (int i = 0; i < Math.Max(engine.Count, expected.Count); i++)
            {
                string have = i < engine.Count ? engine[i] : null;
                string want = i < expected.Count ? expected[i] : null;
                if (want == null) continue;   // 日志没揭晓的那张，什么牌都行
                // 引擎没有的卡（日志生成的记录里才有）：开局牌里给它占位的是填充卡，放过去，之后在状态里记一笔。
                if (have != null && (ReplayCapture.SameCard(have, want)
                    || !IsEngineRecord(record) && ReplayCapture.CardOf(want) == null)) continue;
                if (have == null || !ReplayCapture.SameCard(have, want))
                {
                    game = null;
                    return $"opening hand mismatch for p{player} at position {i + 1}: engine {have ?? "-"} vs record {want}";
                }
            }
        }
        return null;
    }

    // 记录不带牌表，重演的牌表由开局手牌加填充卡拼出来：构筑类卡（乐队经理 ETC_080 这类）在牌里而没有选件时，
    // 引擎建局就抛「Missing sideboard selections」（12_10_09_03_57-07 那局卡在这上面）。给它配一份能过
    // DeckbuildingRules.Validate 的默认选件——记录里的真选件看不见，之后走到从选件里拿牌的步按分歧报。
    // 齐利亚斯取前两个模块（正好两个不同的模块，StartingCard 会把它们合成出场的那张）；其余按卡表顺序取
    // 头几张合规的卡，避开主牌里已有的（张数上限把选件和主牌合起来算）。
    private static IReadOnlyDictionary<string, string[]> DefaultSideboards(List<Card> deck, CardClass heroClass, int player, ReplayReport report)
    {
        var boards = new Dictionary<string, string[]>();
        HashSet<string> main = deck.Select(card => card.Id).ToHashSet();
        foreach (string source in main.Where(DeckbuildingRules.HasSideboard))
        {
            string[] picks;
            if (source == DeckbuildingRules.Zilliax)
                picks = DeckbuildingRules.ZilliaxModules.Take(2).ToArray();
            else
            {
                int slots = DeckbuildingRules.SlotCount(source);
                var found = new List<string>(slots);
                foreach (Card card in Cards.All)
                {
                    if (found.Count == slots) break;
                    if (main.Contains(card.Id) || !DeckbuildingRules.Eligible(source, card, FormatType.FT_WILD)) continue;
                    if (source == DeckbuildingRules.BandManager && heroClass != CardClass.INVALID
                        && !CardClassRules.IsAllowedInDeck(card, heroClass)) continue;
                    found.Add(card.Id);
                }
                if (found.Count != slots) continue;   // 凑不齐就不配，让 Validate 原样报缺选件
                picks = found.ToArray();
            }
            boards[source] = picks;
            report.Notes.Add($"p{player}'s {source} carries a default sideboard [{string.Join(", ", picks)}]"
                + " (the record has no deck list; the real selection is unknown)");
        }
        return boards;
    }

    // 开局手牌的次序换成记录里的次序：逐个位置看，记录在这一位点名的那张牌引擎手里有、却不在这一位，就换过来。
    // 引擎手里没有的（记录里是 null、或者引擎没有这张卡）不动。
    private static void ReorderOpening(HandZone zone, List<string> expected, int player, ReplayReport report)
    {
        int moved = 0;
        for (int i = 0; i < zone.Count && i < expected.Count; i++)
        {
            string want = expected[i];
            if (want == null || ReplayCapture.SameCard(zone[i].Card.Id, want)) continue;
            IPlayable elsewhere = null;
            for (int j = 0; j < zone.Count && elsewhere == null; j++)
                if (j != i && ReplayCapture.SameCard(zone[j].Card.Id, want) && (j >= expected.Count || expected[j] != want))
                    elsewhere = zone[j];
            if (elsewhere == null) continue;
            zone.Swap(zone[i], elsewhere);
            moved++;
        }
        if (moved != 0)
            report.Notes.Add($"p{player}'s opening hand reordered to the record's order ({moved} swap(s); the engine deals a different order)");
    }

    // 引擎自己写的记录（RecordedGame）：开局重演得出来，第一步之前的状态差了就是对不上，不照记录补隐藏信息。
    private static bool IsEngineRecord(ReplayRecord record) => record.Source is { Session: "solostone" };

    // 开局的英雄牌取第一步之前状态里的那张：players 里的 hero 是日志结束时英雄是哪张，对局里打出过英雄牌的
    // 就不是开局的英雄了。皮肤英雄（HERO_07a）落回基名（HERO_07）；基名引擎没有就试试原样。
    private static string StartingHero(ReplayRecord record, int player)
    {
        string id = record.StartState?.Player(player)?.Hero?.Card ?? record.PlayerOf(player)?.Hero;
        if (id == null) return null;
        string baseId = ReplayCapture.BaseHeroId(id);
        if (ReplayCapture.CardOf(baseId) != null) return baseId;
        return ReplayCapture.CardOf(id) != null ? id : null;
    }

    // —— 换牌 ——

    // 一方的换牌：留下哪几张、换牌时牌库顶从上往下依次要抽到哪几张（null = 那一深随便）。
    private sealed class MulliganPlan
    {
        internal int Player;
        internal bool NoRecord;            // 记录里没有这一方 = 全留
        internal bool Inferred;            // 有记录里没记下的抽牌，是从第一步之前的手牌里推出来的
        internal List<string> Keep = new();
        internal List<string> Top = new();
        // 照手牌重推时留牌占的手牌位置（1 起，硬币不在内）。开局手里有同名的两份时，MatchKeepTask 按它挑
        // 留下的是哪一份——实体号的次序和发牌次序相反，按数量挑会挑错副本（2026-12-16 的 -29）。
        internal List<int> KeepSlots = new();
    }

    // 引擎的换牌：每换掉一张，先从牌库顶抽一张补上（补上的牌占被换那张的手牌位置），再把换掉的牌洗回牌库的
    // 随机位置。真实对局里洗回到哪儿日志不记；顶上摆好要抽的牌以后，洗回的牌要是落在还没抽的牌上面，
    // 抽出来的就不是记录里的那张。所以整段换牌连着重来：先按写记录那一局的随机流（k = 0，引擎自己写的
    // 记录这样才分毫不差），不对再取走 k 个随机数重来，取第一条“换完之后的状态和记录第一步之前一样”的流。
    private static string ReplayMulligan(Game game, ReplayRecord record, ReplayReport report, out Game adopted, Action<ReplayDecision> onDecision = null)
    {
        adopted = game;
        string planError = PlanMulligans(game, record, report, out var plans);
        if (planError != null) return planError;
        StateInfo after = record.StartState;
        string firstError = null;
        for (int k = 0; k <= MaxMulliganBurns; k++)
        {
            Game clone = game.CloneExact();
            BurnRandom(clone, k);
            string error = AnswerMulligans(clone, plans, onDecision);
            if (error == null && after != null)
            {
                // 日志生成的记录里，牌库张数、英雄的血量和护甲取决于整副牌表，这一刻的差随后照记录定下来
                // （AdoptStart），这里不比；引擎自己写的记录都比。
                var diffs = CompareState(clone, after, record.LocalPlayer, report, logRecord: !IsEngineRecord(record),
                    skipHiddenStart: !IsEngineRecord(record));
                if (diffs.Count != 0)
                    error = "after the mulligan the engine's state differs from the record's first state: " + string.Join("; ", diffs);
            }
            if (error == null)
            {
                if (k > 0) report.Retries.Add($"mulligan: matched on retry ({k} random draws burned)");
                foreach (var plan in plans)
                    if (plan.Inferred)
                        // 抽牌没记全：少记的是换回去又被抽回来的开局牌，本地玩家的从第一步之前的手牌里读出来，对手的随便。
                        report.Notes.Add($"mulligan of p{plan.Player}: {string.Join(", ", plan.Top.Select(id => id ?? "any"))} on top;"
                            + " the record lists fewer draws than were made (a returned opening card drawn again is left out of the log),"
                            + " the rest was read off the first state's hand or left to whatever is on top");
                adopted = clone;
                AdoptStart(clone, record, report);
                return null;
            }
            if (k == 0) firstError = error;
        }
        return firstError;
    }

    private static string PlanMulligans(Game game, ReplayRecord record, ReplayReport report, out List<MulliganPlan> plans)
    {
        plans = new List<MulliganPlan>();
        foreach (int player in new[] { 2, 1 })       // 引擎里后手先答（Runner.Legal 的次序），照这个次序答
        {
            var controller = Player(game, player);
            if (controller.Choice?.ChoiceType != ChoiceType.MULLIGAN) continue;
            var info = record.MulliganOf(player);
            var plan = new MulliganPlan { Player = player };
            plans.Add(plan);
            if (info == null)
            {
                plan.NoRecord = true;                // 没有记录 = 全留
                continue;
            }
            // 留下的清单里没揭晓的（null）、引擎里没有的卡：引擎手里那张是填充卡（后者开局发牌时占的位），照填充卡留。
            plan.Keep.AddRange((info.Keep ?? new List<string>()).Select(id => id == null || ReplayCapture.CardOf(id) == null
                ? DeckScripting.FillerCard().Id : id));
            var opening = info.Opening;
            // 记录的留牌和第一步之前的手牌对不上（2026-12-16 的 game-2026_12_16_19_43_12-29：日志里换牌的回答比
            // 换牌的结算先记下来，换掉那张在回答里还是旧牌，烧随机数永远对不上）：看得见的手牌才是一局的实情
            // （owner 2026-12-18：记录揭晓的状态是权威），照手牌重推留牌和抽牌，记一笔矛盾。
            var hand = record.StartState?.Player(player)?.Hand;
            if (player == record.LocalPlayer && hand != null && hand.All(id => id != null)
                && !PlanMatchesHand(opening, plan.Keep, info, player, record.FirstPlayer, hand))
            {
                ReplanFromHand(opening, hand, plan, record.FirstPlayer, player);
                report?.Notes.Add($"mulligan of p{player}: the record's keep [{string.Join(", ", info.Keep ?? new List<string>())}]"
                    + " contradicts the first state's hand; the plan follows the hand");
                continue;
            }
            int returned = Returned(opening, plan.Keep);
            int slots = returned + (player == record.FirstPlayer ? 1 : 0);   // 先手第一回合开局还抽 1 张
            var listed = (info.Draws ?? new List<DrawEntry>()).Where(draw => draw.Player == player).Select(draw => draw.Card).ToList();
            if (listed.Count > slots)
                return $"mulligan of p{player} does not add up: {listed.Count} draws listed but only {slots} cards were drawn";
            plan.Top.AddRange(listed);
            if (listed.Count == slots) continue;
            plan.Inferred = true;
            // 记录里的 draws 只记了“不是开局发到的”抽牌：换回去的开局牌要是又被抽回来，日志分不出它和留下的牌，
            // 就没记。本地玩家的手牌看得见：补上的牌占被换那张的手牌位置，第一步之前手牌上那个位置的就是那一次
            // 抽到的牌；先手第一回合抽的那张从手牌里去掉留下的和补上的，剩的正好一张就是它。
            if (player == record.LocalPlayer && hand != null)
            {
                plan.Top.Clear();
                foreach (int position in ReturnedPositions(opening, plan.Keep))
                    plan.Top.Add(position <= hand.Count ? hand[position - 1] : null);
                if (player == record.FirstPlayer)
                {
                    var left = Multiset(hand.Where(id => id != null));
                    foreach (string id in plan.Keep.Concat(plan.Top))
                        if (id != null && left.TryGetValue(id, out int count) && count > 0) left[id] = count - 1;
                    var remaining = left.Where(pair => pair.Value > 0).ToList();
                    plan.Top.Add(remaining.Count == 1 && remaining[0].Value == 1 ? remaining[0].Key : null);
                }
            }
            else
            {
                while (plan.Top.Count < slots) plan.Top.Add(null);   // 对手的牌没揭晓：那一深随便
            }
        }
        return null;
    }

    // 留牌清单套回开局上，推出的手牌，和记录第一步之前的手牌逐格比（推不出的 null 不比）。
    // 换牌补上的牌占被换那张的手牌位置；先手回合 1 的抽牌排在手牌最后。
    private static bool PlanMatchesHand(List<string> opening, List<string> keep, MulliganInfo info, int player, int firstPlayer, List<string> hand)
    {
        int returned = Returned(opening, keep);
        int slots = returned + (player == firstPlayer ? 1 : 0);   // 先手第一回合开局还抽 1 张
        var top = (info.Draws ?? new List<DrawEntry>()).Where(draw => draw.Player == player).Select(draw => draw.Card).ToList();
        while (top.Count < slots) top.Add(null);
        var returnedPositions = new HashSet<int>(ReturnedPositions(opening, keep));
        var implied = new List<string>();
        int drawIndex = 0;
        for (int i = 0; i < opening.Count; i++)
        {
            if (ReplayCapture.IsCoin(opening[i])) { implied.Add(opening[i]); continue; }
            implied.Add(returnedPositions.Contains(i + 1) && drawIndex < top.Count ? top[drawIndex++] : opening[i]);
        }
        if (player == firstPlayer && drawIndex < top.Count) implied.Add(top[drawIndex]);
        for (int i = 0; i < Math.Max(implied.Count, hand.Count); i++)
        {
            string want = i < implied.Count ? implied[i] : null;
            string have = i < hand.Count ? hand[i] : null;
            if (want == null || have == null) continue;
            if (!ReplayCapture.SameCard(want, have)) return false;
        }
        return true;
    }

    // 照第一步之前的手牌重推换牌方案：开局每一格，手上还是原牌的算留（硬币不是牌），换了的位置算换掉，
    // 抽到的就是手上现在的那张；先手回合 1 抽的那张是手里多出来的最后一张（不是正好一张就那一深随便）。
    private static void ReplanFromHand(List<string> opening, List<string> hand, MulliganPlan plan, int firstPlayer, int player)
    {
        plan.Keep.Clear();
        plan.Top.Clear();
        plan.KeepSlots.Clear();
        plan.Inferred = false;
        var left = Multiset(hand.Where(id => id != null && !ReplayCapture.IsCoin(id)));
        for (int i = 0; i < opening.Count && i < hand.Count; i++)
        {
            if (ReplayCapture.IsCoin(opening[i])) continue;
            if (ReplayCapture.SameCard(hand[i], opening[i])) { plan.Keep.Add(opening[i]); plan.KeepSlots.Add(i + 1); }
            else plan.Top.Add(hand[i]);
        }
        if (player == firstPlayer)
        {
            foreach (string id in plan.Keep.Concat(plan.Top))
                if (id != null && left.TryGetValue(id, out int count) && count > 0) left[id] = count - 1;
            var remaining = left.Where(pair => pair.Value > 0).ToList();
            plan.Top.Add(remaining.Count == 1 && remaining[0].Value == 1 ? remaining[0].Key : null);
        }
    }

    // 开局手牌里被换掉的是第几张（1 起）：开局发到的牌去掉留下的那几张，剩下的位置。没揭晓的牌（null）也是
    // 一张牌：留下的清单里的 null 留下一张没揭晓的，其余没揭晓的都算换掉了。
    private static IEnumerable<int> ReturnedPositions(List<string> opening, List<string> keep)
    {
        var pool = Multiset(opening.Where(id => !ReplayCapture.IsCoin(id)).Select(id => id ?? Unknown));
        foreach (string id in keep)
        {
            string key = id ?? Unknown;
            if (pool.TryGetValue(key, out int count) && count > 0) pool[key] = count - 1;
        }
        for (int i = 0; i < opening.Count; i++)
        {
            string id = opening[i];
            if (ReplayCapture.IsCoin(id)) continue;
            string key = id ?? Unknown;
            if (pool.TryGetValue(key, out int count) && count > 0)
            {
                pool[key] = count - 1;
                yield return i + 1;
            }
        }
    }

    private static int Returned(List<string> opening, List<string> keep) => ReturnedPositions(opening, keep).Count();

    private static string AnswerMulligans(Game game, IReadOnlyList<MulliganPlan> plans, Action<ReplayDecision> onDecision = null)
    {
        foreach (var plan in plans)
        {
            var legal = Runner.Legal(game);
            var keepTask = legal.OfType<ChooseTask>()
                .FirstOrDefault(t => t.Controller.Choice?.ChoiceType == ChoiceType.MULLIGAN);
            if (keepTask == null) return $"the engine did not ask p{plan.Player} for a mulligan";
            var offers = legal.OfType<ChooseTask>().Where(t => t.Controller == keepTask.Controller).ToList();
            string error = DeckScripting.ScriptTop(game, keepTask.Controller, plan.Top, new HashSet<int>());
            if (error != null) return $"cannot replay mulligan of p{plan.Player}: {error}";
            ChooseTask chosen = plan.NoRecord
                ? offers.OrderByDescending(t => t.Choices.Count).First()   // 没有记录 = 全留
                : MatchKeepTask(game, offers, plan.Keep, plan.KeepSlots);
            if (chosen == null)
                return $"cannot replay mulligan of p{plan.Player}: keep [{string.Join(", ", plan.Keep)}] is not among the engine's keep choices";
            // 采样钩子：只取记录里真有的换牌决定（NoRecord 是默认全留，不是负责人做过的决定）。
            if (!plan.NoRecord) onDecision?.Invoke(new ReplayDecision(game, plan.Player, chosen, offers, true, null, -1));
            if (!Runner.Act(game, chosen)) return "the engine rejected the mulligan answer";
        }
        return null;
    }

    private static ChooseTask MatchKeepTask(Game game, List<ChooseTask> offers, List<string> keep, List<int> keepSlots)
    {
        string Sort(List<string> ids) => ids == null ? "" : string.Join("|", ids
            .Where(id => !ReplayCapture.IsCoin(id))
            .OrderBy(id => id, StringComparer.Ordinal));
        string wanted = Sort(keep);
        var matching = offers.Where(task => Sort(task.Choices.Select(id => game.IdEntityDic[id].Card.Id).ToList()) == wanted)
            .ToList();
        if (matching.Count > 1 && keepSlots != null && keepSlots.Count > 0)
        {
            // 同一批非硬币留牌对上好几个选项（开局手里有同名的两份）：真实对局留的是记录那些手牌位置上的
            // 实体。Game 建开局时把牌表倒过来建实体（Model/Game.cs），实体号的次序和发牌次序相反——按数量
            // 挑会挑错副本，换掉的格子就错（2026-12-16 的 game-2026_12_16_19_43_12-29：留第 1 格的
            // VAC_460、换第 4 格，按数量挑成了留第 4 格）。留下的实体正好占着记录那些手牌位置的优先；
            // 没有正好对上的（位置推不出）照旧按数量挑。
            bool PositionsMatch(ChooseTask task) => task.Choices
                .Select(id => game.IdEntityDic[id])
                .Where(e => e.Zone?.Type == Zone.HAND && !ReplayCapture.IsCoin(e.Card.Id))
                .Select(e => e.ZonePosition + 1)
                .OrderBy(p => p)
                .SequenceEqual(keepSlots.OrderBy(p => p));
            var positioned = matching.Where(PositionsMatch).ToList();
            if (positioned.Count > 0) return positioned.OrderByDescending(task => task.Choices.Count).First();
        }
        // 硬币不进记录的留牌清单（记录方剥掉它）：同一批非硬币留牌对上「带硬币」和「不带」两个选项，
        // 两个走出来的局面一样，采样的留牌掩码不一样——取带硬币的那个大的（和上面 NoRecord 全留一个倾向）。
        return matching.OrderByDescending(task => task.Choices.Count).FirstOrDefault();
    }

    // 开局的隐藏信息照日志生成的记录第一步之前的状态定。记录里没有牌表：对手的牌库全是填充卡，本地玩家没揭晓过的
    // 牌也是。牌库有多少张、英雄开局多少血、多少护甲，取决于整副牌表（比如里面有 REV_018 就是 40 张牌、40 点血），
    // 引擎推不出来，只能照记录摆成一样；之后每一步里牌库、血量的增减才是引擎自己的事。
    // 引擎自己写的记录不走这一步：它的开局重演得出来，差了就是对不上（LeagueReplayProof 弄坏第一步的血量来验这一点）。
    private static void AdoptStart(Game game, ReplayRecord record, ReplayReport report)
    {
        var after = record.StartState;
        if (after == null || IsEngineRecord(record)) return;
        foreach (int player in new[] { 1, 2 })
        {
            var controller = Player(game, player);
            var expected = after.Player(player);
            if (expected == null) continue;
            if (controller.DeckZone.Count != expected.Deck)
            {
                int had = controller.DeckZone.Count;
                if (DeckScripting.Resize(game, controller, expected.Deck))
                    report.Notes.Add($"p{player}: deck sized to {expected.Deck} cards as the record's first state says (the engine had {had}; the record has no deck list)");
            }
            var hero = controller.Hero;
            if (expected.Hero != null && hero.Health != expected.Hero.Health)
            {
                int had = hero.Health;
                hero.BaseHealth += expected.Hero.Health - had;
                report.Notes.Add($"p{player}: hero health set to {expected.Hero.Health} as the record's first state says (the engine had {had})");
            }
            if (expected.Hero != null && hero.Armor != expected.Hero.Armor)
            {
                int had = hero.Armor;
                hero.Armor = expected.Hero.Armor;
                report.Notes.Add($"p{player}: hero armor set to {expected.Hero.Armor} as the record's first state says (the engine had {had})");
            }
        }
    }

    // —— 步骤 ——

    private sealed class Snapshot
    {
        internal int StepIndex;    // 快照属于“这一步开始之前”
        internal Game Game;
    }

    private static void ReplaySteps(Game game, ReplayRecord record, ReplayReport report, bool verbose, bool continueOnMismatch, Action<ReplayDecision> onDecision)
    {
        var snapshots = new List<Snapshot>();
        int local = record.LocalPlayer;
        for (int s = 0; s < record.Steps.Count; s++)
        {
            var step = record.Steps[s];
            int number = s + 1;

            // 接着比：先让引擎追到记录的这一步（结束的对局接回来、挂着的选择答掉、落下的回合结束掉），再比。
            if (continueOnMismatch)
            {
                Revive(game);
                if (step.Kind != "choice") Unstick(game);
                CatchUp(game, step.Turn);
            }
            Game retry;
            bool arrived = false;
            // 地点的那一段（只限日志记录）：动作步结算到一半（引擎的冷却已挂上、选择还开着），记录里
            // 「选择」那一步的状态是块开着那一刻拍的（冷却还没写进状态）：照它比必然对不上（Chamber of
            // Viscidus 那几局，2026-12-18 诊断 a 的第 7 条）。这一步之前不比，延迟到选择答完的下一段状态
            // 再比——记录在那里的状态和引擎结算完的状态是同一刻的。引擎自己的记录不跳：它的选择步状态
            // 就是结算拍的，跳了反而把该重试的一步放过（league-replay 的 seed 101 就是这么红的）。
            bool deferredChoice = !IsEngineRecord(record) && step.Kind == "choice" && HasPendingChoice(game);
            if (!deferredChoice)
            {
                AlignLocalHand(game, record, s, report);
                SettleCounts(game, record, s, report);   // 数目跟记录走（B）：先把手牌/牌库贴回记录，再比可见状态
                var bridged = CompareBefore(game, record, s, report, out var diffs);
                if (bridged != null) game = bridged;
                if (diffs.Count != 0)
                {
                    // 上一步里答过一次记录没有答案的选择（感知宝珠那类）：换一项答再走一遍，最便宜的救法。
                    if ((retry = TryAlternateAnswer(record, report, snapshots, s, onDecision)) != null) { report.RedoneSteps++; game = retry; continue; }
                    // 这一步之前的状态是上一步执行出来的：上一步里有记录罩不住的随机（随机目标、随机弃牌、抽样本）。
                    // 回到上一步之前，换一条随机数流把这一步重做一遍。
                    if ((retry = TryRetry(record, report, snapshots, s - 1, s, null, onDecision)) != null) { report.RedoneSteps++; game = retry; continue; }
                    // 随机救不了：上一步之后要是有牌自己从牌库里出来了（记录里没有牌表），补种进牌库再重做。
                    if ((retry = TryDeckOuts(game, record, report, snapshots, s, onDecision)) != null) { report.RedoneSteps++; game = retry; continue; }
                    // 烧随机数也撞不中（池大了以后一个候选的命中率太低）：随机召唤抽中了别的候选，把新到的
                    // 随从按记录强制成记录里那张（TryForcedSummon），此后照常比。
                    if ((retry = TryForcedSummon(record, report, snapshots, s, onDecision)) != null) { report.RedoneSteps++; game = retry; continue; }
                    if (!continueOnMismatch)
                    {
                        Fail(report, s, step.Turn, diffs);
                        return;
                    }
                    // 接着比：这一处记下来，照记录把引擎的可见状态整个校正过来（Resync），下一步从记录里的状态出发：
                    // 后面再对不上就是那一步自己的事。回合数追不上的这一步做不了，照做不了记。
                    string line = MismatchLine(record, s, diffs);
                    Resync(game, step.State, record, report, s > 0 ? record.Steps[s - 1] : null, s - 1);
                    bool inTurn = game.Turn == step.State.Turn;
                    if (!inTurn) line += $" — step not replayed: the engine could not get to turn {step.State.Turn}";
                    report.Mismatches.Add(line);
                    NoteFirst(report, s, step.Turn);
                    if (!inTurn) continue;
                    IgnoreLeftovers(game, step.State, record, report, number);
                }
                else
                {
                    arrived = true;
                    report.StepsClean++;
                }
            }
            report.StepsCompared = s + 1;
            if (verbose)
                Console.WriteLine($"{number} turn {step.Turn} p{step.Actor} {step.Kind} {step.Source?.Card ?? "-"}"
                    + $" -> {step.Target?.Card ?? "-"} : ok");

            // 本地玩家发出了选项，日志里却没有跟来动作块，记录到这一步为止、final 和这一步之前一样：
            // 这一下没有结算（对局在同一刻结束了），没有什么可重演的。
            if (UnresolvedLastOption(game, record, s))
            {
                report.Notes.Add($"step {number}: the log has no action block for this option and nothing changed after it; nothing to replay");
                break;
            }

            snapshots.Add(new Snapshot { StepIndex = s, Game = game.CloneExact() });
            snapshots.RemoveAll(snap => snap.StepIndex < s - 1);

            CompareLegal(game, record, s, report);
            AdoptHeroPowers(game, step.State, record, report);

            string error;
            try
            {
                error = ExecuteStep(game, record, s, report, onDecision);
            }
            catch (Exception caught) when (continueOnMismatch)
            {
                // 接着比时引擎抛了（没实现的英雄牌、塞不下的召唤……）也当这一步做不了：记下来，往下走。
                error = $"the engine threw {caught.GetType().Name}: {caught.Message}";
            }
            if (error != null)
            {
                // 决定清单在挂起的选择之外是确定的，重掷随机数救不了它；只有选择本身是随机的（抽样本、发现），
                // 那时选择还挂着：单独的 choice 步回到开着它的上一步之前，动作里带着的选择回到这一步之前。
                int baseStep = HasPendingChoice(game) ? (step.Kind == "choice" ? s - 1 : s) : -1;
                var pick = DeckPick(record, s);
                (int Player, List<string> Cards)? plant = pick.HasValue ? (pick.Value.Player, new List<string> { pick.Value.Card }) : null;
                if (baseStep >= 0 && (retry = TryRetry(record, report, snapshots, baseStep, s, plant, onDecision)) != null)
                {
                    game = retry;
                    continue;
                }
                if (!continueOnMismatch)
                {
                    Fail(report, s, step.Turn, new[] { error });
                    return;
                }
                // 接着比：这一步做不了（引擎没有这张卡、来源不在场上……）。记下来、跳过它。它的结果在下一段状态里：
                // 先把引擎推进到那儿（下一份状态不是在答一个选择时，挂着的选择答掉；落下的回合结束掉），再照那段状态
                // 校正，下一步从记录里的状态出发。
                report.Mismatches.Add($"step {number} (turn {step.Turn}): cannot replay: {error}");
                NoteFirst(report, s, step.Turn);
                if (arrived) report.StepsClean--;
                var next = s + 1 < record.Steps.Count ? record.Steps[s + 1] : null;
                var nextState = next?.State ?? record.Final;
                if (nextState != null)
                {
                    if (next?.Kind != "choice") Unstick(game);
                    CatchUp(game, nextState.Turn);
                    Resync(game, nextState, record, report, step, s);
                    IgnoreLeftovers(game, nextState, record, report, number);
                }
                continue;
            }
            // 这一步走通了：替身发现的选择要是把点名的牌落在了棋盘上（选项实体被召唤吃掉的那一类），
            // 趁下一步比较之前按可见结果采用（AdoptPickOutcome）。
            if (report != null)
                AdoptPickOutcome(game, record, s, report);
        }

        // 一步都没有的记录（对局在第一步之前就结束了，对方投了）：没有「最后一步」可对齐，直接比 final。
        // 终局的手牌对齐照 final 摆（不是最后一步之前的状态：最后一步打出的那张会被塞回去，见 AlignFinalHand）。
        AlignFinalHand(game, record, report);
        foreach (int player in new[] { 1, 2 })
            AlignHandCosts(game, player, record.Final?.Player(player)?.Costs, report);
        var finalDiffs = CompareState(game, record.Final, local, report, !IsEngineRecord(record));
        if (finalDiffs.Count != 0 && !continueOnMismatch)
        {
            report.Stage = "final";
            report.FirstMismatchStep = record.Steps.Count;
            report.FirstMismatchTurn = record.Final.Turn;
            report.Details.AddRange(finalDiffs.Select(d => $"final: {d}"));
            return;
        }
        int recordWinner = record.Result?.Winner ?? 0;
        int engineWinner = game.Player1.PlayState == PlayState.WON ? 1 : game.Player2.PlayState == PlayState.WON ? 2 : 0;
        report.WinnerLine = $", winner {engineWinner} = record {recordWinner}";
        if (continueOnMismatch)
        {
            // 走到头了：第一处对不上的地方照旧报在 FirstMismatchStep 上（外面按它算对没对上），差异都在 Mismatches 里。
            report.WinnerLine = $", engine's winner {engineWinner}, record's {recordWinner}";
            if (finalDiffs.Count != 0)
                report.Mismatches.Add($"final (turn {record.Final.Turn}): {string.Join("; ", finalDiffs.Take(8))}");
            if (recordWinner != 0 && engineWinner != recordWinner && !(engineWinner == 0 && !AnyoneDead(record.Final)))
            {
                report.WinnerLine = $", winner engine {engineWinner} vs record {recordWinner}";
                report.Mismatches.Add(report.WinnerLine);
            }
            report.Continued = true;       // 不再中途停：记录的步骤总是走完（最后一步没有动作块那种照旧算走完）
            if (report.Mismatches.Count != 0 && report.FirstMismatchStep < 0)
            {
                report.Stage = "final";
                report.FirstMismatchStep = record.Steps.Count;
                report.FirstMismatchTurn = record.Final.Turn;
            }
            if (report.Mismatches.Count != 0)
            {
                report.StepsCompared = Math.Max(report.StepsCompared, report.FirstMismatchStep);
                report.StepsMatched = report.FirstMismatchStep;
                return;
            }
            report.StepsCompared = report.StepsMatched = record.Steps.Count;
            return;
        }
        report.StepsCompared = report.StepsMatched = record.Steps.Count;
        if (recordWinner == 0 || engineWinner == recordWinner) return;
        if (engineWinner == 0 && !AnyoneDead(record.Final))
        {
            // 日志里没有投降这一步：真实对局常常是对面投降、掉线结束的，记录的步骤到不了“分出胜负”的那一下。
            // 最后的状态都对上了，引擎的对局还开着，也没人死：这不算对不上。
            report.WinnerLine = $", record's winner {recordWinner}, the engine's game still open (it ended outside the recorded steps)";
            report.Notes.Add("the record's game ended outside the recorded steps (a concede leaves no step); the engine's game still open");
        }
    }

    // 引擎这边的对局已经分出胜负、记录还在走（上一处多算的伤害把人打死了，照记录校正之后没人死）：把对局接回来。
    // 引擎跑到了记录前面（回合数多了）是退不回去的。
    private static void Revive(Game game)
    {
        if (game.Step != Step.FINAL_GAMEOVER) return;
        game.Step = Step.MAIN_ACTION;
        game.NextStep = Step.MAIN_ACTION;
        game.Player1.PlayState = PlayState.PLAYING;
        game.Player2.PlayState = PlayState.PLAYING;
    }

    // 接着比时引擎的回合落在了记录后面（有一步结束回合没做成）：替现在的这个玩家结束回合，直到回合数追上要到的那个。
    // 追不上（挂着选择、没有结束回合这个动作）就算了，那一步照常记成做不了。
    private static void CatchUp(Game game, int turn)
    {
        for (int i = 0; i < 8 && game.Turn < turn && !HasPendingChoice(game); i++)
        {
            var end = Runner.Legal(game).OfType<EndTurnTask>().FirstOrDefault();
            if (end == null || !Runner.Act(game, end)) return;
        }
    }

    // 一步做不了之后引擎里可能挂着没人答的选择（这一步的，或者上一步留下的），后面每一步都会卡在它上面：
    // 照第一项答掉，让对局能往下走。答错了不要紧，下一步之前照记录校正。
    private static void Unstick(Game game)
    {
        for (int i = 0; i < 4 && HasPendingChoice(game); i++)
        {
            var offer = Runner.Legal(game).OfType<ChooseTask>().FirstOrDefault();
            if (offer == null || !Runner.Act(game, offer)) return;
        }
    }

    private static void NoteFirst(ReplayReport report, int s, int turn)
    {
        if (report.FirstMismatchStep >= 0) return;
        report.FirstMismatchStep = s;
        report.FirstMismatchTurn = turn;
    }

    // 接着比时一处差异写成一行：第几步、之前那一步是谁的什么动作、差在哪。差异多半是上一步的效果带来的，
    // 按这一行里的那张卡归并，就是「哪些卡引擎做错了」的清单。
    private static string MismatchLine(ReplayRecord record, int s, List<string> diffs)
    {
        var step = record.Steps[s];
        var before = s > 0 ? record.Steps[s - 1] : null;
        string action = before == null ? "the start" : $"step {s} (turn {before.Turn}) p{before.Actor} {before.Kind}/{before.Block ?? "-"}"
            + $" {before.Source?.Card ?? "-"} -> {before.Target?.Card ?? "-"}{(before.PickedCard != null ? $" pick {before.PickedCard}" : "")}";
        return $"step {s + 1} (turn {step.Turn}) after {action}: {string.Join("; ", diffs.Take(8))}{(diffs.Count > 8 ? $" (+{diffs.Count - 8})" : "")}";
    }

    // 记录里玩家现在的英雄技能引擎里认得（有行为），引擎里现在的却是另一张：照记录换过来。皮肤技能引擎里没有行为
    // （记录里的 CS2_056_H1 和引擎里的 HERO_07bp 是同一个技能），这样的不比。真实对局里技能被换过（对手牌库里的
    // SW_448 对战开始时换成心灵尖刺）：记录里没有牌表，引擎那边这张牌不在牌库里，换技能是在引擎外面补的，记一笔。
    // 画/装饰变体 ID 的装载翻译：记录里所有点名的卡（换牌/抽牌/打出/拾取/牌库底/牌库离开、手牌/场上/
    // 英雄技能/武器）都过一遍 ReplayCapture.Cosmetic。记录对象是本次重演私有的，就地改写。
    private static void TranslateCosmetics(ReplayRecord record)
    {
        if (record == null) return;
        foreach (var mull in record.Mulligan?.Values ?? Enumerable.Empty<MulliganInfo>())
        {
            if (mull.Opening != null) mull.Opening = mull.Opening.Select(Cosm).ToList();
            if (mull.Keep != null) mull.Keep = mull.Keep.Select(Cosm).ToList();
            if (mull.Draws != null) mull.Draws = mull.Draws.Select(d => d.Card == null ? d : new DrawEntry(d.Player, Cosm(d.Card), d.Tag)).ToList();
        }
        foreach (var step in record.Steps ?? new List<StepInfo>())
        {
            if (step.Source?.Card != null) step.Source.Card = Cosm(step.Source.Card);
            if (step.Target?.Card != null) step.Target.Card = Cosm(step.Target.Card);
            if (step.Pick != null) step.Pick = step.Pick.Select(Cosm).ToList();
            if (step.Draws != null) step.Draws = step.Draws.Select(d => d.Card == null ? d : new DrawEntry(d.Player, Cosm(d.Card), d.Tag)).ToList();
            if (step.DeckBottom != null) step.DeckBottom = step.DeckBottom.ToDictionary(kv => kv.Key, kv => kv.Value.Select(Cosm).ToList());
            if (step.DeckOut != null) step.DeckOut = step.DeckOut.ToDictionary(kv => kv.Key, kv => kv.Value.Select(Cosm).ToList());
            TranslateState(step.State);
        }
        TranslateState(record.Final);
    }

    private static void TranslateState(StateInfo state)
    {
        if (state == null) return;
        foreach (int p in new[] { 1, 2 })
        {
            var pl = state.Player(p);
            if (pl == null) continue;
            if (pl.Hand != null) pl.Hand = pl.Hand.Select(Cosm).ToList();
            if (pl.Board != null) foreach (var m in pl.Board) m.Card = Cosm(m.Card);
            if (pl.Power?.Card != null) pl.Power.Card = Cosm(pl.Power.Card);
            if (pl.Weapon?.Card != null) pl.Weapon.Card = Cosm(pl.Weapon.Card);
        }
    }

    private static string Cosm(string id) => ReplayCapture.Cosmetic(id);

    // 记录里这只随从的出场状态：从这一步之后的状态起找打出去的那只（卡名 = 记录点名的 ID），最后落到 final。
    private static MinionState RecordedMinion(ReplayRecord record, int s, int actor, string id)
    {
        for (int i = s + 1; i < record.Steps.Count; i++)
        {
            var hit = record.Steps[i].State?.Player(actor)?.Board?.FirstOrDefault(m => m.Card == id);
            if (hit != null) return hit;
        }
        return record.Final?.Player(actor)?.Board?.FirstOrDefault(m => m.Card == id);
    }

    private static void AdoptHeroPowers(Game game, StateInfo expected, ReplayRecord record, ReplayReport report)
    {
        if (IsEngineRecord(record) || expected == null) return;
        foreach (int p in new[] { 1, 2 })
        {
            var power = expected.Player(p)?.Power;
            string want = power?.Card;
            var current = Player(game, p).Hero.HeroPower;
            if (want == null || current == null || ReplayCapture.SameCard(current.Card.Id, want)) continue;
            Card card = ReplayCapture.CardOf(want);
            // 记录里的 ID 折回去就是槽里这张卡（别名把皮肤技能 ID 解析到了本体）：不换——换会另起一个实体，
            // 用没用过的标记就丢了（2026-12-18 别名分支上三局 power.used 的回退就是这个）。
            if (card == null || !card.Implemented || card == current.Card) continue;
            // 用没用过的标记照记录换牌前的那一刻写回（owner 2026-12-18 的裁决 #4：从记录的状态拿，和 Resync
            // 同一条规矩）；ReplaceHeroPower 另起新实体、旧的那个带着 used 一起进了旁区，不写回就是 False。
            // 这一步的动作要用它的话引擎自己会再写 1。
            bool used = power.Used;
            new SabberStoneCore.Tasks.SimpleTasks.ReplaceHeroPower(card).Process(game, current.Controller, current, null, null);
            if (Player(game, p).Hero.HeroPower != null)
                Player(game, p).Hero.HeroPower[GameTag.EXHAUSTED] = used ? 1 : 0;
            report.Notes.Add($"p{p}'s hero power set to {want} as the record says (the engine had {current.Card.Id};"
                + " the card that swapped it is in a deck the record does not carry)");
        }
    }

    // 接着比时照记录校正引擎的可见状态，让下一步从记录里的状态出发：之后还对不上，就是那一步自己的事，不是上一处的后遗症。
    // 校正的是英雄（血、护甲、攻击力、冰冻、免疫）、法力、牌库张数、英雄技能用没用过、手牌（张数；本地方逐张点名，
    // 连费用）、战场（哪些随从、攻、血、旗标）和武器。推不出来的只有奥秘是哪几张（记录只有张数）：引擎里多了的拿走，
    // 少了的补不上，那一项这一局里不再比。
    private static void Resync(Game game, StateInfo expected, ReplayRecord record, ReplayReport report, StepInfo done, int afterStep)
    {
        if (expected == null) return;
        bool logRecord = !IsEngineRecord(record);
        UnscriptDraws(game, done);
        foreach (int p in new[] { 1, 2 })
        {
            var want = expected.Player(p);
            var player = Player(game, p);
            if (want == null) continue;
            var hero = player.Hero;
            if (want.Hero != null)
            {
                // 血量是底血减去已受的伤：降就加伤，升就抬底血（已有的伤不动）。
                if (hero.Health != want.Hero.Health)
                {
                    if (hero.BaseHealth >= want.Hero.Health) hero.Damage = hero.BaseHealth - want.Hero.Health;
                    else hero.BaseHealth = want.Hero.Health + hero.Damage;
                }
                hero.Armor = want.Hero.Armor;
                hero[GameTag.FROZEN] = want.Hero.Frozen ? 1 : 0;
                hero[GameTag.IMMUNE] = want.Hero.Immune ? 1 : 0;
            }
            if (player.DeckZone.Count != want.Deck) DeckScripting.Resize(game, player, want.Deck);
            ResyncWeapon(player, want.Weapon, logRecord, report);
            if (want.Hero != null)
            {
                // 英雄的攻击力读出来是自己的一路加上武器的（轮到他时）：先照记录写一次，读出来多出的就是武器那一路，
                // 再从写进去的数里把它减掉，读出来才是记录的数。
                hero.AttackDamage = want.Hero.Attack;
                int excess = hero.AttackDamage - want.Hero.Attack;
                if (excess != 0) hero.AttackDamage = want.Hero.Attack - excess;
            }
            ResyncHand(player, want, p == record.LocalPlayer, report);
            ResyncBoard(player, p, want.Board, report, record, afterStep);
            ResyncSecrets(player, want.Secrets, $"p{p}.secrets", report);
            if (want.Power != null && hero.HeroPower != null)
                hero.HeroPower[GameTag.EXHAUSTED] = want.Power.Used ? 1 : 0;
            player[GameTag.TEMP_RESOURCES] = 0;
            // 水晶可以超过 10（owner 2026-12-20 的裁决）：贴记录的法力时把上限也抬到不低于它，不然回合
            // 开始长水晶又把总水晶压回引擎的 10，下一步照旧对不上（AdoptHiddenMana 同一条路）。
            if (want.Mana > player[GameTag.MAXRESOURCES]) player[GameTag.MAXRESOURCES] = want.Mana;
            player[GameTag.RESOURCES] = want.Mana;
            player[GameTag.RESOURCES_USED] = Math.Max(0, want.Mana - want.ManaLeft);
        }
    }

    // 手牌照记录摆，整只手按记录的次序重排。对手的手记录里只有张数（没揭晓）：原来的牌各就各位，多的收到一旁，
    // 少的补填充卡。本地方的手逐张点名：点名的位置放那张牌——这一格已经是它就不动，不然从没点名的位置上挪一张过来
    // （带着自己的费用），再没有就另起一张（引擎没有的卡用填充卡占着，记进 MissingCards）；没点名的位置留原来在那儿的牌，
    // 或者多出来的牌。费用照记录里有的。进出手牌走手牌区自己的 Add / Remove。
    private static void ResyncHand(Controller player, PlayerState want, bool named, ReplayReport report)
    {
        var names = want.Hand ?? new List<string>();
        var pool = player.HandZone.Select(card => (IPlayable)card).ToList();
        bool Fits(IPlayable slot, string id)
        {
            Card card = ReplayCapture.CardOf(id);
            return card == null ? DeckScripting.IsFillerId(slot.Card.Id) : ReplayCapture.SameCard(slot.Card.Id, id);
        }
        var target = new List<IPlayable>();
        var used = new HashSet<int>();
        for (int i = 0; i < names.Count; i++)
        {
            IPlayable pick = null;
            // 记录点名的牌（哪一方都一样：对手被亮过的手牌日志里也有名字）就种那张——owner 2026-12-18 的
            // 规矩：后续出现过的卡就是那一张。named 只在名字解析不出来时决定要不要记 MissingCards。
            if (names[i] != null)
                pick = pool.Where(card => !used.Contains(card.Id) && Fits(card, names[i]))
                    // 这儿本来就有的先留用；其次是没点名位置上的；最后是放错了位置的（它那一格要的是别的牌）。
                    .OrderBy(card => card.ZonePosition == i ? 0
                        : names.Count > card.ZonePosition && names[card.ZonePosition] != null && Fits(card, names[card.ZonePosition]) ? 2 : 1)
                    .ThenBy(card => card.ZonePosition)
                    .FirstOrDefault();
            // 点名的槽位只收点名的那张（上面没找到就 882 另起一张种进去）；没点名的槽位才从现有的牌里按次序坐。
            if (pick == null && names[i] == null)
                pick = pool.Where(card => !used.Contains(card.Id))
                    .OrderBy(card => card.ZonePosition == i ? 0 : DeckScripting.IsFillerId(card.Card.Id) ? 1 : 2)
                    .ThenBy(card => card.ZonePosition)
                    .FirstOrDefault();
            if (pick == null)
            {
                Card card = names[i] != null ? ReplayCapture.CardOf(names[i]) : null;
                if (card == null)
                {
                    if (names[i] != null) report?.MissingCards.Add(names[i]);
                    card = DeckScripting.FillerCard();
                }
                pick = Entity.FromCard(player, card);
            }
            used.Add(pick.Id);
            target.Add(pick);
        }
        foreach (var card in pool)
            if (!used.Contains(card.Id))
            {
                player.HandZone.Remove(card);
                player.SetasideZone.Add(card);
            }
        foreach (var card in target)
            if (card.Zone != null) player.HandZone.Remove(card);
        for (int i = 0; i < target.Count; i++) player.HandZone.Add(target[i], i);
        var costs = want.Costs;
        if (!named || costs == null) return;
        for (int i = 0; i < names.Count && i < costs.Count; i++)
            if (names[i] != null && costs[i] is int cost && ReplayCapture.CardOf(names[i]) != null && player.HandZone[i].Cost != cost)
                player.HandZone[i].Cost = cost;
    }
    // 战场照记录摆：位置上一一对得上（卡、是不是地标）时只改攻、血和旗标；对不上就把引擎里的都撤到一旁，按记录的次序
    // 逐个放进去。进场走战场区自己的 Add：光环照常生效，召唤和进场触发不跑。摆进去的随从没有原来的附魔和触发，
    // 往下靠的是这里写上的数字。补插进来的随从照记录醒来（RecordShowsAttack）：记录里它这一回合还发起过攻击的，
    // EXHAUSTED 那一行不可信——不叫醒的话引擎把它当这回合召唤的，攻击那一步就做不了。
    private static void ResyncBoard(Controller player, int playerNumber, List<MinionState> want, ReplayReport report,
        ReplayRecord record, int afterStep)
    {
        want ??= new List<MinionState>();
        var have = player.BoardZone.Slots.ToList();
        bool alike = have.Count == want.Count;
        for (int i = 0; alike && i < want.Count; i++)
            alike = ReplayCapture.SameCard(have[i].Card.Id, want[i].Card) && (have[i] is BoardObject) == (want[i].Kind == "LOCATION");
        if (!alike)
        {
            foreach (var entity in have)
            {
                ((IZone)player.BoardZone).Remove(entity);
                player.SetasideZone.Add(entity);
            }
            for (int i = 0; i < want.Count; i++)
            {
                Card card = ReplayCapture.CardOf(want[i].Card);
                if (card == null)
                {
                    card = DeckScripting.FillerCard();
                    report?.MissingCards.Add(want[i].Card);
                }
                var entity = Entity.FromCard(player, card);
                if (entity is BoardObject location) player.BoardZone.Add(location, i);
                else player.BoardZone.Add((Minion)entity, i);
            }
            have = player.BoardZone.Slots.ToList();
        }
        for (int i = 0; i < want.Count; i++) Fit(have[i], want[i]);
        if (!alike)
            for (int i = 0; i < want.Count; i++)
                if (have[i] is Minion planted && planted.IsExhausted && want[i]?.Card != null
                    && RecordShowsAttack(record, afterStep, playerNumber, i + 1, want[i].Card))
                {
                    planted.IsExhausted = false;
                    NoteOnce(report, $"planted awake p{playerNumber} {i + 1} {want[i].Card}",
                        $"p{playerNumber}'s board[{i + 1}] ({want[i].Card}) was planted by the resync and the record shows it"
                        + " attacking this turn, so it was planted awake (the record's exhausted row is not trustworthy there)");
                }
    }

    // 补插进来的随从醒不醒的硬凭据（F2）：记录在 afterStep 之后、还是同一个回合的步里，p{player} 棋盘第 pos 格
    // （1 基）上那张 card 有没有发起过攻击（来源是那张随从、带目标的动作步）。攻击只打对面：目标属于行动方
    // 自己一方的行不是攻击（古神激活那类——来源 MINION、目标己方，那是激活打开的选择要问的目标）——算成攻击
    // 会把刚补插的随从错误叫醒。没有就不动：失调照记录。
    private static bool RecordShowsAttack(ReplayRecord record, int afterStep, int player, int pos, string card)
    {
        if (record == null || afterStep < 0 || afterStep + 1 >= record.Steps.Count) return false;
        int turn = record.Steps[afterStep + 1].Turn;
        for (int i = afterStep + 1; i < record.Steps.Count && record.Steps[i].Turn == turn; i++)
        {
            var src = record.Steps[i].Source;
            if (record.Steps[i].Actor != player || record.Steps[i].Target == null
                || record.Steps[i].Target.Player is not int owner || owner == player
                || src?.Kind != "MINION" || src.Pos != pos || !ReplayCapture.SameCard(src.Card, card)) continue;
            return true;
        }
        return false;
    }

    // 强制换卡/补插的随从醒来（F2，ResyncBoard 同一条路）：记录里它这一回合还发起过攻击就把召唤失调摘掉
    // （EXHAUSTED 那一行对补插的随从不可信，攻击行才是硬凭据）。记录没有攻击行就不动：失调照记录。
    private static void WakePlantedMinion(BoardZone board, ReplayRecord record, int afterStep, int player, int slot,
        MinionState wantMinion)
    {
        if (wantMinion == null || board.GetSlot(slot) is not Minion planted || !planted.IsExhausted
            || !RecordShowsAttack(record, afterStep, player, slot + 1, wantMinion.Card)) return;
        planted.IsExhausted = false;
    }

    // 一个场上实体照记录改：攻、血（降就加伤，升就抬底血）、旗标、这回合还能不能动。
    private static void Fit(IPlayable entity, MinionState want)
    {
        if (entity is BoardObject location)
        {
            location[GameTag.DAMAGE] = location[GameTag.HEALTH] - want.Health;
        }
        else if (entity is Minion minion)
        {
            // 攻击力读出来带着光环：先照记录写一次，读出来多出的就是光环那一路，再从写进去的数里减掉。
            minion.AttackDamage = want.Attack;
            int excess = minion.AttackDamage - want.Attack;
            if (excess != 0) minion.AttackDamage = want.Attack - excess;
            if (minion.BaseHealth >= want.Health) minion.Damage = minion.BaseHealth - want.Health;
            else minion.BaseHealth = want.Health + minion.Damage;
            minion.HasTaunt = want.Taunt;
            minion.HasDivineShield = want.Shield;
            minion.HasStealth = want.Stealth;
            minion.IsFrozen = want.Frozen;
            minion.IsSilenced = want.Silenced;
            minion.IsImmune = want.Immune;
            minion.HasWindfury = want.Windfury;
            minion[GameTag.REBORN] = want.Reborn ? 1 : 0;
            minion.ToBeDestroyed = false;
        }
        if (entity is Character figure)
            figure.NumAttacksThisTurn = want.Exhausted ? CombatRules.AttackLimit(figure) : 0;
        entity.IsExhausted = want.Exhausted;
    }

    // 重演第一次照记录摆这把武器时的耐久底数：日志生成的记录没有耐久的基数，记的是用掉几点（不大于 0 的差，
    // CompareWeapon），剩余 = 首见底数 + 差。底数记在武器实体自己的内部标签上（克隆带着它走，照
    // DiscoverRealRules 那批内部标签的写法；32420 无人用）——之前拿「现在的底数」加差，每摆一次底数被蚀掉
    // 一层（引擎 1、记录 -3、再 0 那类），首见的底数才是稳定的基数。
    private const GameTag DurabilityBase = (GameTag)32420;

    // 武器照记录摆：记录里没有就卸掉，有就对上卡、攻击力、耐久。换武器走英雄自己的装备和卸下（Hero.AddWeapon /
    // RemoveWeapon）。日志记录的剩余写成 DAMAGE（Durability 读出来是 DURABILITY - DAMAGE），底数不再动。
    private static void ResyncWeapon(Controller player, WeaponState want, bool logRecord, ReplayReport report)
    {
        var hero = player.Hero;
        Weapon weapon = hero.Weapon;
        if (want == null)
        {
            if (weapon != null) hero.RemoveWeapon();
            return;
        }
        if (weapon == null || !ReplayCapture.SameCard(weapon.Card.Id, want.Card))
        {
            Card card = ReplayCapture.CardOf(want.Card);
            if (weapon != null) hero.RemoveWeapon();
            if (card == null)
            {
                report?.MissingCards.Add(want.Card);
                return;
            }
            if (Entity.FromCard(player, card) is Weapon forged) hero.AddWeapon(forged);
            if ((weapon = hero.Weapon) == null) return;
        }
        weapon.AttackDamage = want.Attack;
        if (logRecord && want.Durability <= 0)
        {
            if (weapon[DurabilityBase] == 0) weapon[DurabilityBase] = weapon[GameTag.DURABILITY];
            int left = weapon[DurabilityBase] + want.Durability;
            weapon[GameTag.DAMAGE] = weapon[GameTag.DURABILITY] - left;
            weapon.ToBeDestroyed = false;
            return;
        }
        weapon[GameTag.DAMAGE] = 0;
        weapon.Durability = want.Durability;
        weapon[DurabilityBase] = 0;
        weapon.ToBeDestroyed = false;
    }

    // 校正之前：done 那一步抽掉的牌原先摆在牌库顶等着（ScriptDecks 先摆牌库、后找动作），引擎没把它们抽走时
    // （那一步做不了，或者引擎里的那张卡不抽），它们还在顶上。从顶上拿掉：不拿的话它们占着位置，往后摆上来的抽牌
    // 都压在它们上面，牌库见底时就没有填充卡可换了。只看顶上那几格（张数是那一步抽的张数），别处的同名牌不动。
    private static void UnscriptDraws(Game game, StepInfo done)
    {
        if (done?.Draws == null) return;
        foreach (int p in new[] { 1, 2 })
        {
            var drawn = Multiset(done.DrawsOf(p).Where(entry => entry.Tag == null && entry.Card != null).Select(entry => entry.Card));
            if (drawn.Count == 0) continue;
            var player = Player(game, p);
            var deck = player.DeckZone;
            int depth = drawn.Values.Sum();
            for (int i = deck.Count - 1; i >= 0 && depth > 0; i--, depth--)
            {
                var card = deck[i];
                string known = drawn.Keys.FirstOrDefault(id => ReplayCapture.SameCard(card.Card.Id, id));
                if (known == null || drawn[known] == 0) continue;
                drawn[known]--;
                deck.Remove(card);
                player.SetasideZone.Add(card);
            }
        }
    }
    // 一条出入说的是哪一项："p1.costs[4] engine 8 vs record 9" 说的是 p1.costs[4]。
    private static string Field(string diff) => diff.Split(" engine ")[0];

    // 校正之后还剩的出入（推不出来的：奥秘是哪几张、随着局面浮动的费用……）在这一局里不再比，只记一笔。
    // 不这样的话它会在后面每一步再报一次，把清单淹了。回合数不算：那要看引擎追不追得上，每一步都得比。
    private static void IgnoreLeftovers(Game game, StateInfo state, ReplayRecord record, ReplayReport report, int number)
    {
        var left = CompareState(game, state, record.LocalPlayer, report, !IsEngineRecord(record))
            .Where(diff => !diff.StartsWith("turn ")).ToList();
        if (left.Count == 0) return;
        foreach (string diff in left) report.Ignored.Add(Field(diff));
        report.Notes.Add($"step {number}: after the state was reset to the record these still differ, and are not compared again in this"
            + $" record: {string.Join("; ", left.Take(6))}{(left.Count > 6 ? $" (+{left.Count - 6})" : "")}");
    }

    // 奥秘记录里只有张数：引擎里多了的从最后一个起拿走；拿不够（任务、任务线也占着位）或者少了的补不上，
    // 那一项这一局里不再比（CompareState 看 Ignored），只记一笔。
    private static void ResyncSecrets(Controller player, int want, string field, ReplayReport report)
    {
        // 真爱永恒（ETC_335）也算一枚（CompareState 同一把尺子）：它不在奥秘区，摘不走，数进来就行。
        int extra = player.AppliedEnchantments?.Any(enchantment =>
            ReplayCapture.SameCard(enchantment.Card.Id, "ETC_335e")) == true ? 1 : 0;
        while (player.SecretZone.OccupiedSecretSlots + extra > want && player.SecretZone.LastOrDefault() is Spell secret)
        {
            player.SecretZone.Remove(secret);
            player.SetasideZone.Add(secret);
        }
        if (player.SecretZone.OccupiedSecretSlots + extra == want || report == null || !report.Ignored.Add(field)) return;
        report.Notes.Add($"{field}: engine {player.SecretZone.OccupiedSecretSlots + extra} where the record says {want}; the record carries"
            + " only the number of secrets, so the state was reset without them and this count is not compared again");
    }

    private static void Fail(ReplayReport report, int s, int turn, IEnumerable<string> details)
    {
        report.FirstMismatchStep = s;
        report.FirstMismatchTurn = turn;
        report.StepsMatched = s;
        report.Details.AddRange(details);
    }

    private static bool AnyoneDead(StateInfo state) =>
        state != null && new[] { state.P1, state.P2 }.Any(player => player?.Hero != null && player.Hero.Health <= 0);

    private static bool UnresolvedLastOption(Game game, ReplayRecord record, int s)
    {
        var step = record.Steps[s];
        return step.Kind == "option" && step.Block == null && !IsSelfTarget(step)
            && s == record.Steps.Count - 1 && record.Final != null
            && CompareState(game, record.Final, record.LocalPlayer, null, !IsEngineRecord(record)).Count == 0;
    }

    // 交易那一步的目标是它自己（交易没有动作块）。
    private static bool IsSelfTarget(StepInfo step) =>
        step.Target != null && step.Source != null && step.Target.Zone == step.Source.Zone
        && step.Target.Pos == step.Source.Pos && ReplayCapture.SameCard(step.Target.Card, step.Source.Card);

    // 一步执行不了或状态对不上时：回到那一步之前的快照，把这一段重做一遍，第一条比过去的流算赢。两类：
    //  - 带着随机的效果（抽样本、发现、洗回）：先试“如数取走 k 个随机数”，再试换一条独立种子的流
    //    （CloneForSimulation，作用等于先取走一大把随机数）；
    //  - 记录里没有牌表，牌库里少了一张该有的牌：从牌库里发现（pick 点名的牌是 deck 里挑走的，见 DeckPick）、
    //    或者自己从牌库里跳出来的牌（见 DeckOuts）。把它补种进牌库，先照原流重做（第一次一个随机数也不取：
    //    这样的牌多是确定性地被带出来的），不对再换流。
    // 重做这一段时每一步之前都重新拍快照：后面各步再要对不上，回到的是这条流上的快照。
    // 返回重做出来的那一局；没有一条流比得过返回 null，调用方手里的那一局不动。
    private static Game TryRetry(ReplayRecord record, ReplayReport report, List<Snapshot> snapshots,
        int baseStep, int failedStep, (int Player, List<string> Cards)? plant, Action<ReplayDecision> onDecision = null)
    {
        if (baseStep < 0) return null;
        var snapshot = snapshots.FirstOrDefault(snap => snap.StepIndex == baseStep);
        if (snapshot == null) return null;
        if (plant.HasValue && plant.Value.Cards.Any(card => ReplayCapture.CardOf(card) == null)) return null;
        for (int k = 1; k <= 128; k++)
        {
            Game clone;
            string how;
            if (plant.HasValue)
            {
                var seeded = plant.Value;
                clone = snapshot.Game.CloneExact();
                if (!DeckScripting.PlantBottom(clone, seeded.Player, seeded.Cards)) return null;
                BurnRandom(clone, k - 1);
                how = $"{k - 1} random draws burned, [{string.Join(", ", seeded.Cards)}] planted in p{seeded.Player}'s deck";
            }
            else if (k <= 64)
            {
                clone = snapshot.Game.CloneExact();
                BurnRandom(clone, k);
                how = $"{k} random draws burned";
            }
            else
            {
                clone = snapshot.Game.CloneForSimulation(k - 63);
                how = $"reseeded ({k - 63})";
            }
            var taken = new List<Snapshot>();
            // 这一遍试走的决定先收着：只有真被采用的那一遍（换流成功、局面已对上）才发给采样钩子，
            // 试错路上那些没被采纳的克隆局面不该进样本。
            var walked = new List<ReplayDecision>();
            bool ok = true;
            for (int i = baseStep; ok && i <= failedStep; i++)
            {
                taken.Add(new Snapshot { StepIndex = i, Game = clone.CloneExact() });
                ok = ReplayOneOnClone(clone, record, i, walked);
            }
            if (!ok) continue;
            snapshots.RemoveAll(snap => snap.StepIndex >= baseStep);   // 换了流，后面的快照都是旧局的了
            snapshots.AddRange(taken);
            report.StepsCompared = report.StepsMatched = failedStep + 1;
            report.Retries.Add($"step {failedStep + 1}: matched on retry ({how})");
            if (onDecision != null) foreach (var decision in walked) onDecision(decision);
            return clone;
        }
        return null;
    }

    // 记录里没有答案的挂起选择（对手回合开始的「感知宝珠」SCH_259 那类：选择是私有的，日志里没有
    // CHOICE 块，记录就没有这一步），重演照第一项答（「留住牌」），真实对局答的是别的项——下一步
    // 之前武器耐久就对不上（诊断 b 的 game-2026_12_14_19_14_53-17）。把上一步重走一遍，无记录答案的
    // 选择照第 alt+1 项答（ExecuteStep 的 altAnswer），这一步之前能对上就收。只有日志记录走
    // （引擎记录的每个选择记录里都有答案）；至多五遍试走，比随机重试便宜，排在梯子最前面。
    private static Game TryAlternateAnswer(ReplayRecord record, ReplayReport report, List<Snapshot> snapshots,
        int failedStep, Action<ReplayDecision> onDecision = null)
    {
        if (IsEngineRecord(record) || failedStep <= 0) return null;
        var snapshot = snapshots.FirstOrDefault(snap => snap.StepIndex == failedStep - 1);
        if (snapshot == null) return null;
        // alt 上限 4：克苏恩之眼那类四选（BE_013t1..t5 里 t5 在第 5 项）也盖得住，五遍试走封顶。
        for (int alt = 1; alt <= 4; alt++)
        {
            Game clone = snapshot.Game.CloneExact();
            if (!ReplayOneOnClone(clone, record, failedStep - 1, null, alt)) continue;
            // 选择要是那一步末尾还挂着（开在回合滚动里），照 alt 答掉再比。
            bool answered = true;
            for (int i = 0; i < 4 && HasPendingChoice(clone); i++)
            {
                var legal = Runner.Legal(clone).OfType<ChooseTask>().ToList();
                var offer = legal.Count > alt ? legal[alt] : legal.FirstOrDefault();
                if (offer == null || !Runner.Act(clone, offer)) { answered = false; break; }
            }
            if (!answered) continue;
            var taken = new List<Snapshot> { new Snapshot { StepIndex = failedStep - 1, Game = snapshot.Game.CloneExact() } };
            // 这一遍试走的决定先收着，采纳了才发采样钩子（和 TryRetry 同一规矩）。
            var walked = new List<ReplayDecision>();
            if (!ReplayOneOnClone(clone, record, failedStep, walked, alt)) continue;
            snapshots.RemoveAll(snap => snap.StepIndex >= failedStep - 1);
            snapshots.AddRange(taken);
            report.StepsCompared = report.StepsMatched = failedStep + 1;
            report.Retries.Add($"step {failedStep + 1}: matched on retry (a choice the record has no answer for was answered"
                + $" with option {alt + 1})");
            if (onDecision != null) foreach (var decision in walked) onDecision(decision);
            return clone;
        }
        return null;
    }

    // 随机召唤的烧随机数搜索撞不中大池：记录与重演同一副卡表，记录里被召出的那张必然在池里，只是
    // 64 次烧加 65 次重播种的样本量在几百张的池里碰不到它（2026-12-15，恩佐斯批次 25 张可收集卡进池后
    // league-replay 的 seed 103 第 81 步就是这一类）。走强制：把上一步执行出来，对「上一步之前不在场上、
    // 这一步才出现」的位置，把随从按记录换成记录里那张（ChangeEntity，新到的随从没有附着 enchantment），
    // 再照常比这一步。只有「全部差异都落在这样的新位置上」才收——每个出的位置先要有 card 一行，同位置
    // 其余属性行当它跟着卡走；换完这一步仍对不上（记录里还有附着加成之类）就放弃，照常报差异。
    private static Game TryForcedSummon(ReplayRecord record, ReplayReport report, List<Snapshot> snapshots, int s,
        Action<ReplayDecision> onDecision = null)
    {
        if (s <= 0) return null;
        var snapshot = snapshots.FirstOrDefault(snap => snap.StepIndex == s - 1);
        if (snapshot == null) return null;
        // 上一步是随机召唤（池大了以后烧随机数撞不中记录那张）：同 TryRetry 的搜索，只是判定放宽到
        // 「这一步执行完，与记录的差异全部落在「这一步新到的位置」上」——每个出的位置先要有 card 一行
        // （diff 文本里棋盘下标是 1 基），同位置其余属性行当它跟着卡走；新到 = 上一步之前的位置上没有随从。
        // 找到一条这样的流就把新到的随从按记录换卡（ChangeEntity，新到的随从没有附着 enchantment），再照常
        // 比这一步；换完仍对不上（记录里还有附着加成之类）就试下一条流，全部不行就照常报差异。
        string declined = null;   // 第一条流的拒绝原因：全败时记一笔（这些形状的差异为什么不收，要能查）
        // 换答与强制合流（2026-12-19 的 game-2026_12_16_19_43_12-28 第 25 步）：上一步要是一次记录没有
        // 答案的分支选择（古神激活那类），只换卡不换答时下一步的技能序列还是错位的——恩佐斯的军团分支
        // 没答对，后面的激活就对不上。alt 0 是照旧的「不换答」，1..4 照 TryAlternateAnswer 的次序换一项。
        // 每档 alt 只试 16 条流：换过答之后召唤的结果本来就要被强制成记录的候选，烧随机数只为别的
        // 随机（伤害掷点那类）留一点余地。
        for (int alt = 0; alt <= 4; alt++)
        for (int k = 0; k < (alt == 0 ? 128 : 16); k++)
        {
            Game clone;
            if (k <= 64)
            {
                clone = snapshot.Game.CloneExact();
                BurnRandom(clone, k);
            }
            else
            {
                clone = snapshot.Game.CloneForSimulation(k - 64);
            }
            // 试走的决定先收着（上一步是这一条流里真执行的，它也是被采用的谱系）：只有这条流真被采纳才发，
            // 收下时把局面当场克隆住（这一遍试走还会接着走，发钩子时原局不在决定点上）。
            var walked = new List<ReplayDecision>();
            string error;
            try { error = ExecuteStep(clone, record, s - 1, null, point => walked.Add(point with { Game = clone.CloneExact() }), alt); } catch { continue; }
            if (error != null) { declined ??= $"re-executing the previous step failed: {error}"; continue; }
            var diffs = CompareState(clone, record.Steps[s].State, record.LocalPlayer, null, !IsEngineRecord(record));
            var countShort = new Dictionary<int, int>();
            var recorded = new Dictionary<(int Player, int Slot), string>();
            bool shaped = true;
            foreach (string diff in diffs)
            {
                // 「战场少了几只」记下来（补进来的格数要对得上）；手牌/牌库/费用的张数行留给换完卡之后的
                // SettleCounts（召唤吃掉的牌库张数照记录凑上）；其余非战场的行照旧放弃——真引擎差异不抹。
                var count = Regex.Match(diff, @"^p([12])\.board engine (\d+) minions vs record (\d+)$");
                if (count.Success)
                {
                    int have = int.Parse(count.Groups[2].Value);
                    int want = int.Parse(count.Groups[3].Value);
                    if (want > have) countShort[int.Parse(count.Groups[1].Value)] = want - have;
                    else shaped = false;
                    if (!shaped) declined ??= "the engine's board has extra minions the record does not have: " + diff;
                    continue;
                }
                if (Reconcilable(diff)) continue;
                var m = Regex.Match(diff, @"^p([12])\.board\[(\d+)\]\.([a-z_]+) engine (.*) vs record (.*)$");
                if (!m.Success)
                {
                    shaped = false;
                    declined ??= "a difference outside the board slots stays loud: " + diff;
                    break;
                }
                var key = (int.Parse(m.Groups[1].Value), int.Parse(m.Groups[2].Value) - 1);   // diff 文本是 1 基
                if (m.Groups[3].Value == "card") recorded[key] = m.Groups[5].Value;
            }
            if (!shaped) continue;
            // 没有逐格的 card 行、只有「战场少了几只」时（召唤效果在占位牌库里一只都召不出来——TOY_518 这类）：
            // 记录的战场和引擎的战场按卡牌 ID 左对齐抵消，剩下的就是从牌库里出来、该补进的那几格。
            if (recorded.Count == 0 && countShort.Count != 0)
            {
                foreach (int p in countShort.Keys.ToArray())
                {
                    var have = Multiset(Player(clone, p).BoardZone.Slots.Select(slot => slot.Card.Id));
                    var want = record.Steps[s].State?.Player(p)?.Board ?? new List<MinionState>();
                    int found = 0;
                    for (int i = 0; i < want.Count; i++)
                    {
                        if (have.TryGetValue(want[i].Card, out int n) && n > 0) { have[want[i].Card] = n - 1; continue; }
                        if (ReplayCapture.CardOf(want[i].Card) == null) { shaped = false; break; }
                        recorded[(p, i)] = want[i].Card;
                        found++;
                    }
                    if (shaped && found != countShort[p]) shaped = false;
                    if (!shaped) break;
                }
            }
            if (!shaped) continue;
            if (recorded.Count == 0) { declined ??= "no per-slot card rows to replace (the divergence is only count rows)"; continue; }
            if (recorded.Count > 4) { declined ??= $"more than four slots differ ({recorded.Count})"; continue; }
            // 这一位置「换过人」才算召唤落位：上一步之前该位置为空，或原占位者在这张记录状态里已经不在了
            // （亡语召唤填的是死掉那只腾出的位置，AGENTS.md 的坑），两条都允许；补进来的格位置本来就没有，
            // 天然算「换过人」。
            bool replaced = recorded.Keys.All(key =>
                record.Steps[s - 1].State.Player(key.Item1)?.Board is not List<MinionState> before
                    || key.Item2 >= before.Count
                    || record.Steps[s].State.Player(key.Item1)?.Board is not List<MinionState> afterBoard
                    || key.Item2 >= afterBoard.Count
                    || !ReplayCapture.SameCard(before[key.Item2].Card, afterBoard[key.Item2].Card));
            if (!replaced) { declined ??= "the differing slot was not newly occupied (the pre-step board already held that slot's card)"; continue; }
            // 逐格换卡/补卡按位置从左到右：补进来的几格要按次序落位（字典的次序没有保证）。
            foreach (var (key, card) in recorded.OrderBy(pair => pair.Key.Item1).ThenBy(pair => pair.Key.Item2))
            {
                var definition = ReplayCapture.CardOf(card) ?? ReplayCapture.CardOf(card.Replace("CORE_", ""));
                var controller = Player(clone, key.Item1);
                var board = controller.BoardZone;
                // 差异文本里的棋盘下标是物理位（含地标）：地标模式下区域下标器数的是随从、会错位/越界，
                // 必须走 GetSlot（2026-12-16，seed 103 第 81 步：地标在场，强制换卡全部被静默拒绝）。
                if (definition == null) { shaped = false; declined ??= "the record's card is not in the engine: " + card; break; }
                var recordBoard = record.Steps[s].State?.Player(key.Item1)?.Board;
                MinionState wantMinion = recordBoard != null && key.Item2 < recordBoard.Count ? recordBoard[key.Item2] : null;
                if (key.Item2 < board.SlotCount)
                {
                    var victim = board.GetSlot(key.Item2);
                    // 强制换卡是「同一召唤事件换候选」，不是真变身；换上的是替身，替身的可见状态照记录摆
                    // （owner 2026-12-18 的裁决 #2：攻血、旗标、失调以记录为准，下面的发现行注明）。
                    Generic.ChangeEntityBlock(controller, victim, definition, true);
                    if (wantMinion != null && board.GetSlot(key.Item2) != null) Fit(board.GetSlot(key.Item2), wantMinion);
                    WakePlantedMinion(board, record, s, key.Item1, key.Item2, wantMinion);
                }
                else
                {
                    // 引擎一只都没召出来（占位牌库里没有候选）：按记录补进那一格。进场走战场区自己的 Add：
                    // 光环照常生效，召唤和进场触发不跑（ResyncBoard 同一条路）；数字照记录摆。
                    var entity = Entity.FromCard(controller, definition);
                    if (entity is BoardObject location) controller.BoardZone.Add(location, key.Item2);
                    else controller.BoardZone.Add((Minion)entity, key.Item2);
                    if (wantMinion != null && board.GetSlot(key.Item2) != null) Fit(board.GetSlot(key.Item2), wantMinion);
                    WakePlantedMinion(board, record, s, key.Item1, key.Item2, wantMinion);
                }
            }
            if (!shaped) continue;
            SettleCounts(clone, record, s, null);   // 召唤吃掉的牌库张数照记录凑上（TOY_518 的 deck −2）
            var after = new Snapshot { StepIndex = s, Game = clone.CloneExact() };
            if (!ReplayOneOnClone(clone, record, s, walked)) { declined ??= "after the forced swap the re-executed step still diverged"; continue; }
            snapshots.RemoveAll(snap => snap.StepIndex >= s - 1);
            snapshots.Add(new Snapshot { StepIndex = s - 1, Game = snapshot.Game.CloneExact() });
            snapshots.Add(after);
            report.StepsCompared = report.StepsMatched = s + 1;
            report.Retries.Add($"step {s + 1}: random summon(s) forced to the record's candidate(s)"
                + $" ({string.Join(", ", recorded.Values.Distinct())})"
                + (alt > 0 ? $"; a choice the record has no answer for was answered with option {alt + 1}" : ""));
            if (onDecision != null) foreach (var decision in walked) onDecision(decision);
            return clone;
        }
        if (declined != null)
            NoteOnce(report, $"forced declined {s}", $"step {s + 1}: the forced-summon ladder declined every stream;"
                + " the first stream's reason: " + declined);
        return null;
    }

    // 取走 k 个随机数。Game.Random 是引擎内部属性，这里用一处受控的反射拿到；引擎更新时这里会显式抛错，不会悄悄算错。
    private static void BurnRandom(Game game, int draws)
    {
        if (draws <= 0) return;
        var property = typeof(Game).GetProperty("Random", BindingFlags.NonPublic | BindingFlags.Instance)
            ?? throw new InvalidOperationException("the engine no longer exposes its random source (Game.Random)");
        if (property.GetValue(game) is not Util.DeepCloneableRandom random)
            throw new InvalidOperationException("the engine's random source is not Util.DeepCloneableRandom");
        for (int i = 0; i < draws; i++) random.Next();
    }

    // 在克隆上把一步完整走一遍（比状态、摆牌库、执行）。克隆上不写报告，行不行只看结果。
    // sample 非空时这一步的决定收进它（TryRetry 的试走：采纳与否定了才知道，先收后发）。
    private static bool ReplayOneOnClone(Game clone, ReplayRecord record, int s, List<ReplayDecision> sample = null, int altAnswer = 0)
    {
        clone = CompareBefore(clone, record, s, null, out var diffs) ?? clone;
        // 试走收下的决定把局面当场克隆住：这一遍试走还会在同一局上接着走后面的步，钩子（整遍走成功才发）
        // 发的时候原局早已不在决定点上了，观察必须取收下那一刻的局面。
        Action<ReplayDecision> collect = sample == null ? null : point => sample.Add(point with { Game = clone.CloneExact() });
        return diffs.Count == 0 && ExecuteStep(clone, record, s, null, collect, altAnswer) == null;
    }

    private static bool HasPendingChoice(Game game) =>
        game.Resolution.HasSuspendedEffect
        || game.Player1.Choice != null && game.Player1.Choice.ChoiceType != ChoiceType.MULLIGAN
        || game.Player2.Choice != null && game.Player2.Choice.ChoiceType != ChoiceType.MULLIGAN;

    // 这一步的选择点名的牌是从牌库里挑走的：选项取自牌库内容，而记录里没有牌表；pick 证明那张卡本来就在
    // 写记录那方的牌库里，牌库里没有就把它补种进去（TryRetry）。单独的 choice 步上生成器给这种抽牌带 "deck"
    // （没带的不算：粘液虚空之室是从手牌里选一张弃掉，恰好又抽到同名的牌）；动作里带着的选择（对手的 block 步）
    // 没有标记，看这一步里这一方是不是从牌库进了这一张，牌库底的（"bottom"）不算。
    private static (int Player, string Card)? DeckPick(ReplayRecord record, int s)
    {
        var step = record.Steps[s];
        string pick = step.PickedCard;
        if (pick == null) return null;
        foreach (var draw in step.DrawsOf(step.Actor))
        {
            if (draw.Card == null || !ReplayCapture.SameCard(draw.Card, pick)) continue;
            if (draw.Tag == DrawEntry.Deck || step.Kind != "choice" && draw.Tag == null) return (step.Actor, pick);
        }
        return null;
    }

    // 上一步之后有牌自己从牌库里出来了（打出海盗以后 CFM_637 自己从牌库跳出来这类）：它不进手牌，不算抽牌，
    // 记录里没有它，只看得出牌库少了几张、战场上多了几张。记录里没有牌表，重演的牌库里没揭晓过的都是填充卡；
    // 结果里多出来的那张就是从牌库里出来的，补种进牌库再重做这一步（TryDeckOuts）。
    // 没揭晓的抽牌（对手抽的牌）按这几类条件候选取试：暗影法术（堕落，1 费）、机械（安娜·特隆?? 安诺伊隆，
    // 1 费机械）、低费法术（奥术飞弹，1 费）。都在引擎里有行为。
    private static readonly string[] HiddenDrawCandidates = { "CS2_063", "GVG_075", "CS2_013" };

    private static Game TryDeckOuts(Game game, ReplayRecord record, ReplayReport report, List<Snapshot> snapshots, int s,
        Action<ReplayDecision> onDecision = null)
    {
        foreach (var plant in DeckOuts(game, record, s))
        {
            Game retry = TryRetry(record, report, snapshots, s - 1, s, plant, onDecision);
            if (retry == null) continue;
            report.Notes.Add($"step {s}: p{plant.Player}'s deck gained [{string.Join(", ", plant.Cards)}]"
                + " (it came out of the deck by itself; the record has no deck list)");
            return retry;
        }
        return null;
    }

    private static List<(int Player, List<string> Cards)> DeckOuts(Game game, ReplayRecord record, int s)
    {
        var plants = new List<(int Player, List<string> Cards)>();
        if (s == 0 || IsEngineRecord(record)) return plants;
        var step = record.Steps[s - 1];
        // 这一步里自己从牌库离开的牌（记录认得的：被施放的、被销毁的——TLC_438 从牌库里施放法术就是这一类，
        // 2026-12-14 起记录带 deck_out），和同一步里带着 ID 的普通抽牌一起沉到牌库底（有的效果读的是牌库底那几
        // 张，摆在顶上没用）；PlantBottom 一张换一张填充卡，牌库张数不动。
        foreach (int player in new[] { 1, 2 })
        {
            var plan = (step.DeckOutOf(player) ?? new List<string>())
                .Concat(step.DrawsOf(player).Where(draw => draw.Card != null && draw.Tag == null).Select(draw => draw.Card))
                .ToList();
            if (plan.Count != 0) plants.Add((player, plan));
        }
        // 记录里没揭晓的那几张抽牌（对手抽的牌日志没亮出来）：抽到它们的效果多半按条件挑（暗影法术、机械、
        // 低费法术——SW_444 的「抽一张暗影法术牌」就是这样），重演方的牌库全是填充卡，条件挑不出来。
        // 每张按几类常见的候选取试（TryRetry 先在副本上验，哪一张让这一步对上了用哪一张）。
        foreach (int player in new[] { 1, 2 })
        {
            int hidden = step.DrawsOf(player).Count(draw => draw.Card == null && draw.Tag == null);
            if (hidden == 0) continue;
            foreach (string candidate in HiddenDrawCandidates)
                plants.Add((player, Enumerable.Repeat(candidate, hidden).ToList()));
        }
        var actual = ReplayCapture.CaptureState(game);
        foreach (int player in new[] { 1, 2 })
        {
            var before = step.State?.Player(player);
            var after = record.Steps[s].State?.Player(player);
            var have = actual.Player(player);
            if (before == null || after == null || have == null) continue;
            // 牌库少掉的张数里，抽牌解释不了的那几张。
            int extra = before.Deck - after.Deck - step.DrawsOf(player).Count();
            if (extra <= 0) continue;
            var pairs = new[] {
                (after.Board.Select(minion => minion.Card).ToList(), have.Board.Select(minion => minion.Card).ToList()),
                (after.Hand.Where(card => card != null).ToList(), have.Hand.ToList()) };
            foreach (var (theirs, mine) in pairs)
            {
                var engineHas = Multiset(mine);
                // 按张数比（同一张牌记录里可能来了两份）：引擎少的那些补种，补到记录里来了几份。
                foreach (var gained in Multiset(theirs))
                {
                    engineHas.TryGetValue(gained.Key, out int count);
                    if (count >= gained.Value) continue;
                    if (ReplayCapture.CardOf(gained.Key) != null)
                        plants.Add((player, Enumerable.Repeat(gained.Key, gained.Value - count).ToList()));
                }
            }
        }
        return plants;
    }

    // 第 s 步之前先比状态。对不上、又正是对手的一次交易留下的出入时，在克隆上补做那次交易再比：
    // 比过了返回克隆（调用方换上它），diffs 清空；否则返回 null，diffs 是原来那些出入。
    private static Game CompareBefore(Game game, ReplayRecord record, int s, ReplayReport report, out List<string> diffs)
    {
        bool log = !IsEngineRecord(record);
        diffs = CompareState(game, record.Steps[s].State, record.LocalPlayer, report, log);
        if (diffs.Count == 0) return null;
        Game trial = BridgeHiddenTrade(game, record, s, diffs);
        if (trial != null)
        {
            var after = CompareState(trial, record.Steps[s].State, record.LocalPlayer, report, log);
            if (after.Count != 0) return null;
            report?.Notes.Add($"step {s + 1}: p{LeagueInvariants.Other(record.LocalPlayer)} spent 1 mana on a trade before this step (a trade is a DECK_ACTION"
                + " block in the log and leaves no step); replayed as a trade of an unrevealed card");
            diffs = after;
            return trial;
        }
        if (AdoptHiddenPrice(game, record, s, diffs, report)) diffs.Clear();
        if (diffs.Count != 0 && AdoptHiddenMana(game, record, s, diffs, report)) diffs.Clear();
        return null;
    }

    // 对手的交易（可交易：花 1 法力把这张手牌放回牌库、抽一张）在日志里是 DECK_ACTION 块，不成步。记录里没有
    // 这一步，只有状态看得出：轮到他之后法力少了 1，手牌、牌库的张数和别的都没变（记录的 block_types 里也数着
    // DECK_ACTION 块）。重演时替他补做一次：把一张记录里没揭晓的手牌（引擎手里是填充卡）换成可交易的卡，照引擎的
    // 规则交易，交易完把牌库、手牌恢复成原来的填充卡——他换掉的是哪张、抽上来的是哪张，记录里都没有，
    // 能比的只有那 1 点法力。在克隆上做；不是这个样子就返回 null。
    private static Game BridgeHiddenTrade(Game game, ReplayRecord record, int s, List<string> diffs)
    {
        if (IsEngineRecord(record) || diffs.Count == 0) return null;
        int opponent = LeagueInvariants.Other(record.LocalPlayer);
        string prefix = $"p{opponent}.mana_left engine ";
        foreach (string diff in diffs)
        {
            // 只有“对手的法力少了 1”这一种出入才补；多一样别的出入都照常报。
            if (!diff.StartsWith(prefix, StringComparison.Ordinal)) return null;
            string[] ends = diff.Substring(prefix.Length).Split(" vs record ");
            if (ends.Length != 2 || !int.TryParse(ends[0], out int engine) || !int.TryParse(ends[1], out int recorded)
                || engine - recorded != 1)
                return null;
        }
        if (record.BlockTypes != null && !(record.BlockTypes.TryGetValue("DECK_ACTION", out int blocks) && blocks > 0)) return null;
        var actor = Player(game, opponent);
        if (game.CurrentPlayer != actor || HasPendingChoice(game)) return null;
        Card tradeable = TradeableCard();
        if (tradeable == null) return null;
        var known = Multiset((record.Steps[s].State?.Player(opponent)?.Hand ?? new List<string>()).Where(id => id != null));
        var unnamed = new List<IPlayable>();
        foreach (var held in actor.HandZone)
        {
            if (known.TryGetValue(held.Card.Id, out int count) && count > 0)
            {
                known[held.Card.Id] = count - 1;
                continue;
            }
            unnamed.Add(held);
        }
        // 记录此刻没点名的手里，先挑引擎里本身就可交易的那张（真实对局里换掉的就是它），没有就动一张填充卡。
        IPlayable victim = unnamed.FirstOrDefault(card => ReplayCapture.CardOf(card.Card.Id) is Card own && own[GameTag.TRADEABLE] == 1)
            ?? unnamed.FirstOrDefault(card => DeckScripting.IsFillerId(card.Card.Id));
        if (victim == null) return null;

        Game trial = game.CloneExact();
        actor = Player(trial, opponent);
        var slot = actor.HandZone.FirstOrDefault(card => card.Id == victim.Id);
        if (slot == null) return null;
        bool ownCard = ReplayCapture.CardOf(slot.Card.Id) is Card definition && definition[GameTag.TRADEABLE] == 1;
        int index = slot.ZonePosition;
        IPlayable traded = slot;
        if (!ownCard)
        {
            actor.HandZone.Remove(slot);
            actor.SetasideZone.Add(slot);
            traded = Entity.FromCard(actor, tradeable);
            actor.HandZone.Add(traded, index);
        }
        if (!Runner.Act(trial, TradeCardTask.Any(actor, traded))) return null;
        if (ownCard) return trial;   // 换掉的是它自己：它回了牌库，真实对局里也是
        // 换回牌库的那张拿走，填充卡放回它的位置：手牌、牌库里就还是清一色的填充卡。
        if (actor.DeckZone.FirstOrDefault(card => card.Id == traded.Id) is { } back)
        {
            int at = back.ZonePosition;
            actor.DeckZone.Remove(back);
            actor.SetasideZone.Add(back);
            actor.SetasideZone.Remove(slot);
            actor.DeckZone.Add(slot, at);
        }
        return trial;
    }

    // 日志记录里的含蓄价格：上一步是某玩家的一次出牌，这一步之前出的差异只有法力（上限、剩余），
    // 记录里的数才是真实对局的——减费/加价/法力上限效果的落点在重演看不见的手牌里（发现降费那类），
    // AlignHandCosts 贴不到它，出完这一手法力就少了一截。把法力照记录贴上（记一笔），这一步照常走。
    // 只贴日志记录（引擎记录确定性重演，法力差是真差异）。方向收窄：剩余法力只贴「引擎付多了」——
    // 引擎付少了可能是自己漏了一笔加价（强力裁决 CAP_404 那类真 bug），要它继续大声报；
    // 上限只贴「记录更高」。别的差异混进来就不贴（那一步另有别的事，法力贴了也走不到一起）。
    private static bool AdoptHiddenPrice(Game game, ReplayRecord record, int s, List<string> diffs, ReplayReport report)
    {
        if (IsEngineRecord(record) || s == 0 || diffs.Count == 0) return false;
        var last = record.Steps[s - 1];
        if ((last.Kind != "block" && last.Kind != "option") || last.Block != "PLAY") return false;
        bool adopted = false;
        foreach (string diff in diffs)
        {
            // 差异项只许是 pX.mana / pX.mana_left 两种；上一步是 pX 打的才贴 pX 的。
            var match = Regex.Match(diff,
                @"^p(\d)\.(mana|mana_left) engine (\d+) vs record (\d+)$");
            if (!match.Success) return false;
            int who = int.Parse(match.Groups[1].Value);
            if (who != last.Actor) return false;
            string field = match.Groups[2].Value;
            int engine = int.Parse(match.Groups[3].Value), recorded = int.Parse(match.Groups[4].Value);
            if (field == "mana_left" && engine >= recorded) return false;   // 引擎付得不多：不贴
            if (field == "mana" && engine >= recorded) return false;        // 上限只贴记录更高的
            adopted = true;
        }
        if (!adopted) return false;
        foreach (int p in new[] { 1, 2 })
        {
            var want = record.Steps[s].State?.Player(p);
            if (want == null) continue;
            var player = Player(game, p);
            if (player == null) continue;
            int hadMana = player.BaseMana + player.TemporaryMana;
            int hadLeft = player.RemainingMana;
            if (hadMana != want.Mana || hadLeft != want.ManaLeft)
            {
                player[GameTag.TEMP_RESOURCES] = 0;
                player[GameTag.RESOURCES] = want.Mana;
                player[GameTag.RESOURCES_USED] = Math.Max(0, want.Mana - want.ManaLeft);
                NoteOnce(report, $"price p{p}@{s}", $"step {s + 1}: p{p}'s mana set from {hadMana}/{hadLeft} to"
                    + $" the record's {want.Mana}/{want.ManaLeft} after p{last.Actor} played {last.Source?.Card ?? "-"}"
                    + " (the price came from an effect the replay cannot see)");
            }
        }
        return true;
    }

    // 隐对手的法力轨迹采纳（owner 2026-12-20 的裁决：水晶可以超过 10；来源卡未揭晓的对手段落照记录贴状态）。
    // 证据 game-2026_12_19_15_50_05-20：对手的法力从第 ~97 步起 11→12→13→14→15——每个对手回合开始 +1，
    // 越过引擎 10 的上限；提上限的是哪张卡，对手的牌库没揭晓，记录里看不出来。引擎的长水晶（ChangeManaCrystal、
    // 回合开始的 MainRessources）都在 MAXRESOURCES 上封顶，这些数引擎表示不出来，之后这一方的 mana/mana_left
    // 比较一步不落全对不上。重演这边把隐座位（对手）的法力照记录贴上（写 MAXRESOURCES 和 RESOURCES）：
    // 只贴隐座位（本地方照旧大声报）；只贴引擎比记录低的方向；整座位的法力行要能解释成「上限+水晶状态」
    // ——记录的水晶超过 10（不提上限表示不出来），或者差异在回合边界首次出现（上一段状态的总水晶引擎还
    // 对得上、这一段 turn 涨了、记录正好 +1：回合开始长一颗被上限压住的水晶的样子）。混着别的真差异不贴
    // （SettleCounts 的诚实规则同款）；一条法力行都不沾（只有张数）也不贴。
    private static bool AdoptHiddenMana(Game game, ReplayRecord record, int s, List<string> diffs, ReplayReport report)
    {
        if (IsEngineRecord(record) || s <= 0 || diffs.Count == 0) return false;
        int hidden = LeagueInvariants.Other(record.LocalPlayer);
        var state = record.Steps[s].State;
        var previous = record.Steps[s - 1].State;
        var want = state?.Player(hidden);
        if (want == null) return false;
        var player = Player(game, hidden);
        if (player == null) return false;
        int hadMana = player.BaseMana + player.TemporaryMana;
        int hadLeft = player.RemainingMana;
        // 两条凭据占一条（整座位一起判：上限差和剩余差是同一件事的两行）。
        bool capRaise = want.Mana > 10;
        bool turnBoundary = !capRaise && previous != null && state.Turn > previous.Turn
            && previous.Player(hidden)?.Mana == hadMana && want.Mana == previous.Player(hidden)?.Mana + 1;
        if (!capRaise && !turnBoundary) return false;
        bool anyMana = false;
        foreach (string diff in diffs)
        {
            if (Reconcilable(diff)) continue;    // 张数那一路：SettleCounts 自己贴，不挡
            if (!IsManaRow(diff)) return false;  // 混着真差异：不贴，照旧大声报
            var match = Regex.Match(diff, @"^p(\d)\.(mana|mana_left) engine (\d+) vs record (\d+)$");
            anyMana = true;
            if (int.Parse(match.Groups[1].Value) != hidden
                || int.Parse(match.Groups[3].Value) >= int.Parse(match.Groups[4].Value))
                return false;   // 本地方的法力行、或引擎不比记录低：不贴（照旧大声报）
        }
        if (!anyMana) return false;
        player[GameTag.TEMP_RESOURCES] = 0;
        // 上限跟着抬（只抬不压）：回合开始长水晶以它为顶，下一次 +1 引擎自己就长得出来。
        if (want.Mana > player[GameTag.MAXRESOURCES]) player[GameTag.MAXRESOURCES] = want.Mana;
        player[GameTag.RESOURCES] = want.Mana;
        player[GameTag.RESOURCES_USED] = Math.Max(0, want.Mana - want.ManaLeft);
        NoteOnce(report, $"hidden mana p{hidden}@{s}", $"step {s + 1}: p{hidden}'s mana set from {hadMana}/{hadLeft} to"
            + $" the record's {want.Mana}/{want.ManaLeft} (the owner's ruling: mana crystals may exceed 10; the hidden"
            + " seat's cap-raising card was never revealed, so its mana trajectory is adopted from the record)");
        return true;
    }

    private static Card _tradeableCard;

    // 任意一张引擎实现了的可交易的卡（补做对手的交易时用它）：按卡牌 ID 排序取第一张，每次是同一张。
    private static Card TradeableCard() => _tradeableCard ??= Cards.All
        .Where(card => card.Implemented && card[GameTag.TRADEABLE] == 1)
        .OrderBy(card => card.Id, StringComparer.Ordinal)
        .FirstOrDefault();

    // 一份记录里只记一次的发现（克隆上试重做时 report 为 null，不记）。
    private static void NoteOnce(ReplayReport report, string key, string text)
    {
        if (report == null || !report.Noted.Add(key)) return;
        report.Notes.Add(text);
    }

    // 执行一步（状态已经比过、快照已经拍过）：摆牌库、补手牌、找到合法的决定、执行、答这一步里带着的选择。
    // 返回 null 表示走通了；report 为 null 时不记发现。
    private static string ExecuteStep(Game game, ReplayRecord record, int s, ReplayReport report, Action<ReplayDecision> onDecision,
        int altAnswer = 0)
    {
        var step = record.Steps[s];
        int number = s + 1;
        try
        {
            string scriptError = ScriptDecks(record, s, game, report);
            if (scriptError != null) return $"cannot script step {number} (turn {step.Turn}): {scriptError}";
            // 记录点名的牌引擎没有、或者有这张卡没有行为：先记一笔，这一步之后对不上时就看得出是哪儿的事。
            // 英雄攻击和英雄技能不记：这两项按玩家认，不按卡牌 ID（皮肤英雄、皮肤技能的 ID 引擎里没有）。
            var src = step.Source;
            if (report != null && step.Kind != "choice" && src?.Card != null && src.Kind != "HERO" && src.Kind != "HERO_POWER")
            {
                Card played = ReplayCapture.CardOf(src.Card);
                if (played == null)
                {
                    report.MissingCards.Add(src.Card);
                    report.Notes.Add($"step {number}: the engine does not have card {src.Card} that p{step.Actor} plays");
                }
                else if (!played.Implemented)
                {
                    report.BlankCards.Add(src.Card);
                    report.Notes.Add($"step {number}: the engine has card {src.Card} but no behaviour for it (p{step.Actor} plays a blank)");
                }
            }
            string handError = EnsureHandCard(game, record, s, report);
            if (handError != null) return handError;

            var legal = Runner.Legal(game);
            string error = FindTask(game, legal, record, s, out var task, out var adoptEntity, out var adoptWant);
            if (error != null) return error;
            // 采样钩子：这一步的决定已经对上（局面已校齐、动作已找到），观察和答案都从这一刻取。
            onDecision?.Invoke(new ReplayDecision(game, step.Actor, task, legal, false, step, s));
            if (!Runner.Act(game, task))
                return $"cannot replay step {number} (turn {step.Turn}): the engine rejected the action"
                    + $" ({ReplayCapture.DescribeTask(task, game)}); legal were: {DescribeLegal(game, legal)}";
            // 单独的 choice 步上记录点名的牌不在选项里：照占位的那份答完（FindPick 给出），把被答掉的那张
            // 实体换成点名的牌，记一笔发现（owner 2026-12-18：记录揭晓的牌就是那一张唯一的牌；占位答一下、
            // 再换成它，不算对不上）。引擎根本没有这张卡时 FindPick 已经照旧报了。
            if (adoptEntity.HasValue)
            {
                string adoptError = AdoptPickedEntity(game, Player(game, step.Actor), adoptEntity.Value, adoptWant, report, number);
                if (adoptError != null) return $"cannot replay step {number} (turn {step.Turn}): {adoptError}";
                NoteOnce(report, $"pick {adoptWant}", $"step {number}: the record's pick {adoptWant} was not among the engine's offers"
                    + " (the replay's stand-in answered); answered with a stand-in offer and put"
                    + $" {adoptWant} in its place");
            }

            // 对手做的选择日志里和他自己的动作在同一个动作块里，记在这一步的 pick 上：动作执行完选择还挂着，接着答。
            // 一次动作可能连着几轮选择（发现两张的那类），生成器一步只存得下第一笔：第一轮照记录的 pick 答，
            // 后面的轮次照第一项答（对手选了什么日志多半也没揭晓）。pick 点名的牌不在引擎的选项里时：选项是
            // 重演方的占位（牌库、手牌没揭晓的槽位、随机池）——照占位的那份答，答完把那张实体换成点名的牌
            // （在哪个区就换哪里），记一笔发现；引擎根本没有这张卡、或者记录自己点名的那一格写着别的牌，才照旧报。
            // 目标是行动方自己手里一张牌的打出也走这里（日志把「选一张手牌」的目标记在打出的那一块上；引擎是打出之后
            // 开选择来问）：不论是谁打的，打出之后挂着的那个选择照这个目标答。本地玩家别的选择各有自己的一步，答完这一轮就停。
            // 引擎自己写的记录不走这条路：它的每个选择都单成一步，记录本身就是完整的。
            bool ownHand = TargetsOwnHand(step);
            // altAnswer > 0 时本地玩家的挂起分支选择也照换答答（TryForcedSummon 的换答合流）：真实对局的
            // 分支选择如果没成步（选中的分支本身不开发现，古神的军团那类），记录里就没有 choice 步，
            // 本地玩家也照常答——这一路只在换答重试的克隆上走（alt 0 的主流程照旧不动本地玩家的选择）。
            if (!IsEngineRecord(record) && step.Kind != "choice"
                && (step.Actor != record.LocalPlayer || ownHand || altAnswer > 0 || step.Branch != null))
            {
                for (int round = 0; round < 4 && HasPendingChoice(game); round++)
                {
                    var offers = Runner.Legal(game).OfType<ChooseTask>()
                        .Where(t => t.Controller.Choice?.ChoiceType is ChoiceType.GENERAL or ChoiceType.TARGET)
                        .Where(t => NumberOf(game, t.Controller) == step.Actor).ToList();
                    if (offers.Count == 0) break;
                    string CardOfOffer(ChooseTask offer) => offer.Choices.Count != 0 && game.IdEntityDic.ContainsKey(offer.Choices[0])
                        ? game.IdEntityDic[offer.Choices[0]].Card.Id : "?";
                    // 第一轮照记录答：分支激活用 branch（日志 SendOption 的 selectedSubOption），普通选择用
                    // pick。后续轮（分支带的目标选择那一段）：本地玩家只答 TARGET 型里记录点名的目标牌
                    // （B2/B3），答不了留给它自己的 choice 步；对手照记录的目标牌挑，没有目标就 blind 答重试
                    // 那一项——对手的选择日志里多半没揭晓，也没有自己的 choice 步。
                    string want = round == 0
                        ? (ownHand ? step.Target.Card : (step.Branch ?? step.PickedCard))
                        : step.Target?.Card;
                    bool swapped = false;
                    int offerEntity = 0;
                    ChooseTask chosen;
                    if (round > 0 && step.Actor == record.LocalPlayer)
                    {
                        // 本地玩家的后续轮（恩佐斯那类分支激活：分支选择答完还挂着第二轮的目标选择）：
                        // 只答 TARGET 型、且记录的目标牌就在选项里的；发现那类的 GENERAL 选择不动——它
                        // 有自己的 choice 步，blind 答第一项会把那一步偷走。答不了就把挂着的选择留给它。
                        string targetCard = step.Target?.Card;
                        if (Player(game, step.Actor).Choice?.ChoiceType != ChoiceType.TARGET || targetCard == null
                            || offers.All(offer => !ReplayCapture.SameCard(CardOfOffer(offer), targetCard)))
                        {
                            NoteOnce(report, $"fold round {round} p{step.Actor}@{number}",
                                $"step {number}: round {round + 1} of the choices this action opened is left pending;"
                                + " the record's own choice step answers it");
                            break;
                        }
                        chosen = offers.First(offer => ReplayCapture.SameCard(CardOfOffer(offer), targetCard));
                    }
                    else if (want == null)
                    {
                        // altAnswer：TryAlternateAnswer 的换答重试。记录没有这一下的答案（对手的私有选择，
                        // 感知宝珠那类），默认照第一项答；真实对局答的是别的项——重试路上换一项再走。
                        // 对手没有自己的 choice 步（日志里选择都记在动作块上）：后续轮记录多半没揭晓，
                        // blind 答是唯一往前走的路。
                        chosen = offers[Math.Min(altAnswer, offers.Count - 1)];
                    }
                    else
                    {
                        chosen = offers.FirstOrDefault(offer => ReplayCapture.SameCard(CardOfOffer(offer), want));
                        if (chosen == null)
                        {
                            // 记录的 branch 不是这轮挂起的选择的答案（泰坦激活那类：branch 是技能号，技能的
                            // 效果随后自己开选择）：不占位、不换牌——blind 答第一项再把技能牌换上去只会污染
                            // 局面（技能牌不是任何区里的实体），记录自己的 choice 步会来答，留着不动。
                            if (round == 0 && !ownHand && step.Branch != null)
                            {
                                NoteOnce(report, $"branch {want}", $"step {number}: the record's branch {want} is not among"
                                    + $" the engine's offers [{string.Join(", ", offers.Select(CardOfOffer))}]; the pending"
                                    + " choice is left for the record's own choice step to answer");
                                break;
                            }
                            // 这一步的抽牌记录说是从牌库里挑走的（DeckPick）：不换——这一步的效果读的是牌库
                            // 内容（从牌库里发现、从牌库里施放那类），占位牌库喂不出过滤的候选，后面的选择
                            // 就开不出来（2026-12-19 的 game-2026_12_12_10_50_39-11：三连从牌库里发现）。照旧
                            // 报出去，重试的路上把点名的牌补种进牌库重做（TryRetry 的 plant）。
                            var deckPick = DeckPick(record, s);
                            // 混合策略（2026-12-19 整库重演的账）：挂起的选择在，就现场采用（-03/-10/-04 的链
                            // 比梯子植牌多拿 60 步）；挂起的不在（-11 的三连卡组发现，下一发选择开不出来），
                            // 才报出去走梯子的植牌重做。
                            if (deckPick.HasValue && !HasPendingChoice(game) && ReplayCapture.SameCard(deckPick.Value.Card, want))
                                return $"cannot replay step {number} (turn {step.Turn}): pick {want} is not among the engine's"
                                    + $" offers [{string.Join(", ", offers.Select(CardOfOffer))}] (the record draws it out of"
                                    + " the deck; it is planted into the deck and this step is redone)";
                            // 引擎没有这张卡：真对不上，照旧报（真差异不许占位）。
                            if (ReplayCapture.CardOf(want) == null)
                                return $"cannot replay step {number} (turn {step.Turn}): pick {want} is not among the engine's"
                                    + $" offers [{string.Join(", ", offers.Select(CardOfOffer))}] and the engine does not have this card";
                            // 手牌目标那一格记录自己点名了别的牌：记录自相矛盾，照旧报。
                            if (ownHand && step.State?.Player(step.Actor)?.Hand is List<string> namedHand
                                && step.Target.Pos - 1 >= 0 && step.Target.Pos - 1 < namedHand.Count
                                && namedHand[step.Target.Pos - 1] != null
                                && !ReplayCapture.SameCard(namedHand[step.Target.Pos - 1], want))
                                return $"cannot replay step {number} (turn {step.Turn}): pick {want} is not among the engine's"
                                    + $" offers [{string.Join(", ", offers.Select(CardOfOffer))}] (the record's hand names that slot"
                                    + $" {namedHand[step.Target.Pos - 1]})";
                            chosen = PickOfferAt(game, offers, ownHand ? step.Target?.Pos : null) ?? offers[0];
                            offerEntity = chosen.Choices.Count != 0 ? chosen.Choices[0] : 0;
                            swapped = true;
                        }
                    }
                    if (!Runner.Act(game, chosen))
                        return $"cannot replay step {number} (turn {step.Turn}): the engine rejected the answer to the choice";
                    if (swapped)
                    {
                        string swapError = AdoptPickedEntity(game, Player(game, step.Actor), offerEntity, want, report, number);
                        if (swapError != null) return $"cannot replay step {number} (turn {step.Turn}): {swapError}";
                        NoteOnce(report, $"pick {want}", $"step {number}: the record's pick {want} was not among the engine's offers"
                            + " (the replay's stand-in answered); answered with a stand-in offer and put"
                            + $" {want} in its place");
                    }
                }
            }
            return null;
        }
        catch (Exception caught) when (caught is InvalidOperationException or ArgumentException or NullReferenceException
            or InvalidCastException)
        {
            // InvalidCastException 也收：重演照记录种下的手牌（记录点名的牌就该是那张）落进引擎里某个
            // 假定 Character 的路径时，引擎的类型假定不当就在这里炸（2026-12-19 的两局 store：魔眼秘术师
            // 弃掉种进去的法术）。照旧按「这一步做不了」报出，不炸整局。
            return $"the engine threw {caught.GetType().Name} at step {number} (turn {step.Turn}): {caught.Message}";
        }
    }

    // —— E4：可见状态 ——

    // report 为 null 时不记发现（在克隆上试重做）。logRecord 是日志生成的记录：两处放松，手牌里引擎没有的卡
    // （CompareHand）和武器耐久的基数（CompareWeapon）。skipHiddenStart：开局那一刻的牌库张数、血量、护甲不比，
    // 它们取决于整副牌表，记录里没有，随后照记录定下来（AdoptStart）。
    private static List<string> CompareState(Game game, StateInfo expected, int localPlayer, ReplayReport report = null,
        bool logRecord = false, bool skipHiddenStart = false)
    {
        var diffs = new List<string>();
        if (expected == null) return diffs;
        var actual = ReplayCapture.CaptureState(game);
        if (actual.Turn != expected.Turn)
            diffs.Add($"turn engine {actual.Turn} vs record {expected.Turn}");
        foreach (int p in new[] { 1, 2 })
        {
            string x = $"p{p}";
            var a = actual.Player(p);
            var e = expected.Player(p);
            if (e == null) continue;
            if (a.Mana != e.Mana) diffs.Add($"{x}.mana engine {a.Mana} vs record {e.Mana}");
            if (a.ManaLeft != e.ManaLeft) diffs.Add($"{x}.mana_left engine {a.ManaLeft} vs record {e.ManaLeft}");
            CompareHero(x, a.Hero, e.Hero, diffs, skipHiddenStart);
            // 日志记录里隐藏玩家的 EXHAUSTED 不可靠：客户端只在标签变化时写它，没写过的格子记录里是
            // False 缺省（2026-12-19 诊断的 game-2026_12_08_18_56_32-13 第 41 步：当回合召唤的随从记录里
            // 是醒着的）。隐藏玩家不比疲劳；本地的照比（本地日志带）。引擎记录两边都照比。
            CompareBoard(x, a, e, diffs, logRecord && p != localPlayer);
            CompareHand(x, a, e, p == localPlayer, diffs, report, logRecord);
            if (!skipHiddenStart && a.Deck != e.Deck) diffs.Add($"{x}.deck engine {a.Deck} vs record {e.Deck}");
            // 真爱永恒（ETC_335）客户端数成一枚奥秘（英雄旁边的 Objective），引擎里是控制者身上的 ETC_335e
            // 附魔、不在奥秘区（LoveEverlasting 的注释）：挂着就给引擎这边加一（ResyncSecrets 同一把尺子）。
            int secrets = a.Secrets + (Player(game, p).AppliedEnchantments?.Any(enchantment =>
                ReplayCapture.SameCard(enchantment.Card.Id, "ETC_335e")) == true ? 1 : 0);
            if (secrets != e.Secrets) diffs.Add($"{x}.secrets engine {a.Secrets} vs record {e.Secrets}");
            if (a.Power != null && e.Power != null && a.Power.Used != e.Power.Used)
                diffs.Add($"{x}.power.used engine {a.Power.Used} vs record {e.Power.Used}");
            Weapon weapon = Player(game, p).Hero.Weapon;
            CompareWeapon(x, a.Weapon, e.Weapon, weapon == null ? 0 : weapon[GameTag.DURABILITY] - weapon.Durability, logRecord, report, diffs);
        }
        // 接着比时补不上、已经记过一笔的那几项（Ignored）不再比。
        if (report != null && report.Ignored.Count != 0)
            diffs.RemoveAll(diff => report.Ignored.Contains(Field(diff)));
        return diffs;
    }

    // 血量是减过 DAMAGE 的（受伤只改 DAMAGE），直接和引擎现在的血量比。
    private static void CompareHero(string x, HeroState a, HeroState e, List<string> diffs, bool skipHiddenStart)
    {
        // 英雄牌 ID 不比（皮肤）：记录 HERO_07a、引擎 HERO_07 说的是同一个英雄。
        if (e == null) return;
        if (!skipHiddenStart && a.Health != e.Health) diffs.Add($"{x}.hero.health engine {a.Health} vs record {e.Health}");
        if (!skipHiddenStart && a.Armor != e.Armor) diffs.Add($"{x}.hero.armor engine {a.Armor} vs record {e.Armor}");
        if (a.Attack != e.Attack) diffs.Add($"{x}.hero.atk engine {a.Attack} vs record {e.Attack}");
        if (a.Frozen != e.Frozen) diffs.Add($"{x}.hero.frozen engine {a.Frozen} vs record {e.Frozen}");
        if (a.Immune != e.Immune) diffs.Add($"{x}.hero.immune engine {a.Immune} vs record {e.Immune}");
    }

    private static void CompareBoard(string x, PlayerState a, PlayerState e, List<string> diffs, bool skipExhausted = false)
    {
        var engineBoard = a.Board ?? new List<MinionState>();
        var recordBoard = e.Board ?? new List<MinionState>();
        if (engineBoard.Count != recordBoard.Count)
            diffs.Add($"{x}.board engine {engineBoard.Count} minions vs record {recordBoard.Count}");
        int last = Math.Min(engineBoard.Count, recordBoard.Count);
        for (int i = 0; i < last; i++)
        {
            var m = engineBoard[i];
            var r = recordBoard[i];
            string f = $"{x}.board[{i + 1}]";
            if (!ReplayCapture.SameCard(m.Card, r.Card))
            {
                diffs.Add($"{f}.card engine {m.Card} vs record {r.Card}");
            }
            if (m.Kind != r.Kind) diffs.Add($"{f}.kind engine {m.Kind} vs record {r.Kind}");
            if (m.Attack != r.Attack) diffs.Add($"{f}.atk engine {m.Attack} vs record {r.Attack}");
            if (m.Health != r.Health) diffs.Add($"{f}.health engine {m.Health} vs record {r.Health}");
            if (m.Pos != r.Pos) diffs.Add($"{f}.pos engine {m.Pos} vs record {r.Pos}");
            Flag(f, "taunt", m.Taunt, r.Taunt, diffs);
            Flag(f, "shield", m.Shield, r.Shield, diffs);
            Flag(f, "stealth", m.Stealth, r.Stealth, diffs);
            Flag(f, "frozen", m.Frozen, r.Frozen, diffs);
            Flag(f, "silenced", m.Silenced, r.Silenced, diffs);
            Flag(f, "immune", m.Immune, r.Immune, diffs);
            if (!skipExhausted)
                Flag(f, "exhausted", m.Exhausted, r.Exhausted, diffs);
            Flag(f, "reborn", m.Reborn, r.Reborn, diffs);
            Flag(f, "windfury", m.Windfury, r.Windfury, diffs);
        }
    }

    private static void CompareHand(string x, PlayerState a, PlayerState e, bool indexWise, List<string> diffs,
        ReplayReport report, bool logRecord)
    {
        var engineHand = a.Hand;
        var recordHand = e.Hand ?? new List<string>();
        int engineCount = engineHand.Count;
        if (engineCount != recordHand.Count)
            diffs.Add($"{x}.hand engine {engineCount} cards vs record {recordHand.Count}");
        // 引擎没有的卡只会出现在日志生成的记录里：这张牌重演不出来，占位的是一张填充卡。这里放过去，只记一笔发现；
        // 到它被打出来、或者它的效果该发生的那一步才对不上，报在那儿。
        bool Missing(int i) => logRecord && i < recordHand.Count && recordHand[i] != null
            && ReplayCapture.CardOf(recordHand[i]) == null;
        void StandIn(int i)
        {
            report?.MissingCards.Add(recordHand[i]);
            NoteOnce(report, $"{x}.hand {recordHand[i]}",
                $"the engine does not have card {recordHand[i]} that sits in {x}'s hand; a filler card stands in until it is played");
        }
        if (indexWise)
        {
            // 本地方：手牌顺序日志里是确切的，按下标比；null 项（没揭晓）跳过。费用只比记录里有的。
            int last = Math.Min(engineCount, recordHand.Count);
            for (int i = 0; i < last; i++)
            {
                if (recordHand[i] == null) continue;
                if (ReplayCapture.SameCard(engineHand[i], recordHand[i])) continue;
                if (!Missing(i))
                {
                    diffs.Add($"{x}.hand[{i + 1}] engine {engineHand[i]} vs record {recordHand[i]}");
                    continue;
                }
                // 占位的只能是填充卡；那个位置上要是别的牌，说明手牌错位了，照常报。
                if (DeckScripting.IsFillerId(engineHand[i])) StandIn(i);
                else diffs.Add($"{x}.hand[{i + 1}] engine {engineHand[i]} vs record {recordHand[i]}");
            }
            var costs = e.Costs;
            for (int i = 0; i < last; i++)
                if (!Missing(i) && costs != null && i < costs.Count && costs[i] is int want && want != a.Costs[i])
                    diffs.Add($"{x}.costs[{i + 1}] engine {a.Costs[i]} vs record {want}");
        }
        else
        {
            // 对手的手牌：日志不记换位，顺序是推测的，按集合比——张数要相等，记录里已揭晓的 ID（非 null）
            // 都要在引擎手里。没揭晓的那些引擎手里是什么都行：日志生成的记录里它们是 null，对手随机发现的牌
            // 重演时多半是另一张，要到打出来才看得出（见 EnsureHandCard）。
            var engine = Multiset(engineHand);
            var record = Multiset(recordHand.Where((id, i) => id != null && !Missing(i)));
            foreach (var pair in record)
                if (!engine.TryGetValue(pair.Key, out int have) || have < pair.Value)
                    diffs.Add($"{x}.hand engine is missing {pair.Value} x {pair.Key} the record knows");
            for (int i = 0; i < recordHand.Count; i++)
                if (Missing(i)) StandIn(i);
            if (e.Costs != null)
            {
                var engineCosts = Multiset(a.Costs.Select(cost => (int?)cost));
                for (int i = 0; i < e.Costs.Count; i++)
                {
                    if (e.Costs[i] is not int want || Missing(i)) continue;
                    if (engineCosts.TryGetValue(want, out int have) && have > 0) engineCosts[want] = have - 1;
                    else diffs.Add($"{x}.costs engine has no card costing {want} the record knows");
                }
            }
        }
    }

    private static Dictionary<string, int> Multiset(IEnumerable<string> ids)
    {
        var counts = new Dictionary<string, int>();
        foreach (string id in ids) counts[id] = counts.GetValueOrDefault(id) + 1;
        return counts;
    }

    private static Dictionary<int?, int> Multiset(IEnumerable<int?> values)
    {
        var counts = new Dictionary<int?, int>();
        foreach (int? value in values) counts[value] = counts.GetValueOrDefault(value) + 1;
        return counts;
    }

    // 武器的耐久。引擎自己写的记录记的是剩下的耐久，照数比。日志生成的记录里没有基数：记录里每把武器装上时
    // 都是 0，之后每用一下 −1、−2（卡表里它们是 3 点、1 点），也就是只记了用掉几点。所以日志记录另认一种对法：
    // 引擎用掉的耐久（DURABILITY 标签减剩下的）等于记录里耐久的相反数。耐久加过也成立（加的是 DURABILITY）。
    // 这个样子第一次碰见时记一笔发现。
    private static void CompareWeapon(string x, WeaponState a, WeaponState e, int engineDamage, bool logRecord,
        ReplayReport report, List<string> diffs)
    {
        if (a == null && e == null) return;
        if (a == null || e == null)
        {
            diffs.Add($"{x}.weapon engine {(a == null ? "none" : a.Card)} vs record {(e == null ? "none" : e.Card)}");
            return;
        }
        if (!ReplayCapture.SameCard(a.Card, e.Card)) diffs.Add($"{x}.weapon.card engine {a.Card} vs record {e.Card}");
        if (a.Attack != e.Attack) diffs.Add($"{x}.weapon.atk engine {a.Attack} vs record {e.Attack}");
        if (a.Durability == e.Durability) return;
        if (!logRecord || engineDamage != -e.Durability)
        {
            diffs.Add($"{x}.weapon.durability engine {a.Durability} vs record {e.Durability}");
            return;
        }
        NoteOnce(report, "weapon durability", $"{x}'s weapon {e.Card}: the record says durability {e.Durability} where the engine has {a.Durability};"
            + " log-derived records carry no durability base (a weapon starts at 0 and counts down), so durability is compared as points used");
    }

    private static void Flag(string field, string name, bool engine, bool record, List<string> diffs)
    {
        if (engine != record) diffs.Add($"{field}.{name} engine {engine} vs record {record}");
    }

    // —— E5：合法动作清单（发现，不算对不上） ——

    private static void CompareLegal(Game game, ReplayRecord record, int s, ReplayReport report)
    {
        var step = record.Steps[s];
        if (step.Legal == null || step.Kind is not ("option" or "end_turn") || step.Actor != record.LocalPlayer) return;
        // 英雄和英雄技能只按类型比（记录里可能是皮肤的 ID）；幸运币的几种 ID 算同一张。
        string Normalize(string[] entry) => entry == null || entry.Length < 1 ? ""
            : entry[0] is "HERO" or "HERO_POWER" ? entry[0]
            : $"{entry[0]} {(entry.Length > 1 && entry[1] != null ? ReplayCapture.EngineId(entry[1]) : "-")}";
        var want = step.Legal.Select(Normalize).OrderBy(id => id, StringComparer.Ordinal).ToList();
        var have = ReplayCapture.LegalSignature(Runner.Legal(game)).Select(Normalize).OrderBy(id => id, StringComparer.Ordinal).ToList();
        var engineOnly = have.Except(want).ToList();
        var recordOnly = want.Except(have).ToList();
        if (engineOnly.Count == 0 && recordOnly.Count == 0) return;
        report.LegalFindings.Add($"step {s + 1}: legal actions differ: engine has [{string.Join(", ", engineOnly)}]"
            + $" not in the record; record has [{string.Join(", ", recordOnly)}] the engine does not offer");
    }

    // 本地玩家的手牌日志里是完整的：引擎手里和记录差一张换一张。随机生成的牌引擎和真局会不同（生成的都
    // 换成记录里那张）；记录器自己的抽牌条目也可能认错实体（2026-12-14 的 game-2026_12_14_19_14_53-03：
    // 抽牌条目写背刺、手牌状态里第 8 张是殒命暗影）。挂着选择或有待选效果的时候不动（它们押着手里的实体）。
    // 换进来的牌照 EnsureHandCard 的写法，费用的问题照旧由那一步自己报。
    private static void AlignLocalHand(Game game, ReplayRecord record, int s, ReplayReport report)
    {
        var step = record.Steps[s];
        if (step.Kind == "choice" || game.Resolution.HasSuspendedEffect
            || game.CurrentPlayer.Choice != null || game.CurrentOpponent.Choice != null) return;
        AlignHandNames(game, record.LocalPlayer, step.State?.Player(record.LocalPlayer)?.Hand, report,
            $"step {s + 1}");
        AlignHandCosts(game, record.LocalPlayer, step.State?.Player(record.LocalPlayer)?.Costs, report);
    }

    // 终局对齐用的是 final 的手牌（AlignLocalHand 那个包装走的是「最后一步之前的状态」——最后一步自己
    // 打出/弃掉的那张会被它塞回手牌去，2026-12-19 的 game-2026_12_12_10_50_39-07：第 28 步打出第二张
    // 解读手相、final 对齐又按第 28 步之前的状态把它塞回来，final 就永远差一张）。
    private static void AlignFinalHand(Game game, ReplayRecord record, ReplayReport report)
    {
        if (game.Resolution.HasSuspendedEffect
            || game.CurrentPlayer.Choice != null || game.CurrentOpponent.Choice != null) return;
        AlignHandNames(game, record.LocalPlayer, record.Final?.Player(record.LocalPlayer)?.Hand, report, "final");
    }

    private static void AlignHandNames(Game game, int player, List<string> expected, ReplayReport report, string origin)
    {
        if (expected == null) return;
        var owner = Player(game, player);
        for (int i = 0; i < expected.Count && i < owner.HandZone.Count; i++)
        {
            string id = expected[i];
            if (id == null || ReplayCapture.SameCard(owner.HandZone[i].Card.Id, id)) continue;
            Card card = ReplayCapture.CardOf(id);
            if (card == null) continue;
            var victim = owner.HandZone[i];
            int index = victim.ZonePosition;
            owner.HandZone.Remove(victim);
            owner.SetasideZone.Add(victim);
            var created = Entity.FromCard(owner, card);
            owner.HandZone.Add(created, index);
            report?.Notes.Add($"{origin}: p{player}'s hand aligned to the record at position {i + 1}:"
                + $" the engine held {victim.Card.Id}, the record knows {id}");
        }
    }

    // 手牌的费用对齐：记录里费用已知（本地的全知道；对手的是日志里带出来的那些）而引擎里不同，就把引擎的
    // 改成记录里的（对不上多半是换进来的牌带着基础价，或者费用被重演看不见的效果动过）。只动费用，不动牌。
    // 随机费用的那张（AdaptiveCostEffect）光环每次刷新都把费用重算回去，写多少都被它盖掉（费用 0 vs 9 那类）：
    // 先把它身上的自适应光环摘掉再写——记录的费用就是实机的费用，记一笔。
    private static void AlignHandCosts(Game game, int player, List<int?> costs, ReplayReport report)
    {
        if (costs == null) return;
        var hand = Player(game, player).HandZone;
        for (int i = 0; i < costs.Count && i < hand.Count; i++)
        {
            if (!costs[i].HasValue || hand[i].Cost == costs[i].Value) continue;
            int had = hand[i].Cost;
            if (hand[i].OngoingEffect is SabberStoneCore.Auras.AdaptiveCostEffect adaptive)
            {
                adaptive.Remove();
                report?.Notes.Add($"p{player}'s hand[{i + 1}] ({hand[i].Card.Id}) adaptive cost effect removed so the"
                    + $" record's cost sticks (it kept re-computing the cost over the pinned value)");
            }
            hand[i].Cost = costs[i].Value;
            report?.Notes.Add($"p{player}'s hand[{i + 1}] ({hand[i].Card.Id}) cost set from {had} to {costs[i].Value} as the record says");
        }
    }

    // 这一条出入是不是「数目跟记录」那一类（SettleCounts 和 TryForcedSummon 共用）：手牌张数、牌库张数、
    // 记录点名的手牌缺一张、费用。其余（战场、英雄、法力、武器、奥秘、回合）都不是。
    private static bool Reconcilable(string diff) =>
        Regex.IsMatch(diff, @"^p[12]\.hand engine \d+ cards vs record \d+$")
        || Regex.IsMatch(diff, @"^p[12]\.deck engine \d+ vs record \d+$")
        || Regex.IsMatch(diff, @"^p[12]\.hand engine is missing \d+ x \S+ the record knows$")
        || diff.Contains(".costs");

    // 这一条出入是不是法力行（上限、剩余）：含蓄价格采纳（AdoptHiddenPrice）和数目贴平的容忍门共用。
    private static bool IsManaRow(string diff) =>
        Regex.IsMatch(diff, @"^p\d\.(mana|mana_left) engine \d+ vs record \d+$");

    // 数目跟记录走（owner 2026-12-18 的裁决 #1：不设开关——引擎自己写的记录和混着真差异的步子照旧大声报）。
    // 只比张数和没揭晓的槽位：差异全是这一类时，手牌照记录重摆（ResyncHand：本地方逐张点名补种，没点名的
    // 拿走/补占位卡），牌库凑数（Resize，只动填充卡），费用照记录；都记一笔发现，一张牌只记一次。
    // 混进任何别的差异（战场、英雄、法力、武器、已揭晓的手牌身份）就不补，照常走下面的重试梯子——
    // 效果读的是一副不知道内容的牌库，张数差是占位牌库的正常结果；别的差是真引擎差异，不许被抹掉。
    private static void SettleCounts(Game game, ReplayRecord record, int s, ReplayReport report)
    {
        if (IsEngineRecord(record) || s <= 0 || HasPendingChoice(game)) return;
        var state = record.Steps[s].State;
        if (state == null) return;
        var diffs = CompareState(game, state, record.LocalPlayer, null, true);
        if (diffs.Count == 0) return;
        // 法力行不挡数目这一路的贴平：出牌的法力差是含蓄价格（CompareBefore 里的 AdoptHiddenPrice 随后
        // 接手），手牌/牌库张数差是牌库内容（这里的贴平接手）——两边的救法不该互相挡死（2026-12-19 的
        // game-2026_12_08_18_56_32-13 第 42 步、12_18_20_40_04-04 第 26 步就是这两类一起来）。
        if (!diffs.All(diff => Reconcilable(diff) || IsManaRow(diff))) return;
        var previous = record.Steps[s - 1];
        foreach (int p in new[] { 1, 2 })
        {
            var want = state.Player(p);
            if (want == null) continue;
            var player = Player(game, p);
            int hadHand = player.HandZone.Count;
            int hadDeck = player.DeckZone.Count;
            ResyncHand(player, want, p == record.LocalPlayer, report);
            if (player.DeckZone.Count != want.Deck) DeckScripting.Resize(game, player, want.Deck);
            AlignHandCosts(game, p, want.Costs, report);
            NoteOnce(report, $"settle p{p} {previous.Source?.Card ?? previous.Kind}",
                $"step {s} after p{previous.Actor} played {previous.Source?.Card ?? "-"}: p{p}'s hand/deck counts set to the"
                + $" record's (hand {hadHand}→{want.Hand?.Count ?? hadHand}, deck {hadDeck}→{want.Deck}); the effect reads deck"
                + " content the replay's stand-in deck does not carry");
        }
    }

    // —— 牌库摆位：先底段后顶部 ——

    private static string ScriptDecks(ReplayRecord record, int s, Game game, ReplayReport report)
    {
        var step = record.Steps[s];
        var reserved = new HashSet<int>();
        // 引擎没有的卡摆不了，记一笔；抽到它时状态会对不上。
        if (report != null)
            foreach (string id in (step.Draws ?? new List<DrawEntry>()).Select(draw => draw.Card)
                .Concat((step.DeckBottom?.Values ?? Enumerable.Empty<List<string>>()).SelectMany(ids => ids).ToList()))
                if (id != null && ReplayCapture.CardOf(id) == null)
                    report.Notes.Add($"step {s + 1}: the engine does not have card {id} that the record names");
        foreach (int player in new[] { 1, 2 })
        {
            var segment = step.DeckBottomOf(player);
            if (segment == null || segment.Count == 0) continue;
            // 挑选（打出 WW_092）那一步的 deck_bottom 是选择提供出来的次序，第一张在最底下；交换（打出 TSC_908）
            // 那一步是从这一段的上面往下面排，最后一张在最底下。按打出的牌分。
            bool offers = ReplayCapture.SameCard(step.Source?.Card, RecordedGame.FrackingCardId);
            string error = offers
                ? DeckScripting.ScriptBottomOffers(game, Player(game, player), segment, reserved)
                : DeckScripting.ScriptBottom(game, Player(game, player), segment, reserved);
            if (error != null) return $"p{player}'s deck bottom: {error}";
        }
        // 挑选的回答那一步（上一步打出的是 WW_092）：上一步摆在牌库底的选项还在底段等着按次序结算，先占住。
        // 不占的话顶部清单里一张同名的牌会把它挪到顶上（见 DeckScripting.ReserveBottom）。
        if (step.Kind == "choice" && s > 0
            && ReplayCapture.SameCard(record.Steps[s - 1].Source?.Card, RecordedGame.FrackingCardId))
        {
            foreach (int player in new[] { 1, 2 })
            {
                var segment = record.Steps[s - 1].DeckBottomOf(player);
                if (segment != null) DeckScripting.ReserveBottom(Player(game, player), segment, reserved);
            }
        }
        foreach (int player in new[] { 1, 2 })
        {
            // draws 带第三项的不摆到牌库顶："bottom" 已经由 deck_bottom 摆在牌库底，"deck" 是从牌库中间挑走的（见 DeckPick）。
            // 记录方把「牌库→战场」的不经过手的召唤（亡语从牌库召唤、抽到即召唤的复本）也按牌库前后差补记成
            // 抽牌。引擎自己写的记录带牌表、发牌次序确定，这一步的自然执行本来就会送出同一张——把它摆上牌库顶
            // 反而改了牌序，同一步里的随机召唤就抽中别的了（2026-12-19，泰坦记录重放：食物大战主菜的亡语）。
            // 认法：这张牌在下一段状态里在这一方战场上而不在这方手里。引擎记录的手牌逐格点名，认得出；
            // 日志记录的对手手牌全是 null 认不出，照旧摆顶（那边的牌库是占位卡，跟着重试梯子走）。
            var after = s + 1 < record.Steps.Count ? record.Steps[s + 1].State : record.Final;
            var tops = new List<string>();
            foreach (var entry in step.DrawsOf(player).Where(entry => entry.Tag == null))
            {
                if (IsEngineRecord(record) && entry.Card != null && after?.Player(player)?.Hand is List<string> nextHand
                    && nextHand.Count > 0 && nextHand.All(id => id != null) && !nextHand.Contains(entry.Card)
                    && after.Player(player)?.Board?.Any(m => ReplayCapture.SameCard(m.Card, entry.Card)) == true)
                    continue;   // 牌库→战场的召唤：不摆，确定的执行自己会送
                tops.Add(entry.Card);
            }
            if (tops.Count == 0) continue;
            string error = DeckScripting.ScriptTop(game, Player(game, player), tops, reserved);
            if (error != null) return $"p{player}'s deck top: {error}";
        }
        return null;
    }

    // 对手打出的手牌，日志到打出时才揭晓。重演时引擎手里那张可能是随机生成的另一张（发现、随机给牌），
    // 或者引擎根本没生成出来。记录说此刻手里有它而引擎手里没有：照记录换进来，换掉一张记录里没揭晓的牌，
    // 手牌张数不变。这是重放时照记录补的，记一笔发现，不算对不上。
    private static string EnsureHandCard(Game game, ReplayRecord record, int s, ReplayReport report)
    {
        var step = record.Steps[s];
        if (step.Kind == "choice" || step.Actor == record.LocalPlayer || step.Source?.Zone != "HAND" || step.Source.Card == null)
            return null;
        var actor = Player(game, step.Actor);
        string want = step.Source.Card;
        if (actor.HandZone.Any(card => ReplayCapture.SameCard(card.Card.Id, want))) return null;
        Card card = ReplayCapture.CardOf(want);
        if (card == null) return $"cannot replay step {s + 1} (turn {step.Turn}): p{step.Actor} plays {want}: the engine does not have this card";
        var known = Multiset((step.State?.Player(step.Actor)?.Hand ?? new List<string>()).Where(id => id != null));
        var engineCounts = Multiset(actor.HandZone.Select(item => item.Card.Id));
        // 替身的人选：记录没点名的槽位（null）照旧让；点名的 ID 引擎里多出来的那份也可以让——那是重演方自己
        // 生成的替身，记录点名的份数别的副本已经满足了（2026-12-18：对手手里全是引擎生成的牌、没有「没揭晓的
        // 槽位」可换的那一类）。同分时先填充卡、先引擎生成的牌，起手发到的真牌最后；记录说的那个手牌位置上的
        // 永远最优先（打了另一张，之后的手牌次序就对不上）。
        IPlayable victim = null;
        int bestScore = int.MaxValue;
        foreach (var held in actor.HandZone)
        {
            string id = held.Card.Id;
            bool named = known.TryGetValue(id, out int wanted) && wanted > 0;
            if (named && (!engineCounts.TryGetValue(id, out int copies) || copies <= wanted)) continue;
            if (step.Source.Pos == held.ZonePosition + 1) { victim = held; break; }
            int score = (named ? 4 : 0)
                + (DeckScripting.IsFillerId(id) ? 0
                    : HiddenZoneRules.ProvenanceOf(held).Kind == ProvenanceKind.Opening ? 2 : 1);
            if (score < bestScore) { bestScore = score; victim = held; }
        }
        // 手里的牌记录都点名了、也没有多余副本：没有能换的。不补，照常去找合法的决定，找不到就在那儿报。
        if (victim == null) return null;
        int index = victim.ZonePosition;
        actor.HandZone.Remove(victim);
        actor.SetasideZone.Add(victim);
        // 记录点名奇利亚斯画框（组装体的实体 id 就是画法框，比卡时按 TOY_330 认，ReplayCapture.EngineId）：
        // 从记录的攻血（和嘲讽）拟合模块对，走引擎自己的合成装上真正的组装卡——Pylon 的「其他随从 +1 攻击」
        // 光环、Ticking 的按随从降费这些异能跟着模块一起回来（卡表的画框行是 0/0 占位，数值全在实体标签里，
        // 2026-12-19 的 game-2026_12_14_22_03_28-01 就是它）。拟合不中（状态没出现、八模块两两都齐不上的）
        // 照旧落画框架、把攻血写上——那一版残余的差异由状态对齐和法力采纳兜着。
        Card build = card;
        MinionState zilliax = null;
        if (DeckbuildingRules.IsZilliaxArt(want))
        {
            zilliax = RecordedMinion(record, s, step.Actor, want);
            if (zilliax != null)
            {
                Card fitted = FitZilliax(zilliax);
                if (fitted != null)
                {
                    build = fitted;
                    report?.Notes.Add($"step {s + 1}: {want} is an assembled Zilliax; the module pair is fitted from the"
                        + $" record's board ({zilliax.Attack}/{zilliax.Health}{(zilliax.Taunt ? ", taunt" : "")})"
                        + " and built through the engine's own composition (the modules' behaviours come with it)");
                    zilliax = null;
                }
            }
        }
        var created = Entity.FromCard(actor, build);
        if (zilliax != null)
        {
            // 画框架本身 0/0：记录的攻血（和嘲讽）在进手时写上（AV_130 同一条路：手牌标签随进场带入），
            // 不然框架当场死。
            created[GameTag.ATK] = zilliax.Attack;
            created[GameTag.HEALTH] = zilliax.Health;
            if (zilliax.Taunt) created[GameTag.TAUNT] = 1;
            report?.Notes.Add($"step {s + 1}: {want} is a Zilliax art frame; its module stats come from the record's board"
                + $" ({zilliax.Attack}/{zilliax.Health}{(zilliax.Taunt ? ", taunt" : "")}), adopted onto the stand-in");
        }
        actor.HandZone.Add(created, index);
        report?.Notes.Add($"step {s + 1}: p{step.Actor} plays {want}: the replay's hand did not hold it (it was generated at random),"
            + $" put in place of {victim.Card.Id}");
        // 换进来的牌带着引擎默认的费用；这一下出不起时（记录里出得起，费用被重演看不见的效果降过——
        // 发现降费那类），把费用设成现在剩的法力。带费用光环的牌（组装奇利亚斯的上发条模块按随从降费
        // 那类，2026-12-19 的 game-2026_12_14_22_03_28-01）：直接写的费用会在光环下一次重算时被顶回去，
        // 再补一枚永久的 SUB 修正把差值压住（CostRules.AddModifier 的标量留在实体上，随光环重算一起生效）。
        // 设多了还是出不起、设少了之后法力对不上，都会报在那一步。
        if (created.Cost > actor.RemainingMana)
        {
            int had = created.Cost;
            int gap = had - Math.Max(0, actor.RemainingMana);
            created.Cost = Math.Max(0, actor.RemainingMana);
            CostRules.AddModifier((Playable)created, EffectOperator.SUB, gap);
            report?.Notes.Add($"step {s + 1}: {want}'s cost set from {had} to {created.Cost}"
                + " (the record plays it with less mana than the engine's price; the reduction came from an effect"
                + " the replay cannot see; a permanent cost modifier holds it there)");
        }
        return null;
    }

    // 从记录的出场数值拟合奇利亚斯的模块对：八个模块两两合成，攻血都对上、嘲讽一致的候选里，
    // 先取合成卡没有触发器的那对（2026-12-19 的 game-2026_12_14_22_03_28-01：3/5 有两对——
    // 能量+避雷针和上发条+避雷针，两对都带避雷针的光环分不出；能量模块「回合开始翻倍攻击」的
    // 触发器会把攻翻到 6，记录里它一直是 3，所以排除带触发的），再取带光环的（避雷针的
    // 「你的其他随从 +1 攻击」是状态里看得见的那条异能）。分不出就取第一个候选（模块按卡表序）。
    // 装错了差异照常报。
    private static Card FitZilliax(MinionState played)
    {
        var modules = DeckbuildingRules.ZilliaxModules
            .Select(id => ReplayCapture.CardOf(id))
            .Where(m => m != null)
            .ToList();
        Card best = null;
        int Rank(Card c)
        {
            if (c.Power?.Trigger != null) return 0;   // 有触发器（回合开始翻倍那类）：最不可信
            if (c.Power?.Aura != null) return 2;      // 无触发带光环（避雷针的 +1 攻击是状态里看得见的）
            return 1;                                 // 无触发无光环
        }
        for (int i = 0; i < modules.Count; i++)
            for (int j = i + 1; j < modules.Count; j++)
            {
                Card composed;
                try { composed = GeneratedDefinitionRules.Deluxe(modules[i], modules[j]); }
                catch (Exception caught) when (caught is OverflowException or ArgumentException) { continue; }
                if (composed.ATK != played.Attack || composed.Health != played.Health) continue;
                if (played.Taunt && composed[GameTag.TAUNT] != 1) continue;
                if (best == null || Rank(composed) > Rank(best)) best = composed;
            }
        return best;
    }
    // 手牌/牌库按原下标换实体（和 PlaceCard 的换实体同一条路），别的区（被施放、被弃、候选区）
    // ChangeEntityBlock 原位换卡。张数不动；引擎没有点名的卡时调用方在答之前已经照旧报了。
    // 这张实体要是已经出了区（无处可寻）：记一笔，等记录再点名它的时候 EnsureHandCard 会补。
    private static string AdoptPickedEntity(Game game, Controller actor, int offerEntityId, string want, ReplayReport report, int number)
    {
        Card card = ReplayCapture.CardOf(want);
        if (card == null) return null;
        // 泰坦技能的衍生物（TTN_429t 那类）不是任何区里的实体：技能牌不建实体、不进任何区域
        // （Actions/TitanRules），把答掉的选项换成它只会污染局面（换出来的牌哪儿都不在，真技能也没用上）。
        // 技能声明（Card.TitanAbilities）在引擎内部、重演这边够不着，照卡面认（IsTitanAbilityToken）。
        if (IsTitanAbilityToken(card))
        {
            NoteOnce(report, $"token {want}", $"step {number}: the record's pick {want} is a titan ability token and is no"
                + " entity in any zone; the answered offer stays as it is and no card is swapped in");
            return null;
        }
        IPlayable entity = game.IdEntityDic.TryGetValue(offerEntityId, out var found) ? found : null;
        if (entity == null || entity.Zone == null)
        {
            NoteOnce(report, $"adopt pick {want}", $"step {number}: the answered offer is gone; {want} is only planted"
                + " when the record names it again");
            return null;
        }
        if (entity.Zone == actor.HandZone)
        {
            int index = entity.ZonePosition;
            actor.HandZone.Remove(entity);
            actor.SetasideZone.Add(entity);
            actor.HandZone.Add(Entity.FromCard(actor, card), index);
        }
        else if (entity.Zone == actor.DeckZone)
        {
            int index = entity.ZonePosition;
            actor.DeckZone.Remove(entity);
            actor.SetasideZone.Add(entity);
            Generic.InsertIntoDeck(actor, Entity.FromCard(actor, card), index);
        }
        else
        {
            Generic.ChangeEntityBlock(actor, entity, card, true);
        }
        // 发现/挖底的干系实体（DiscoverRealRules.BoundEntity）：替身选项身上系着牌库里的真身，效果结算读的
        // 是真身（挖底抽上来那张、IgneousLavagorger 的护甲读真身的费用那类）。只换替身不换真身，读到的还是
        // 替身牌库里的那张：真身也换成点名的牌（BoundEntity 还指着同一个实体号，往后读就是点名的牌）。
        int boundId = entity[DiscoverRealRules.BoundEntity];
        if (boundId != 0 && game.IdEntityDic.TryGetValue(boundId, out var bound) && bound?.Zone == actor.DeckZone)
            Generic.ChangeEntityBlock(actor, bound, card, true);
        return null;
    }

    // 泰坦技能牌照卡面认（TTN_429t、TTN_429t2、YOG_516t 那类）：0 费法术、ID 是「去掉尾巴 t/t 数字之后还在
    // 引擎里的另一张牌」。头牌不是泰坦也认不出（引擎的技能声明内部够不着），这一条没有更硬的凭据——认错的
    // 代价只是一次换牌被跳过、记一笔发现。
    private static bool IsTitanAbilityToken(Card card)
    {
        if (card == null || card.Type != CardType.SPELL || card.Cost != 0) return false;
        string id = card.Id;
        int cut = id.Length;
        while (cut > 0 && id[cut - 1] >= '0' && id[cut - 1] <= '9') cut--;
        if (cut == 0 || id[cut - 1] != 't') return false;
        string head = id.Substring(0, cut - 1);
        if (head.Length == 0) return false;
        Card headCard = ReplayCapture.CardOf(head);
        return headCard != null && !ReferenceEquals(headCard, card);
    }

    // 选择答掉之后，点名的牌落到了实机把它放下的地方，而引擎在同一格上落的是别的。两种来历：替身答的发现
    // （选项实体在召唤落地时被吃掉，AdoptPickedEntity 无处可换，棋盘上留的是替身召唤的那张）；pick 就在
    // 选项里、答得也对，但召唤随后落到格子上的随机结果是引擎自己的牌而不是点名的（YOP_004 的格子落成了
    // GDB_862 那类）。只要 pick 在下一步的状态里作为棋盘随从落在具体的格子上、引擎那一格不是它，就照可见
    // 结果把那一格换成点名的牌（ChangeEntityBlock + Fit，TryForcedSummon 同一条路）。其余门槛照旧：记录
    // 下一状态的棋盘数目和引擎一致（只许换、不许插不许删）、点名的牌最多落在四个格子上；引擎棋盘上已经有
    // 同名的随从、又不在点名的格子上就不再换（两张重名把真身挤掉）；换完还有别的差异就照常走下一步的比较
    // ——真正的引擎错不许被它盖住。
    private static void AdoptPickOutcome(Game game, ReplayRecord record, int s, ReplayReport report)
    {
        if (IsEngineRecord(record) || report == null) return;
        var step = record.Steps[s];
        if (step.Kind != "choice") return;
        string pick = step.PickedCard;
        if (pick == null || ReplayCapture.CardOf(pick) == null) return;
        var next = s + 1 < record.Steps.Count ? record.Steps[s + 1].State : record.Final;
        if (next == null) return;
        var wantBoard = next.Player(step.Actor)?.Board;
        if (wantBoard == null) return;
        var slots = new List<int>();
        for (int i = 0; i < wantBoard.Count; i++)
            if (wantBoard[i]?.Card != null && ReplayCapture.SameCard(wantBoard[i].Card, pick))
                slots.Add(i);
        if (slots.Count == 0 || slots.Count > 4) return;
        var actor = Player(game, step.Actor);
        if (actor.BoardZone.Count != wantBoard.Count) return;   // 数目不一致：那是召唤数目的事，不许在这里换
        var named = new HashSet<int>(slots);
        foreach (int i in slots)
        {
            var want = wantBoard[i];
            var have = actor.BoardZone[i];
            if (ReplayCapture.SameCard(have.Card.Id, want.Card)) continue;
            Card card = ReplayCapture.CardOf(want.Card);
            if (card == null) return;
            // 引擎棋盘上已经有同名的随从、又不在记录点名的格子上：再换就是两张重名、把真身挤掉
            // （BT_703 换上、恩佐斯被顶到尾后那类）。这一格不动，记一笔，让后面的状态校正（Resync）去贴。
            bool duplicate = false;
            for (int j = 0; j < actor.BoardZone.Count && !duplicate; j++)
                if (j != i && !named.Contains(j)
                    && ReplayCapture.SameCard(actor.BoardZone[j].Card.Id, want.Card)) duplicate = true;
            if (duplicate)
            {
                NoteOnce(report, $"pick outcome skip {pick}@{s}", $"step {s + 1}: the record's pick {pick} would be re-skinned onto"
                    + $" p{step.Actor}'s board slot {i + 1}, but the engine already holds a {want.Card} elsewhere on the board;"
                    + " the slot is left for the state resync to settle");
                continue;
            }
            Generic.ChangeEntityBlock(actor, have, card, true);
            Fit(have, want);
            NoteOnce(report, $"pick outcome {pick}@{s}",
                $"step {s + 1}: the record's pick {pick} is adopted by its visible outcome at p{step.Actor}'s"
                + $" board slot {i + 1} (the answered offer was consumed by the summon)");
        }
    }

    // —— E3：把记录里的一步对到引擎的合法决定 ——

    private static string FindTask(Game game, IReadOnlyList<PlayerTask> legal, ReplayRecord record, int s,
        out PlayerTask found, out int? adoptEntity, out string adoptWant)
    {
        found = null;
        adoptEntity = null;
        adoptWant = null;
        var step = record.Steps[s];
        int number = s + 1;
        switch (step.Kind)
        {
            case "end_turn":
            {
                int current = NumberOf(game, game.CurrentPlayer);
                if (current != step.Actor)
                    return $"cannot replay step {number} (turn {step.Turn}): it is p{current}'s turn in the engine";
                found = legal.OfType<EndTurnTask>().FirstOrDefault(t => NumberOf(game, t.Controller) == step.Actor);
                if (found == null)
                    return $"cannot replay step {number} (turn {step.Turn}): p{step.Actor} cannot end the turn now; legal were: {DescribeLegal(game, legal)}";
                return null;
            }
            case "choice":
            {
                // 挂着的选择有两种：GENERAL（发现、样本）和 TARGET（效果接着问目标），都按同一份记录答。
                string error = FindPick(game, legal, record, s, out found, out adoptEntity, out adoptWant);
                return error == null ? null : $"cannot replay step {number} (turn {step.Turn}): {error}";
            }
            default:
                return MatchAction(game, legal, record, s, out found);
        }
    }

    // 在挂着的选择里找记录选中的那一张：pick 是选中的牌的卡牌 ID，没揭晓（null）时随便哪一张都行。
    // 在 ExecuteStep 传进来的同一份 legal 里找：选项任务每次 Runner.Legal 都新造，再生成一遍就换成
    // 另一批实例了，答案要和摆观察用的那份合法清单是同一批（采样按引用在里面找位次）。
    // 点名的牌不在选项里而引擎有这张卡：照占位的那份答（adoptEntity 把答掉的那张实体号带给 ExecuteStep，
    // 答完换成点名的牌）；引擎没有这张卡才照旧报——那是真对不上。
    private static string FindPick(Game game, IReadOnlyList<PlayerTask> legal, ReplayRecord record, int s,
        out PlayerTask found, out int? adoptEntity, out string adoptWant)
    {
        found = null;
        adoptEntity = null;
        adoptWant = null;
        var step = record.Steps[s];
        var offers = legal.OfType<ChooseTask>()
            .Where(t => t.Controller.Choice?.ChoiceType is ChoiceType.GENERAL or ChoiceType.TARGET)
            .Where(t => NumberOf(game, t.Controller) == step.Actor).ToList();
        if (offers.Count == 0)
            return $"no choice is pending for p{step.Actor} in the engine";
        string want = step.PickedCard;
        if (want == null)
        {
            found = offers[0];
            return null;
        }
        string CardOf(ChooseTask offer) => offer.Choices.Count != 0 && game.IdEntityDic.ContainsKey(offer.Choices[0])
            ? game.IdEntityDic[offer.Choices[0]].Card.Id : "?";
        found = offers.FirstOrDefault(offer => ReplayCapture.SameCard(CardOf(offer), want));
        if (found != null) return null;
        // 从牌库里挑走的（DeckPick）：不换——效果读的是牌库内容，占位牌库喂不出过滤的候选，后面的选择
        // 就开不出来。照旧报出去，重试的路上补种进牌库重做（TryRetry 的 plant）。
        var deckPick = DeckPick(record, s);
        if (deckPick.HasValue && ReplayCapture.SameCard(deckPick.Value.Card, want))
            return $"pick {want} is not among the engine's offers [{string.Join(", ", offers.Select(CardOf))}]"
                + " (the record draws it out of the deck; it is planted into the deck and this step is redone)";
        if (ReplayCapture.CardOf(want) == null)
            return $"pick {want} is not among the engine's offers [{string.Join(", ", offers.Select(CardOf))}]"
                + " and the engine does not have this card";
        found = PickOfferAt(game, offers, null) ?? offers[0];
        var chosen = found as ChooseTask;
        adoptEntity = chosen != null && chosen.Choices.Count != 0 ? chosen.Choices[0] : 0;
        adoptWant = want;
        return null;
    }

    // 记录点的手牌位置上的那一份选项（选自己手牌的选择，pos 是 1 起）；没有就 null。
    private static ChooseTask PickOfferAt(Game game, List<ChooseTask> offers, int? pos)
    {
        if (!pos.HasValue || pos.Value <= 0) return null;
        foreach (var offer in offers)
            if (offer.Choices.Count != 0 && game.IdEntityDic.TryGetValue(offer.Choices[0], out var entity)
                && entity.ZonePosition + 1 == pos.Value)
                return offer;
        return null;
    }

    // option（本地玩家的选项）和 block（对手在顶层发起的动作块）都按来源对。
    private static string MatchAction(Game game, IReadOnlyList<PlayerTask> legal, ReplayRecord record, int s, out PlayerTask found)
    {
        found = null;
        var step = record.Steps[s];
        int number = s + 1;
        var src = step.Source;
        if (src == null) return $"cannot replay step {number}: the step has no source";
        var actor = Player(game, step.Actor);
        if (HasPendingChoice(game))
            return $"cannot replay step {number} (turn {step.Turn}): a choice is still pending in the engine but the record's step"
                + $" is not a choice; legal were: {DescribeLegal(game, legal)}";
        int current = NumberOf(game, game.CurrentPlayer);
        if (current != step.Actor)
            return $"cannot replay step {number} (turn {step.Turn}): it is p{current}'s turn in the engine";
        if (src.Card == null)
            return $"cannot replay step {number} (turn {step.Turn}): the record does not name the card p{step.Actor} acts with"
                + " (it was never revealed in the log)";

        string targetError = ResolveTarget(game, step, out var target);
        if (targetError != null) return $"cannot replay step {number} (turn {step.Turn}): {targetError}";
        bool wantsTarget = step.Target != null;

        if (src.Kind == "HERO" && src.Zone != "HAND")
        {
            // 英雄攻击：HeroAttackTask 没有来源实体，攻的就是行动方的英雄。
            var attacks = legal.OfType<HeroAttackTask>().Where(t => t.Controller == actor).ToList();
            found = attacks.FirstOrDefault(t => t.ActionTarget == target)
                ?? (wantsTarget ? null : attacks.FirstOrDefault());
            return found == null ? NoMatch(game, legal, step, number) : null;
        }
        if (src.Kind == "HERO_POWER")
        {
            // 英雄技能只按玩家认（皮肤记录里的技能 ID 和引擎的不同）；目标用来挑。
            var powers = legal.OfType<HeroPowerTask>().Where(t => t.Controller == actor).ToList();
            found = powers.FirstOrDefault(t => t.ActionTarget == target)
                ?? (wantsTarget ? null : powers.FirstOrDefault());
            return found == null ? NoMatch(game, legal, step, number) : null;
        }
        if (src.Kind == "STARSHIP")
        {
            // 发射星舰：等待发射的船不建实体，记录里是造出来的 STARSHIP 来源（RecordedGame.SourceRef）；按玩家认，
            // 船的卡牌 ID 用来挑（哪一艘只看主人的职业，正常只有一种）。
            var launches = legal.OfType<LaunchStarshipTask>().Where(t => t.Controller == actor).ToList();
            found = launches.FirstOrDefault(t => step.PickedCard != null && ReplayCapture.SameCard(t.Ship.Id, step.PickedCard))
                ?? launches.FirstOrDefault();
            return found == null ? NoMatch(game, legal, step, number) : null;
        }
        if (src.Zone == "HAND")
        {
            // 出手牌（引擎把少数手牌当“激活”给，比如 BE_017 这类：来源对上就行）。
            var same = legal.Where(t => t.Controller == actor && t.Source != null && t.Source.Zone != null
                && t.Source.Zone.Type == Zone.HAND && ReplayCapture.SameCard(t.Source.Card.Id, src.Card));
            // 没有动作块的是交易（日志里是 DECK_ACTION 块，目标就是它自己）这类不出牌的动作：先认交易、备战、手牌动作（熔锻），
            // 认不到再当出牌（对局在选项发出后同一刻结束，那一下没有块、也没结算，见 UnresolvedLastOption）。
            // 同名的好几张：先认记录说的手牌位置上的那一张（本地方的手牌次序日志里是确切的，打了另一张，之后的手牌次序就对不上）。
            IOrderedEnumerable<PlayerTask> ordered = step.Block == null
                ? same.OrderByDescending(t => src.Pos >= 1 && t.Source.ZonePosition + 1 == src.Pos)
                    .ThenByDescending(t => t is TradeCardTask).ThenByDescending(t => t is PrepareCardTask).ThenByDescending(t => t is HandActionTask).ThenByDescending(t => t is PlayCardTask)
                : same.OrderByDescending(t => src.Pos >= 1 && t.Source.ZonePosition + 1 == src.Pos).ThenByDescending(t => t is PlayCardTask);
            int? zonePosition = PlayedZonePosition(record, s);
            found = ordered
                .ThenByDescending(t => wantsTarget && t.ActionTarget == target)
                .ThenByDescending(t => t is PlayCardTask play && play.Source is (Minion or BoardObject)
                    && zonePosition is int position && play.ZonePosition == position)
                .FirstOrDefault();
            // 目标是自己手里的一张牌：引擎不在打出的时候指它，打出之后开一个选择来问（Actions/DecisionBattlecry.cs 那一类）。
            // 引擎给得出带目标的打法就用它；给不出就认不带目标的那种，那张牌在 ExecuteStep 里答选择时给出。
            // 抉择打出（CFM_308 这类）：branch 是选中的分支牌（SendOption 的 selectedSubOption），同一张牌
            // 的打出任务按分支各有一份（ChooseOne 指着分支实体）。分支对得上就照它认；对不上（branch 不是
            // 这张牌的哪一支）就不动，照旧走上面的排序和后面的兜底。
            if (step.Branch != null && ReplayCapture.CardOf(src.Card)?.ChooseOne == true)
            {
                var byBranch = legal.OfType<PlayCardTask>()
                    .Where(t => t.Controller == actor && t.Source != null && ReplayCapture.SameCard(t.Source.Card.Id, src.Card)
                        && t.ChooseOne != 0 && game.IdEntityDic.TryGetValue(t.ChooseOne, out var option)
                        && ReplayCapture.SameCard(option.Card.Id, step.Branch))
                    .ToList();
                var picked = byBranch.FirstOrDefault(t => t.ActionTarget == target) ?? byBranch.FirstOrDefault();
                if (picked != null && (!wantsTarget || picked.ActionTarget == target || picked.ActionTarget == null))
                {
                    found = picked;
                    if (picked.ActionTarget == null) wantsTarget = false;
                }
            }
            if ((found == null || wantsTarget && found.ActionTarget != target) && TargetsOwnHand(step))
            {
                wantsTarget = false;
                found = ordered
                    .ThenByDescending(t => t is PlayCardTask play && play.Source is (Minion or BoardObject)
                        && zonePosition is int position && play.ZonePosition == position)
                    .FirstOrDefault();
            }
            if (found == null || wantsTarget && found.ActionTarget != target) return NoMatch(game, legal, step, number);
            return null;
        }
        if (src.Zone == "PLAY" && src.Kind is "MINION" or "LOCATION")
        {
            var source = BoardAt(actor, src.Pos);
            if (source == null || !ReplayCapture.SameCard(source.Card.Id, src.Card))
                source = actor.BoardZone.Slots.FirstOrDefault(card => ReplayCapture.SameCard(card.Card.Id, src.Card));
            if (source == null)
                return $"cannot replay step {number} (turn {step.Turn}): p{step.Actor} has no {src.Kind} {src.Card} on the board";
            var sameSource = legal.Where(t => t.Controller == actor && t.Source == source).ToList();
            found = sameSource
                // 有目标就是攻击，没有目标才是它自己的激活（古神、地标那类）。泰坦的 pick 说的是哪个技能，
                // 排在最前；日志把技能号记在 branch 上（pick 是空的），两处都看。
                .OrderByDescending(t => wantsTarget ? t.ActionTarget == target : t is not MinionAttackTask)
                .ThenByDescending(t => t is TitanTask titanUse && (step.PickedCard ?? step.Branch) != null
                    && ReplayCapture.SameCard(titanUse.Ability.Id, step.PickedCard ?? step.Branch))
                .FirstOrDefault();
            if (found == null || wantsTarget && found.ActionTarget != target)
            {
                // 分支激活（BE_017 这类）：记录带 branch 和目标，目标其实是激活打开的选择要问的，不是动作
                // 自己的（引擎的激活任务不带目标，照记录的目标找就报 cannot replay）。来源上认得到不带目标
                // 的激活任务就用它，不再要目标——目标由 ExecuteStep 的分支轮答。
                // 不带 branch 的激活也一样（古神在场上、BE_017/BE_013 开 GENERAL 选择那类）：记录把选择
                // 第二轮选中的目标写在了激活步上，branch 是空的。同源的合法任务里没有攻击、只有这种不带
                // 目标的激活（ACTIVATE）时直接认它；有攻击在就照旧——那时目标对不上是真差异，要大声报。
                var activation = sameSource.FirstOrDefault(t => t is not MinionAttackTask && t.ActionTarget == null);
                bool activationOnly = activation != null && !sameSource.Any(t => t is MinionAttackTask)
                    && activation is (ActivateLocationTask or ActivateOldGodTask);
                if (activation != null && (step.Branch != null || activationOnly))
                {
                    found = activation;
                    wantsTarget = false;
                }
            }
            if (found == null || wantsTarget && found.ActionTarget != target) return NoMatch(game, legal, step, number);
            return null;
        }
        // 别的来源（墓地里、牌库里的牌发起的动作）：只按卡牌 ID 对。
        found = legal.FirstOrDefault(t => t.Controller == actor && t.Source != null && ReplayCapture.SameCard(t.Source.Card.Id, src.Card));
        return found == null ? NoMatch(game, legal, step, number) : null;
    }

    private static string NoMatch(Game game, IReadOnlyList<PlayerTask> legal, StepInfo step, int number)
    {
        string verb = step.Source?.Zone == "HAND" ? "plays"
            : step.Source?.Kind is "MINION" or "HERO" ? "attacks"
            : step.Source?.Kind == "HERO_POWER" ? "uses"
            : step.Source?.Kind == "LOCATION" ? "activates" : "acts with";
        string target = step.Target == null ? "-" : $"p{step.Target.Player} {step.Target.Card ?? step.Target.Kind}";
        return $"cannot replay step {number} (turn {step.Turn}): p{step.Actor} {verb} {step.Source?.Card ?? "-"} -> {target};"
            + $" legal were: {DescribeLegal(game, legal)}";
    }

    private static string DescribeLegal(Game game, IReadOnlyList<PlayerTask> legal)
    {
        var items = legal.Select(t => ReplayCapture.DescribeTask(t, game)).ToList();
        return "[" + string.Join("; ", items.Take(20)) + (items.Count > 20 ? "; ..." : "") + "]";
    }

    // 摆的位置：记录的 position 是客户端的 selectedPosition，战场从左数第几个（1 起），引擎的 ZonePosition 从 0 数。
    // 对手打出随从、地标时日志没有这一项：看这一步之后的战场。它插在原来的随从之间，原来的随从次序不变、只是
    // 往后挪。之后的战场只多它一张时，去掉它正好是之前的战场，去掉的那一位就是；多出来好几张时（战吼召唤的排在
    // 它后面），它在从左往右第一个和原来不一样的位置上，扣掉它和后面召唤出来的，剩下的和原来一样。
    // 两种都认不出来就不管（引擎按默认位置摆），对不上就报。
    private static int? PlayedZonePosition(ReplayRecord record, int s)
    {
        var step = record.Steps[s];
        if (step.Source == null || step.Source.Card == null) return null;
        if (step.Position is int position) return position > 0 ? position - 1 : null;
        var before = step.State?.Player(step.Actor)?.Board;
        var after = (s + 1 < record.Steps.Count ? record.Steps[s + 1].State : record.Final)?.Player(step.Actor)?.Board;
        if (before == null || after == null || after.Count <= before.Count) return null;
        bool Same(MinionState left, MinionState right) =>
            ReplayCapture.SameCard(left.Card, right.Card) && left.Kind == right.Kind;
        bool IsThePlayed(MinionState minion) =>
            ReplayCapture.SameCard(minion.Card, step.Source.Card) && minion.Kind == step.Source.Kind;
        if (after.Count == before.Count + 1)
            for (int i = 0; i < after.Count; i++)
            {
                if (!IsThePlayed(after[i])) continue;
                bool same = true;
                for (int j = 0; j < after.Count && same; j++)
                {
                    if (j == i) continue;
                    int rest = j < i ? j : j - 1;
                    same = Same(after[j], before[rest]);
                }
                if (same) return i;
            }
        int extra = after.Count - before.Count - 1;
        for (int i = 0; i <= before.Count; i++)
        {
            if (i < before.Count && Same(after[i], before[i])) continue;
            if (!IsThePlayed(after[i])) return null;
            for (int j = i; j < before.Count; j++)
                if (!Same(after[j + 1 + extra], before[j])) return null;
            return i;
        }
        return null;
    }

    // 这一步的目标是行动方自己手里的一张牌：真实对局在打出时就指它（「选一张手牌弃掉」这类战吼）。
    private static bool TargetsOwnHand(StepInfo step) => step.Target?.Zone == "HAND" && step.Target.Player == step.Actor;

    // 目标参照落到引擎实体：kind HERO 就是那方的英雄（卡牌 ID 忽略，皮肤）；PLAY 上的 MINION/LOCATION
    // 是那方战场第 pos 个；HAND 是那方手牌第 pos 张；SECRET 是那方第 pos 个奥秘。记录给出非 null 的卡牌 ID 时
    // 必须对得上：那个位置上的不是它，就按卡牌 ID 再找一次（日志不记对手手牌里的位置变动，位置可能是旧的）。
    private static string ResolveTarget(Game game, StepInfo step, out IPlayable target)
    {
        target = null;
        var t = step.Target;
        if (t == null) return null;
        var player = t.Player is int owner ? Player(game, owner) : Player(game, step.Actor);
        IPlayable entity;
        if (t.Kind == "HERO") entity = player.Hero;
        else if (t.Zone == "HAND") entity = t.Pos >= 1 && t.Pos <= player.HandZone.Count ? player.HandZone[t.Pos - 1] : null;
        else if (t.Zone == "PLAY") entity = t.Pos >= 1 && t.Pos <= player.BoardZone.Slots.Count ? player.BoardZone.Slots[t.Pos - 1] : null;
        else if (t.Zone == "SECRET") entity = player.SecretZone.FirstOrDefault(secret => secret.ZonePosition + 1 == t.Pos);
        else entity = null;
        if (entity != null && t.Card != null && t.Kind != "HERO" && !ReplayCapture.SameCard(entity.Card.Id, t.Card))
        {
            IPlayable byCard = t.Zone == "HAND"
                ? player.HandZone.FirstOrDefault(card => ReplayCapture.SameCard(card.Card.Id, t.Card))
                : t.Zone == "PLAY" ? player.BoardZone.Slots.FirstOrDefault(card => ReplayCapture.SameCard(card.Card.Id, t.Card)) : null;
            if (byCard == null)
                return $"the record's target does not match the engine (engine {entity.Card.Id} vs record {t.Card} at p{t.Player} {t.Zone}/{t.Kind}@{t.Pos})";
            entity = byCard;
        }
        if (entity == null)
            return $"the record points at a target the engine does not have (p{t.Player} {t.Zone}/{t.Kind}@{t.Pos} {t.Card ?? ""})";
        target = entity;
        return null;
    }

    private static IPlayable BoardAt(Controller player, int pos)
    {
        var slots = player.BoardZone.Slots;
        return pos >= 1 && pos <= slots.Count ? slots[pos - 1] : null;
    }

    private static Controller Player(Game game, int number) => number == 1 ? game.Player1 : game.Player2;

    private static int NumberOf(Game game, Controller player) => player == game.Player1 ? 1 : 2;
}
