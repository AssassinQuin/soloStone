// 倒带器（TTN_920t9）单卡行为文件：1 费法术，一个随从移回拥有者的手牌。
// 挂钩点：LeagueCardAttribute 自动登记（facts 行 97694）；本体天才米米尔隆（TTN_920）随机获取它。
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
    /// <summary>倒带器（TTN_920t9）：1 费法术，一个随从移回拥有者的手牌（Generic.ReturnToHandBlock）。</summary>
    internal static class MimironsRewinder
    {
        [LeagueCard("TTN_920t9", 97694, Version = "7d7d540fed80")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, stack) => {
                if (t is Minion minion) Generic.ReturnToHandBlock.Invoke(minion.Controller, minion);
            }) };
            // 目标需求（卡表行不导出 reqs）：限任意随从（字典与交换/喇叭共用，在 TTN_920.cs internal 共享）。
            card.SetPlayRequirements(MimirontheMastermind.AnyMinionTarget);
        }
    }
}
