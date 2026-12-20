using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Conditions;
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
    /// 心能提取者（REV_332，dbf 78142）：2 费 1/4。「每当一个友方随从受到伤害，随机使你手牌中的一张随从牌获得+1/+1。」
    /// 触发挂在随从自己身上（TAKE_DAMAGE 事件的事件源是挨打的角色）：TriggerSource.FRIENDLY 限定自己一方的
    /// 事件源，Condition 再限定是随从（英雄挨打不算），写法同暗裔毁灭者（EMERALD_DREAM 的 EmberrootDestroyer）。
    /// 结算时从手牌的随从牌里随机挑一张（g.OnRandomHappened 记一笔随机）挂附魔 REV_332e（+1/+1）；
    /// 手里没有随从牌就不做。这张随从自己挨打也算“友方随从”，离场后触发随实体移除。
    /// </summary>
    internal static class AnimaExtractor
    {
        internal const int DbfId = 78142;
        internal const int EnchantDbfId = 79988;
        internal const string EnchantId = "REV_332e";

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 2c23faffffa9）。
        [LeagueCard("REV_332", 78142, Version = "2c23faffffa9")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { Trigger = new Trigger(TriggerType.TAKE_DAMAGE) {
                TriggerSource = TriggerSource.FRIENDLY,
                Condition = new SelfCondition(p => p is Minion),
                SingleTask = Extract
            } };
        }

        // 衍生附魔：+1/+1。
        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 7349acc688d1）。
        [LeagueCard("REV_332e", 79988, Version = "7349acc688d1")]
        internal static void ConfigureEnchant(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { Enchant = new Enchant(Effects.AttackHealth_N(1)) };
        }

        private static readonly ISimpleTask Extract = new CustomTask((g, c, s, t, stack) => {
            var minions = c.HandZone.Where(p => p.Card.Type == CardType.MINION).ToArray();
            if (minions.Length == 0) return;
            var pick = minions[g.Random.Next(minions.Length)];
            g.OnRandomHappened(true);
            Generic.AddEnchantmentBlock(g, Cards.FromId(EnchantId), (IPlayable)s, pick);
        });
    }
}
