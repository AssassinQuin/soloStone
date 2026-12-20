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
    /// 粗暴的猢狲（VAC_938）：「每当其他友方海盗攻击时，使其获得+1/+1。」
    /// 「每当攻击时」用 ATTACK（伤害结算前发，官方口径）；MINIONS_EXCEPT_SELF 把它自己排除在外。
    /// 攻击的是海盗（条件看事件来源）、猢狲自己在场上就够了。
    /// </summary>
    internal static class HozenRoughhouser
    {
        internal const int DbfId = 107181;

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 17ddcc1874e8）。
        [LeagueCard("VAC_938", 107181, Version = "17ddcc1874e8")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { Trigger = new Trigger(TriggerType.ATTACK) {
                TriggerSource = TriggerSource.MINIONS_EXCEPT_SELF,
                Condition = SelfCondition.IsRace(Race.PIRATE),
                SingleTask = new AddEnchantmentTask("VAC_938e", EntityType.TARGET) } };
        }

        // 粗暴好斗（VAC_938e）：+1/+1。
        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 5d477089dbf7）。
        [LeagueCard("VAC_938e", 107182, Version = "5d477089dbf7")]
        internal static void ConfigureBuff(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { Enchant = new Enchant(Effects.Attack_N(1), Effects.Health_N(1)) };
        }
    }
}
