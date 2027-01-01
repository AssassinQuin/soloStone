// 海盗帕奇斯（CFM_637）的冲锋卡表修正：基行文件（无 Version），配在 GangsCardsGen 的注册上。
using SabberStoneCore.Model;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 海盗帕奇斯（CFM_637，Patches the Pirate，dbf 40465）的冲锋是卡表修正：基础卡文件这一版没带 CHARGE 标签
    /// （卡表 HearthstoneJSON 的 GameTag 里有 CHARGE），行为仍在自带的 GangsCardsGen（打出海盗后从牌库召唤）。
    /// 这张卡没有卡表行，走基行文件（无 Version）配在注册表那张上。证明：tests/league/Cards/CFM_637.cs。
    /// </summary>
    internal static class PatchesThePirateCard
    {
        [LeagueCard("CFM_637", 40465, UsesLegacy = true)]
        internal static void Configure(Card card)
        {
            card.SetPrintedCharge(true);
        }
    }
}
