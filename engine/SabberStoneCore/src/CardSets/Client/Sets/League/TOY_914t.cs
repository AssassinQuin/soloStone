using SabberStoneCore.Conditions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    internal static partial class WretchedQueen
    {

        // 卑劣骑士（TOY_914t）：5 费 4/6 的恶魔，嘲讽在定义里，没有行为。
        [LeagueCard("TOY_914t", 106281, Version = "9f392d420d07")]
        internal static void ConfigureIgnobleKnight(Card card)
        {
            card.Implemented = true;
        }
    }
}
