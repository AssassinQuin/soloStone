using SabberStoneCore.Conditions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 安保自动机（TSC_928，dbf 72338）：2 费 1/3 机械。
    /// 「在你召唤一个机械后，获得 +1/+1。」召唤触发只看己方（TriggerSource.MINIONS），
    /// 条件是被召唤的是机械；它自己上场的那一次不算（引擎对 AFTER_SUMMON 的自身排除）。
    /// +1/+1 走卡表里的 TSC_928e 附魔，每召唤一个机械叠一层。
    /// </summary>
    internal static class SecurityAutomaton
    {
        internal const int DbfId = 72338;
        internal const int BuffDbfId = 72887;   // TSC_928e：+1/+1

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 8def5f68b52c）。
        [LeagueCard("TSC_928", 72338, Version = "8def5f68b52c")]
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

        // TSC_928e：+1/+1 的附魔。
        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 ea6fdf47c55a）。
        [LeagueCard("TSC_928e", 72887, Version = "ea6fdf47c55a")]
        internal static void ConfigureBuff(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { Enchant = new Enchant(Effects.AttackHealth_N(1)) };
        }
    }
}
