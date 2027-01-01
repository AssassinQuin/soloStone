using SabberStoneCore.Conditions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    internal static partial class TreasureDistributor
    {

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 ce8f7a4685d2）。
        [LeagueCard("TOY_518", 103548, Version = "0b32f9b04b00")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { Trigger = new Trigger(TriggerType.AFTER_SUMMON) {
                TriggerSource = TriggerSource.FRIENDLY,
                Condition = SelfCondition.IsRace(Race.PIRATE),
                SingleTask = new AddEnchantmentTask("TOY_518e", EntityType.TARGET) } };
        }
    }
}
