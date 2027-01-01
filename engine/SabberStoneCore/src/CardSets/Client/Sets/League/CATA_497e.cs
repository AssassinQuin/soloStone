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
    internal static partial class Ultraxion
    {
        [LeagueCard("CATA_497e", 127449, StandardModule = true)]
        internal static void ConfigureEnchantment(Card card)
 { card.Implemented = true; card.Power = new Power(); }
    }
}
