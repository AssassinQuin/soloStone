using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    internal static partial class KurtrusDemonRender
    {

        // 魔蝠尖啸者（AV_204t2，dbf 67880）：3 费 1/4 恶魔，突袭。突袭的标签在定义行里（791），卡自己不用写；这里只登记。
        [LeagueCard("AV_204t2", 67880, Version = "8994913c4899")]
        internal static void ConfigureFelbat(Card card)
        {
            card.Implemented = true;
        }
    }
}
