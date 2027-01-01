using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static partial class ThawFromIce
    {
        [LeagueCard("BE_257", DbfId, StandardModule = true)]
        internal static void Configure(Card card) => AssembleRules.Configure(card);
    }
}
