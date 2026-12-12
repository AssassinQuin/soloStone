using SabberStoneCore.Actions;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Enchants;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 提克特斯（DMF_118，dbf 61646）：6 费 8/8 恶魔。「战吼：移除你牌库顶的五张牌。腐化：改为你对手的牌库。」
    /// 腐化（Corrupt）是手里变形的另一种进度（Actions/HandProgressRules 的 HigherCostPlayed）：手里这张牌的费用比打出的那张低，
    /// 打出的那张结算完它就换成腐化版 DMF_118t；两边都看当时的费用，保留手里的附魔。
    /// 移除是从牌库顶拿走，移出游戏（搁置区），牌库不足五张就移到空。
    /// </summary>
    internal static class Tickatus
    {
        [LeagueCard("DMF_118", 61646, Version = "f44e172202e0")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Tags[GameTag.TAG_SCRIPT_DATA_NUM_1] = 1;
            card.HandProgress = new HandProgressDefinition("DMF_118t", 1, HandProgressMode.HigherCostPlayed);
            card.Power = new Power { PowerTask = RemoveTop(true) };
        }

        // 腐化后的提克特斯（DMF_118t）：移除你对手牌库顶的五张牌。
        [LeagueCard("DMF_118t", 62039, Version = "11aefbc2bfc4")]
        internal static void ConfigureCorrupted(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Power = new Power { PowerTask = RemoveTop(false) };
        }

        private static ISimpleTask RemoveTop(bool own) => new CustomTask((g, c, s, t, k) => {
            var owner = own ? c : c.Opponent;
            for (int i = 0; i < 5 && !owner.DeckZone.IsEmpty; i++)
                owner.SetasideZone.Add(owner.DeckZone.Remove(owner.DeckZone.TopCard));
        });
    }
}
