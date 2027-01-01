using SabberStoneCore.Actions;
using SabberStoneCore.Conditions;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;
using SabberStoneCore.Tasks;
using SabberStoneCore.Enchants;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    internal static partial class CommandTheElements
    {

        // 搬移磐石（SW_031t，dbf 64323）：第二段，三张过载牌，奖励召唤活体土石并装下一段。
        [LeagueCard("SW_031t", StageTwoDbfId, Version = "569bc27e9aaf")]
        internal static void ConfigureStageTwo(Card card)
        {
            card.Implemented = true;
            QuestDefinition.Register(new QuestDefinition(StageTwoDbfId, 3,
                QuestRewardKind.NextStepIntoPlay, StageThreeId));
            card.Power = new Power { Trigger = OverloadPlayTrigger };
        }
    }
}
