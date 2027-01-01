// 匿名记录的占位牌库缺少对战开始时的水晶上限效果，只恢复上限，不回填资源。
using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;

namespace LeagueSim;

internal static class ReplayMana
{
    private static bool RevealedOpening(ReplayRecord record) =>
        !ReplayCommon.IsEngineRecord(record) && record.Decks == null
        && record.Steps?.Any(step => step.Draws?.Any(draw =>
            draw.Card == "EDR_000" && draw.Tag == null && draw.Player is 1 or 2) == true) == true;

    /// <summary>抽牌揭示伊瑟拉且双方的自然增长跨过十费时，恢复开局共享上限。</summary>
    internal static void RestoreOpening(Game game, ReplayRecord record, ReplayReport report)
    {
        if (!RevealedOpening(record)) return;
        // 排除一次性跳费。对方已超过十费，自己恰好在换回合时从十涨到十一。
        // 不复制记录中的剩余法力，过载、支付和随后继续涨水晶都由引擎计算。
        for (int i = 1; i < record.Steps.Count; i++)
        {
            var end = record.Steps[i - 1];
            var start = record.Steps[i];
            if (end.Kind != "end_turn" || end.Actor is not (1 or 2)
                || start.Actor != LeagueInvariants.Other(end.Actor) || start.Turn != end.Turn + 1
                || end.State?.Player(end.Actor)?.Mana is not > 10
                || end.State.Player(start.Actor)?.Mana != 10 || start.State?.Player(start.Actor)?.Mana != 11) continue;
            if (game.Player1[GameTag.MAXRESOURCES] != 10 || game.Player2[GameTag.MAXRESOURCES] != 10) return;
            game.Player1[GameTag.MAXRESOURCES] = game.Player2[GameTag.MAXRESOURCES] = 15;
            report.Notes.Add($"opening: inferred shared EDR_000 cap from a revealed draw and turn {start.Turn} crystal growth");
            return;
        }
    }

    /// <summary>双方均已越过十费且抽牌记录揭示伊瑟拉时，按开局效果恢复至少十五点上限。</summary>
    internal static int RestoredCap(ReplayRecord record, StateInfo state, int seat, int mana, ReplayReport report)
    {
        if (mana is <= 10 or >= 15 || !RevealedOpening(record)
            || state.Player(LeagueInvariants.Other(seat))?.Mana is not > 10)
            return mana;

        ReplayCommon.NoteOnce(report, $"mana cap p{seat}",
            $"p{seat}: inferred a 15-crystal cap on resync from an EDR_000 draw and both players exceeding 10");
        return 15;
    }
}
