using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 锅炉燃料（WW_441）：「当你打出、弃掉或销毁这张牌时，抽两张牌。」打出走 PowerTask，弃掉走弃牌触发。
    /// 「销毁」目前只有一种来源：抽到它时手牌已满，被烧掉（Generic.AddHandPhase，经 Trigger.RunCardDestroyed）。
    /// 它在牌库里时触发器是激活的；被烧的那一刻它已经离开牌库，触发器随之移除，所以那一下是按定义补发的。
    /// </summary>
    internal static class FurnaceFuel
    {
        internal const int DbfId = 102903;

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 d2c6309fc5c2）。
        [LeagueCard("WW_441", 102903, Version = "d2c6309fc5c2")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power {
                PowerTask = new DrawTask(2),
                Trigger = new MultiTrigger(
                    new Trigger(TriggerType.DISCARD) {
                        TriggerActivation = TriggerActivation.HAND,
                        TriggerSource = TriggerSource.SELF,
                        SingleTask = new DrawTask(2)
                    },
                    new Trigger(TriggerType.CARD_DESTROYED) {
                        TriggerActivation = TriggerActivation.HAND_OR_DECK,
                        TriggerSource = TriggerSource.SELF,
                        SingleTask = new DrawTask(2)
                    })
            };
        }
    }
}
