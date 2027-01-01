// 铁锈特使拉斯维克斯的亡语和九种终极传说随从的效果。
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Auras;
using SabberStoneCore.CardSets.Client;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    internal static partial class EnvoyRustwix
    {

        // 真菌守卫（BT_136tt，dbf 58095）：10 费 9/9，嘲讽在定义里，没有行为。真菌冲锋手（BT_136tt2，dbf 58096）：10 费 9/9，冲锋在定义里。
        [LeagueCard("BT_136tt", 57986, Version = "e0e8b7e6480d")]
        internal static void ConfigureFungalGuardian(Card card)
        {
            card.Implemented = true;
        }
    }
}
