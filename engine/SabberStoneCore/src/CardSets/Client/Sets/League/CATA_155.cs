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
        [LeagueCard("CATA_155", 124138, StandardModule = true)]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            ColossalRules.Declare(card, "CATA_155t", "CATA_155t1");
            card.Power = new Power();
        }
    }
}
