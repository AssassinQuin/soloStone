using SabberStoneCore.Enums;
using SabberStoneCore.Model;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 玉莲帮刺客（CFM_634，Lotus Assassin，dbf 40441）的潜行是卡表修正：基础卡文件这一版没带 STEALTH 标签
    /// （卡表 HearthstoneJSON 的 mechanics 里有），行为仍在自带的 GangsCardsGen（攻击杀死随从后重新潜行）。
    /// 这张卡没有卡表行（不在 wild.json，基文件的行也未经刷新——潜行由这里声明），所以走基行文件（无 Version）
    /// 配在注册表那张上——潜行本来就该对所有对局生效。证明：tests/league/Cards/CFM_634.cs。
    /// </summary>
    internal static class LotusAssassin
    {
        [LeagueCard("CFM_634", 40441, UsesLegacy = true)]
        internal static void Configure(Card card)
        {
            card.Stealth = true;
            card.Tags[GameTag.STEALTH] = 1;
        }
    }
}
