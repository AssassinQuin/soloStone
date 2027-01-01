using SabberStoneCore.Tasks;
using SabberStoneCore.Model.Entities;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static partial class HornOfPlenty
    {
        [LeagueCard("EDR_270e", 115081, StandardModule = true)]
        internal static void ConfigureDiscount(Card card)
        {
 card.Implemented = true;
            card.Power = new Power { Enchant = new Enchant(Effects.ReduceCost(2)) };
        }
    }
}
