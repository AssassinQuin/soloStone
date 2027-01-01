using SabberStoneCore.Actions;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Costs;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static partial class ArisenOnyxia
    {
        [LeagueCard("CATA_155e2", 129203, StandardModule = true)]
        internal static void ConfigureBlood(Card card)
        {
            card.Implemented = true;
            card.Power = new Power();
        }
    }
}
