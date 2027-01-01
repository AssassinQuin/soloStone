using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Kettle;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    internal static partial class SargerasTheDestroyer
    {

        // 小鬼（TTN_960t6，dbf 101511）：2 费 3/2 恶魔，白板，数值来自定义行。
        [LeagueCard("TTN_960t6", 101511, Version = "dd16836e3850")]
        internal static void ConfigureImp(Card card)
        {
            card.Implemented = true;
        }
    }
}
