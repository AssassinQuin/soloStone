using SabberStoneCore.Conditions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets.DRG
{
    /// <summary>
    /// 降落伞步兵（DRG_056，中立 2 费 2/2 海盗）：「在你打出一个海盗后，从手牌召唤该随从。」
    /// 触发器照 Patches（CFM_637，从牌库）的形状写，区换成手牌：
    /// RemoveFromHand(SOURCE) 再 SummonTask()。不在手牌（在场、牌库、坟场）时触发器不活。
    /// </summary>
    internal static class ParachuteBrigand
    {
        internal const int DbfId = 55401;

        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power {
                Trigger = new Trigger(TriggerType.PLAY_MINION) {
                    TriggerActivation = TriggerActivation.HAND,
                    TriggerSource = TriggerSource.FRIENDLY,
                    Condition = SelfCondition.IsRace(Race.PIRATE),
                    SingleTask = ComplexTask.Create(
                        new ConditionTask(EntityType.HERO, SelfCondition.IsNotBoardFull),
                        new FlagTask(true, new RemoveFromHand(EntityType.SOURCE)),
                        new FlagTask(true, new SummonTask()))
                }
            };
        }
    }
}
