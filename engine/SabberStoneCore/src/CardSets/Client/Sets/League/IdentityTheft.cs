using SabberStoneCore.Enchants;
using System;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 盗用身份（REV_253）：「发现你对手的手牌和牌库中各一张牌的复制。」
    /// 三个选项是对手的卡（按卡牌身份各取一张）：一张从对手手牌随机抽、两张从对手牌库按身份抽
    /// （手牌没牌就少一张，牌库不够就给现有的）。选项实体是发现自己的搁置区复制（Generic.CreateChoiceCards），
    /// 回答后把选中的那张挪进你的手牌（上游「地图」TLC_464 的同一个办法），对手的那张原实体不动——
    /// 这就是「复制」而不是抽走。ChoiceAction.STACK 把选中的实体放上任务栈。
    /// </summary>
    internal static class IdentityTheft
    {
        internal const int DbfId = 77368;

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 130ca089c919）。
        [LeagueCard("REV_253", 77368, Version = "130ca089c919")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power {
                PowerTask = new DecisionSpellTask("league/rev-253/v1",
                    // 卡面说「发现」：选择按发现记，答完发「在你发现一张牌后」（league-discover-event 的扫描核对）。
                    new DiscoverThenContinueTask(Offers, DiscoverRealRules.PrepareDiscover), AddChosenToHand)
            };
        }

        // 一张对手手牌 + 两张对手牌库（同一身份算一个选项，抽到的再从那一组里随机挑一张）。
        private static Card[] Offers(Game g, Controller c, IEntity s, TaskStack k)
        {
            var opponent = c.Opponent;
            var offers = new System.Collections.Generic.List<Card>();
            if (opponent.HandZone.Count > 0)
                offers.Add(opponent.HandZone[g.Random.Next(opponent.HandZone.Count)].Card);
            var groups = opponent.DeckZone.Select(p => p.Card).GroupBy(card => card.Identity).Select(grp => grp.ToList()).ToList();
            foreach (var pick in DiscoverRealRules.Take(groups, 2, g))
                offers.Add(pick.Count == 1 ? pick[0] : pick[g.Random.Next(pick.Count)]);
            return offers.Distinct().ToArray();
        }

        // 选中的搁置区实体挪进手牌（手牌满就烧掉，照抽牌的规矩；空选项就什么都不做）。
        private static readonly ISimpleTask AddChosenToHand = new CustomTask((g, c, s, t, stack) =>
        {
            var chosen = stack?.Playables?.LastOrDefault();
            if (chosen == null || chosen.Zone != c.SetasideZone || c.HandZone.IsFull) return;
            Generic.AddHandPhase(c, c.SetasideZone.Remove(chosen));
        });
    }
}
