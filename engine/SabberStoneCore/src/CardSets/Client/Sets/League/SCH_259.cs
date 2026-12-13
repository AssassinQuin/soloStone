using System.Linq;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 感知宝珠（SCH_259，dbf 59151）：1 费 0/4 的中立传说武器。卡表文本「在你的回合开始时，检视你牌库顶的卡牌。
    /// 你可以将其置于牌库底，并失去1点耐久度。」
    /// 规则出处（Hearthstone Wiki 的 Sphere of Sapience 页，2026-12-13 下载原页读过）：卡面「At the start of your turn,
    /// look at your top card. You can put it on the bottom and lose 1 Durability.」（18.0.0 加入，之后卡面没有改过；这张卡没有蓝贴）；
    /// 页面备注「At the of start of the turn, the player is shown a Discover scene with two cards. The first is the card to
    /// be drawn normally, while the second is A New Fate.」「To normally draw a card, the player simply chooses the first
    /// card.」「To draw a different card, the player chooses A New Fate. Doing this costs 1 Durability of the weapon, and
    /// the first card is then put on the bottom of the deck.」
    /// 选择在回合开始的阶段，抽牌在它之后（Actions/TurnStartChoiceRules）：答完才抽。页面还有一句「The card that the player
    /// draws from A New Fate is the second card to be drawn normally」，标着要出处；这里照卡面做——牌库顶那张放到牌库底之后，
    /// 这个回合照常抽到的是下一张。
    /// 牌库是空的就没有什么可看的：不出选择，照常进入回合。
    /// </summary>
    internal static class SphereOfSapience
    {
        /// <summary>新的命运（SCH_259t）：0 费法术「另抽一张牌。」，只在感知宝珠的选择里出现。</summary>
        internal const string NewFate = "SCH_259t";

        [LeagueCard("SCH_259", 59151, Version = "f5fbe7450c90")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Power = new Power { Trigger = new Trigger(TriggerType.TURN_START) {
                SingleTask = new SuspendableTask("league/sch-259-look-at-the-top-card/v1", new ISimpleTask[] {
                    // 两个选项：正常要抽的那张牌在前，新的命运在后。
                    new DiscoverThenContinueTask((g, c, s, k) => c.DeckZone.Count == 0
                        ? new Card[0]
                        : new[] { c.DeckZone.TopCard.Card, Cards.FromId(NewFate) }),
                    new CustomTask((g, c, s, t, k) => {
                        var chosen = k.Playables?.LastOrDefault();
                        // 留下这张牌：这个回合照常抽到它，武器不掉耐久。
                        if (chosen == null || chosen.Card.AssetId != Cards.FromId(NewFate).AssetId) return;
                        // 另抽一张：这张放到牌库底，武器失去 1 点耐久；这个回合抽到的是下一张。
                        c.DeckZone.PutOnBottom(c.DeckZone.TopCard);
                        ((Weapon)s).Damage += 1;
                    })
                })
            } };
        }

        // 新的命运（SCH_259t，dbf 62233）：卡表文本「另抽一张牌。」（「Draw a different card.」），0 费法术。
        // 它只是选择里的一个选项，不被打出：选了它之后的事是宝珠的触发做的。
        [LeagueCard("SCH_259t", 62233, Version = "5ac828f63c7a")]
        internal static void ConfigureNewFate(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
        }
    }
}
