using SabberStoneCore.Actions;
using SabberStoneCore.Auras;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    internal static partial class ConstructPylons
    {

        // 灵能矩阵（SC_755e2，dbf 118197，建造水晶塔的附魔）：卡表文本「Your next Protoss card this turn costs (2) less.」
        [LeagueCard("SC_755e2", 118197, Version = "3cd12648ae07")]
        internal static void ConfigureEnchant(Card card)
        {
            card.Implemented = true;
            card.Tags[GameTag.TAG_ONE_TURN_EFFECT] = 1;
            card.Power = new Power {
                Aura = FamilyRules.CostLess(CardFamily.Protoss, 2, null, AuraType.HAND),
                Trigger = FamilyRules.RemovedWhenPlayed(CardFamily.Protoss)
            };
        }
    }
}
