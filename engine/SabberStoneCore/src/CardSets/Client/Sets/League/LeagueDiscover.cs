using System;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 「从你的牌库中发现一张符合条件的牌」（大地坠饰、暗中生长）。
    /// 选项是牌库里符合 filter 的牌，每个卡牌身份最多出现一次（同名的两张算一个选项，和 DiscoverRealRules.Sample 一样），
    /// 最多三个，多了均匀抽三个。展示给玩家的是搁置区里的实体，用 DiscoverRealRules.BoundEntity 记着它在牌库里的原实体
    /// （照 DredgeRules 的写法）；这一次选择算一次发现。牌库里没有符合条件的牌就不开选择，后面的步骤照跑。
    /// 回答后由 <see cref="DrawChosen"/> 把选中的原实体抽上来。
    /// </summary>
    internal static class LeagueDiscover
    {
        /// <summary>开选择的一步，放在 DecisionSpellTask 的第一步。</summary>
        internal static DiscoverThenContinueTask FromDeck(Func<IPlayable, bool> filter) =>
            new DiscoverThenContinueTask((g, c, s, k) => Offers(c, filter), Bind);

        private static Card[] Offers(Controller c, Func<IPlayable, bool> filter)
        {
            var groups = c.DeckZone.Where(filter).GroupBy(p => p.Card.Identity).Select(g => g.ToList()).ToList();
            return DiscoverRealRules.Take(groups, 3, c.Game)
                .Select(g => g.Count == 1 ? g[0] : g[c.Game.Random.Next(g.Count)])
                .Select(p => p.Card).ToArray();
        }

        // 展示实体按卡牌 ID 对回牌库里的原实体；没有原实体（不该发生）就不绑，回答后 DrawChosen 什么都不抽。
        private static void Bind(IEntity source, IPlayable offer)
        {
            var c = source.Controller;
            offer[Generic.PrivateDecisionOfferTag] = c.PlayerId;
            var real = c.DeckZone.FirstOrDefault(p => p.Card.Id == offer.Card.Id);
            if (real == null) return;
            offer[DiscoverRealRules.BoundEntity] = real.Id;
            DiscoverRealRules.CopyDisplay(offer, real);
            if (c.Choice != null && c.Choice.HistoryDiscoverId == 0) c.Game.Facts.MarkDiscover(c.Choice);
        }

        /// <summary>
        /// 回答后的一步：把选中的原实体从牌库里抽上来（Generic.Draw，抽牌的触发照发；手牌满就烧掉）。
        /// 返回抽上来的那张牌，它已经不在牌库里或是被烧掉的，返回 null。
        /// </summary>
        internal static IPlayable DrawChosen(Game g, Controller c, TaskStack stack)
        {
            var offer = stack?.Playables?.LastOrDefault();
            if (offer == null || !g.IdEntityDic.TryGetValue(offer[DiscoverRealRules.BoundEntity], out var real)
                || real.Zone != c.DeckZone) return null;
            Generic.Draw(c, real);
            return real.Zone == c.HandZone ? real : null;
        }
    }
}
