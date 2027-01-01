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

        // 反制法术（TSC_032t2，dbf 72003）：卡表文本「反制你的对手使用的下一张法术牌。」（「Counter the next spell your
        // opponent plays.」），0 费法术。同上，只是选择里的一个选项。
        [LeagueCard("TSC_032t2", 72003, Version = "851919488930")]
        internal static void ConfigureSpellCounter(Card card)
        {
            card.Implemented = true;
        }
    }
}
