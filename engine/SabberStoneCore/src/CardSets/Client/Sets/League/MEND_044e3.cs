using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static partial class TranquilClearing
    {

        [LeagueCard("MEND_044e3", 131955, StandardModule = true)]
        internal static void ConfigureSleep(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { Trigger = PlayLockRules.Expiry() };
        }
    }
}
