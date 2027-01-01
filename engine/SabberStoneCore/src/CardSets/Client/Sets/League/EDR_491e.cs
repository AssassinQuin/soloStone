using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.SimpleTasks;
namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static partial class ArchdruidOfThorns
    {
        [LeagueCard("EDR_491e",119206, StandardModule = true)]
        internal static void ConfigureGrant(Card card) { card.Implemented=true; card.Power=new Power(); }
    }
}
