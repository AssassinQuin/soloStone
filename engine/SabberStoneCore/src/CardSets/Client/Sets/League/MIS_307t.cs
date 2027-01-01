using SabberStoneCore.Actions;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Enchants;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    internal static partial class MurlocGrowfin
    {

        // 模塑鱼人宝宝（MIS_307t）：1 费 1/1 突袭，突袭来自定义标签；属性值由战吼改写。
        [LeagueCard("MIS_307t", 108626, Version = "cacbb214b096")]
        internal static void ConfigureTinyfin(Card card)
        {
            card.Implemented = true;
        }
    }
}
