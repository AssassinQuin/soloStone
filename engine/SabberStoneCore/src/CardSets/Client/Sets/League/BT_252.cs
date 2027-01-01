// 复苏（BT_252）单卡行为文件：回 3 点生命 + 发现一张法术牌。
// 挂钩点：LeagueCardAttribute 自动登记；发现走 DiscoverTask 的类型化发现。
using System.Collections.Generic;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 复苏（BT_252，dbf 56595）：1 费牧师普通圣光法术。
    /// 卡面文本「恢复#3点 生命值。发现一张法术牌。」。
    /// 规则出处（Hearthstone Wiki 的 Renew 页，下载原页读过）：页面无 Rulings，按卡面文本实现。
    /// 读法：治疗走 HealTask（#3 不吃法强），可以指定任意角色（REQ_TARGET_TO_PLAY，不限随从与敌我）；
    /// 发现走 DiscoverTask 的类型化发现（法术牌），选项照发现规矩进手牌（手牌满进墓地）。
    /// </summary>
    internal static class Renew
    {
        [LeagueCard("BT_252", 56595, Version = "a6eb2c0af7ba")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.SetPlayRequirements(new Dictionary<PlayReq, int> { { PlayReq.REQ_TARGET_TO_PLAY, 0 } });
            card.Power = new Power {
                PowerTask = ComplexTask.Create(
                    new HealTask(3, EntityType.TARGET),
                    new DiscoverTask(CardType.SPELL, CardClass.INVALID, default, ChoiceAction.HAND))
            };
        }
    }
}
