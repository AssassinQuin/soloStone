using System.Collections.Generic;
using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    internal static partial class LibramOfDivinity
    {

        // 神性圣契（GDB_138e2，dbf 115363，回手的载体）：自己回合结束时手牌里加一张神性圣契，然后撤掉。
        [LeagueCard("GDB_138e2", 115363, Version = "0e81b636e5a8")]
        internal static void ConfigureReturn(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { Trigger = new Trigger(TriggerType.TURN_END) {
                RemoveAfterTriggered = true, SingleTask = new AddCardTo("GDB_138", EntityType.HAND) } };
        }
    }
}
