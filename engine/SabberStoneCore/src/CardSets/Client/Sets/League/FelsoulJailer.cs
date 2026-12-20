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
    /// 邪魂狱卒（CS3_003，dbf 103102）：「战吼：使你的对手弃掉一张随从牌。亡语：移回弃掉的牌。」
    /// 战吼从对手的手牌里随机弃一张随从牌（没有就什么也不发生），弃掉那张的实体编号记在监狱长
    /// 身上的私有标签（引擎没有占用的 33100 段）。亡语时那张还是「弃掉时的那张」才移回对手手牌：还在对手的墓地，
    /// 而且没有上过场——它已经被复活、抽回、打出去过或换过实体时，无从谈起，什么也不做；一张牌只移回一次，
    /// 移回之后忘掉；对手手牌满了也放不进去（留在墓地）。
    /// </summary>
    internal static class FelsoulJailer
    {
        internal const int DbfId = 103102;

        /// <summary>私有标签：被弃掉的随从牌实体编号。</summary>
        private const GameTag DiscardedId = (GameTag)33100;

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 e07d52b39384）。
        [LeagueCard("CS3_003", 103102, Version = "e07d52b39384")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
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
                    // 上过场的实体带着伤：恩佐斯的操纵让活着的狱卒先触发一次亡语，牌回了手，对手把它打出去、它死了，
                    // 又躺回墓地；再移回的就是一具尸体，打出来是负血留在场上（2026-12-13 夜重打的 39,060 局里 1 局）。
                    bool untouched = discarded.Zone == c.Opponent.GraveyardZone && discarded.OrderOfPlay == 0;
                    if (!untouched) return;
                    c.Opponent.GraveyardZone.Remove(discarded);
                    Generic.AddHandPhase(c.Opponent, discarded);
                    s[DiscardedId] = 0;
                }) };
        }
    }
}
