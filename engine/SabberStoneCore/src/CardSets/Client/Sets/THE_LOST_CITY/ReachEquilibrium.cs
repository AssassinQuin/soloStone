using SabberStoneCore.Actions;
using SabberStoneCore.Conditions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static partial class ReachEquilibrium
    {
        private static void Component(Card card, int school, string reward)
        {
            card.Implemented = true;
            QuestDefinition.Register(new QuestDefinition(card.AssetId, 4, QuestRewardKind.CardToHand, reward));
            QuestRules.RegisterComponent(card.AssetId, 117544);
            card.Power = new Power { Trigger = new Trigger(TriggerType.AFTER_CAST) {
                TriggerSource = TriggerSource.FRIENDLY,
                Condition = new SelfCondition(p => p[GameTag.SPELL_SCHOOL] == school),
                SingleTask = new CustomTask((g, c, s, t, stack) => QuestRules.Advance((Spell)s))
            } };
        }
    }
}
