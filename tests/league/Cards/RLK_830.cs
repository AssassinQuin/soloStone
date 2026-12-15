using System;
using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;

// 血肉巨兽（RLK_830，引擎文件 Sets/League/RLK_830.cs）：9 费 4/8 的中立稀有亡灵随从，嘲讽，
// 「亡语：抽取另一张亡灵牌并召唤一个它的复制。」断言：卡表数值、抽到亡灵并召唤它的复制（落在它死的位置）、
// 牌库没有亡灵就不抽不召唤、冒烟。牌库里的亡灵用本批的感染食尸鬼 RLK_653。
internal static class RLK_830Proof
{
    private const string Id = "RLK_830";
    private const string Ghoul = "RLK_653";

    private static readonly string[] Fillers = { MechanicProof.Ogre, MechanicProof.Wisp, MechanicProof.Boar, MechanicProof.Raptor, MechanicProof.Taunt, MechanicProof.Golem };

    [GroupProof("card-RLK_830")]
    internal static void Run()
    {
        MechanicProof.Registered(Id, Ghoul);
        Numbers();
        DrawsAndSumsACopy();
        NoUndeadNothingHappens();
        FullBoard();
        Smoke();
    }

    private static void Numbers()
    {
        var card = Cards.FromId(Id);
        Check(card.Type == CardType.MINION && card.Collectible && card.Cost == 9 && card[GameTag.ATK] == 4 && card[GameTag.HEALTH] == 8
            && card.Class == CardClass.NEUTRAL && card.Rarity == Rarity.RARE && card[GameTag.DEATHRATTLE] == 1
            && card[GameTag.TAUNT] == 1 && card.IsRace(Race.UNDEAD),
            $"Flesh Behemoth is a 9 mana 4/8 neutral rare Undead with Taunt and a Deathrattle: {card.Cost} mana, {card[GameTag.ATK]}/{card[GameTag.HEALTH]}");
    }

    private static void DrawsAndSumsACopy()
    {
        // 牌库顶一只感染的食尸鬼（5 费 5/4 亡灵）：抽到它（进手），召唤一个复制（5/4，场上）。
        var game = MechanicProof.NewGame(MechanicProof.Deck(Ghoul, MechanicProof.Wisp), MechanicProof.Deck(MechanicProof.Wisp));
        var player = game.Player1;
        MechanicProof.SetHand(player, Id);
        game.DeathProcessingAndAuraUpdate();
        MechanicProof.Mana(player, 9);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        MechanicProof.Damage(game, player.BoardZone[0], 8);
        var drawn = MechanicProof.InHand(player, Ghoul);
        Check(drawn != null && drawn[GameTag.ATK] == 5, $"the Ghoul was drawn into hand: {drawn[GameTag.ATK]}/{drawn[GameTag.HEALTH]}");
        var copy = player.BoardZone.Single(m => m.Card.Id == Ghoul);
        Check(copy.AttackDamage == 5 && copy.Health == 4 && player.BoardZone.Count == 1,
            $"a copy of the drawn Undead was summoned where the Behemoth died: {copy.AttackDamage}/{copy.Health}");
    }

    private static void NoUndeadNothingHappens()
    {
        var game = MechanicProof.NewGame(MechanicProof.Deck(MechanicProof.Wisp), MechanicProof.Deck(MechanicProof.Wisp));
        var player = game.Player1;
        MechanicProof.SetHand(player, Id);
        game.DeathProcessingAndAuraUpdate();
        MechanicProof.Mana(player, 9);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        MechanicProof.Damage(game, player.BoardZone[0], 8);
        Check(player.BoardZone.Count == 0 && player.HandZone.Count == 0,
            $"no Undead in the deck: nothing drawn, nothing summoned (hand {player.HandZone.Count})");
    }

    private static void FullBoard()
    {
        var game = MechanicProof.NewGame(MechanicProof.Deck(Ghoul, MechanicProof.Wisp), MechanicProof.Deck(MechanicProof.Wisp));
        var player = game.Player1;
        MechanicProof.SetHand(player, Id);
        game.DeathProcessingAndAuraUpdate();
        MechanicProof.Mana(player, 9);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        foreach (string filler in Fillers.Take(6))
            LeagueCardsProof.Summon(player, filler);
        Check(player.BoardZone.Count == 7 && player.BoardZone.IsFull, $"full board: {Board(player)}");
        MechanicProof.Damage(game, player.BoardZone[0], 8);
        Check(player.BoardZone.Count(m => m.Card.Id == Ghoul) == 1, $"the drawn Ghoul is in hand and its copy takes the freed slot: {Board(player)}");
        Check(MechanicProof.InHand(player, Ghoul) != null, "the drawn Undead is in hand");
    }

    private static void Smoke()
    {
        var run = MechanicProof.Smoke("flesh-behemoth", new[] { Id, Ghoul }.Concat(MechanicProof.Classics.Take(13)).ToArray());
        Check(run.Played.GetValueOrDefault(Id) > 0, "Flesh Behemoth was played in the smoke games");
        Console.WriteLine("  Flesh Behemoth was played " + run.Played.GetValueOrDefault(Id) + " times in the smoke games");
    }

    private static string Board(Controller player) => string.Join(", ", player.BoardZone.Select(m => m.Card.Id));

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
