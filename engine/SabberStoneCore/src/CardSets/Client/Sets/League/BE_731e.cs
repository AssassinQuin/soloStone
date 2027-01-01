using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.SimpleTasks;
namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static partial class PrimalRockfang
    {
        [LeagueCard("BE_731e",133443, StandardModule = true)]
        internal static void ConfigureGrant(Card card) { card.Implemented=true; card.Power=new Power(); }
    }
}
