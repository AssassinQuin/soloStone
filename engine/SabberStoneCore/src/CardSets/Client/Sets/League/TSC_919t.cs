using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enchants;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    internal static partial class AzsharanSentinel
    {

        // 沉没的哨兵（TSC_919t，dbf 72213）：5 费 5/6 圣盾/嘲讽/吸血，数值和关键字都在定义里，没有行为。
        [LeagueCard("TSC_919t", 72213, Version = "679e8af7d55f")]
        internal static void ConfigureToken(Card card)
        {
            card.Implemented = true;
        }
    }
}
