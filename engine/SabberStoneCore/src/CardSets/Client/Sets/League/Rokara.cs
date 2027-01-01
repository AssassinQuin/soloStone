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
    internal static partial class Rokara
    {
        internal const int DbfId = 63125;
        internal const int EnchantDbfId = 63132;
        internal const string EnchantId = "BAR_847e";
    }
}
