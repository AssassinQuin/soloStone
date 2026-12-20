using SabberStoneCore.Tasks;
using SabberStoneCore.Enchants;
using System.Collections.Generic;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 罪犯列队（CORE_REV_517）：「选择一个友方随从。召唤 3 个它的复制。过载：（2）」
    /// 核心版是另一张卡（dbf 118122），REV_517 原版没有上游脚本；这里照文本写。
    /// 复制走 SummonCopyTask（带着复制时的攻血），过载（2）来自卡表标签，引擎自己结。
    /// </summary>
    internal static class CriminalLineup
    {
        internal const int DbfId = 118122;
        internal const string Id = "CORE_REV_517";

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 58e81d61298d）。
        [LeagueCard("CORE_REV_517", 118122, Version = "58e81d61298d")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.SetPlayRequirements(new Dictionary<PlayReq, int> {
                { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 }, { PlayReq.REQ_FRIENDLY_TARGET, 0 } });
            card.Power = new Power {
                PowerTask = ComplexTask.Create(
                    new SummonCopyTask(EntityType.TARGET),
                    new SummonCopyTask(EntityType.TARGET),
                    new SummonCopyTask(EntityType.TARGET))
            };
        }
    }
}
