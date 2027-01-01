using SabberStoneCore.Conditions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    internal static partial class BurningBladeAcolyte
    {

        // 恶魔生物（BAR_072t）：6 费 5/8 的恶魔，嘲讽在定义里，没有行为。
        [LeagueCard("BAR_072t", 62589, Version = "945465a55b09")]
        internal static void ConfigureDemonspawn(Card card)
        {
            card.Implemented = true;
        }
    }
}
