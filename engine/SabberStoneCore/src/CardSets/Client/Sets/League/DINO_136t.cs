using SabberStoneCore.Actions;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static partial class HornOfFeasting
    {

        [LeagueCard("DINO_136t", 118502, StandardModule = true)]
        internal static void ConfigureRaptor(Card card) { card.Implemented = true; }
    }
}
