using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.SimpleTasks;
namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static class ArchdruidOfThorns
    {
        [LeagueCard("EDR_491",115307, StandardModule = true)]
        internal static void Configure(Card card)
        {
 card.Implemented=true;
            card.Power=new Power { PowerTask=new CustomTask((g,c,s,t,stack)=>PayloadRules.GainDeathsThisTurn((IPlayable)s,"EDR_491e")) };
        }
        [LeagueCard("EDR_491e",119206, StandardModule = true)]
        internal static void ConfigureGrant(Card card) { card.Implemented=true; card.Power=new Power(); }
    }
}
