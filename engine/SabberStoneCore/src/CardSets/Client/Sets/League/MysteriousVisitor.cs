using SabberStoneCore.Enchants;
using SabberStoneCore.Model.Entities;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 神秘访客（REV_246）：「战吼：使你从对手处复制的卡牌的法力值消耗减少（2）点。」
    /// 「从对手处复制的卡牌」是你手里的、带复制标记的那几张（PayloadRules.CopiedFromOpponent，
    /// 和嫉妒收割者同一个判定）；每张一个永久的费用修正（CostRules.AddModifier，照亮同一个办法）。
    /// </summary>
    internal static class MysteriousVisitor
    {
        internal const int DbfId = 77298;

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 de28774d9900）。
        [LeagueCard("REV_246", 77298, Version = "de28774d9900")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, stack) =>
            {
                foreach (var copied in c.HandZone.Where(PayloadRules.CopiedFromOpponent).ToArray())
                    CostRules.AddModifier((Playable)copied, EffectOperator.SUB, 2);
            }) };
        }
    }
}
