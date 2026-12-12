using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;

namespace SabberStoneCore.Actions
{
    /// <summary>
    /// 从手里打出时、别的打出效果之前，往手里加卡：微型化（加一张 1 费 1/1 的版本）和巨型化（加一张 8 费 8/8 的版本）。
    /// 规则（Hearthstone Wiki 的 Miniaturize、Gigantify 两页，2026-12-12 查）：只在从手里打出时发生，被召唤不算；
    /// 排在战吼和别的打出效果前面；加进手牌的位置就是这张牌刚才在的位置；加的是另一张卡（卡表里的 Mini、Gigantic 版），
    /// 不带原牌身上的附魔。
    /// 卡在 Configure 里写 <c>card.OnPlayAdds = new[] { "TOY_375t" }</c>。调用点只有 Actions/PlayCard 的 PlayMinionCore 一处。
    /// </summary>
    internal static class OnPlayRules
    {
        internal static void AddVersions(Controller c, IPlayable source, int handPosition)
        {
            var adds = source.Card.OnPlayAdds;
            if (adds == null) return;
            for (int i = 0; i < adds.Length; i++)
                Generic.AddHand(c, Entity.FromCard(c, Cards.FromId(adds[i])), handPosition < 0 ? -1 : handPosition + i);
        }
    }
}
