using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enchants;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 并鳍奇兵（TSC_960，dbf 74652）：3 费 2/1 的中立鱼人。「突袭。战吼：召唤一个本随从的复制。」
    /// 规则出处（Hearthstone Wiki 的 Twin-fin Fin Twin 页，2026-12-15 下载原页读过）：卡面如上；页面没有备注一节，
    /// 补丁记录只有 23.0 加入。突袭、鱼人都在定义标签里；战吼召唤的复制走引擎的 SummonCopyTask(SOURCE)
    /// （时空追猎者 TIME_605 同一条路）：复制按当时实体状态来（手里的附魔、受的伤都跟着），落在本体右边；
    /// 场满召唤不出来（任务自己 STOP）。
    /// </summary>
    internal static class TwinFinFinTwin
    {
        internal const int DbfId = 74652;

        [LeagueCard("TSC_960", DbfId, Version = "3a8e341d1bfd")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Power = new Power {
                PowerTask = EffectContext.Task(ctx => ctx.RunLegacy(new SummonCopyTask(EntityType.SOURCE, side: SummonSide.RIGHT)))
            };
        }
    }
}
