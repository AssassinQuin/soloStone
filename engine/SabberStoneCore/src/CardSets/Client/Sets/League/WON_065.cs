using SabberStoneCore.Enums;
using SabberStoneCore.Conditions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    internal static partial class ShipsChirurgeon
    {

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 24a239a0022f）。
        [LeagueCard("WON_065", 102600, Version = "b974b20104a2")]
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
    }
}
