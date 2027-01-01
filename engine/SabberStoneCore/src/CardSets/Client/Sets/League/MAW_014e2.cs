using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    internal static partial class ProsecutorMeltranix
    {

        // 真·无法使用（MAW_014e2，dbf 86230）：带限制的附魔，卡表文本「You can only play the left and right-most cards in your hand.」。
        // 挂在被限制的玩家身上，他的回合结束时到点撤掉（HandLockRules.Expiry）。
        // 带限制的附魔，挂在被限制的玩家身上，他的回合结束时到点撤掉（HandLockRules.Expiry）。
        [LeagueCard("MAW_014e2", 86230, Version = "1a0c824df06a")]
        internal static void ConfigureEnchant(Card card)
        {
            card.Implemented = true;
            HandLockRules.Declare(card);
            card.Power = new Power { Trigger = HandLockRules.Expiry() };
        }
    }
}
