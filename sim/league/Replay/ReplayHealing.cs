// 匿名记录缺少牌库身份和随机召唤结果。只在引擎试算能复现可见状态时采纳。
using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using static LeagueSim.ReplayCommon;
using static LeagueSim.ReplayExecute;
using static LeagueSim.ReplayState;
using static LeagueSim.ReplayRetry;

namespace LeagueSim;

internal static class ReplayHealing
{
    /// <summary>仅当重复占位卡挡住回满生命的战吼时，在副本中验证单次无重复判定。</summary>
    internal static Game TrySingletonHeal(Game game, ReplayRecord record, int s, ReplayReport report)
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
        for (int i = 0; i < unknown.Length; i++) unknown[i].Card = vanilla[i];
        if (ExecuteStep(clone, record, s, null, null) != null || HasPendingChoice(clone)
            || !deck.Select(c => c.Id).SequenceEqual(ids)) return null;
        for (int i = 0; i < unknown.Length; i++)
        {
            if (unknown[i].Card != vanilla[i]) return null;
            unknown[i].Card = filler;
        }
        if (CompareState(clone, next, record.LocalPlayer, null, true).Count != 0) return null;
        report.RetriedSteps.Add(s + 1);
        report.Retries.Add($"step {s + 1}: verified {src.Card} full heal with distinct anonymous deck slots");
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
