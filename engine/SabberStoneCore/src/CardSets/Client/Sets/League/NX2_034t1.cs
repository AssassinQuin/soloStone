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

        // 死亡骑士科尔萨斯（NX2_034t1，dbf 86728）：6 费 6/6，突袭在定义里；亡语见上。
        [LeagueCard("NX2_034t1", 86728, Version = "1761969bc057")]
        internal static void ConfigureKorthazz(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { DeathrattleTask = HorsemenDeathrattle(4) };
        }
    }
}
