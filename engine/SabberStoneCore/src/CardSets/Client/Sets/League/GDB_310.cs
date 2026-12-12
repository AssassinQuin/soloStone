using SabberStoneCore.Actions;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 虚灵神谕者（GDB_310，dbf 111972）：3 费 2/3。「法术伤害 +1。法术迸发：抽两张法术牌。」
    /// 法术伤害是它自带的附魔；法术迸发走 Actions/SpellburstRules。抽法术牌用引擎的按条件抽牌
    /// （EffectContext.DrawWhere）：抽两次，每次从牌库里随机抽一张法术牌，牌库里法术牌不够就抽到几张是几张，没有就不抽、不吃疲劳。
    /// </summary>
    internal static class EtherealOracle
    {
        private static ISimpleTask DrawTwoSpells() => EffectContext.Task(ctx => {
            ctx.DrawWhere(card => card.Card.Type == CardType.SPELL);
            ctx.DrawWhere(card => card.Card.Type == CardType.SPELL);
            return TaskState.COMPLETE;
        });

        [LeagueCard("GDB_310", 111972, Version = "87421eb1d263")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            // 法术伤害的写法同大法师卡雷格和星辰平衡（Sets/CATACLYSM、EMERALD_DREAM）：随从自带的附魔。
            card.Power = new Power {
                Enchant = new Enchant(new Effect(GameTag.SPELLPOWER, EffectOperator.ADD, 1)),
                Trigger = SpellburstRules.Trigger(DrawTwoSpells())
            };
        }
    }
}
