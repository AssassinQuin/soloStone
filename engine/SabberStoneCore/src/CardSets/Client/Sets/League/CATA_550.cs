using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static partial class Magmaw
    {
        [LeagueCard("CATA_550", 122865, StandardModule = true, Version = "281e93d77776")]
        internal static void Configure(Card card)
        {
 card.Implemented = true;
            ColossalRules.DeclareRefill(card, "CATA_550t", 99);
        }
    }
}
