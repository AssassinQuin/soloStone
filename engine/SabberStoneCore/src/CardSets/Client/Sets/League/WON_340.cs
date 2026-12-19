using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 盗墓匪贼（WON_340，dbf 105562）：4 费 6/4 的盗贼普通亡灵随从。卡表文本「亡语：获取一张幸运币。」
    /// 规则出处（Hearthstone Wiki 的 Tomb Pillager (Caverns of Time) 页，2026-12-19 下载原页读过）：页面没有
    /// 备注一节，补丁记录只有 27.2.0.183876（2023-08-22）「Added.」（LOE_012 的独立印刷；引擎自带文件里的
    /// LOE_012 是同一句亡语的老印刷，不动它）。幸运币是引擎自带的 GAME_005，亡语照上游 LOE_012 同一条路
    /// （AddCardTo 进手牌——AddHandPhase 的手牌阶段路径，满手牌在路上烧掉）。
    /// </summary>
    internal static class TombPillager
    {
        internal const int DbfId = 105562;

        [LeagueCard("WON_340", DbfId, Version = "64fc740948cb")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Power = new Power
            {
                DeathrattleTask = new AddCardTo("GAME_005", EntityType.HAND),
            };
        }
    }
}
