using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    internal static partial class Legionnaire
    {

        // 行军令（AV_130e，dbf 70233）：「+2/+2。」数值附魔。
        [LeagueCard("AV_130e", 70233, Version = "a5c1410b518b")]
        internal static void ConfigureEnchant(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { Enchant = new Enchant(Effects.Attack_N(2), Effects.Health_N(2)) };
        }
    }
}
