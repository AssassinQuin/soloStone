using System.Linq;
using SabberStoneCore.Enchants;
using SabberStoneCore.Actions;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static partial class LieInWait
    {
        [LeagueCard("TLC_513e2", 120950, StandardModule = true)]
        internal static void ConfigurePlayerEffect(Card card)
        {
 card.Implemented = true;
            card.Power = new Power { Trigger = new Trigger(TriggerType.DEATH) {
                TriggerSource = TriggerSource.MINIONS,
                Condition = new SabberStoneCore.Conditions.SelfCondition(p => p.Card.Id == "TLC_513t2"),
                SingleTask = new CustomTask((g, c, s, t, stack) => {
                    if (!c.DeckZone.IsFull)
                        new MoveToDeck(EntityType.TARGET).Process(g, c, s, t, stack);
                })
            } };
        }
    }
}
