using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 食物大战（VAC_533，dbf 106390）：3 费的战士法术，卡表文本「为你的对手召唤一份0/4的主菜。当它死亡时，从你的牌库中召唤一个随从。」
    /// 规则出处（Hearthstone Wiki 的 Food Fight 页，2026-12-18 下载原页读过）：卡面「Summon a 0/4 Entrée for your opponent.
    /// When it dies, summon a minion from your deck.」（第二句是主菜自己卡面的亡语，见下面主菜）；补丁记录读到最后一条是
    /// Patch 35.0.0（2026-03-10）费用降回 3（32.0.3 曾升到 4），按这一版建。页面没有备注一节。
    /// 主菜直接进对手的战场；对手场满时整段不发生（照传唤出庭 MAW_027 的写法：先看 IsFull，再 Entity.FromCard + SummonBlock）。
    /// 主菜的亡语唤的是「它的对手」（就是施法者）牌库里的随从：施法者的战场满时、或牌库里没有随从牌时，什么都不发生、
    /// 牌留在牌库里（照引擎对手召唤的惯例）。
    /// </summary>
    internal static class FoodFight
    {
        internal const int DbfId = 106390;
        internal const string TokenId = "VAC_533t";

        [LeagueCard("VAC_533", DbfId, Version = "5ca5a1b90937")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, stack) => {
                var opponent = c.Opponent;
                if (opponent == null || opponent.BoardZone.IsFull) return;
                var entree = (Minion)Entity.FromCard(opponent, Cards.FromId(TokenId));
                Generic.SummonBlock(g, entree, -1, s);
            }) };
        }

        // 主菜（VAC_533t，dbf 106391）：0/4 的战士随从衍生物；「Deathrattle: Your opponent summons a minion from their
        // deck.」（Hearthstone Wiki 的 Entrée 页，2026-12-18 下载原页读过；页面把它标成 Random）。
        // 从施法者的牌库随机挑一张随从牌，出牌库、进场（照 SummonTask 的路：先 Remove 再 SummonBlock）。
        [LeagueCard("VAC_533t", 106391, Version = "341610d9c7bc")]
        internal static void ConfigureEntree(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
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
