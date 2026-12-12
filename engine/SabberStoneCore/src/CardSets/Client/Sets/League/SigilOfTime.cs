using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 时间咒符（YOG_401，dbf 101660）：3 费咒符法术。「在你的下个回合开始时，额外抽三张牌。」
    /// 咒符打法照 BE 的孵蛋咒符（SigilofHatching）：施放时当场激活一个回合开始触发
    /// （RemoveAfterTriggered，只响一次），到我方下个回合开始时抽三张。
    /// </summary>
    internal static class SigilOfTime
    {
        internal const int DbfId = 101660;

        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, stack) => {
                new Trigger(TriggerType.TURN_START) {
                    RemoveAfterTriggered = true,
                    SingleTask = new DrawTask(3)
                }.Activate((IPlayable)s, asAncillary: ((IPlayable)s).ActivatedTrigger != null);
            }) };
        }
    }
}
