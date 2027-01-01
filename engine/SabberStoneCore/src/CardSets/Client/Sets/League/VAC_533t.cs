using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    internal static partial class FoodFight
    {

        // 主菜（VAC_533t，dbf 106391）：0/4 的战士随从衍生物；「Deathrattle: Your opponent summons a minion from their
        // deck.」（Hearthstone Wiki 的 Entrée 页，2026-12-18 下载原页读过；页面把它标成 Random）。
        // 从施法者的牌库随机挑一张随从牌，出牌库、进场（照 SummonTask 的路：先 Remove 再 SummonBlock）。
        [LeagueCard("VAC_533t", 106391, Version = "c1124e3b6bec")]
        internal static void ConfigureEntree(Card card)
        {
            card.Implemented = true;
            card.Power = new Power {
                DeathrattleTask = new CustomTask((g, c, s, t, stack) => {
                    var caster = c.Opponent;
                    if (caster == null || caster.BoardZone.IsFull) return;
                    var minions = caster.DeckZone.Where(p => p.Card.Type == CardType.MINION).ToArray();
                    if (minions.Length == 0) return;
                    var pick = minions[g.Random.Next(minions.Length)];
                    g.OnRandomHappened(true);
                    pick.Zone.Remove(pick);
                    Generic.SummonBlock(g, (Minion)pick, -1, s);
                })
            };
        }
    }
}
