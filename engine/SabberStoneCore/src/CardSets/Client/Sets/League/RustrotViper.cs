using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 锈烂蝰蛇（SW_072）：「可交易。战吼：摧毁对手的武器。」可交易来自定义里的 TRADEABLE 标签
    /// （交易是引擎自己的通道，照奇迹推销员的写法）。战吼就是销毁对手的武器（OP_WEAPON）。
    /// </summary>
    internal static class RustrotViper
    {
        internal const int DbfId = 64720;

        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Power = new Power { PowerTask = new DestroyTask(EntityType.OP_WEAPON) };
        }
    }
}
