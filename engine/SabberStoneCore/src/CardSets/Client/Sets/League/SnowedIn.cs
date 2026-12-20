using System.Collections.Generic;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 冰雪围困（AV_322，dbf 68246）：3 费法术。「消灭一个受伤的随从。冻结所有其他随从。」
    /// 只能指定一个受伤的随从为目标（REQ_DAMAGED_TARGET 这类出牌要求在引擎的出牌合法性里把关）；
    /// 结算是先销毁目标，再把全场随从（含对方）冻结：冻结就是 SetGameTagTask 把 FROZEN 设为 1，
    /// 引擎这个任务自带冻结的事实记录和回合解冻流程。目标销毁后已不参与判定，冻结全场不改变可见结果。
    /// </summary>
    internal static class SnowedIn
    {
        internal const int DbfId = 68246;

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 0f69f8350bec）。
        [LeagueCard("AV_322", 68246, Version = "0f69f8350bec")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.SetPlayRequirements(new Dictionary<PlayReq, int> {
                { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 }, { PlayReq.REQ_DAMAGED_TARGET, 0 } });
            card.Power = new Power { PowerTask = ComplexTask.Create(
                new DestroyTask(EntityType.TARGET),
                new SetGameTagTask(GameTag.FROZEN, 1, EntityType.ALLMINIONS)) };
        }
    }
}
