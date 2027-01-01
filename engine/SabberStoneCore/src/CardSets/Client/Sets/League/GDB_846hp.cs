using SabberStoneCore.Enchants;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    internal static partial class ExarchNaielle
    {

        // 追踪（GDB_846hp，dbf 114016）：「发现一张你牌库中的牌。」1 费英雄技能，只作为奈丽换上的技能出现。
        [LeagueCard("GDB_846hp", 114016, Version = "c66d07dffa72")]
        internal static void ConfigureTracking(Card card)
        {
            card.Implemented = true;
            card.Power = new Power {
                PowerTask = StateTaskList.Suspendable("league/gdb-846-tracking/v1",
                    LeagueDiscover.FromDeck(_ => true),
                    new CustomTask((g, c, s, t, k) => {
                        LeagueDiscover.DrawChosen(g, c, k);
                    }))
            };
        }
    }
}
