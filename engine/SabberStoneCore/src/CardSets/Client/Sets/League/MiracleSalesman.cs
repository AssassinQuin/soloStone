using System;
using System.Collections.Generic;
using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 奇迹推销员（WW_331）：「亡语：获取一张可交易的蛇油。」可交易来自定义里的 TRADEABLE 标签，
    /// 亡语就是把蛇油（WW_331t）发进手牌。
    /// </summary>
    internal static partial class MiracleSalesman
    {
        internal const int DbfId = 100101;

        private static void Token(Card card)
        {
            card.Implemented = true;
        }
    }
}
