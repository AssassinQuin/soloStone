using SabberStoneCore.Model;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 战列巡航舰（SC_999t，dbf 114363）：圣骑士、萨满、战士发射的星舰（Hearthstone Wiki 的 Starship 页：
    /// 「Paladin, Shaman, and Warrior launch Battlecruiser as their Starship, which is a Mech unlike the ships
    /// launched by other classes」）。定义行 0/0 机械：发射时 StarshipRules.Launch 把全部已死配件的攻血总和
    /// 写进它自己的攻血，效果也照配件拼（引擎里只有超级电容器带发射效果）。白板、不可收集、不进任何池。
    /// </summary>
    internal static class Battlecruiser
    {
        [LeagueCard("SC_999t", 114363, Version = "ffe6150a6764")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
        }
    }
}
