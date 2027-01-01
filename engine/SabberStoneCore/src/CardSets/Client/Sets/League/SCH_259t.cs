using System.Linq;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    internal static partial class SphereOfSapience
    {

        // 新的命运（SCH_259t，dbf 62233）：卡表文本「另抽一张牌。」（「Draw a different card.」），0 费法术。
        // 它只是选择里的一个选项，不被打出：选了它之后的事是宝珠的触发做的。
        [LeagueCard("SCH_259t", 62233, Version = "5ac828f63c7a")]
        internal static void ConfigureNewFate(Card card)
        {
            card.Implemented = true;
        }
    }
}
