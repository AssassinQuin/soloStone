using SabberStoneCore.Conditions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    internal static partial class SecurityAutomaton
    {

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 8def5f68b52c）。
        [LeagueCard("TSC_928", 72338, Version = "7f6e2e83df67")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power {
                Trigger = new Trigger(TriggerType.AFTER_SUMMON) {
                    TriggerSource = TriggerSource.MINIONS,
                    Condition = SelfCondition.IsRace(Race.MECHANICAL),
                    SingleTask = new AddEnchantmentTask("TSC_928e", EntityType.SOURCE)
                }
            };
        }
    }
}
