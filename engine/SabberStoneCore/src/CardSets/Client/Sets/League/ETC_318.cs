using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Enchants;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 布吉舞乐（ETC_318，dbf 90689）：3 费圣骑士法术。「从你的牌库中召唤两个1费随从。压轴：再召唤一个。」
    /// 压轴（Finale）走 Actions/KeywordRules。从牌库里各随机挑一张 1 费随从召唤上场，照奔雷骏马（Thunderbringer）的写法；
    /// 场面满了就停，牌库里没有 1 费随从就空跑。
    /// </summary>
    internal static class BoogieDown
    {
        [LeagueCard("ETC_318", 90689, Version = "0f9154df3d09")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, k) => {
                int count = KeywordRules.Finale(c) ? 3 : 2;
                for (int i = 0; i < count; i++) SummonOneCost(g, c, (IPlayable)s);
            }) };
        }

        private static void SummonOneCost(Game g, Controller c, IPlayable source)
        {
            if (c.BoardZone.IsFull) return;
            var pool = c.DeckZone.Where(p => p is Minion && p.Cost == 1).ToArray();
            if (pool.Length == 0) return;
            var minion = (Minion)pool[g.Random.Next(pool.Length)];
            if (pool.Length > 1) g.OnRandomHappened(true);
            c.DeckZone.Remove(minion);
            Generic.SummonBlock(g, minion, -1, source);
        }
    }
}
