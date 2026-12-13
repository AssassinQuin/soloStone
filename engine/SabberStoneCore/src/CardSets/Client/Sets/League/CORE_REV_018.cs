using SabberStoneCore.Enums;
using SabberStoneCore.Model;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 雷纳索尔王子（CORE_REV_018，dbf 111689）：3 费 3/4 中立传说，核心系列（Core reserve）对 REV_018 的重印。卡表文本
    /// 「你的套牌容量和初始生命值为40。」效果是被动的：牌表带他开局 40 血，卡上没有 Power；对局中途进场的他什么都不改，
    /// 就是一张普通的 3/4。
    /// 规则出处（Hearthstone Wiki 的 Prince Renathal (Core) 页，2026-12-13 下载原页读过）：卡面「Your deck size and starting Health
    /// are 40.」，页面列的机制是 Set health、Start of Game，同原版。引擎里两条规则都按卡牌 ID 认人，原来只认 REV_018，
    /// 2026-12-13 起也认核心版（Actions/DeckbuildingRules：RenathalCore、开局 40 血、和裂魂者阿扎莉娜不能同牌表）。
    /// 乐队那一处也一样：原版按 E11 挡在乐队外，核心版是同一张牌，也挡在外。它在对手池里出现在一个近似原型（没有成型
    /// 牌表、只有详情页卡牌清单）的牌表里，开局的牌表里就有他，所以开局 40 血这一条必须认核心版。
    /// </summary>
    internal static class PrinceRenathalCore
    {
        [LeagueCard("CORE_REV_018", 111689, Version = "3f69b36263af")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
        }
    }
}
