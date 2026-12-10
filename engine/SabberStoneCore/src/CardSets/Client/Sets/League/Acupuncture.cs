using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 针灸（VAC_419）：「对双方英雄造成 $4 点伤害。」先打自己的英雄，再打对方的英雄（EntityType.HEROES 的次序），吃法强。
    /// </summary>
    internal static class Acupuncture
    {
        internal const int DbfId = 106709;

        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Power = new Power { PowerTask = new DamageTask(4, EntityType.HEROES, true) };
        }
    }
}
