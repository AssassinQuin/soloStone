using SabberStoneCore.Model.Entities;
using SabberStoneCore.Enchants;
using System.Collections.Generic;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 月度魔范员工（WORK_009，dbf 110761）：「战吼：使一个友方随从获得吸血。」直接把
    /// GameTag.LIFESTEAL 写在目标随从身上（卡表没给这一批导出附魔牌）；被沉默时随标签一起被清掉，
    /// 和关键字增益的口径一致。
    /// </summary>
    internal static class ImployeeOfTheMonth
    {
        internal const int DbfId = 110761;

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 7bfabce694eb）。
        [LeagueCard("WORK_009", 110761, Version = "7bfabce694eb")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.SetPlayRequirements(new Dictionary<PlayReq, int> {
                { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 }, { PlayReq.REQ_FRIENDLY_TARGET, 0 } });
            card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, k) => {
                if (t is Minion minion && minion.Zone == c.BoardZone) minion[GameTag.LIFESTEAL] = 1;
            }) };
        }
    }
}
