using SabberStoneCore.Conditions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    internal static partial class DragonmawSkyStalker
    {

        // 龙骑士（BT_726t）：3 费 3/4，白板，没有行为。
        [LeagueCard("BT_726t", 57200, Version = "fdefb19bb6d6")]
        internal static void ConfigureDragonrider(Card card)
        {
            card.Implemented = true;
        }
    }
}
