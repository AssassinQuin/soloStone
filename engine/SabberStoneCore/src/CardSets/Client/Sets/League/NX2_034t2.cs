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

        // 征讨骑士泽利克（NX2_034t2，dbf 86729）：6 费 6/6，嘲讽在定义里；亡语见上。
        [LeagueCard("NX2_034t2", 86729, Version = "ff2430258cd4")]
        internal static void ConfigureZeliek(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { DeathrattleTask = HorsemenDeathrattle(8) };
        }
    }
}
