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
    /// 公诉人梅尔特拉尼克斯（MAW_014，dbf 79598）：4 费 2/6 的恶魔猎手传说随从（恶魔）。卡表文本「战吼：你的对手在其下回合中只能使用最左边和最右边的牌。」
    /// 规则出处（Hearthstone Wiki 的 Prosecutor Mel'tranix 页，2026-12-13 下载原页读过；页面没有 Notes）：卡面
    /// 「Battlecry: Your opponent can only play their left- and right-most cards on their next turn.」；Wiki mechanics 列
    /// Battlecry、Lock in hand；页面的 Card changes 只有 Added in 24.4.0.150659（2022-09-27），没有后来的改动。
    /// 「只能打最左和最右」是一个玩家层面的出牌限制，挂在 Actions/HandLockRules：战吼把真·无法使用（MAW_014e2，dbf 86230）
    /// 装到对手身上，对手的下一个回合里只有边上的两张手牌能打，他回合结束时附魔整个撤掉。怎么读、持续到什么时候，
    /// 都写在 HandLockRules 的文件注释里。
    /// </summary>
    internal static class ProsecutorMeltranix
    {
        internal const string Id = "MAW_014", EnchantId = "MAW_014e2";

        [LeagueCard("MAW_014", 79598, Version = "7b4c1b07fc58")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Power = new Power
            {
                PowerTask = new CustomTask((g, c, s, t, stack) =>
                    HandLockRules.Restrict(c.Opponent, (IPlayable)s, EnchantId))
            };
        }

        // 真·无法使用（MAW_014e2，dbf 86230）：带限制的附魔，卡表文本「You can only play the left and right-most cards in your hand.」。
        // 挂在被限制的玩家身上，他的回合结束时到点撤掉（HandLockRules.Expiry）。
        // 带限制的附魔，挂在被限制的玩家身上，他的回合结束时到点撤掉（HandLockRules.Expiry）。
        [LeagueCard("MAW_014e2", 86230, Version = "1a0c824df06a")]
        internal static void ConfigureEnchant(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            HandLockRules.Declare(card);
            card.Power = new Power { Trigger = HandLockRules.Expiry() };
        }
    }
}
