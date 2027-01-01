using SabberStoneCore.Conditions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    internal static partial class Rokara
    {

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 f4f4c339e0d4）。
        [LeagueCard("BAR_847", 63125, Version = "f4f4c339e0d4")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { Trigger = new Trigger(TriggerType.AFTER_ATTACK) {
                TriggerSource = TriggerSource.FRIENDLY,
                Condition = new SelfCondition(m => m is Model.Entities.Minion minion
                    && minion.Health > 0 && !minion.ToBeDestroyed),
                SingleTask = new AddEnchantmentTask(EnchantId, EntityType.SOURCE)
            } };
        }
    }
}
