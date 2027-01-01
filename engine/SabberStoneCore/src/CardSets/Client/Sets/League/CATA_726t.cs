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
        [LeagueCard("CATA_726t", 125433, StandardModule = true)]
        internal static void ConfigureArm(Card card)
        {
 card.Implemented = true;
            card.Power = new Power { Trigger = new Trigger(TriggerType.TURN_END) {
                SingleTask = new CustomTask((g,c,s,t,stack) => HeraldRules.ConsumeNeighbor((Minion)s))
            } };
        }
    }
}
