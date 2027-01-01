// 血帆征兵员（VAC_430）：2 费 4/1 中立随从，战吼发现一张海盗牌。
using SabberStoneCore.Enchants;
// 挂钩点：Power.PowerTask 的 DiscoverTask Criteria 路线——没有 PIRATE 的 DiscoverType，种族过滤走 tagValueCriteria（CARDRACE == Pirate）。
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 血帆征兵员（VAC_430，dbf 107799）：2 费 4/1 中立普通随从，「战吼： 发现一张海盗牌。」。
    /// 规则出处：wiki 缓存（private/wiki-cache/VAC_430.txt）只有 infobox——Battlecry、Discover、
    /// Generate、Pirate-generating；页面无 Rulings，按卡面文本实现：三选一进手，类型不限
    /// （海盗随从和海盗武器都在池里），池按引擎发现的一般规则带本职业与中立（DiscoverTask criteria 路线同口径）。
    /// </summary>
    internal static class BloodsailRecruiter
    {
        [LeagueCard("VAC_430", 107799, Version = "b97b8c459c15")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power
            {
                PowerTask = new DiscoverTask(CardType.INVALID, CardClass.INVALID,
                    (GameTag.CARDRACE, RelaSign.EQ, (int)Race.PIRATE))
            };
        }
    }
}
