using System;
using System.Linq;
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
    /// 月光指引（DED_002）：「发现你牌库中一张牌的复制。如果你在本回合中使用这张复制，则抽取本体。」
    /// 发现的三个选项从牌库里抽（同一张牌的重印算一张，写法同 THE_LOST_CITY 的 Cursed Catacombs，选项实体也用它建），
    /// 每个选项绑着牌库里那个原实体。选中的不是把原实体拿走，而是新建一张它的复制放进手牌，并给这张复制挂上
    /// 衍生附魔 DED_002e（月光之路）：复制被玩家打出之后，抽牌库里对应的那个本体。
    /// 挂附魔走引擎自己的“跟随”机制（FollowRules，和 CAP_002 找寻足迹同一个写法）：附魔跟着复制离开手牌，
    /// 复制被打出之后触发；复制以别的方式离开手牌就一起没了；附魔带“本回合”标签，回合结束也清掉。
    /// 本体在打出之前已经不在牌库里（被抽走、被销毁），就什么都不抽。
    /// 挂着的选择是引擎的待回答决定；被别的效果间接施放时由引擎自己随机选完。
    /// </summary>
    internal static class MoonlitGuidance
    {
        internal const int DbfId = 65583;
        internal const int PathDbfId = 66624;

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 e710017cc58b）。
        [LeagueCard("DED_002", 65583, Version = "e710017cc58b")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { PowerTask = new DecisionSpellTask("league/ded-002-moonlit-guidance/v1",
                // 卡面说「发现」：按发现记挪到 DiscoverThenContinueTask 的准备步骤里（league-discover-event 的
                // 扫描靠 OfferPreparations 表核对，图里看不见 Offers 自己做的标记）。
                new DiscoverThenContinueTask(Offers, DiscoverRealRules.PrepareDiscover), TakeCopy) };
        }

        // 牌库里随机三张不同的牌做选项（不足三张给现有的张数，牌库空就没有选择）；按发现记在准备步骤里做。
        private static Card[] Offers(Game game, Controller controller, IEntity source, TaskStack stack)
        {
            using var scope = game.Facts.ChoiceOffers();
            var groups = controller.DeckZone.GroupBy(p => p.Card.Identity).Select(group => group.ToList()).ToList();
            var picked = DiscoverRealRules.Take(groups, 3, game)
                .Select(group => group.Count == 1 ? group[0] : group[game.Random.Next(group.Count)]).ToArray();
            if (picked.Length > 0)
            {
                Generic.CreateChoice(controller, source, ChoiceType.GENERAL, ChoiceAction.STACK,
                    picked.Select(real => CursedCatacombs.CreateOffer(controller, source, real).Id).ToList());
            }
            return Array.Empty<Card>();
        }

        // 选中的选项绑着牌库里的原实体：新建一张它的复制进手牌，再挂上“打出它就抽本体”的附魔。
        private static readonly ISimpleTask TakeCopy = new CustomTask((g, c, s, t, k) => {
            var offer = k.Playables.LastOrDefault();
            if (offer == null || !g.IdEntityDic.TryGetValue(offer[DiscoverRealRules.BoundEntity], out var original)) return;
            var copy = Entity.FromCard(c, original.Card, new EntityData { [GameTag.CREATOR] = s.Id, [GameTag.DISPLAYED_CREATOR] = s.Id });
            Generic.AddHandPhase(c, copy);
            // 复制没进手牌（手牌满）就不用挂。
            if (copy.Zone == c.HandZone) FollowRules.Grant((IPlayable)s, copy, "DED_002e");
        });

        // 复制被打出之后：摘掉附魔，抽牌库里那张本体（和这张复制是同一张牌的那张，重印也算同一张）。
        private static readonly ISimpleTask DrawOriginal = new CustomTask((g, c, s, t, k) => {
            if (!(s is Enchantment path) || !(path.Target is IPlayable copy)) return;
            var original = c.DeckZone.FirstOrDefault(p => p.Card.IsSameCardAs(copy.Card));
            if (original != null) Generic.Draw(c, original);
        });

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 10e9930027c6）。
        [LeagueCard("DED_002e", 66624, Version = "10e9930027c6")]
        internal static void ConfigurePath(Card card) => FollowRules.ConfigureGrant(card,
            StateTaskList.Chain(FollowRules.Consume, DrawOriginal));
    }
}
