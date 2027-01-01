using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    internal static partial class RivendareWarrider
    {

        // 瘟疫骑士布雷迈克斯（NX2_034t，dbf 86727）：6 费 6/6，吸血在定义里；亡语见上。
        [LeagueCard("NX2_034t", 86727, Version = "693184f109ea")]
        internal static void ConfigureBlaumeux(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { DeathrattleTask = HorsemenDeathrattle(2) };
        }
    }
}
