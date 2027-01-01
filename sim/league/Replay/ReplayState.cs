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
using static LeagueSim.ReplayCommon;
using static LeagueSim.ReplayResync;

namespace LeagueSim;

internal static class ReplayState
{
    // 一条出入说的是哪一项："p1.costs[4] engine 8 vs record 9" 说的是 p1.costs[4]。
    private static string Field(string diff) => diff.Split(" engine ")[0];

    // 校正之后还剩的出入（推不出来的：奥秘是哪几张、随着局面浮动的费用……）在这一局里不再比，只记一笔。
    // 不这样的话它会在后面每一步再报一次，把清单淹了。回合数不算：那要看引擎追不追得上，每一步都得比。
    internal static void IgnoreLeftovers(Game game, StateInfo state, ReplayRecord record, ReplayReport report, int number)
    {
        var left = CompareState(game, state, record.LocalPlayer, report, !IsEngineRecord(record))
            .Where(diff => !diff.StartsWith("turn ")).ToList();
        if (left.Count == 0) return;
        foreach (string diff in left) report.Ignored.Add(Field(diff));
        report.Notes.Add($"step {number}: after the state was reset to the record these still differ, and are not compared again in this"
            + $" record: {string.Join("; ", left.Take(6))}{(left.Count > 6 ? $" (+{left.Count - 6})" : "")}");
    }

