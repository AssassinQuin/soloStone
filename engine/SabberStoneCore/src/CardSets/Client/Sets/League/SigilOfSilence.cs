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
    /// 沉默咒符（BAR_705，dbf 63467）：0 费咒符法术。「在你的下个回合开始时，沉默所有敌方随从。」
    /// 咒符打法同孵蛋咒符：施放时激活一个回合开始触发（只响一次），结算时沉默全部敌方随从
    /// （SilenceTask，OP_MINIONS）。没有敌方随从就什么都不做。
    /// </summary>
    internal static class SigilOfSilence
    {
        internal const int DbfId = 63467;

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 5da49f30dfc6）。
        [LeagueCard("BAR_705", 63467, Version = "5da49f30dfc6")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, stack) => {
                new Trigger(TriggerType.TURN_START) {
                    RemoveAfterTriggered = true,
                    SingleTask = new SilenceTask(EntityType.OP_MINIONS)
                }.Activate((IPlayable)s, asAncillary: ((IPlayable)s).ActivatedTrigger != null);
            }) };
        }
    }
}
