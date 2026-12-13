using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 洛欧塞布（CORE_FP1_030，dbf 120998）：5 费 5/5 中立传说，核心系列（Core reserve）对 FP1_030 的重印。卡表文本
    /// 「战吼：下个回合敌方法术的法力值消耗增加（5）点。」
    /// 规则出处（Hearthstone Wiki 的 Loatheb (Core) 页，2026-12-13 下载原页读过）：卡面「Battlecry: Enemy spells cost (5) more
    /// next turn.」，和原版一字不差。行为照原版（NaxxCardsGen 的 Loatheb）：给对方挂上游自带定义和行为的附魔 FP1_030e
    /// （Necrotic Aura，「Your spells cost (5) more this turn.」），不登记第二遍。
    /// 它在对手池里只出现在乐队经理的乐队里。
    /// </summary>
    internal static class LoathebCore
    {
        [LeagueCard("CORE_FP1_030", 120998, Version = "943187658e50")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Power = new Power { PowerTask = new AddEnchantmentTask("FP1_030e", EntityType.OP_CONTROLLER) };
        }
    }
}
