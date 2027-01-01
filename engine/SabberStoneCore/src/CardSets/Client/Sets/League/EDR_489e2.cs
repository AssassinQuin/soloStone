using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static partial class Agamaggan
    {
        [LeagueCard("EDR_489e2", 120560, StandardModule = true)]
        private static void Register_EDR_489e2(Card card) => ConfigureGrant(card);
    }
}
