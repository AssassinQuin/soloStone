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
    internal static partial class ShipsChirurgeon
    {
        internal const int DbfId = 102600;
    }
}
