using SabberStoneCore.Actions;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Enchants;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    internal static partial class Tickatus
    {

        // 腐化后的提克特斯（DMF_118t）：移除你对手牌库顶的五张牌。
        [LeagueCard("DMF_118t", 62039, Version = "862d47efc98a")]
        internal static void ConfigureCorrupted(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { PowerTask = RemoveTop(false) };
        }
    }
}
