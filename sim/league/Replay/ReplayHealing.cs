// 匿名记录缺少牌库身份和随机召唤结果。只在引擎试算能复现可见状态时采纳。
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using static LeagueSim.ReplayCommon;
using static LeagueSim.ReplayExecute;
using static LeagueSim.ReplayState;
using static LeagueSim.ReplayRetry;

namespace LeagueSim;

internal static class ReplayHealing
{
    /// <summary>紧接双战吼的两次抽牌按逆序揭示两次探底，只在实际结算与可见状态相同时采纳。</summary>
    internal static Game TryDoubleDredge(Game game, ReplayRecord record, int s, ReplayReport report,
        System.Action<ReplayDecision> onDecision = null)
    {
        var step = record.Steps[s];
        if (step.Source is not { Card: "TID_714", Zone: "HAND" } || step.PickedCard == null
            || IsEngineRecord(record) || record.Decks != null || step.Actor == record.LocalPlayer
            || step.Block != "PLAY" || s + 1 >= record.Steps.Count) return null;
        var next = record.Steps[s + 1];
        var actor = Player(game, step.Actor);
        var draws = next.DrawsOf(step.Actor).ToArray();
        if (!actor.ExtraBattlecry || next.Actor != step.Actor || next.Turn != step.Turn
            || next.Source is not { Card: "TIME_715", Zone: "HAND" } || next.Block != "PLAY"
            || next.State?.P1 == null || next.State.P2 == null || draws.Length != 2
            || draws.Any(d => d.Tag != null || d.Card == null) || draws[1].Card != step.PickedCard
            || draws[0].Card == draws[1].Card || actor.DeckZone.Count < 4
            || draws.Count(d => !actor.DeckZone.Any(c => c.Card.Id == d.Card))
                > actor.DeckZone.Count(c => DeckScripting.IsFillerId(c.Card.Id))) return null;

        // 第一抽是第二次探底放上去的牌。重排已有实体，保留深海来客等先前挂上的费用修正。
        var trial = game.CloneExact();
        var player = Player(trial, step.Actor);
        var deck = player.DeckZone;
        ReplayDecision pending = null;
        bool Prepare() => DeckScripting.ScriptBottom(trial, player, new[] { draws[0].Card, draws[1].Card }, new()) == null;
        if (ExecuteStep(trial, record, s, null, onDecision == null ? null : d => pending = d,
                projectDeck: Prepare) != null || HasPendingChoice(trial)
            || deck.TopCard.Card.Id != draws[0].Card || deck[deck.Count - 2].Card.Id != draws[1].Card
            || CompareState(trial, next.State, record.LocalPlayer, null, true).Count != 0) return null;
        report.RetriedSteps.Add(s + 1);
        report.Retries.Add($"step {s + 1}: verified repeated dredge by drawing {draws[0].Card}, {draws[1].Card}");
        if (pending != null) onDecision(pending);
        return trial;
    }

