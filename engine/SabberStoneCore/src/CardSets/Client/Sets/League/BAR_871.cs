// 士兵车队（BAR_871）在己方回合开始召唤白银之手新兵。
using SabberStoneCore.Triggers;
using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    internal static class SoldiersCaravan
    {
        [LeagueCard("BAR_871", 63690, Version = "dbedeb2cb37a")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { Trigger = new Trigger(TriggerType.TURN_START) {
                TriggerSource = TriggerSource.FRIENDLY,
                SingleTask = new SummonTask("CS2_101t", 2)
            } };
        }
    }
}
