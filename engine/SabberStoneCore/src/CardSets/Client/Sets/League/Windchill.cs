using SabberStoneCore.Tasks;
using SabberStoneCore.Enchants;
using System.Collections.Generic;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 冷风（AV_266）：「冻结一个随从。抽一张牌。」
    /// </summary>
    internal static class Windchill
    {
        internal const int DbfId = 67932;

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 266ae904ad63）。
        [LeagueCard("AV_266", 67932, Version = "266ae904ad63")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.SetPlayRequirements(new Dictionary<PlayReq, int> {
                { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 } });
            card.Power = new Power {
                PowerTask = ComplexTask.Create(
                    new SetGameTagTask(GameTag.FROZEN, 1, EntityType.TARGET),
                    new DrawTask(1))
            };
        }
    }
}
