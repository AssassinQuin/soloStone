using System;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static partial class Divergence
    {
        [LeagueCard("TIME_030e1", 123012, StandardModule = true)]
        // 外部费用附魔声明：脚本值在最终费用阶段扣减，不进 CostManager；CostRules 按这个声明识别与移除。
        internal static void CostHalf(Card card) { card.Implemented = true; card.ExpiresOnHandExit = true; card.ExternalCostEnchant = true; card.Power = new Power(); }
    }
}
