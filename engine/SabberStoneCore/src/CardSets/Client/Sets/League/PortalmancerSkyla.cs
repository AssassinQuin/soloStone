using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 传送门操控师斯奇拉（WORK_063，dbf 110965）：6 费随从。「潜行者游客 战吼：使你手牌中法力值
    /// 消耗最低和最高的法术牌的法力值消耗互换。」按结算时的现费用找手牌里的最低和最高法术
    /// （至少两张法术才换），各自用 CostRules.AddModifier 永久置成对方的费用。
    /// 「游客」是组牌限制，引擎的模拟对局里不生效。
    /// </summary>
    internal static class PortalmancerSkyla
    {
        internal const int DbfId = 110965;

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 0f8e65f5dbdb）。
        [LeagueCard("WORK_063", 110965, Version = "0f8e65f5dbdb")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, k) =>
            {
                List<IPlayable> spells = c.HandZone.Where(p => p.Card.Type == CardType.SPELL).ToList();
                if (spells.Count < 2) return;
                var lowest = spells.OrderBy(p => p.Cost).First();
                var highest = spells.OrderBy(p => p.Cost).Last();
                int lowestCost = lowest.Cost, highestCost = highest.Cost;   // 先抄下来：第一个 SET 会改到第二个要读的费用
                CostRules.AddModifier((Playable)lowest, EffectOperator.SET, highestCost);
                CostRules.AddModifier((Playable)highest, EffectOperator.SET, lowestCost);
            }) };
        }
    }
}
