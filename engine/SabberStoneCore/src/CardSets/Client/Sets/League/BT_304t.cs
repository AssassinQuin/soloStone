using SabberStoneCore.Conditions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    internal static partial class EnhancedDreadlord
    {

        // 绝望的恐惧魔王（BT_304t）：5 费 5/5 的恶魔，吸血在定义里，没有行为。
        [LeagueCard("BT_304t", 57702, Version = "c8c95c1abdce")]
        internal static void ConfigureDesperateDreadlord(Card card)
        {
            card.Implemented = true;
        }
    }
}
