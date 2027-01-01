using SabberStoneCore.Conditions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    internal static partial class StonebornGeneral
    {

        // 墓翼蝠（REV_375t）：8 费 8/8，突袭在定义里，没有行为。
        [LeagueCard("REV_375t", 79533, Version = "b546286e7007")]
        internal static void ConfigureGravewing(Card card)
        {
            card.Implemented = true;
        }
    }
}
