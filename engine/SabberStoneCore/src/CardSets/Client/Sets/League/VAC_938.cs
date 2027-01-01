using SabberStoneCore.Conditions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    internal static partial class HozenRoughhouser
    {

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 17ddcc1874e8）。
        [LeagueCard("VAC_938", 107181, Version = "9bd1d70d8886")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { Trigger = new Trigger(TriggerType.ATTACK) {
                TriggerSource = TriggerSource.MINIONS_EXCEPT_SELF,
                Condition = SelfCondition.IsRace(Race.PIRATE),
                SingleTask = new AddEnchantmentTask("VAC_938e", EntityType.TARGET) } };
        }
    }
}
