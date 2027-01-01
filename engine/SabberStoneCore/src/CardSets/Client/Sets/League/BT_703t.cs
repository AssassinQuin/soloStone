using SabberStoneCore.Conditions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    internal static partial class CursedVagrant
    {

        // 被诅咒的阴影（BT_703t，dbf 57498）：7 费 7/5 的亡灵随从，潜行在定义标签里，白板，没有行为。
        [LeagueCard("BT_703t", 57498, Version = "dfd2e54c3966")]
        internal static void ConfigureCursedShadow(Card card)
        {
            card.Implemented = true;
        }
    }
}
