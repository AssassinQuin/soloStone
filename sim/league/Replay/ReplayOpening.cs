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

namespace LeagueSim;

/// <summary>
/// 记录的开局：建牌库（带牌表照单建，日志记录用开局手牌加占位卡）、换牌前把开局手牌
/// 对到记录的次序、装饰变体 ID 的装载翻译。回放入口见 ReplayPlayer。
/// </summary>
internal static class ReplayOpening
{
    // —— 开局 ——

    internal static string Setup(ReplayRecord record, ReplayReport report, out Game game)
    {
        game = null;
        var format = record.Source?.Format switch {
            null or "" or "FT_WILD" => FormatType.FT_WILD,
            "FT_STANDARD" => FormatType.FT_STANDARD,
            _ => FormatType.FT_UNKNOWN
        };
        if (format == FormatType.FT_UNKNOWN) return $"unsupported replay format {record.Source.Format}";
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
        var sideboards1 = record.DeckOf(1)?.Sideboards ?? DefaultSideboards(record, deck1, Cards.FromId(hero1).Class, 1, report, format);
        var sideboards2 = record.DeckOf(2)?.Sideboards ?? DefaultSideboards(record, deck2, Cards.FromId(hero2).Class, 2, report, format);
        var config = new GameConfig {
            Player1Name = "Player 1", Player2Name = "Player 2",
            Player1HeroCard = Cards.FromId(hero1), Player1HeroClass = Cards.FromId(hero1).Class,
            Player1Deck = deck1,
            Player2HeroCard = Cards.FromId(hero2), Player2HeroClass = Cards.FromId(hero2).Class,
            Player2Deck = deck2,
            Player1Sideboards = sideboards1,
            Player2Sideboards = sideboards2,
            FormatType = format, WildLeague = format == FormatType.FT_WILD,
            StartPlayer = record.FirstPlayer, Shuffle = false, RandomSeed = seed,
            SkipMulligan = false, History = false, Logging = false
        };
        if (format == FormatType.FT_STANDARD) config.UseStandardRotation();
        game = new Game(config);
        game.StartGame();
        ReplayMana.RestoreOpening(game, record, report);
        if (record.DeckOf(1)?.Cards is { } cards1) Archetypes.BindOriginalDeck(game.Player1, cards1);
        if (record.DeckOf(2)?.Cards is { } cards2) Archetypes.BindOriginalDeck(game.Player2, cards2);
        // 日志记录没有牌表：牌库是用同一张填充卡补到 30 张的，开局牌表（DeckCards）里于是满是重复，任何
        // 「套牌里没有相同的牌」的牌（孤胆游侠雷诺 WW_0700 等）都会被判成有重复而不生效。只改开局牌表的
        // 账（不动牌库实体）：把重复的填充卡换成别的实现过的随从定义，记录自己开局发到的重复真牌不动
        // （那才说明真牌表有重复）。三局雷诺的记录里都清场了，引擎清不动。引擎自己写的记录（带牌表）不走这一步。
        if (record.DeckOf(1) == null) MakeStandInDeckDistinct(game.Player1);
        if (record.DeckOf(2) == null) MakeStandInDeckDistinct(game.Player2);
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

    // 只改开局牌表（Controller.DeckCards）的账：把重复的填充卡换成别的实现过的随从定义，让「套牌里没有
    // 相同的牌」在日志记录的占位牌表上按真牌表那样成立。牌库实体、手牌、费用都不动；记录自己发到的重复
    // 真牌也保留（那是真牌表就重复的证据）。
    private static void MakeStandInDeckDistinct(Controller player)
    {
        string fillerId = DeckScripting.FillerCard().Id;
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var extras = new List<int>();
        for (int i = 0; i < player.DeckCards.Count; i++)
        {
            string id = player.DeckCards[i].Id;
            if (!seen.Add(id) && id == fillerId) extras.Add(i);
        }
        if (extras.Count == 0) return;
        var pool = Cards.All.Where(c => c.Implemented && c.Collectible && c.Type == CardType.MINION)
            .OrderBy(c => c.AssetId).ToList();
        int k = 0;
        foreach (int index in extras)
        {
            while (k < pool.Count && !seen.Add(pool[k].Id)) k++;
            if (k >= pool.Count) break;
            player.DeckCards[index] = pool[k++];
        }
    }

    // 记录不带牌表，重演的牌表由开局手牌加填充卡拼出来：构筑类卡（乐队经理 ETC_080 这类）在牌里而没有选件时，
    // 引擎建局就抛「Missing sideboard selections」（12_10_09_03_57-07 那局卡在这上面）。给它配一份能过
    // DeckbuildingRules.Validate 的默认选件——记录里的真选件看不见，之后走到从选件里拿牌的步按分歧报。
    // 齐利亚斯取前两个模块（正好两个不同的模块，StartingCard 会把它们合成出场的那张）；其余按卡表顺序取
    // 头几张合规的卡，避开主牌里已有的（张数上限把选件和主牌合起来算）。
    /// <summary>只在匿名日志里按打出后的连续发现恢复已揭晓的乐队成员。</summary>
    internal static IEnumerable<Card> RevealedBand(ReplayRecord record, int player)
    {
        if (IsEngineRecord(record) || player != record.LocalPlayer || record.DeckOf(player) != null) yield break;
        bool drawn = false;
        for (int i = 0; i < record.Steps.Count; i++)
        {
            var step = record.Steps[i];
            if (drawn && step.Actor == player && step.Kind == "option"
                && step.Source is { Zone: "HAND", Card: DeckbuildingRules.BandManager })
            {
                for (int j = i + 1; j < record.Steps.Count; j++)
                {
                    var choice = record.Steps[j];
                    if (choice.Actor != player || choice.Turn != step.Turn || choice.Kind != "choice"
                        || choice.Choice != "GENERAL" || choice.DrawsOf(player).Any()
                        || ReplayCapture.CardOf(choice.PickedCard) is not Card selected) break;
                    yield return selected;
                }
                yield break;
            }
            drawn |= step.DrawsOf(player).Any(d => d.Card == DeckbuildingRules.BandManager);
        }
    }

    private static IReadOnlyDictionary<string, string[]> DefaultSideboards(ReplayRecord record, List<Card> deck, CardClass heroClass, int player, ReplayReport report, FormatType format)
    {
        var revealed = RevealedBand(record, player).Where(c => DeckbuildingRules.Eligible(DeckbuildingRules.BandManager, c, format)
            && CardClassRules.IsAllowedInDeck(c, heroClass) && !deck.Any(m => m.Identity == c.Identity))
            .DistinctBy(c => c.Identity).Take(DeckbuildingRules.SlotCount(DeckbuildingRules.BandManager)).ToArray();
        if (revealed.Length != 0 && !deck.Any(c => c.Id == DeckbuildingRules.BandManager))
        {
            // 起手区保留原样，只替换明确属于未知牌库的槽位。
            int slot = deck.FindLastIndex(c => c.Id == DeckScripting.FillerCard().Id);
            if (slot >= record.MulliganOf(player).Opening.Count)
                deck[slot] = Cards.FromId(DeckbuildingRules.BandManager);
        }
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
                var candidates = source == DeckbuildingRules.BandManager ? revealed.Concat(Cards.All) : Cards.All;
                foreach (Card card in candidates)
                {
                    if (found.Count == slots) break;
                    if (found.Contains(card.Id)) continue;
                    if (main.Contains(card.Id) || !DeckbuildingRules.Eligible(source, card, format)) continue;
                    if (source == DeckbuildingRules.BandManager && heroClass != CardClass.INVALID
                        && !CardClassRules.IsAllowedInDeck(card, heroClass)) continue;
                    found.Add(card.Id);
                }
                if (found.Count != slots) continue;   // 凑不齐就不配，让 Validate 原样报缺选件
                picks = found.ToArray();
            }
            boards[source] = picks;
            report.InferredSideboards.Add(source);
            report.Notes.Add($"p{player}'s {source} carries a default sideboard [{string.Join(", ", picks)}]"
                + " (unknown slots filled after any revealed selections)");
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

    // 记录里玩家现在的英雄技能引擎里认得（有行为），引擎里现在的却是另一张：照记录换过来。皮肤技能引擎里没有行为
    // （记录里的 CS2_056_H1 和引擎里的 HERO_07bp 是同一个技能），这样的不比。真实对局里技能被换过（对手牌库里的
    // SW_448 对战开始时换成心灵尖刺）：记录里没有牌表，引擎那边这张牌不在牌库里，换技能是在引擎外面补的，记一笔。
    // 画/装饰变体 ID 的装载翻译：记录里所有点名的卡（换牌/抽牌/打出/拾取/牌库底/牌库离开、手牌/场上/
    // 英雄技能/武器）都过一遍 ReplayCapture.Cosmetic。记录对象是本次重演私有的，就地改写。
    internal static void TranslateCosmetics(ReplayRecord record)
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
}
