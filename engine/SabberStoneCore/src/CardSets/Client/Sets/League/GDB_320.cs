using SabberStoneCore.Auras;
using SabberStoneCore.Enchants;
using SabberStoneCore.Model;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 艾瑞达蛮兵（GDB_320，dbf 111981）：7 费 5/6 的中立普通恶魔，嘲讽、吸血（关键字来自定义行）。卡表文本
    /// 「嘲讽，吸血。战场上每有一个敌方随从，本牌的法力值消耗便减少（1）点。」
    /// 规则出处（Hearthstone Wiki 的 Eredar Brute 页，2026-12-13 下载原页读过）：卡面「Taunt, Lifesteal Costs (1) less for each enemy minion.」；
    /// 版本是补丁记录的最后一条「Patch 31.0.0.210009 (2024-10-29): Added.」。页面没有备注一节。
    /// 费用修饰是引擎现成的 AdaptiveCostEffect（无界空宇、血肉巨人的写法），数值是对方战场上随从的个数——效果看得见的那些
    /// （BoardZone.CountInteractable，光束的写法）。
    /// </summary>
    internal static class EredarBrute
    {
        [LeagueCard("GDB_320", 111981, Version = "0a82c3be6af0")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Power = new Power { Aura = new AdaptiveCostEffect(p => p.Controller.Opponent.BoardZone.CountInteractable()) };
        }
    }
}
