// 黄金麦克风（ETC_078t2）单卡行为文件：1 费 1/2 武器，卡面无文本、无行为（白板）。
// 挂钩点：LeagueCardAttribute 自动登记（facts 行 96957）；本体 MC布林顿（ETC_078）的战吼把它装备给自己。
using SabberStoneCore.Model;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>黄金麦克风（ETC_078t2）：1 费 1/2 武器，卡面无文本，无行为。</summary>
    internal static class GoldenMicrophone
    {
        [LeagueCard("ETC_078t2", 96957, Version = "e5ce41f52a5a")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
        }
    }
}
