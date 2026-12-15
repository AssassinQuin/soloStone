using System;
using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;

// 游戏主持奈姆希（TOY_524，引擎文件 Sets/League/TOY_524.cs）：5 费 3/6 的术士传说随从，
// 「战吼：抽一张恶魔牌。亡语：与其交换位置。」断言：卡表数值、战吼抽到恶魔（牌库顶摆一只）、
// 亡语：恶魔从手里下场（落在奈姆希的位置）、奈姆希的牌回到手里那张恶魔原来的位置、
// 恶魔已经不在手里（打出去死掉）就不换、牌库里没有恶魔就什么都不记、冒烟。
// 抽到的恶魔用史诗的空灵发条师不行——用一张有行为的恶魔：改进型恐惧魔王 BT_304（本批第一类的 8 负 5/5）。
internal static class TOY_524Proof
{
    private const string Id = "TOY_524";
    private const string Demon = "BT_304";

    [GroupProof("card-TOY_524")]
    internal static void Run()
    {
        MechanicProof.Registered(Id, Demon);
        Numbers();
        SwapPlacesOnDeath();
        DemonGoneNoSwap();
        Smoke();
    }

    private static void Numbers()
    {
        var card = Cards.FromId(Id);
        Check(card.Type == CardType.MINION && card.Collectible && card.Cost == 5 && card[GameTag.ATK] == 3 && card[GameTag.HEALTH] == 6
            && card.Class == CardClass.WARLOCK && card.Rarity == Rarity.LEGENDARY && card[GameTag.DEATHRATTLE] == 1
            && card[GameTag.BATTLECRY] == 1,
            $"Game Master Nemsy is a 5 mana 3/6 Warlock legendary with a Battlecry and a Deathrattle: {card.Cost} mana, {card[GameTag.ATK]}/{card[GameTag.HEALTH]}");
    }

    private static void SwapPlacesOnDeath()
    {
        // 牌库顶一只 8 负恐惧魔王（6 费 5/5 恶魔）：战吼抽到它；打死奈姆希：恶魔下场、奈姆希回手。
        var game = MechanicProof.NewGame(MechanicProof.Deck(Demon, MechanicProof.Wisp), MechanicProof.Deck(MechanicProof.Wisp));
        var player = game.Player1;
        MechanicProof.SetHand(player, Id);
        game.DeathProcessingAndAuraUpdate();
        MechanicProof.Mana(player, 5);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        Check(player.HandZone.Count(p => p.Card.Id == Demon) == 1, "the battlecry drew the Demon into hand");
        var demon = MechanicProof.InHand(player, Demon);
        int demonPosition = demon.ZonePosition;
        MechanicProof.Damage(game, player.BoardZone[0], 6);
        Check(player.BoardZone.Count == 1 && player.BoardZone[0].Card.Id == Demon,
            $"the Demon came out of hand into Nemsy's place: {Board(player)}");
        var nemsy = player.HandZone.FirstOrDefault(p => p.Card.Id == Id);
        Check(nemsy != null && nemsy.ZonePosition == Math.Min(demonPosition, player.HandZone.Count - 1),
            $"Nemsy's card took the Demon's old hand slot (was index {demonPosition}, now {nemsy?.ZonePosition})");
    }

    private static void DemonGoneNoSwap()
    {
        var game = MechanicProof.NewGame(MechanicProof.Deck(MechanicProof.Wisp), MechanicProof.Deck(MechanicProof.Wisp));
        var player = game.Player1;
        var opponent = game.Player2;
        MechanicProof.SetHand(player, Id, Demon);
        game.DeathProcessingAndAuraUpdate();
        // 基础法力封顶 10，奈姆希加恶魔一共 11 费：奈姆希这一回合打出，恶魔下个回合打出。
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        MechanicProof.EndTurn(player);
        MechanicProof.EndTurn(opponent);
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, MechanicProof.InHand(player, Demon));
        var demonOnBoard = player.BoardZone.First(m => m.Card.Id == Demon);
        MechanicProof.Damage(game, demonOnBoard, 7);
        // 恶魔死了：它的亡语召唤了 BT_304t；奈姆希还在场上，恶魔不在手里。
        Check(!player.BoardZone.Any(m => m.Card.Id == Demon) && player.BoardZone.Any(m => m.Card.Id == Demon + "t"),
            $"the Demon died and its deathrattle summoned the Dreadlord token: {Board(player)}");
        var nemsy = player.BoardZone.First(m => m.Card.Id == Id);
        MechanicProof.Damage(game, nemsy, 6);
        Check(player.HandZone.Count(p => p.Card.Id == Id) == 0 && !player.HandZone.Any(p => p.Card.Id == Demon),
            $"the Demon is no longer in hand: no swap on Nemsy's death (board {Board(player)}, hand {player.HandZone.Count})");
    }

    private static void Smoke()
    {
        var run = MechanicProof.Smoke("game-master-nemsy", new[] { Id }.Concat(MechanicProof.Classics).ToArray());
        Check(run.Played.GetValueOrDefault(Id) > 0, "Game Master Nemsy was played in the smoke games");
        Console.WriteLine("  Game Master Nemsy was played " + run.Played.GetValueOrDefault(Id) + " times in the smoke games");
    }

    private static string Board(Controller player) => string.Join(", ", player.BoardZone.Select(m => m.Card.Id));

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
