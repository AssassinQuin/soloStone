using SabberStoneCore.Enchants;
using System;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 灵魂监狱长（CS3_003，dbf 103102）：「战吼：使你的对手弃掉一张随从牌。亡语：移回弃掉的牌。」
    /// 战吼从对手的手牌里随机弃一张随从牌（没有就什么也不发生），弃掉那张的实体编号记在监狱长
    /// 身上的私有标签（引擎没有占用的 33100 段）。亡语时那张还在对手墓地才移回对手手牌——
    /// 它已经被复活、抽回或换过实体时，无从谈起，什么也不做；对手手牌满了也放不进去（留在墓地）。
    /// </summary>
    internal static class FelsoulJailer
    {
        internal const int DbfId = 103102;

        /// <summary>私有标签：被弃掉的随从牌实体编号。</summary>
        private const GameTag DiscardedId = (GameTag)33100;

        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Power = new Power {
                PowerTask = new CustomTask((g, c, s, t, k) => {
                    var minions = c.Opponent.HandZone.Where(p => p.Card.Type == CardType.MINION).ToArray();
                    if (minions.Length == 0) return;
                    var discarded = minions[g.Random.Next(minions.Length)];
                    s[DiscardedId] = discarded.Id;
                    Generic.DiscardBlock(c.Opponent, discarded);
                }),
                DeathrattleTask = new CustomTask((g, c, s, t, k) => {
                    int id = s[DiscardedId];
                    if (id <= 0 || !(g.IdEntityDic[id] is IPlayable discarded)) return;
                    if (discarded.Zone != c.Opponent.GraveyardZone) return;
                    c.Opponent.GraveyardZone.Remove(discarded);
                    Generic.AddHandPhase(c.Opponent, discarded);
                }) };
        }
    }
}
