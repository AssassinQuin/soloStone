using SabberStoneCore.Model;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 白银之手新兵（CS2_101t2，dbf 105917）：1 费 1/1 的圣骑士随从，白板，不可收集。
    /// 它不是新卡：Hearthstone Wiki 的 Silver Hand Recruit 页（2026-12-15 下载原页读过）写明 29.0（2024-03-11）起
    /// 「召唤白银之手新兵时随机选用七种画之一」，CS2_101t2 到 CS2_101t8 就是这七种画的卡牌 ID，2024-03-14 还修过
    /// 「它们被 Tyr's Tears 之类当成不同随从」的 bug——零售把它们当同一只新兵。引擎自带的定义文件里只有 CS2_101t 一行，
    /// 重演真实对局会碰到画变体的 ID，所以给这张补上定义行（tokens.txt）并按白板登记（只有 Implemented，没有行为）。
    /// 要不要在重演映射层把它折回 CS2_101t，由主会话定；在本引擎里两种读法行为一致（都是无行为的 1/1）。
    /// </summary>
    internal static class SilverHandRecruitVariant
    {
        internal const int DbfId = 105917;

        [LeagueCard("CS2_101t2", DbfId, Version = "1bca50d9b836")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
        }
    }
}
