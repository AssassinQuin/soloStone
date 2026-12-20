using System.Linq;
using SabberStoneCore.Actions;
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
    /// 饥饿食客哈姆（VAC_340）：「德鲁伊游客 嘲讽。在你的回合结束时，吃掉敌方牌库中的一个随从以获得+2/+2。」
    /// 回合结束的触发（只在自己的回合结束时）从对方牌库的随从里随机挑一张，让它离开牌库，
    /// 再给自己挂附魔 VAC_340e（+2/+2）。对方牌库里没有随从时什么都不做，也不获得增益。
    /// 「游客」是组牌规则（牌表里可以带德鲁伊的度假卡），对局里没有行为，引擎也不检查牌表。
    /// 「吃掉」写成销毁（Generic.DestroyCardBlock：离开牌库进墓地，它自己“被销毁时”的效果当场结算，
    /// 比如炉底燃料抽 2）。卡牌维基只把它归在“从牌库里移走”一类，没有说明被吃的牌进不进墓地、算不算被销毁；
    /// 这里用引擎里“不在战场上的卡被别的效果销毁”的同一个块，是假设。
    /// </summary>
    internal static class HammTheHungry
    {
        internal const int DbfId = 107770;
        internal const int EnchantDbfId = 109193;
        internal const string EnchantId = "VAC_340e";

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 b7d190bfb763）。
        [LeagueCard("VAC_340", 107770, Version = "b7d190bfb763")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { Trigger = new Trigger(TriggerType.TURN_END) {
                TriggerSource = TriggerSource.ALL,
                SingleTask = Eat
            } };
        }

        // 衍生附魔：+2/+2。
        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 95bd1bf5e2df）。
        [LeagueCard("VAC_340e", 109193, Version = "95bd1bf5e2df")]
        internal static void ConfigureEnchant(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { Enchant = new Enchant(Effects.AttackHealth_N(2)) };
        }

        private static readonly ISimpleTask Eat = new CustomTask((g, c, s, t, stack) => {
            // 哈姆已经不在场上（被移回手、被变形）时不再吃东西。
            if (!(s is Minion ham) || ham.Zone != c.BoardZone) return;
            var meals = c.Opponent.DeckZone.Where(p => p is Minion).ToArray();
            if (meals.Length == 0) return;
            var meal = meals[g.Random.Next(meals.Length)];
            g.OnRandomHappened(true);
            Generic.DestroyCardBlock(c.Opponent, meal);
            Generic.AddEnchantmentBlock(g, Cards.FromId(EnchantId), ham, ham);
        });
    }
}
