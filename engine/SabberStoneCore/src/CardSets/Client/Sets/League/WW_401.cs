// 枪手库尔特鲁斯（WW_401）通过手牌伤害规则逐枪结算。
using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using System.Linq;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>开局牌表没有重复时，每枪从仍在敌方手牌中的随从重新抽取目标。</summary>
    internal static class GunslingerKurtrus
    {
        internal const int DbfId = 98652;

        [LeagueCard("WW_401", 98652, Version = "e500fc6be717")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, k) => {
                if (!DeckbuildingRules.StartedWithNoDuplicates(c)) return;
                for (int shot = 0; shot < 6; shot++)
                {
                    Minion[] hand = c.Opponent.HandZone.OfType<Minion>().ToArray();
                    if (hand.Length == 0) break;                  // 枪杀的随从当场消灭，不在手里了
                    Minion victim = hand[g.Random.Next(hand.Length)];
                    HandDamageRules.Hit(victim, 2);
                }
            }) };
        }

    }
}
