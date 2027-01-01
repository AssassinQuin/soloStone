using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    internal static partial class BlademasterOkani
    {

        // 反制随从（TSC_032t，dbf 72001）：卡表文本「反制你的对手使用的下一张随从牌。」（「Counter the next minion your
        // opponent plays.」），0 费法术。它只是选择里的一个选项，不被打出。
        [LeagueCard("TSC_032t", 72001, Version = "97cdd43d9c68")]
        internal static void ConfigureMinionCounter(Card card)
        {
            card.Implemented = true;
        }
    }
}
