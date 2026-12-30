// 领舞（ETC_328，引擎文件 Sets/League/ETC_328.cs）的逐卡证明：卡表数值、卡面文本、
// 每条能力一组断言（场景断结果，不做冒烟替代）、末尾一行冒烟局。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

internal static class LeadDancerProof
{
    private const string Id = "ETC_328";

    [GroupProof("card-ETC_328")]
    internal static void Run()
    {
        MechanicProof.Registered(Id);
        Numbers();
        DeathrattleSummonsSmallerMinionFromDeck();
        NoCandidateAtOrAboveAttackStaysEmpty();
        Smoke();
    }

    // 卡表行（facts/league/wild.json）的真实数值——生成器预填，不许手抄。
    private static void Numbers()
    {
        var card = Cards.FromId(Id);
        Check(card.Type == CardType.MINION && card.Cost == 6 && card[GameTag.ATK] == 4 && card[GameTag.HEALTH] == 2
            && card.Class == CardClass.PALADIN && card.Rarity == Rarity.RARE,
            $"Lead Dancer is a 6 mana {card[GameTag.ATK]}/{card[GameTag.HEALTH]} paladin rare: {card.Cost} mana, {card[GameTag.ATK]}/{card[GameTag.HEALTH]}");
        string text = System.Text.RegularExpressions.Regex.Replace(
            card.Text.Replace("[x]", "").Replace("<b>", "").Replace("</b>", "").Replace("\n", " "), @"\s+", " ");
        Check(text.Contains("Deathrattle: Summon a minion from your deck with less Attack"), $"its text: {text}");
    }

    // 牌库里除一只 7/7 巨人外全是 1/1 小精灵：死了从牌库拉一只小的上场，牌库少一张。
    private static void DeathrattleSummonsSmallerMinionFromDeck()
    {
        var game = MechanicProof.NewGame(MechanicProof.Deck(MechanicProof.Golem), MechanicProof.Deck());
        var player = game.Player1;
        LeagueCardsProof.Summon(player, Id);
        var dancer = player.BoardZone.Single(m => m.Card.Id == Id);
        int deckBefore = player.DeckZone.Count;
        MechanicProof.Damage(game, dancer, 2);
        Check(player.BoardZone.Count == 1 && player.BoardZone[0].Card.Id == MechanicProof.Wisp
            && player.DeckZone.Count == deckBefore - 1,
            $"death summoned a deck Wisp (attack 1 < 4): {Board(player)}, deck {deckBefore} -> {player.DeckZone.Count}");
    }

    // 牌库里全是攻击力不小于它的随从（4 攻雪人对 4 攻领舞）：死了不上场，牌库不动。
    private static void NoCandidateAtOrAboveAttackStaysEmpty()
    {
        var game = MechanicProof.NewGame(
            Enumerable.Repeat(Cards.FromId("CS2_182"), 30).ToList(),
            Enumerable.Repeat(Cards.FromId(MechanicProof.Wisp), 30).ToList());
        var player = game.Player1;
        LeagueCardsProof.Summon(player, Id);
        var dancer = player.BoardZone.Single(m => m.Card.Id == Id);
        int deckBefore = player.DeckZone.Count;
        MechanicProof.Damage(game, dancer, 2);
        Check(player.BoardZone.Count == 0 && player.DeckZone.Count == deckBefore,
            $"no smaller minion in the deck, nothing summoned: {Board(player)}, deck stays {player.DeckZone.Count}");
    }

    private static void Smoke()
    {
        var run = MechanicProof.Smoke("lead-dancer", new[] { Id }.Concat(MechanicProof.Classics).ToArray());
        Check(run.Played.GetValueOrDefault(Id) > 0, "the greedy mirror played Lead Dancer");
    }

    private static string Board(Controller player) => string.Join(", ", player.BoardZone.Select(m => m.Card.Id));

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
