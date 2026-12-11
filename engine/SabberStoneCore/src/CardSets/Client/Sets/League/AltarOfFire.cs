using SabberStoneCore.Enchants;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 烈焰祭坛（BAR_913，dbf 63211）：「摧毁双方牌库顶的三张牌。」先主方后对方，各毁牌库顶三张
    /// （剩几张毁几张），走共用小块 LeagueDeckTop（进墓地并当场触发「被销毁」的效果）。
    /// </summary>
    internal static class AltarOfFire
    {
        internal const int DbfId = 63211;

        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, k) => {
                LeagueDeckTop.DestroyTopOfDeck(c, 3);
                LeagueDeckTop.DestroyTopOfDeck(c.Opponent, 3);
            }) };
        }
    }
}
