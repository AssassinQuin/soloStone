using SabberStoneCore.Enums;
using SabberStoneCore.Conditions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 随船外科医师（WON_065）：「在你召唤一个随从后，使它获得 +1 生命值。」
    /// 召唤触发（SUMMON，TriggerSource.FRIENDLY，只认所属者的召唤；TARGET 是被召唤的那个随从），
    /// +1 生命是医疗援助（WON_065e）的附魔。打出它自己时附魔还没挂上，所以不会给自己加。
    /// 潜行的、静止的（Untouchable）召唤不触发（照引擎「哪些随从算数」的规矩）。
    /// </summary>
    internal static class ShipsChirurgeon
    {
        internal const int DbfId = 102600;

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 24a239a0022f）。
        [LeagueCard("WON_065", 102600, Version = "24a239a0022f")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { Trigger = new Trigger(TriggerType.SUMMON) {
                TriggerSource = TriggerSource.FRIENDLY,
                Condition = new SelfCondition(p => p is Minion minion
                    && minion.Zone == minion.Controller.BoardZone && !minion.Untouchable),
                SingleTask = new AddEnchantmentTask("WON_065e", EntityType.TARGET)
            } };
        }

        /// <summary>+1 生命的附魔。</summary>
        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 560a6541702f）。
        [LeagueCard("WON_065e", 102836, Version = "560a6541702f")]
        internal static void ConfigureBuff(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { Enchant = new Enchant(Effects.Health_N(1)) };
        }
    }
}
