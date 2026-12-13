using SabberStoneCore.Conditions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 雷诺·杰克逊（CORE_LOE_011，dbf 76314）：6 费 4/6 中立传说，核心系列（Core reserve）对 LOE_011 的重印。卡表文本
    /// 「战吼：如果你的牌库里没有相同的牌，则为你的英雄恢复所有生命值。」
    /// 规则出处（Hearthstone Wiki 的 Reno Jackson (Core) 页，2026-12-13 下载原页读过）：卡面「Battlecry: If your deck has no
    /// duplicates, fully heal your hero.」，和原版一字不差；全标签 858=2883 指向原版。行为照原版（LoeCardsGen 的 Reno Jackson）：
    /// 引擎自己的高地条件 SelfCondition.IsNoDupeInDeck（看现在的牌库里有没有身份相同的两张，同引擎对这句话的读法），成立就回满血。
    /// 它在对手池里只出现在乐队经理的乐队里，所以要从乐队里发现出来再打。
    /// </summary>
    internal static class RenoJacksonCore
    {
        [LeagueCard("CORE_LOE_011", 76314, Version = "d6e924ccfa85")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Power = new Power { PowerTask = ComplexTask.Create(
                new ConditionTask(EntityType.SOURCE, SelfCondition.IsNoDupeInDeck),
                new FlagTask(true, new HealFullTask(EntityType.HERO))) };
        }
    }
}
