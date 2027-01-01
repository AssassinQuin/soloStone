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

        // 驯服火焰（SW_031t2，dbf 64324）：第三段，两张过载牌，奖励布鲁坎进手牌（QuestDefinition 送）。
        [LeagueCard("SW_031t2", StageThreeDbfId, Version = "6f4ff3c5d0bb")]
        internal static void ConfigureStageThree(Card card)
        {
            card.Implemented = true;
            QuestDefinition.Register(new QuestDefinition(StageThreeDbfId, 2,
                QuestRewardKind.CardToHand, BrukanId));
            card.Power = new Power { Trigger = OverloadPlayTrigger };
        }
    }
}
