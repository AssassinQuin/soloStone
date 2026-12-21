using SabberStoneCore.Enchants;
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
    /// 精魂商贩（WORK_015，dbf 110768）：6 费 6/6 的恶魔猎手普通恶魔随从，卡表文本「突袭。亡语：随机使你手牌中的一张随从牌的法力值消耗减少（6）点。」
    /// 突袭来自定义标签；亡语从控制者手牌里的随从牌随机挑一张（g.Random，多于一张时记一笔随机），挂上 WORK_015e（减 6 费）。
    /// </summary>
    internal static class SpiritPeddler
    {
        internal const int DbfId = 110768;

        [LeagueCard("WORK_015", DbfId, Version = "417f3c708546")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { DeathrattleTask = new CustomTask((g, c, s, t, k) => {
                var minions = c.HandZone.Where(p => p.Card.Type == CardType.MINION).ToArray();
                if (minions.Length == 0) return;
                if (minions.Length > 1) g.OnRandomHappened(true);
                var pick = minions[g.Random.Next(minions.Length)];
                Generic.AddEnchantmentBlock(g, Cards.FromId("WORK_015e"), (IPlayable)s, pick);
            }) };
        }
    }
}
