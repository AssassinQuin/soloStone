using SabberStoneCore.Conditions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    internal static partial class RingMatron
    {

        // 火焰小鬼（DMF_533t）：2 费 3/2 的恶魔，白板，没有行为。
        [LeagueCard("DMF_533t", 63273, Version = "82db325d5603")]
        internal static void ConfigureFieryImp(Card card)
        {
            card.Implemented = true;
        }
    }
}
