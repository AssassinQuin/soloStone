using SabberStoneCore.Actions;
using SabberStoneCore.Conditions;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;
using SabberStoneCore.Tasks;
using SabberStoneCore.Enchants;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    internal static partial class CommandTheElements
    {

        // 活体土石（SW_031t8，dbf 68136）：3 费 3/3 嘲讽元素，白板（嘲讽、种族、数值都在定义行里），只登记。
        [LeagueCard("SW_031t8", LivingEarthDbfId, Version = "4ffae6da2170")]
        internal static void ConfigureLivingEarth(Card card)
        {
            card.Implemented = true;
        }
    }
}
