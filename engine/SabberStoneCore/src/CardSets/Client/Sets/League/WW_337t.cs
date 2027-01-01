using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Conditions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Tasks;
using SabberStoneCore.Triggers;


namespace SabberStoneCore.CardSets.Client.Sets.League
{
    internal static partial class SpiritOfTheBadlands
    {

        [LeagueCard("WW_337t", 101422, Version = "dee3f2b81285")]
        internal static void ConfigureMirage(Card card)
        {
            card.Implemented = true;
            card.PlayAvailabilityPredicate = (c, _) => false;
            card.Power = new Power {
                Trigger = new Trigger(TriggerType.TURN_START) {
                    TriggerActivation = TriggerActivation.HAND,
                    SingleTask = new CustomTask(TransformIntoDeckMinion)
                }
            };
        }
    }
}
