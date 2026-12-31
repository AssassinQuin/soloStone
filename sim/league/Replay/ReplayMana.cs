// 匿名记录的占位牌库缺少对战开始时的水晶上限效果。只在已报告偏差后的状态校正中补回。
using System.Linq;

namespace LeagueSim;

internal static class ReplayMana
{
    /// <summary>双方均已越过十费且抽牌记录揭示伊瑟拉时，按开局效果恢复至少十五点上限。</summary>
    internal static int RestoredCap(ReplayRecord record, StateInfo state, int seat, int mana, ReplayReport report)
    {
        if (mana is <= 10 or >= 15 || ReplayCommon.IsEngineRecord(record)
            || record.Decks != null || record.Steps == null
            || state.Player(LeagueInvariants.Other(seat))?.Mana is not > 10)
            return mana;

        // 只认牌库抽取，不将场上的复制或变形当成开局证据。不改当前水晶数或已花费法力。
        if (!record.Steps.Any(step => step.Draws?.Any(draw =>
                draw.Card == "EDR_000" && draw.Tag == null && draw.Player is 1 or 2) == true))
            return mana;
        ReplayCommon.NoteOnce(report, $"mana cap p{seat}",
            $"p{seat}: inferred a 15-crystal cap on resync from an EDR_000 draw and both players exceeding 10");
        return 15;
    }
}
