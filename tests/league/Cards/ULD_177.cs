using System;
using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;

// 八爪巨怪（ULD_177，引擎文件 Sets/League/ULD_177.cs，登记在 LeagueCards.cs）：8 费 8/8 的中立传说随从，野兽，
// 「亡语：抽八张牌。」
// 一张牌一组断言：有行为、卡表数值、死掉后从牌库顶依次抽 8 张、手牌满了其余的烧掉、冒烟。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class ULD_177Proof
{
    private const string Id = "ULD_177";

    [GroupProof("card-ULD_177")]
    internal static void Run()
    {
        var card = Cards.FromId(Id);
        Check(card.Implemented && card.Power?.DeathrattleTask != null, "Octosari has a behaviour: a Deathrattle");
        Numbers();
        DrawsEightFromTheTop();
        FullHandBurnsTheRest();
        Smoke();
    }

    private static void Numbers()
    {
        var card = Cards.FromId(Id);
        Check(card.Type == CardType.MINION && card.Collectible && card.Cost == 8 && card[GameTag.ATK] == 8 && card[GameTag.HEALTH] == 8
            && card.Class == CardClass.NEUTRAL && card.Rarity == Rarity.LEGENDARY && card[GameTag.DEATHRATTLE] == 1,
            $"Octosari is an 8 mana 8/8 neutral legendary with a Deathrattle: {card.Cost} mana, {card[GameTag.ATK]}/{card[GameTag.HEALTH]}");
    }

    // 牌表不洗牌：MechanicProof.Classics 各两张，MechanicProof.Deck 用小精灵补满 30 张。
    private static Game NewGameWithAClassicsDeck() =>
        MechanicProof.NewGame(MechanicProof.Deck(MechanicProof.Classics.Concat(MechanicProof.Classics).ToArray()),
            Enumerable.Repeat(Cards.FromId(MechanicProof.Wisp), 30));

    // 打出八爪巨怪并让它死掉。
    private static void PlayAndKill(Game game)
    {
        var player = game.Player1;
        MechanicProof.Mana(player, 8);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        var octosari = player.BoardZone[0];
        Check(octosari.Card.Id == Id && octosari.AttackDamage == 8 && octosari.Health == 8, $"Octosari is played as an 8/8: {octosari.AttackDamage}/{octosari.Health}");
        MechanicProof.Damage(game, octosari, 8);
        Check(octosari.Zone == player.GraveyardZone && player.BoardZone.IsEmpty, "Octosari is dead");
    }

    // 手里只有它：死掉后手里是从牌库顶依次抽的 8 张（牌库顶先抽）。
    private static void DrawsEightFromTheTop()
    {
        var game = NewGameWithAClassicsDeck();
        var player = game.Player1;
        MechanicProof.SetHand(player, Id);
        game.DeathProcessingAndAuraUpdate();
        int inDeck = player.DeckZone.Count;
        var expected = player.DeckZone.ToList().AsEnumerable().Reverse().Take(8).Select(c => c.Card.Id).ToArray();
        PlayAndKill(game);
        Check(player.HandZone.Count == 8 && player.HandZone.Select(c => c.Card.Id).SequenceEqual(expected) && player.DeckZone.Count == inDeck - 8,
            "eight cards are drawn from the top of the deck, top first: " + string.Join(", ", player.HandZone.Select(c => c.Card.Id))
            + "; expected " + string.Join(", ", expected));
    }

    // 手里拿着它和九张别的牌：打出去以后手里 9 张，死后抽 8 张，第一张进手（满 10 张），其余 7 张烧掉。
    private static void FullHandBurnsTheRest()
    {
        var game = NewGameWithAClassicsDeck();
        var player = game.Player1;
        MechanicProof.SetHand(player, new[] { Id }.Concat(MechanicProof.Classics.Take(9)).ToArray());
        game.DeathProcessingAndAuraUpdate();
        MechanicProof.Mana(player, 8);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        Check(player.HandZone.Count == 9, $"nine cards are left in hand: {player.HandZone.Count}");
        int inDeck = player.DeckZone.Count, inGrave = player.GraveyardZone.Count;
        MechanicProof.Damage(game, player.BoardZone[0], 8);
        Check(player.HandZone.Count == 10 && player.DeckZone.Count == inDeck - 8 && player.GraveyardZone.Count == inGrave + 1 + 7,
            $"the hand fills to 10 and the other 7 drawn cards are burnt: hand {player.HandZone.Count}, deck {inDeck} -> {player.DeckZone.Count}, "
            + $"graveyard {inGrave} -> {player.GraveyardZone.Count} (Octosari and the 7 burnt)");
    }

    private static void Smoke()
    {
        var run = MechanicProof.Smoke("octosari", new[] { Id }.Concat(MechanicProof.Classics).ToArray());
        Check(run.Played.GetValueOrDefault(Id) > 0, "Octosari was played in the smoke games");
        Console.WriteLine("  Octosari was played " + run.Played.GetValueOrDefault(Id) + " times in the smoke games");
    }

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