    /// <summary>仅在本地完整手牌和牌库共同证明大地坠饰没有抽牌时，试算匿名格全为非随从的分支。</summary>
    internal static Game TryEmptyPendant(Game game, ReplayRecord record, int s, ReplayReport report,
        System.Action<ReplayDecision> onDecision)
    {
        var step = record.Steps[s];
        if (step.Source is not { Card: "DEEP_026", Zone: "HAND", Kind: "SPELL", Pos: > 0 } src
            || step.Kind != "option" || step.Block != "PLAY" || step.Actor != record.LocalPlayer
            || src.Player != step.Actor || IsEngineRecord(record) || record.Decks != null
            || step.Pick?.Count > 0 || step.Draws?.Count > 0 || step.DeckOut?.Count > 0
            || step.DeckBottom?.Count > 0 || s + 1 >= record.Steps.Count) return null;
        var following = record.Steps[s + 1];
        var before = step.State?.Player(step.Actor);
        var after = following.State?.Player(step.Actor);
        if (following.Actor != step.Actor || following.Kind == "choice" || following.Turn != step.Turn
            || following.State?.P1 == null || following.State.P2 == null || before?.Hand == null
            || after?.Hand == null || before.Hand.Count < src.Pos || before.Hand[src.Pos - 1] != src.Card
            || before.Hand.Contains(null) || before.Deck != after.Deck || before.Hero == null
            || before.Hero.Health != after.Hero?.Health
            || !before.Hand.Where((_, i) => i != src.Pos - 1).SequenceEqual(after.Hand)) return null;

        var trial = game.CloneExact();
        var player = Player(trial, step.Actor);
        var deck = player.DeckZone;
        var slots = deck.OfType<Minion>().ToArray();
        if (deck.Count != before.Deck || slots.Length == 0
            || slots.Any(c => !DeckScripting.IsFillerId(c.Card.Id) || c.AppliedEnchantments?.Count > 0
                || c.Cost != c.Card.Cost)) return null;

        // 发现以实体类型筛选，单改 Card 不会改变 Minion 身份。只在副本里借用这张无牌库触发的法术，
        // 执行后按实体号复原所有匿名格，不把试算用的法术写入动作前的采样快照。
        var original = deck.Select(c => (c.Id, c.Card)).ToArray();
        var substitute = Cards.FromId(src.Card);
        IPlayable[] temporary = null;
        bool Prepare()
        {
            temporary = slots.Select(c => Generic.ChangeEntityBlock(player, c, substitute, false)).ToArray();
            return temporary.All(c => c.Card == substitute && c is not Minion);
        }
        ReplayDecision pending = null;
        if (ExecuteStep(trial, record, s, null, onDecision == null ? null : d => pending = d, projectDeck: Prepare) != null
            || temporary == null
            || HasPendingChoice(trial) || !deck.Select(c => c.Id).SequenceEqual(original.Select(c => c.Id))) return null;
        foreach (var c in temporary)
        {
            if (c.Zone != deck || c.Card != substitute || c.AppliedEnchantments?.Count > 0) return null;
            Generic.ChangeEntityBlock(player, c, DeckScripting.FillerCard(), false);
        }
        if (!original.SequenceEqual(deck.Select(c => (c.Id, c.Card)))
            || CompareState(trial, following.State, record.LocalPlayer, null, true).Count != 0) return null;
        report.RetriedSteps.Add(s + 1);
        report.Retries.Add($"step {s + 1}: verified {src.Card} without minion offers in anonymous deck slots");
        if (pending != null) onDecision(pending);
        return trial;
    }

