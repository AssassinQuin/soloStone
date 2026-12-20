using System;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 罪孽交响曲（ETC_085，dbf 91001）：「发现并演奏一段乐章。将其他六段乐章洗入你的牌库。」
    /// 七段乐章是固定的七张衍生（ETC_085t..t8，卡表里没有 t5）：发现走挂起选择（对局外用
    /// Game.GetPendingDecisions / TryAnswer 回答；被别的效果间接施放时引擎自己随机选完），
    /// 选中的一段立刻施放（不在手里停留，费用不用付），其余六段各洗一张新实体进牌库。
    /// </summary>
    internal static class SymphonyOfSins
    {
        internal const int DbfId = 91001;

        /// <summary>方向选择的挂起配方键，模块名带版本。</summary>
        private const string RecipeKey = "league/etc-085-symphony/v1";

        /// <summary>七段乐章，按发现给的顺序。</summary>
        private static readonly string[] Movements = {
            "ETC_085t", "ETC_085t2", "ETC_085t3", "ETC_085t4", "ETC_085t6", "ETC_085t7", "ETC_085t8" };

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 4dae0ccc45d9）。
        [LeagueCard("ETC_085", 91001, Version = "4dae0ccc45d9")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { PowerTask = new DecisionSpellTask(RecipeKey,
                // 卡面说「发现」：按发现记挪到 DiscoverThenContinueTask 的准备步骤里（league-discover-event 的
                // 扫描靠 OfferPreparations 表核对，图里看不见 Offers 自己做的标记）。
                new DiscoverThenContinueTask(Offers, DiscoverRealRules.PrepareDiscover), PlayChosen) };
        }

        private static Card[] Offers(Game game, Controller controller, IEntity source, TaskStack stack)
        {
            using var scope = game.Facts.ChoiceOffers();
            Generic.CreateChoiceCards(controller, source, null, ChoiceType.GENERAL, ChoiceAction.STACK,
                Movements.Select(Cards.FromId).ToArray(), null);
            return Array.Empty<Card>();
        }

        // 选中的一段立刻施放；其余六段洗进牌库（新实体， DISPLAYED_CREATOR 指向本牌）。
        private static readonly ISimpleTask PlayChosen = new CustomTask((g, c, s, t, k) =>
        {
            var chosen = k.Playables.LastOrDefault();
            if (chosen == null) return;
            foreach (string id in Movements.Where(id => id != chosen.Card.Id))
                c.DeckZone.AddGenerated(Cards.FromId(id), s, shuffle: true);
            new EffectContext(g, c.Id, s.Id, stack: k).CastSpell(chosen.Id, HistoryCastKind.Effect);
        });
    }

    /// <summary> Movement of Envy（ETC_085t）：移除对手牌库顶的 6 张牌（剩几张毁几张）。</summary>
    internal static class MovementOfEnvy
    {
        internal const int DbfId = 91963;

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 23a6a1de120a）。
        [LeagueCard("ETC_085t", 91963, Version = "23a6a1de120a")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, k) =>
                LeagueDeckTop.DestroyTopOfDeck(c.Opponent, 6)) };
        }
    }

    /// <summary>
    /// Movement of Pride（ETC_085t2）：「抽你法力值消耗最高的随从牌。使其法力值消耗减少（6）点。」
    /// 并列最高时随机抽一张；抽上来后把罪孽交响（ETC_085e，减费附魔）挂到那张手上牌上。
    /// </summary>
    internal static class MovementOfPride
    {
        internal const int DbfId = 91964;

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 7604cc0ddf22）。
        [LeagueCard("ETC_085t2", 91964, Version = "7604cc0ddf22")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, k) =>
            {
                var minions = c.DeckZone.Where(p => p.Card.Type == CardType.MINION).ToArray();
                if (minions.Length == 0) return;
                int highest = minions.Max(p => p.Card.Cost);
                var tied = minions.Where(p => p.Card.Cost == highest).ToArray();
                var drawn = Generic.Draw(c, tied[g.Random.Next(tied.Length)]);
                new EffectContext(g, c.Id, s.Id).GiveBuff(drawn.Id, "ETC_085e");
            }) };
        }
    }

    /// <summary> Movement of Wrath（ETC_085t3）：对所有角色造成 $6 点伤害（吃法强）。</summary>
    internal static class MovementOfWrath
    {
        internal const int DbfId = 91965;

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 5c93ebbe2278）。
        [LeagueCard("ETC_085t3", 91965, Version = "5c93ebbe2278")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { PowerTask = new DamageTask(6, EntityType.ALL, true) };
        }
    }

    /// <summary>
    /// Movement of Gluttony（ETC_085t4）：「使你手牌、牌库和战场中的一个随机随从获得 +6/+6。」
    /// 三个区里可出现的随从一起挑（战场只数可互动的随从）；是手牌/牌库里的牌也照样挂附魔，
    /// 进场时攻血随附魔一起生效。
    /// </summary>
    internal static class MovementOfGluttony
    {
        internal const int DbfId = 94743;

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 5454c348f87d）。
        [LeagueCard("ETC_085t4", 94743, Version = "5454c348f87d")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, k) =>
            {
                var minions = c.HandZone.Where(p => p.Card.Type == CardType.MINION)
                    .Concat(c.DeckZone.Where(p => p.Card.Type == CardType.MINION))
                    .Concat(c.BoardZone.Interactable).ToArray();
                if (minions.Length == 0) return;
                new EffectContext(g, c.Id, s.Id).GiveBuff(minions[g.Random.Next(minions.Length)].Id, "ETC_085e2");
            }) };
        }
    }

    /// <summary> Movement of Desire（ETC_085t6）：吸血（卡表标签）。对敌方英雄造成 $6 点伤害（吃法强）。</summary>
    internal static class MovementOfDesire
    {
        internal const int DbfId = 92042;

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 ca98431ceea2）。
        [LeagueCard("ETC_085t6", 92042, Version = "ca98431ceea2")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { PowerTask = new DamageTask(6, EntityType.OP_HERO, true) };
        }
    }

    /// <summary> Movement of Greed（ETC_085t7）：抽六张牌（手牌满了就烧掉）。</summary>
    internal static class MovementOfGreed
    {
        internal const int DbfId = 94744;

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 226c36ee67f1）。
        [LeagueCard("ETC_085t7", 94744, Version = "226c36ee67f1")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { PowerTask = new DrawTask(6) };
        }
    }

    /// <summary> Movement of Sloth（ETC_085t8）：召唤一只 6/6 恶魔，具有嘲讽和复生（ETC_t8t，卡表标签）。</summary>
    internal static class MovementOfSloth
    {
        internal const int DbfId = 94745;

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 5b63f626d220）。
        [LeagueCard("ETC_085t8", 94745, Version = "5b63f626d220")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { PowerTask = new SummonTask("ETC_t8t") };
        }
    }

    /// <summary> Sinphonic（ETC_085e）：法力值消耗减少（6）点（Movement of Pride 的减费附魔）。</summary>
    internal static class SinphonicEnchant
    {
        internal const int DbfId = 91002;

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 5680a059be09）。
        [LeagueCard("ETC_085e", 91002, Version = "5680a059be09")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { Enchant = new Enchant(Effects.ReduceCost(6)) };
        }
    }

    /// <summary> Endless Appetite（ETC_085e2）：+6/+6（Movement of Gluttony 的增益附魔）。</summary>
    internal static class EndlessAppetiteEnchant
    {
        internal const int DbfId = 94382;

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 8c6011359e2d）。
        [LeagueCard("ETC_085e2", 94382, Version = "8c6011359e2d")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { Enchant = new Enchant(Effects.AttackHealth_N(6)) };
        }
    }

    /// <summary> Bored Doomlord（ETC_t8t）：6/6 恶魔，嘲讽、复生（卡表标签），没有行为。</summary>
    internal static class BoredDoomlord
    {
        internal const int DbfId = 94746;

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 c68351c31d51）。
        [LeagueCard("ETC_t8t", 94746, Version = "c68351c31d51")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
        }
    }
}
