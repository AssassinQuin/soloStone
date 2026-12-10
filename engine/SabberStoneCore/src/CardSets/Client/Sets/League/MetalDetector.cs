using SabberStoneCore.Enchants;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 金属探测器（VAC_330）：「亡语：获取一张幸运币。」
    /// 武器的亡语：被换掉或耐久用完时由引擎结算（Hero.RemoveWeapon 看 Card 的亡语标签），这里只写亡语任务。
    /// </summary>
    internal static class MetalDetector
    {
        internal const int DbfId = 107753;
        private const string Coin = "GAME_005";

        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Power = new Power { DeathrattleTask = new AddCardTo(Coin, EntityType.HAND) };
        }
    }
}
