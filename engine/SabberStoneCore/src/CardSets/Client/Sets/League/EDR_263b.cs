using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static partial class GraceOfTheGreatwolf
    {
        [LeagueCard("EDR_263b", 115498, StandardModule = true)]
        internal static void ConfigureWolves(Card card)
        {
 card.Implemented = true;
            card.Power = new Power { PowerTask = new SummonTask("EDR_850pe",2) };
        }
    }
}
