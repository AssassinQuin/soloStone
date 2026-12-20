using SabberStoneCore.Auras;
using SabberStoneCore.Enchants;
using SabberStoneCore.Model;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 邪火神射手（YOP_030）：「你的英雄技能的法力值消耗减少（1）点。」场上光环打到自己的
    /// 英雄技能上（HEROPOWER，照 CORE 焊炬破坏狂的写法），离场还原。
    /// </summary>
    internal static class FelfireDeadeye
    {
        internal const int DbfId = 61968;

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 0542193c0b3f）。
        [LeagueCard("YOP_030", 61968, Version = "0542193c0b3f")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { Aura = new Aura(AuraType.HEROPOWER, Effects.AddCost(-1)) };
        }
    }
}
