using SabberStoneCore.Tasks;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 赛车回火（YOP_033，dbf 61971）：「抽三张牌。对你的英雄造成 $3 点伤害。」$3 吃法强。
    /// </summary>
    internal static class Backfire
    {
        internal const int DbfId = 61971;

        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Power = new Power { PowerTask = ComplexTask.Create(
                new DrawTask(3),
                new DamageTask(3, EntityType.HERO, true)) };
        }
    }
}
