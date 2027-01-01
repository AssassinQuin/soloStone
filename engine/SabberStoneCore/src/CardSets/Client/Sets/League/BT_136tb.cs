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

        // 姆希冲锋（BT_136tb，dbf 57994）：「Summon a 9/9 Bruiser with Rush.」冲锋手本体是 BT_136tt2（9/9 冲锋在定义里）。
        [LeagueCard("BT_136tb", 57784, Version = "4e435dc53e43")]
        internal static void ConfigureMsshiAttac(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { PowerTask = new SummonTask("BT_136tt2", 1) };
        }
    }
}
