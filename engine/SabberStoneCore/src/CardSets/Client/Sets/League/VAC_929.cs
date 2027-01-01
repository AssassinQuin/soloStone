// 惊险悬崖召唤冲锋海盗，己方英雄攻击结算后重新开启地标。
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Actions;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    internal static class DangerousCliffside
    {
        internal const int DbfId = 106614;
        /// <summary>登记惊险悬崖的地标效果和重新开启触发。</summary>
        [LeagueCard("VAC_929", 106614, Version = "80b60d5d5a9c")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power {
                LocationActivation = new LocationActivation {
                    Target = LocationTargetKind.None,
                    Task = new SummonTask(FallingIllidari.Id, 2)
                },
                Trigger = new Trigger(TriggerType.AFTER_ATTACK) {
                    TriggerSource = TriggerSource.HERO,
                    SingleTask = new CustomTask((g, c, s, t, k) => {
                        if (s is BoardObject location && location.Zone == c.BoardZone)
                            LocationRules.Reopen(location);
                    })
                }
            };
        }
    }
}
