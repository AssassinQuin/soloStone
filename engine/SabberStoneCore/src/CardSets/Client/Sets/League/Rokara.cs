using SabberStoneCore.Conditions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 洛卡拉（BAR_847，dbf 63125）：3 费 2/3 突袭（突袭随卡表）。
    /// 「在一个友方随从攻击并存活下来后，使其获得+1/+1。」
    /// AFTER_ATTACK 触发挂在洛卡拉自己身上，TriggerSource.FRIENDLY 限定攻击者是己方随从
    /// （攻击时的事件源就是攻击者，写法同盖亚·科技构造体 THE_SUNKEN_CITY 的 GaiaTheTechtonic）；
    /// Condition 检查攻击者还活着（攻击后血量大于 0、没有被判死），活着的那张随从
    /// （也就是攻击者自己，含洛卡拉自己）挂附魔 BAR_847e（+1/+1）。
    /// </summary>
    internal static class Rokara
    {
        internal const int DbfId = 63125;
        internal const int EnchantDbfId = 63132;
        internal const string EnchantId = "BAR_847e";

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

        // 衍生附魔：+1/+1。
        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 5d477089dbf7）。
        [LeagueCard("BAR_847e", 63132, Version = "5d477089dbf7")]
        internal static void ConfigureEnchant(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { Enchant = new Enchant(Effects.AttackHealth_N(1)) };
        }
    }
}
