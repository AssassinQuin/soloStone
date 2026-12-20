using SabberStoneCore.Enchants;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 星云（GDB_479）：「发现并召唤两个法力值消耗为（8）的随从，并使其具有嘲讽和扰魔。」
    /// 近似：两次发现合成一次（选中的那只召唤两只）。引擎的挂起选择在一次回答的收尾里开
    /// 不出第二个选择（试过两次：DecisionSpellTask 的续跑里和 LeagueChoices 的回答回调里，
    /// 第二个选择都挂不到 controller.Choice 上），这里用只挂一次的 LeagueChoices 路
    /// （解读手相的做法）：选项是按卡表现造的展示实体（8 费可收集、有行为的随从，均匀取三个），
    /// 选中的从搁置区移出来，带嘲讽和扰魔召唤，再召唤一只同样的复制。场满就少召唤。
    /// 差别记入报告：真实卡两次发现可以选两只不同的随从。
    /// </summary>
    internal static class Nebula
    {
        internal const int DbfId = 114348;

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 09de82c23be2）。
        [LeagueCard("GDB_479", 114348, Version = "09de82c23be2")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            // 卡面说「发现并召唤」（近似：两次发现合成一次，见类的注释）：这一次选择按发现记
            // （LeagueChoices.DiscoverPick），答完发「在你发现一张牌后」（league-discover-event 的扫描核对）。
            LeagueChoices.AnswerBy(card, Resolve);
            LeagueChoices.DiscoverPick(card);
            card.Power = new Power { PowerTask = StateTaskList.Chain(OpenFirst, LeagueChoices.Deliver) };
        }

        // 8 费随从的展示实体：卡表里可收集、有行为、费用 8 的随从，均匀取三个。
        private static List<IPlayable> DisplayOffers(Game g, Controller c)
        {
            var pool = Cards.All.Where(p => p.Type == CardType.MINION && p.Cost == 8 && p.Collectible && p.Implemented)
                .ToList();
            var offers = new List<IPlayable>(3);
            while (offers.Count < 3 && pool.Count > 0)
            {
                int pick = g.Random.Next(pool.Count);
                offers.Add(Entity.FromCard(c, pool[pick], new EntityData { [GameTag.ZONE] = (int)Zone.SETASIDE }, c.SetasideZone));
                pool.RemoveAt(pick);
            }
            return offers;
        }

        private static readonly ISimpleTask OpenFirst = new CustomTask((g, c, s, t, k) =>
        {
            var ctx = new EffectContext(g, c.Id, s.Id, t?.Id, k);
            LeagueChoices.PickExisting(ctx, DisplayOffers(g, c), Resolve);
        });

        // 选中的展示实体从搁置区移出来召唤（带嘲讽和扰魔），再召唤一只同样的复制；
        // 场满就按 NzothDreamsEnd 同款把多出来的移出对局。
        private static void Resolve(IPlayable chosen)
        {
            var controller = chosen.Controller;
            var game = controller.Game;
            if (chosen.Zone == controller.SetasideZone) controller.SetasideZone.Remove(chosen);
            GiveTauntAndElusive(chosen);
            if (!controller.BoardZone.IsFull)
            {
                Generic.SummonBlock(game, (Minion)chosen, -1, chosen);
                if (!controller.BoardZone.IsFull)
                {
                    var copy = Entity.FromCard(controller, chosen.Card);
                    GiveTauntAndElusive(copy);
                    Generic.SummonBlock(game, (Minion)copy, -1, chosen);
                }
            }
            else chosen[GameTag.ZONE] = (int)Zone.REMOVEDFROMGAME;
        }

        private static void GiveTauntAndElusive(IPlayable minion)
        {
            minion[GameTag.TAUNT] = 1;
            minion[GameTag.CANT_BE_TARGETED_BY_SPELLS] = 1;
            minion[GameTag.CANT_BE_TARGETED_BY_HERO_POWERS] = 1;
        }
    }
}
