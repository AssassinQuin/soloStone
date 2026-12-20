using SabberStoneCore.Enchants;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static class Felrattler
    {
        internal const int DbfId = 117030;
        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 3af821d5513f）。
        [SabberStoneCore.CardSets.Client.Sets.League.LeagueCard("WC_701", 63407, Version = "3af821d5513f")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { DeathrattleTask = new DamageTask(1, EntityType.OP_MINIONS) };
        }
    }
}
