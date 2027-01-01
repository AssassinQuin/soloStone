using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static partial class NeonInnovation
    {
        [LeagueCard("TIME_016e",123406, StandardModule = true)]
        internal static void ConfigureBuff(Card card)
        {
 card.Implemented=true;
            card.Power=new Power { Enchant=new Enchant(Effects.Attack_N(5),Effects.Health_N(5)) };
        }
    }
}
