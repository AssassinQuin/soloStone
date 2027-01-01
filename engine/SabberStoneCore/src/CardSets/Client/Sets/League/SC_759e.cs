using SabberStoneCore.Actions;
using SabberStoneCore.Auras;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    internal static partial class ShieldBattery
    {

        // 卡莱智慧（SC_759e，dbf 118216，护盾充能器的附魔）：卡表文本「Your next Protoss spell costs (2) less.」
        [LeagueCard("SC_759e", 118216, Version = "28e39a44dbe4")]
        internal static void ConfigureEnchant(Card card)
        {
            card.Implemented = true;
            card.Power = new Power {
                Aura = FamilyRules.CostLess(CardFamily.Protoss, 2, CardType.SPELL, AuraType.HAND),
                Trigger = FamilyRules.RemovedWhenPlayed(CardFamily.Protoss, CardType.SPELL)
            };
        }
    }
}
