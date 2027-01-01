using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 诚信商家格里伏塔（VAC_959）：「战吼：发现一款神奇的护符，赠予双方玩家。（敌人的护符为
    /// 伪劣版本！）」七款护符都是 1 费法术，卡表里一对两号：真品是 t 后缀（VAC_959t01t 等，
    /// 牌面没有机关），伪劣版是去掉 t 的那号（VAC_959t01 等，牌面带斜体机关——卡表给伪劣情意
    /// t01e2、伪造 t06e 这两张附魔记的正是斜体那号的效果）。发现照液压压裂的写法（挂起选择 +
    /// LeagueChoices 回答回调），答完真品进我的手牌，伪劣版进对手的手牌，手牌满了那张就没了。
    /// 每款护符的行为一节一节排在下面；随机卡牌走引擎的离线池（Cards.RandomPool）。
    /// </summary>
    internal static partial class Griftah
    {
        internal const int DbfId = 108967;

        // 七款护符的真品 id（t 后缀）；伪劣版是去掉结尾 t 的同号。
        internal static readonly string[] Amulets = {
            "VAC_959t01t", "VAC_959t05t", "VAC_959t06t", "VAC_959t07t", "VAC_959t08t", "VAC_959t09t", "VAC_959t10t"
        };

        // 开发现：七款护符的真品卡作为候选实体（临时放进挂起区，答完留在那里）。
        private static readonly ISimpleTask OpenChoice = new CustomTask((g, c, s, t, k) => {
            var offers = Amulets.Select(id => Entity.FromCard(c, Cards.FromId(id), new EntityData(), c.SetasideZone))
                .ToList();
            LeagueChoices.PickExisting(new EffectContext(g, c.Id, s.Id, t?.Id, k), offers, Resolve);
        });

        // 回答：真品（t 后缀）进我的手牌，伪劣版（去掉 t 的同号）进对手的手牌。
        private static void Resolve(IPlayable chosen)
        {
            var controller = chosen.Controller;
            string realId = chosen.Card.Id;
            string phonyId = realId.EndsWith("t") ? realId[..^1] : realId;
            if (!controller.HandZone.IsFull)
                Generic.AddHandPhase(controller, Entity.FromCard(controller, Cards.FromId(realId)));
            var opponent = controller.Opponent;
            if (opponent != null && !opponent.HandZone.IsFull)
                Generic.AddHandPhase(opponent, Entity.FromCard(opponent, Cards.FromId(phonyId)));
        }

        // 三张随机传说进手牌（手牌满了那几张就没了）；带创建者记号，给伪劣版的变形认牌用。
        private static void GiveLegendaries(Game game, Controller controller, IEntity source,
            IPlayable target, TaskStack stack)
        {
            var legendaries = Cards.RandomPool(game, PoolDestination.Hand, (IPlayable)source)
                .All.Where(p => p[GameTag.RARITY] == (int)Rarity.LEGENDARY).ToArray();
            for (int i = 0; i < 3 && !controller.HandZone.IsFull && legendaries.Length > 0; i++)
                Generic.AddHandPhase(controller, Entity.FromCard(controller,
                    legendaries[game.Random.Next(legendaries.Length)],
                    new EntityData { [GameTag.DISPLAYED_CREATOR] = source.Id }));
        }

        // 召唤 4 费随从：随机卡造实体、盖嘲讽、经引擎入场；返回召唤的随从给伪劣版用。
        private static Minion SummonFourCost(Game game, Controller controller, IEntity source,
            IPlayable target, TaskStack stack)
        {
            if (controller.BoardZone.IsFull) return null;
            var cards = Cards.RandomPool(game, PoolDestination.Summon, source as IPlayable).MinionsOfCost(4);
            if (cards == null || cards.Count == 0) return null;
            var minion = Entity.FromCard(controller, cards[game.Random.Next(cards.Count)],
                new EntityData { [GameTag.ZONE] = (int)Zone.PLAY, [GameTag.DISPLAYED_CREATOR] = source.Id }) as Minion;
            if (minion == null) return null;
            minion[GameTag.TAUNT] = 1;
            Generic.SummonBlock(game, minion, -1, source);
            return minion;
        }

        private static Action<Game, Controller, IEntity, IPlayable, TaskStack> ApplyDiscounts(bool includeSpells) =>
            (game, controller, source, target, stack) => {
                var enchant = Cards.FromId("SCH_158e2");
                foreach (var card in controller.HandZone.ToArray())
                {
                    if (!includeSpells && card.Card.Type == CardType.SPELL) continue;
                    Generic.AddEnchantmentBlock(game, enchant, (IPlayable)source, card);
                }
            };
    }
}
