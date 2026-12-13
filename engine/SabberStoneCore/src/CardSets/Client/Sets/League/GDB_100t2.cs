using SabberStoneCore.Model;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 流亡者的希望（GDB_100t2，dbf 110094）：中立的星舰，Mage 和 Priest 发射它（Hearthstone Wiki 的 Starship 页：
    /// 「The two remaining classes, Mage and Priest, use the neutral Starship, The Exile's Hope」），其余六个只有
    /// 外观差异的船也发它（近似，见 StarshipRules.ShipCard）。定义行 0/0：发射时 StarshipRules.Launch 把全部
    /// 已死配件的攻血总和写进它自己的攻血。白板、不可收集、不进任何池。
    /// </summary>
    internal static class ExilesHope
    {
        [LeagueCard("GDB_100t2", 110094, Version = "c87a25339c27")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
        }
    }
}
