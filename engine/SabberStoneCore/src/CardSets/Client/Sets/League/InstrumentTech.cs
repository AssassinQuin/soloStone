using SabberStoneCore.Enchants;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 乐器技师（ETC_418，dbf 90808）：2 费 2/2。
    /// 「战吼：抽一张武器牌。」牌库里随机抽一张武器（DrawWhere 的公平搜索）；
    /// 牌库里没有武器就什么都不发生，也不疲劳。
    /// </summary>
    internal static class InstrumentTech
    {
        internal const int DbfId = 90808;

        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Power = new Power {
                PowerTask = new CustomTask((g, c, s, t, k) =>
                    new EffectContext(g, c.Id, s.Id, t?.Id, k).DrawWhere(p => p is Weapon))
            };
        }
    }
}
