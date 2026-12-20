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

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 7b801d40d169）。
        [LeagueCard("VAC_419", 106709, Version = "7b801d40d169")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { PowerTask = new DamageTask(4, EntityType.HEROES, true) };
        }
    }
}
