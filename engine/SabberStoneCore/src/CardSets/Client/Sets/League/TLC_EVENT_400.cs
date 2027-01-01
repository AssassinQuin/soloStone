using SabberStoneCore.Conditions;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static class StormTheGates
    {
        [LeagueCard("TLC_EVENT_400", 120648, StandardModule = true)]
        internal static void Configure(Card card)
        {
 card.Implemented = true; card.ConsumesHistory = true;
            QuestDefinition.Register(new QuestDefinition(120648, 3, QuestRewardKind.CardToHand, "ICC_828t"));
            card.Power = new Power { Trigger = new Trigger(TriggerType.AFTER_PLAY_MINION) {
                TriggerSource = TriggerSource.FRIENDLY,
                Condition = new SelfCondition(played => {
                    var races = played.Game.HistoryFacts.Query.Plays().LastOrDefault(f => f.EntityId == played.Id)?.Races ?? played.Card.Races;
                    return races.Contains(Race.BEAST) || races.Contains(Race.UNDEAD) || races.Contains(Race.ALL);
                }),
                SingleTask = new CustomTask((g,c,s,t,stack) => QuestRules.Advance((Spell)s))
            } };
        }
    }
}