    /// <summary>仅当重复占位卡挡住回满生命的战吼时，在副本中验证单次无重复判定。</summary>
    internal static Game TrySingletonHeal(Game game, ReplayRecord record, int s, ReplayReport report,
        System.Action<ReplayDecision> onDecision = null)
    {
        var step = record.Steps[s];
        if (step.Source is not { Card: "LOE_011" or "CORE_LOE_011", Zone: "HAND", Kind: "MINION" } src
            || step.Block != "PLAY" || src.Player != step.Actor || IsEngineRecord(record) || record.Decks != null) return null;
        var next = s + 1 < record.Steps.Count ? record.Steps[s + 1].State : record.Final;
        var actor = Player(game, step.Actor);
        if (next?.Turn != step.Turn || next.P1 == null || next.P2 == null || actor.Hero.Damage <= 0
            || next.Player(step.Actor).Hero?.Health != actor.Hero.Health + actor.Hero.Damage
            || next.Player(step.Actor).Deck != actor.DeckZone.Count
            || step.State?.Player(step.Actor)?.Hero?.Health != actor.Hero.Health) return null;
        var clone = game.CloneExact();
        var deck = Player(clone, step.Actor).DeckZone;
        var filler = DeckScripting.FillerCard();
        var unknown = deck.Where(c => c.Card.Id == filler.Id).Skip(1).ToArray();
        if (unknown.Length == 0 || deck.Where(c => c.Card.Id != filler.Id).GroupBy(c => c.Card.Identity).Any(g => g.Count() > 1))
            return null;

        // 只借用不同的白板身份。牌库位置、实体和定义在试算后必须能原样恢复。
        var ids = deck.Select(c => c.Id).ToArray();
        var seen = deck.Select(c => c.Card.Identity).ToHashSet();
        var vanilla = Cards.All.Where(c => c.Implemented && c.Collectible && c.Type == CardType.MINION
            && c.Text == null && c.Power?.PowerTask == null).OrderBy(c => c.AssetId)
            .Where(c => seen.Add(c.Identity)).Take(unknown.Length).ToArray();
        if (vanilla.Length != unknown.Length) return null;
        bool Prepare()
        {
            for (int i = 0; i < unknown.Length; i++) unknown[i].Card = vanilla[i];
            return true;
        }
        ReplayDecision pending = null;
        if (ExecuteStep(clone, record, s, null, onDecision == null ? null : d => pending = d,
                projectDeck: Prepare) != null || HasPendingChoice(clone)
            || !deck.Select(c => c.Id).SequenceEqual(ids)) return null;
        for (int i = 0; i < unknown.Length; i++)
        {
            if (unknown[i].Card != vanilla[i]) return null;
            unknown[i].Card = filler;
        }
        var diffs = CompareState(clone, next, record.LocalPlayer, null, true);
        if (diffs.Count != 0 && s + 1 < record.Steps.Count
            && WeaponResidual(game, record, report, s, s + 1) is { } carried)
            diffs.RemoveAll(carried.Contains);
        if (diffs.Count != 0) return null;
        report.RetriedSteps.Add(s + 1);
        report.Retries.Add($"step {s + 1}: verified {src.Card} full heal with distinct anonymous deck slots");
        if (pending != null) onDecision(pending);
        return clone;
    }

    /// <summary>在泰坦发现选项出现前核对随机召唤，保留引擎赋予的嘲讽与吸血。</summary>
    internal static void MatchTitanSummon(Game game, ReplayRecord record, int s, ReplayReport report)
    {
        var step = record.Steps[s];
        if (step.Source is not { Card: "TTN_429", Zone: "PLAY" } || IsEngineRecord(record)
            || s + 1 >= record.Steps.Count || step.Branch != "TTN_429t3" && !ShowsHeroesSummon(record, s)) return;
        var choice = record.Steps[s + 1];
        bool pending = choice.Kind == "choice";
        if (pending && choice.Actor != step.Actor || choice.Turn != step.Turn
            || choice.State?.P1 == null || choice.State.P2 == null) return;
        var before = step.State?.Player(step.Actor)?.Board;
        var after = choice.State.Player(step.Actor).Board;
        if (before == null || after == null || after.Count != before.Count + 1
            || after[^1] is not { Taunt: true, Kind: "MINION", Card: not null } added
            || !before.Select(m => m.Card).SequenceEqual(after.Take(before.Count).Select(m => m.Card))) return;
        var pool = Cards.RandomPool(game, PoolDestination.Summon).MinionsOfCost(6);
        if (!pool.Any(c => c.Id == added.Card)) return;
        var rng = RandomSource(game).Clone();
        for (int offset = 0; offset < 4096; offset++)
        {
            if (pool[rng.Next(pool.Count)].Id != added.Card) continue;
            var trial = game.CloneExact();
            BurnRandom(trial, offset);
            if (ExecuteStep(trial, record, s, null, null) != null || HasPendingChoice(trial) != pending) return;
            if (Player(trial, step.Actor).BoardZone.SlotCount != after.Count) continue;
            var summoned = Player(trial, step.Actor).BoardZone.GetSlot(after.Count - 1);
            if (summoned?.Card.Id != added.Card || summoned[GameTag.LIFESTEAL] == 0
                || CompareState(trial, choice.State, record.LocalPlayer, null, true).Count != 0) continue;
            if (offset == 0) return;
            BurnRandom(game, offset);
            report.RetriedSteps.Add(s + 1);
            report.Retries.Add($"step {s + 1}: matched Titan summon {added.Card} before discovery, {offset} random draws burned");
            return;
        }
    }
}
