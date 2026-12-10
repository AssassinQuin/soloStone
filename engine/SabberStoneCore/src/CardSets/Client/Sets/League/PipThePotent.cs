using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model.Entities;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 皮普，强力水霸（WW_394）：「战吼：复制你手牌中法力值消耗为（1）的牌。」
    /// 手牌里每一张当前费用是 1 的牌，各复制一张放到手牌（Generic.Copy，照破碎映像进手牌的写法；
    /// 手牌满时放不下的照抽牌的规矩烧掉）。复制按手牌从左到右的顺序逐张放。
    /// </summary>
    internal static class PipThePotent
    {
        internal const int DbfId = 102052;

        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, stack) =>
            {
                foreach (var playable in c.HandZone.Where(p => p.Cost == 1 && p != s).ToArray())
                    if (!c.HandZone.IsFull)
                        Generic.Copy(c, (IPlayable)s, playable, Zone.HAND);
            }) };
        }
    }
}
