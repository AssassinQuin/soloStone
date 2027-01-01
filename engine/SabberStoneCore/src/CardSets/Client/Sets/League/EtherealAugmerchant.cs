using System.Collections.Generic;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 虚灵改装师（BT_724，dbf 57184）：1 费 1/4。
    /// 「战吼：对一个随从造成 1 点伤害，并使其获得法术伤害 +1。」
    /// 先打 1 点再上卡表里的 BT_724e 附魔（法术伤害 +1，沉默可去）。
    /// </summary>
    internal static partial class EtherealAugmerchant
    {
        internal const int DbfId = 57184;
        internal const int BuffDbfId = 59718;   // BT_724e：法术伤害 +1
    }
}
