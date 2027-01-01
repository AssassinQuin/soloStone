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
    internal static partial class SecurityAutomaton
    {
        internal const int DbfId = 72338;
        internal const int BuffDbfId = 72887;   // TSC_928e：+1/+1
    }
}
