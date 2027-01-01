using System.Collections.Generic;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static partial class AirSupport
    {

        [LeagueCard("CATA_564e", 128591, StandardModule = true)]
        internal static void ConfigureBuff(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { Enchant = new Enchant(new Effect(GameTag.MEGA_WINDFURY, EffectOperator.SET, 1),
                new Effect(GameTag.CANNOT_ATTACK_HEROES, EffectOperator.SET, 1)) };
        }
    }
}
