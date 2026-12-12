using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;

namespace SabberStoneCore.Actions
{
    /// <summary>
    /// 「在手里对一张牌做一个动作」。现在只有熔锻（Forge）；加一种动作只改这个文件和 <see cref="HandActionTask"/> 不用动。
    /// <para>熔锻（Hearthstone Wiki 的 Forge 页，2026-12-12 查）：手里的一张熔锻牌，花 2 费把它变成熔锻版；不会变回去；
    /// 和所有手里升级一样保留手里的附魔；不算打出一张牌；牌留在手里原来的位置。</para>
    /// 卡在 Configure 里写 <c>card.ForgeTarget = "YOG_502t"</c>（卡表里熔锻版的卡牌 ID）。
    /// 可交易的换牌和备战是原来就有的两种动作，各是自己的一种任务（TradeCardTask、PrepareCardTask），没有动。
    /// </summary>
    internal static class HandActionRules
    {
        internal enum Kind { None, Forge }

        // 卡表里熔锻关键字的标签。
        internal const GameTag ForgeTag = (GameTag)2785;

        internal static Kind Of(Card card) => card.ForgeTarget != null ? Kind.Forge : Kind.None;

        /// <summary>做这个动作花多少法力；这张牌没有动作是 -1。</summary>
        internal static int Cost(IPlayable source) => Of(source.Card) == Kind.Forge ? 2 : -1;

        internal static void Perform(Controller c, IPlayable source)
        {
            if (Of(source.Card) != Kind.Forge) return;
            var target = Cards.FromId(source.Card.ForgeTarget);
            if (target != null) HandProgressRules.TransformKeepingEnchantments(source, target);
        }
    }
}
