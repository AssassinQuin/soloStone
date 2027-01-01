using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static partial class StaffOfTrickery
    {
        [LeagueCard("JAIL_875e", 126244, StandardModule = true)]
        internal static void ConfigureDiscount(Card card)
        {
 card.Implemented = true;
            card.Power = new Power { Enchant = new Enchant(Cost.Effect(EffectOperator.SUB, 0)) { UseScriptTag = true } };
        }
    }
}
