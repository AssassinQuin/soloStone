using SabberStoneCore.Model;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 灰舌将领（BT_423，dbf 56860）：4 费 3/5 的恶魔猎人普通随从，德莱尼。卡表文本「<b>嘲讽，吸血</b>」。
    /// 规则出处（Hearthstone Wiki 的 Ashtongue Battlelord 页，2026-12-19 下载原页读过）：卡面只有嘲讽和吸血两个
    /// 关键词，页面没有备注一节；补丁记录最后两条「Patch 31.0.0.210009 (2024-10-29): Now a Draenei (was no minion
    /// type).」「Patch 17.0.0.44222 (2020-03-26): Added.」——德莱尼是现行（卡表行的种族也是德莱尼）。
    /// 白板：嘲讽（190）和吸血（685）都在定义标签里，没有行为要写；这里登记是为了把「有行为」记上，数值由
    /// card-BT_423 钉住。
    /// </summary>
    internal static class AshtongueBattlelord
    {
        internal const int DbfId = 56860;

        [LeagueCard("BT_423", DbfId, Version = "a14f06299c5b")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
        }
    }
}
