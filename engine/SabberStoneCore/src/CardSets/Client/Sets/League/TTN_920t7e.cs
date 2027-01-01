// 身体互换（TTN_920t7e）单卡行为文件：交换（TTN_920t7）互换属性的历史载体附魔，无行为（白板）。
// 挂钩点：LeagueCardAttribute 自动登记（facts 行 105054）；交换施放时经 StatGainRules 挂到两边的随从上。
using SabberStoneCore.Model;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>身体互换（TTN_920t7e）：互换的历史载体（SwapAttackHealthTask 的写法），无 Power。</summary>
    internal static class BodySwap
    {
        [LeagueCard("TTN_920t7e", 105054, Version = "c58ecb877701")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
        }
    }
}
