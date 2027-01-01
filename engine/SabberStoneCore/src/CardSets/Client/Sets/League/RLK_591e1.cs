using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Conditions;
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
    internal static partial class BonelordFrostwhisper
    {

        // 巫妖死亡诅咒减费（RLK_591e1，dbf 130009）：「Costs (0).」挂在手牌上的减费附魔（−99，出口有下限）。
        [LeagueCard("RLK_591e1", 130009, Version = "9d056b6f3e60")]
        internal static void ConfigureDiscount(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { Enchant = new Enchant(Effects.ReduceCost(99)) };
        }
    }
}