    // 第 s 步之前先比状态。对不上、又正是对手的一次交易留下的出入时，在克隆上补做那次交易再比：
    // 比过了返回克隆（调用方换上它），diffs 清空；否则返回 null，diffs 是原来那些出入。
    internal static Game CompareBefore(Game game, ReplayRecord record, int s, ReplayReport report, out List<string> diffs)
    {
        bool log = !IsEngineRecord(record);
        var fresh = TakeFreshSummons(game);
        diffs = CompareState(game, record.Steps[s].State, record.LocalPlayer, report, log);
        // 亡语级联这一轮新召的随从：日志记录里的 exhausted 行是客户端没写过标签的缺省 False，引擎的新召
        // 是失调 True——照「日志比不了的就不比、引擎自己写的记录照旧比」的先例，只在召唤后第一次比较豁免
        // （证据 game-2026_12_19_15_50_05-20 第 89 步：BE_017@4 级联召的两只 2/2，记录 False、引擎 True）。
        if (fresh != null && log && diffs.RemoveAll(diff => FreshExhaustedDiff(game, diff, fresh)) != 0)
            NoteOnce(report, $"fresh summons {s}", $"step {s + 1}: the minions the previous step's cascade summoned are"
                + " not compared for exhaustion (the client log does not write the tag for them; the engine's own"
                + " records keep the comparison)");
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
                ReplayResync.RestoreSpentMana(player, want);
                NoteOnce(report, $"price p{p}@{s}", $"step {s + 1}: p{p}'s mana set from {hadMana}/{hadLeft} to"
                    + $" the record's {want.Mana}/{want.ManaLeft} after p{last.Actor} played {last.Source?.Card ?? "-"}"
                    + " (the price came from an effect the replay cannot see)");
            }
        }
        return true;
    }

    // 隐对手的法力轨迹采纳（水晶可以超过 10；来源卡未揭晓的对手段落照记录贴状态）。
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
        ReplayResync.RestoreSpentMana(player, want);
        NoteOnce(report, $"hidden mana p{hidden}@{s}", $"step {s + 1}: p{hidden}'s mana set from {hadMana}/{hadLeft} to"
            + $" the record's {want.Mana}/{want.ManaLeft} (the owner's ruling: mana crystals may exceed 10; the hidden"
            + " seat's cap-raising card was never revealed, so its mana trajectory is adopted from the record)");
        return true;
    }

    // 这一条「exhausted engine True vs record False」指的是不是本轮级联新召的那只：按差行里的战场格取引擎的
    // 实体（差行文本的下标是物理格，含地标），是本轮召唤账上的随从才算。
    private static bool FreshExhaustedDiff(Game game, string diff, HashSet<int> fresh)
    {
        var match = Regex.Match(diff, @"^p(\d)\.board\[(\d+)\]\.exhausted engine True vs record False$");
        if (!match.Success) return false;
        int slot = int.Parse(match.Groups[2].Value) - 1;
        var board = Player(game, int.Parse(match.Groups[1].Value)).BoardZone;
        if (slot < 0 || slot >= board.SlotCount || board.GetSlot(slot) is not Minion minion) return false;
        return fresh.Contains(minion.Id);
    }

    private static Card _tradeableCard;

    // 任意一张引擎实现了的可交易的卡（补做对手的交易时用它）：按卡牌 ID 排序取第一张，每次是同一张。
    private static Card TradeableCard() => _tradeableCard ??= Cards.All
        .Where(card => card.Implemented && card[GameTag.TRADEABLE] == 1)
        .OrderBy(card => card.Id, StringComparer.Ordinal)
        .FirstOrDefault();

    // —— E4：可见状态 ——

    // report 为 null 时不记发现（在克隆上试重做）。logRecord 是日志生成的记录：两处放松，手牌里引擎没有的卡
    // （CompareHand）和武器耐久的基数（CompareWeapon）。skipHiddenStart：开局那一刻的牌库张数、血量、护甲不比，
    // 它们取决于整副牌表，记录里没有，随后照记录定下来（AdoptStart）。
    // startState 是记录的第一份状态，只由终局比较传入：起始血量超过 30 的英雄死亡时记录终局少 10，见 CompareHero。
    internal static List<string> CompareState(Game game, StateInfo expected, int localPlayer, ReplayReport report = null,
        bool logRecord = false, bool skipHiddenStart = false, StateInfo startState = null)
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
            CompareHero(x, a.Hero, e.Hero, diffs, skipHiddenStart, startState?.Player(p)?.Hero?.Health);
            // 日志记录里隐藏玩家的 EXHAUSTED 不可靠：客户端只在标签变化时写它，没写过的格子记录里是
            // False 缺省（game-2026_12_08_18_56_32-13 第 41 步：当回合召唤的随从记录里是醒着的）。
            // 隐藏玩家不比疲劳；本地的照比（本地日志带）。引擎记录两边都照比。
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

    // 血量是减过 DAMAGE 的（受伤只改 DAMAGE），直接和引擎现在的血量比。终局有一条记录侧口径：起始血量
    // 超过 30 的英雄（威奈尔 REV_018 的 40 血）被伤害打死时，客户端死亡结算剥掉「血量设为 40」的附魔，
    // HEALTH 回 30，转换器 health = HEALTH − DAMAGE 比死亡瞬间少（首步血量 − 30）。引擎没有这个剥附魔，
    // 重演把起始血量照记录钉成 40（AdoptStart），值是真实的。只在终局比较（ReplayDriver 的 final 调用传
    // 记录首步血量）、两边都 ≤ 0 时按「受到的伤害」归一：记录值 +（首步血量 − 30）＝首步血量 − DAMAGE，
    // 与引擎同口径（证据 game-2026_12_21_21_06_05-12：16+5甲吃 24 点分摊，引擎 0、记录 −10）。步内比较、
    // 30 血局和活英雄不归一，差异照旧大声报。
    private static void CompareHero(string x, HeroState a, HeroState e, List<string> diffs, bool skipHiddenStart,
        int? recordStartHealth = null)
    {
        // 英雄牌 ID 不比（皮肤）：记录 HERO_07a、引擎 HERO_07 说的是同一个英雄。
        if (e == null) return;
        int recordHealth = e.Health;
        if (recordStartHealth is > 30 && a.Health <= 0 && recordHealth <= 0)
            recordHealth += recordStartHealth.Value - 30;
        if (!skipHiddenStart && a.Health != recordHealth)
            diffs.Add($"{x}.hero.health engine {a.Health} vs record {e.Health}");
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
            // 日志记录里对手手牌的费用是残缺且会过期的（位置未知、动态费用如 BE_721 的连击减费不会随日志更新；
            // 12_08_18_56_32-14：记录写着 8，引擎按 5 张连击牌算成 0，费用对齐把自适应光环摘掉、
            // 钉回 8，反而打不出）。日志记录不比对手手牌费用；引擎自己写的记录照旧比。
            if (e.Costs != null && !logRecord)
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

    // 本地玩家的手牌日志里是完整的：引擎手里和记录差一张换一张。随机生成的牌引擎和真局会不同（生成的都
    // 换成记录里那张）；记录器自己的抽牌条目也可能认错实体（game-2026_12_14_19_14_53-03：
    // 抽牌条目写背刺、手牌状态里第 8 张是殒命暗影）。挂着选择或有待选效果的时候不动（它们押着手里的实体）。
    // 换进来的牌照 EnsureHandCard 的写法，费用的问题照旧由那一步自己报。
    internal static void AlignLocalHand(Game game, ReplayRecord record, int s, ReplayReport report)
    {
        var step = record.Steps[s];
        if (step.Kind == "choice" || game.Resolution.HasSuspendedEffect
            || game.CurrentPlayer.Choice != null || game.CurrentOpponent.Choice != null) return;
        AlignHandNames(game, record.LocalPlayer, step.State?.Player(record.LocalPlayer)?.Hand, report,
            $"step {s + 1}", s > 0 && !IsEngineRecord(record) && record.Decks == null ? record.Steps[s - 1] : null);
        AlignHandCosts(game, record.LocalPlayer, step.State?.Player(record.LocalPlayer)?.Costs, report);
    }

    // 终局对齐用的是 final 的手牌（AlignLocalHand 那个包装走的是「最后一步之前的状态」——最后一步自己
    // 打出/弃掉的那张会被它塞回手牌去，game-2026_12_12_10_50_39-07：第 28 步打出第二张
    // 解读手相、final 对齐又按第 28 步之前的状态把它塞回来，final 就永远差一张）。
    internal static void AlignFinalHand(Game game, ReplayRecord record, ReplayReport report)
    {
        if (game.Resolution.HasSuspendedEffect
            || game.CurrentPlayer.Choice != null || game.CurrentOpponent.Choice != null) return;
        AlignHandNames(game, record.LocalPlayer, record.Final?.Player(record.LocalPlayer)?.Hand, report, "final");
    }

    // 只搬运能由附魔定义单独解释的加法。固定身材、多个叠加来源和外部光环不能按同一增量重放。
    private static (int Attack, int Health)? DrawBonus(Minion held, StepInfo previous, int player, string id)
    {
        // 常规属性 getter 会把旧卡面写入缓存，连被拒绝的试探也会影响后续换牌。
        held.PeekStats(out int currentAttack, out int currentHealth, out _);
        // 之前的合法动作查询也可能已缓存替身卡面。无增减益时按新定义取值。
        if (currentAttack - (held.AuraEffects?.ATK ?? 0) == held.Card.ATK
            && currentHealth - (held.AuraEffects?.Health ?? 0) == held.Card.Health
            && held.AppliedEnchantments?.Count is null or 0) return (0, 0);
        var grant = held.AppliedEnchantments?.FirstOrDefault(e => e.Card.Id == "DMF_069e")?.Card;
        if (grant == null)
        {
            if (previous?.DrawsOf(player).Where(d => d.Tag == null).Select(d => d.Card).SequenceEqual(new[] { id }) != true
                || previous.State?.Player(player)?.Board?.Any(m => m.Card == "DMF_069" && !m.Silenced) != true) return null;
            grant = Cards.FromId("DMF_069e");
        }
        var effects = grant.Power?.Enchant?.Effects;
        if (effects == null || effects.Any(e => e.Operator != EffectOperator.ADD
            || e.Tag is not (GameTag.ATK or GameTag.HEALTH))) return null;
        int attack = effects.Where(e => e.Tag == GameTag.ATK).Sum(e => e.Value);
        int health = effects.Where(e => e.Tag == GameTag.HEALTH).Sum(e => e.Value);
        return currentAttack - (held.AuraEffects?.ATK ?? 0) == held.Card.ATK + attack
            && currentHealth - (held.AuraEffects?.Health ?? 0) == held.Card.Health + health
            ? (attack, health) : null;
    }

    private static void AlignHandNames(Game game, int player, List<string> expected, ReplayReport report, string origin, StepInfo previous = null)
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
            string hadId = victim.Card.Id;
            // 原位换定义（ChangeEntityBlock，不动实体号）：实体号不变，它进手之后的居住史、身上的附魔和费用
            // 修正都跟着过去——黑暗执事 BE_012 的就绪门槛（在手时施放过暗影法术）读的就是实体号在手里的
            // 居住窗口，另起一张的话窗口是空的、门槛恒 0（game-2026_12_11_22_11_40-02 第 37-38 步那一族）。
            // 娃娃机在抽牌时已把 +3/+3 写进替身。原位换定义保留的是绝对值，需以真牌重算。
            // 快照可能只保留数值，须有上一步的单次抽牌和亡语来源作证，不能拿下次出牌的身材倒填。
            var bonus = victim is Minion held && card.Type == CardType.MINION && DeckScripting.IsFillerId(hadId)
                ? DrawBonus(held, previous, player, id) : null;
            var changed = Generic.ChangeEntityBlock(owner, victim, card, false);
            if (bonus is { } gain && changed is Minion actual && actual.Card.Id == card.Id)
            {
                actual.PeekStats(out int attack, out int health, out _);
                if (attack - (actual.AuraEffects?.ATK ?? 0) != card.ATK + gain.Attack)
                    actual.AttackDamage = card.ATK + gain.Attack;
                if (health - (actual.AuraEffects?.Health ?? 0) != card.Health + gain.Health)
                    actual.BaseHealth = card.Health + gain.Health;
                if (gain != (0, 0))
                    report?.Notes.Add($"{origin}: p{player} retained the +{gain.Attack}/+{gain.Health} draw bonus on {id}");
            }
            report?.Notes.Add($"{origin}: p{player}'s hand aligned to the record at position {i + 1}:"
                + $" the engine held {hadId}, the record knows {id}");
        }
    }

    // 手牌的费用对齐：记录里费用已知（本地的全知道；对手的是日志里带出来的那些）而引擎里不同，就把引擎的
    // 改成记录里的（对不上多半是换进来的牌带着基础价，或者费用被重演看不见的效果动过）。只动费用，不动牌。
    // 随机费用的那张（AdaptiveCostEffect）光环每次刷新都把费用重算回去，写多少都被它盖掉（费用 0 vs 9 那类）：
    // 先把它身上的自适应光环摘掉再写——记录的费用就是实机的费用，记一笔。
    internal static void AlignHandCosts(Game game, int player, List<int?> costs, ReplayReport report)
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
    internal static bool Reconcilable(string diff) =>
        Regex.IsMatch(diff, @"^p[12]\.hand engine \d+ cards vs record \d+$")
        || Regex.IsMatch(diff, @"^p[12]\.deck engine \d+ vs record \d+$")
        || Regex.IsMatch(diff, @"^p[12]\.hand engine is missing \d+ x \S+ the record knows$")
        || diff.Contains(".costs");

    // 这一条出入是不是法力行（上限、剩余）：含蓄价格采纳（AdoptHiddenPrice）、数目贴平的容忍门和
    // 强制召唤的形状门共用。
    internal static bool IsManaRow(string diff) =>
        Regex.IsMatch(diff, @"^p\d\.(mana|mana_left) engine \d+ vs record \d+$");

    // 数目跟记录走（不设开关——引擎自己写的记录和混着真差异的步子照旧大声报）。
    // 只比张数和没揭晓的槽位：差异全是这一类时，手牌照记录重摆（ResyncHand：本地方逐张点名补种，没点名的
    // 拿走/补占位卡），牌库凑数（Resize，只动填充卡），费用照记录；都记一笔发现，一张牌只记一次。
    // 混进任何别的差异（战场、英雄、法力、武器、已揭晓的手牌身份）就不补，照常走下面的重试梯子——
    // 效果读的是一副不知道内容的牌库，张数差是占位牌库的正常结果；别的差是真引擎差异，不许被抹掉。
    internal static void SettleCounts(Game game, ReplayRecord record, int s, ReplayReport report)
    {
        if (IsEngineRecord(record) || s <= 0 || HasPendingChoice(game)) return;
        var state = record.Steps[s].State;
        if (state == null) return;
        var diffs = CompareState(game, state, record.LocalPlayer, null, true);
        if (diffs.Count == 0) return;
        // 法力行不挡数目这一路的贴平：出牌的法力差是含蓄价格（CompareBefore 里的 AdoptHiddenPrice 随后
        // 接手），手牌/牌库张数差是牌库内容（这里的贴平接手）——两边的救法不该互相挡死（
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
            if (p == record.LocalPlayer || IsEngineRecord(record)) AlignHandCosts(game, p, want.Costs, report);
            NoteOnce(report, $"settle p{p} {previous.Source?.Card ?? previous.Kind}",
                $"step {s} after p{previous.Actor} played {previous.Source?.Card ?? "-"}: p{p}'s hand/deck counts set to the"
                + $" record's (hand {hadHand}→{want.Hand?.Count ?? hadHand}, deck {hadDeck}→{want.Deck}); the effect reads deck"
                + " content the replay's stand-in deck does not carry");
        }
    }
}
