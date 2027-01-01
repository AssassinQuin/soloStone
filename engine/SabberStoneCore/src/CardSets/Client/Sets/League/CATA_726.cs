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
    internal static partial class ChogallMastermind
    {
        [LeagueCard("CATA_726", 125432, StandardModule = true)]
        internal static void Configure(Card card)
        {
 card.Implemented = true;
            ColossalRules.Declare(card, "CATA_726t", "CATA_726t1");
        }
    }
}
