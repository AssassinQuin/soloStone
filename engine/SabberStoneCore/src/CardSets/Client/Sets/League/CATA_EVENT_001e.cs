using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Effects;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static partial class DestructivePhoenix
    {
        [LeagueCard("CATA_EVENT_001e", 130827, StandardModule = true)]
        internal static void Fire(Card card)
 { card.Implemented = true; card.ExpiresOnHandExit = true; card.Power = new Power(); }
    }
}
