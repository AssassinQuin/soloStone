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
    internal static class Griftah
    {
        internal const int DbfId = 108967;

        // 七款护符的真品 id（t 后缀）；伪劣版是去掉结尾 t 的同号。
        internal static readonly string[] Amulets = {
            "VAC_959t01t", "VAC_959t05t", "VAC_959t06t", "VAC_959t07t", "VAC_959t08t", "VAC_959t09t", "VAC_959t10t"
        };

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 2a7228f13221）。
        [LeagueCard("VAC_959", 108967, Version = "2a7228f13221")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            // 卡面说「Discover an amazing Amulet」：现有实体选择按发现记（LeagueChoices.DiscoverPick），答完发
            // 「在你发现一张牌后」（league-discover-event 的扫描核对）。
            LeagueChoices.AnswerBy(card, Resolve);
            LeagueChoices.DiscoverPick(card);
            card.Power = new Power { PowerTask = StateTaskList.Chain(OpenChoice, LeagueChoices.Deliver) };
        }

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

        // 迷情护符（VAC_959t01t，真品）：「直到你的回合结束，夺取一个敌方随从的控制权。」
        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 e084ec1633be）。
        [LeagueCard("VAC_959t01t", 108978, Version = "e084ec1633be")]
        internal static void ConfigureMindControl(Card card)
        {
            card.Implemented = true;
            card.SetPlayRequirements(new Dictionary<PlayReq, int> {
                { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 },
                { PlayReq.REQ_ENEMY_TARGET, 0 }, { PlayReq.REQ_NUM_MINION_SLOTS, 1 } });
            card.Power = new Power {
                PowerTask = ComplexTask.Create(
                    new ControlTask(EntityType.TARGET),
                    new AddEnchantmentTask("VAC_959t01e", EntityType.TARGET))
            };
        }

        // 伪劣迷情护符（VAC_959t01）：夺取的随从本回合攻击力变为 1（虚假情意）。
        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 56dc7610feb9）。
        [LeagueCard("VAC_959t01", 108974, Version = "56dc7610feb9")]
        internal static void ConfigureMindControlPhony(Card card)
        {
            ConfigureMindControl(card);
            card.Power = new Power {
                PowerTask = ComplexTask.Create(
                    new ControlTask(EntityType.TARGET),
                    new AddEnchantmentTask("VAC_959t01e", EntityType.TARGET),
                    new AddEnchantmentTask("VAC_959t01e2", EntityType.TARGET))
            };
        }

        // 情感之力（VAC_959t01e）：回合结束把被夺走的随从交还给对手。
        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 73eca14d4c27）。
        [LeagueCard("VAC_959t01e", 108977, Version = "73eca14d4c27")]
        internal static void ConfigureControlRevert(Card card)
        {
            card.Implemented = true;
            card.Power = new Power {
                Trigger = new Trigger(TriggerType.TURN_END) {
                    SingleTask = new ControlTask(EntityType.TARGET, opposite: true)
                }
            };
        }

        // 虚假情意（VAC_959t01e2）：本回合攻击力变为 1（一回合效果标签在定义里，回合结束自动撤）。
        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 2fd0cad18fe2）。
        [LeagueCard("VAC_959t01e2", 108979, Version = "2fd0cad18fe2")]
        internal static void ConfigureHumility(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { Enchant = new Enchant(Effects.SetAttack(1)) };
        }

        // 追踪护符（VAC_959t05t，真品）：随机获取 3 张传说卡牌。
        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 33c80a133f7f）。
        [LeagueCard("VAC_959t05t", 109035, Version = "33c80a133f7f")]
        internal static void ConfigureLegendaries(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { PowerTask = new CustomTask(GiveLegendaries) };
        }

        // 伪劣追踪护符（VAC_959t05）：获取的 3 张传说变形成为同费用的普通卡牌。
        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 2093f6f94cdf）。
        [LeagueCard("VAC_959t05", 109034, Version = "2093f6f94cdf")]
        internal static void ConfigureLegendariesPhony(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, k) => {
                GiveLegendaries(g, c, s, t, k);
                var pool = Cards.RandomPool(g, PoolDestination.Hand, (IPlayable)s).All;
                foreach (var card2 in c.HandZone.ToArray())
                {
                    if (card2[GameTag.DISPLAYED_CREATOR] != s.Id) continue;
                    var commons = pool.Where(p => p[GameTag.RARITY] == (int)Rarity.COMMON
                        && p.Cost == card2.Card.Cost).ToArray();
                    if (commons.Length == 0) continue;
                    Generic.ChangeEntityBlock(c, card2, commons[g.Random.Next(commons.Length)], true);
                }
            }) };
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

        // 生灵护符（VAC_959t06t，真品）：随机召唤一个 4 费随从并使其获得嘲讽。
        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 e428a7132ae1）。
        [LeagueCard("VAC_959t06t", 109037, Version = "e428a7132ae1")]
        internal static void ConfigureSummons(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, k) => SummonFourCost(g, c, s, t, k)) };
        }

        // 伪劣生灵护符（VAC_959t06）：召唤的那个随从被伪造（VAC_959t06e）钉住，无法攻击。
        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 56d778f2740e）。
        [LeagueCard("VAC_959t06", 109036, Version = "56d778f2740e")]
        internal static void ConfigureSummonsPhony(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, k) => {
                var summoned = SummonFourCost(g, c, s, t, k);
                if (summoned != null)
                    Generic.AddEnchantmentBlock(g, Cards.FromId("VAC_959t06e"), (IPlayable)s, summoned);
            }) };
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

        // 伪造（VAC_959t06e）：无法攻击。
        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 107fc619db6c）。
        [LeagueCard("VAC_959t06e", 115992, Version = "107fc619db6c")]
        internal static void ConfigureForgery(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { Enchant = new Enchant(new Effect(GameTag.CANT_ATTACK, EffectOperator.SET, 1)) };
        }

        // 守卫护符（VAC_959t07t，真品）：造成 $6 点伤害（吃法强），目标任意。
        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 d3e73a38064a）。
        [LeagueCard("VAC_959t07t", 109039, Version = "d3e73a38064a")]
        internal static void ConfigureDamage(Card card)
        {
            card.Implemented = true;
            card.SetPlayRequirements(new Dictionary<PlayReq, int> { { PlayReq.REQ_TARGET_TO_PLAY, 0 } });
            card.Power = new Power { PowerTask = new DamageTask(6, EntityType.TARGET, true) };
        }

        // 伪劣守卫护符（VAC_959t07）：仅可对随从（目标资格收窄）。
        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 549ba28d7057）。
        [LeagueCard("VAC_959t07", 109038, Version = "549ba28d7057")]
        internal static void ConfigureDamagePhony(Card card)
        {
            ConfigureDamage(card);
            card.SetPlayRequirements(new Dictionary<PlayReq, int> {
                { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 } });
        }

        // 能量护符（VAC_959t08t，真品）：为你的英雄恢复 #12 点生命值。
        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 5be0e3e2004c）。
        [LeagueCard("VAC_959t08t", 109041, Version = "5be0e3e2004c")]
        internal static void ConfigureHeal(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { PowerTask = new HealTask(12, EntityType.HERO) };
        }

        // 伪劣能量护符（VAC_959t08）：恢复 12 点之后受到 6 点伤害。
        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 77c894a81f4f）。
        [LeagueCard("VAC_959t08", 109040, Version = "77c894a81f4f")]
        internal static void ConfigureHealPhony(Card card)
        {
            card.Implemented = true;
            card.Power = new Power {
                PowerTask = ComplexTask.Create(
                    new HealTask(12, EntityType.HERO),
                    new DamageTask(6, EntityType.HERO))
            };
        }

        // 灵动护符（VAC_959t09t，真品）：抽三张牌。
        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 b326b56d81e4）。
        [LeagueCard("VAC_959t09t", 109043, Version = "b326b56d81e4")]
        internal static void ConfigureDraw(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { PowerTask = new DrawTask(3) };
        }

        // 伪劣灵动护符（VAC_959t09）：抽三张之后随机弃掉手牌里的两张（抽来的三张里通常在其中）。
        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 63ecbf81aef2）。
        [LeagueCard("VAC_959t09", 109042, Version = "63ecbf81aef2")]
        internal static void ConfigureDrawPhony(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, k) => {
                for (int i = 0; i < 3; i++) Generic.Draw(c);
                var hand = c.HandZone.ToArray();
                for (int i = 0; i < 2 && hand.Length > 0; i++)
                {
                    var pick = hand[g.Random.Next(hand.Length)];
                    hand = hand.Where(p => p != pick).ToArray();
                    Generic.DiscardBlock.Invoke(c, pick);
                }
            }) };
        }

        // 挺进护符（VAC_959t10t，真品）：使你手牌中的所有卡牌的法力值消耗减少（1）点（逐张挂常驻
        // 减费附魔，照恶魔研习的减费附魔 SCH_158e2）。
        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 dc412d7b7c5b）。
        [LeagueCard("VAC_959t10t", 109045, Version = "dc412d7b7c5b")]
        internal static void ConfigureDiscount(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { PowerTask = new CustomTask(ApplyDiscounts(includeSpells: true)) };
        }

        // 伪劣挺进护符（VAC_959t10）：法术牌除外。
        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 3f9bfcbf637e）。
        [LeagueCard("VAC_959t10", 109044, Version = "3f9bfcbf637e")]
        internal static void ConfigureDiscountPhony(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { PowerTask = new CustomTask(ApplyDiscounts(includeSpells: false)) };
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
