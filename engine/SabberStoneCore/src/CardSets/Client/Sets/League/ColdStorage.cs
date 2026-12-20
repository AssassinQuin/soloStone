using SabberStoneCore.Tasks;
using SabberStoneCore.Enchants;
using System.Collections.Generic;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 冰冷贮藏（NX2_009）：「冻结一个随从，将一张它的复制置入你的手牌。」
    /// 冻结走引擎的 SetGameTagTask（FROZEN，冻结事实照记）；复制是崭新的实体（CopyTask 进手牌）。
    /// </summary>
    internal static class ColdStorage
    {
        internal const int DbfId = 86505;

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 066cea5dffac）。
        [LeagueCard("NX2_009", 86505, Version = "066cea5dffac")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.SetPlayRequirements(new Dictionary<PlayReq, int> {
                { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 } });
            card.Power = new Power {
                PowerTask = ComplexTask.Create(
                    new SetGameTagTask(GameTag.FROZEN, 1, EntityType.TARGET),
                    new CopyTask(EntityType.TARGET, Zone.HAND))
            };
        }
    }
}
