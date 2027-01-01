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

        // 姆希守卫（BT_136ta，dbf 57995）：「Summon a 9/9 Guardian with Taunt.」守卫本体是 BT_136tt（9/9 嘲讽在定义里）。
        [LeagueCard("BT_136ta", 57783, Version = "d3c012c522c7")]
        internal static void ConfigureMsshiProtec(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { PowerTask = new SummonTask("BT_136tt", 1) };
        }
    }
}
