using SabberStoneCore.Actions;
using SabberStoneCore.Auras;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static class Ultraxion
    {
        [LeagueCard("CATA_497", 122832, StandardModule = true)]
        internal static void Configure(Card card)
        {
 card.Implemented = true;
            card.Power = new Power { PowerTask = new CustomTask((g,c,s,t,stack) => {
                int amount = 1 + HeraldRules.Count(c);
                HeraldRules.Resolve(c,s);
                // 自己的附魔自己报名：折扣接收方（各版死亡之翼）暂留在 CostRules.DeathwingDiscount，待 B2' facts 目录。
                CostRules.GrantDeathwingDiscount((IPlayable)s, "CATA_497e", amount);
            }) };
        }
        [LeagueCard("CATA_497e", 127449, StandardModule = true)]
        internal static void ConfigureEnchantment(Card card)
 { card.Implemented = true; card.Power = new Power(); }
    }
}
