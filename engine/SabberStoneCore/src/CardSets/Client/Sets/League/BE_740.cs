using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static partial class Chisel
    {
        [LeagueCard("BE_740", DbfId, StandardModule = true)]
        internal static void Configure(Card card) => AssembleRules.Configure(card);
    }
}
