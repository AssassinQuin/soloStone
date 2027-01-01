using System.Collections.Generic;
using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    internal static partial class LibramOfWisdom
    {

        // 圣光的智慧（BT_025e，dbf 57472）：「+1/+1。亡语：将一张‘智慧圣契’置入你的手牌。」只作为智慧圣契的附魔出现。
        [LeagueCard("BT_025e", 57472, Version = "2e75579a8854")]
        internal static void ConfigureEnchant(Card card)
        {
            card.Implemented = true;
            card.Power = new Power {
                Enchant = new Enchant(Effects.Attack_N(1), Effects.Health_N(1)),
                DeathrattleTask = new AddCardTo("BT_025", EntityType.HAND)
            };
        }
    }
}
