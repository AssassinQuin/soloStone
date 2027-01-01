using SabberStoneCore.Actions;
using SabberStoneCore.Conditions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    internal static partial class ImbuedAxe
    {

        // 已注能的灌能战斧（REV_933t）：英雄攻击后，受伤的随从获得+2/+2。
        [LeagueCard("REV_933t", 83537, Version = "7ec96e9b8539")]
        internal static void ConfigureInfused(Card card)
        {
            card.Implemented = true;
            card.Power = new Power {
                Trigger = new Trigger(TriggerType.AFTER_ATTACK) { TriggerSource = TriggerSource.HERO, SingleTask = BuffDamaged(2, 2) }
            };
        }
    }
}
