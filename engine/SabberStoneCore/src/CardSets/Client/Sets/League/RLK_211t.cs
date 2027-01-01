using System.Linq;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    internal static partial class DealWithADevil
    {

        // 邪能邪犬（RLK_211t，dbf 86611）：3 费 3/3 的恶魔，吸血（685）在定义标签里，没有行为；不进任何随机池。
        [LeagueCard("RLK_211t", 86611, Version = "bbfb2af10ab9")]
        internal static void ConfigureFelfiend(Card card)
        {
            card.Implemented = true;
        }
    }
}
