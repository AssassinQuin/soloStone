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
        [LeagueCard("TLC_513", 117222, StandardModule = true)]
        internal static void Configure(Card card)
        {
 card.Implemented = true;
            QuestDefinition.Register(new QuestDefinition(117222, 5, QuestRewardKind.CardToHand, "TLC_513t"));
            card.Power = new Power { Trigger = new Trigger(TriggerType.SHUFFLE_INTO_DECK) {
                TriggerSource = TriggerSource.FRIENDLY,
                FastExecution = true,
                SingleTask = new CustomTask((g, c, s, t, stack) => {
                    var fact = g.HistoryFacts.Query.Events<ShuffleOperationFact>().LastOrDefault();
                    if (fact == null || fact.EntityId != t.Id || fact.ControllerId != c.Id
                        || fact.DestinationControllerId != c.Id) return;
                    int operation = unchecked((int)fact.OperationId);
                    if (s[PayloadRules.Generation] == operation) return;
                    s[PayloadRules.Generation] = operation;
                    QuestRules.Advance((Spell)s);
                })
            } };
        }
    }
}
