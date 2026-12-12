using SabberStoneCore.Actions;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 困窘的机械师（GDB_463，dbf 111313）：2 费 2/1 德莱尼。「圣盾。法术迸发：抽一张德莱尼。」
    /// 圣盾是卡表自带的标签；法术迸发走 Actions/SpellburstRules。抽德莱尼用引擎的按条件抽牌
    /// （EffectContext.DrawWhere）：从牌库里随机抽一张德莱尼，牌库里没有德莱尼就不抽、不吃疲劳。
    /// </summary>
    internal static class TroubledMechanic
    {
        [LeagueCard("GDB_463", 111313, Version = "e710e206adaf")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Power = new Power {
                Trigger = SpellburstRules.Trigger(EffectContext.Task(ctx => {
                    ctx.DrawWhere(candidate => candidate.Card.IsRace(Race.DRAENEI));
                    return TaskState.COMPLETE;
                }))
            };
        }
    }
}
