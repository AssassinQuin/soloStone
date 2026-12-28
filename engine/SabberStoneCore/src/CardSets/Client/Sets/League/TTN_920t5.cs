// 冷却液（TTN_920t5）单卡行为文件：0 费法术，你打出的下一张牌本回合费用减 2（挂附魔 TTN_920e2）。
// 挂钩点：LeagueCardAttribute 自动登记（facts 行 97690）；本体天才米米尔隆（TTN_920）随机获取它。
using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>冷却液（TTN_920t5）：0 费法术，「你打出的下一张牌本回合费用减 2」。</summary>
    internal static class MimironsCoolant
    {
        [LeagueCard("TTN_920t5", 97690, Version = "2aa4635ca547")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, stack) =>
                Generic.AddEnchantmentBlock(g, Cards.FromId("TTN_920e2"), (IPlayable)s, c)) };
        }
    }
}
