using System;
using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;

// 奥尔多侍从（BT_020，引擎文件 Sets/League/BT_020.cs）：1 费 1/3 的圣骑士普通德莱尼，
// 「战吼：在本局对战中，你的圣契牌的法力值消耗减少（1）点。」
// 一张牌一组断言：卡表数值、手牌里和牌库里的圣契各减 1、别的牌不减、随从死了还在、再打出一张再减 1、
// 后来进手牌的圣契也是减过的、冒烟。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class AldorAttendantProof
{
    private const string Id = "BT_020", Enchant = "BT_020e";
    private const string Coin = MechanicProof.Coin, Boar = MechanicProof.Boar, Wisdom = "BT_025", Divinity = "GDB_138";
    private const string Might = "CS2_087";       // 力量的祝福，1 费圣骑士法术，不是圣契

    [GroupProof("card-BT_020")]
    internal static void Run()
    {
        MechanicProof.Registered(Id, Enchant);
        Numbers();
        LibramsCostLessThisGame();
        Smoke();
    }

    private static void Numbers()
    {
        var card = Cards.FromId(Id);
        Check(card.Type == CardType.MINION && card.Cost == 1 && card[GameTag.ATK] == 1 && card[GameTag.HEALTH] == 3
            && card.Class == CardClass.PALADIN && card.Rarity == Rarity.COMMON && card[GameTag.CARDRACE] == 2 && card[GameTag.BATTLECRY] == 1,
            $"Aldor Attendant is a 1 mana 1/3 Paladin common Draenei (CARDRACE 2) with Battlecry: {card.Cost} mana, "
            + $"{card[GameTag.ATK]}/{card[GameTag.HEALTH]}, race {card[GameTag.CARDRACE]}");
    }

    // 手里是两张侍从、智慧圣契（2 费）、神性圣契（4 费）、力量的祝福（1 费）和幸运币，牌库里另有一张神性圣契。
    // 打出侍从：手牌里的两张圣契各减 1，牌库里那张也减 1，祝福不动。侍从死了还在；再打出一张再减 1。
    // 打出减到 0 费的智慧圣契，随从死后亡语带回一张新的智慧圣契，它进手牌就是 0 费。
    private static void LibramsCostLessThisGame()
    {
        var game = MechanicProof.NewGame(MechanicProof.Deck(Divinity), MechanicProof.Deck());
        var player = game.Player1;
        MechanicProof.Mana(player, 10);
        MechanicProof.SetHand(player, Id, Id, Wisdom, Divinity, Might, Coin);
        game.DeathProcessingAndAuraUpdate();
        int before = player.DeckZone.Single(c => c.Card.Id == Divinity).Cost;
        Check(before == 4 && Cost(player, Wisdom) == 2 && Cost(player, Divinity) == 4 && Cost(player, Might) == 1, "4, 2 and 1 mana before the Battlecry");
        var attendant = First(player, Id);
        MechanicProof.Play(player, attendant);
        Check(Cost(player, Wisdom) == 1 && Cost(player, Divinity) == 3 && Cost(player, Might) == 1 && Cost(player, Coin) == 0,
            $"after the Battlecry the Librams cost 1 less: Wisdom {Cost(player, Wisdom)}, Divinity {Cost(player, Divinity)}, Might {Cost(player, Might)}");
        Check(player.DeckZone.Single(c => c.Card.Id == Divinity).Cost == 3, "the Libram in the deck costs 3 too");
        MechanicProof.Damage(game, (SabberStoneCore.Model.Entities.Minion)attendant, 3);
        Check(attendant.Zone == player.GraveyardZone && Cost(player, Wisdom) == 1, "the reduction stays after the Attendant dies");
        MechanicProof.Play(player, First(player, Id));
        Check(Cost(player, Wisdom) == 0 && Cost(player, Divinity) == 2 && Cost(player, Might) == 1,
            $"a second Attendant takes another 1 off the Librams only: Wisdom {Cost(player, Wisdom)}, Divinity {Cost(player, Divinity)}, Might {Cost(player, Might)}");

        var boar = LeagueCardsProof.Summon(player, Boar);
        MechanicProof.Play(player, MechanicProof.InHand(player, Wisdom), boar);
        MechanicProof.Damage(game, boar, 2);
        Check(MechanicProof.Hand(player).Count(id => id == Wisdom) == 1 && Cost(player, Wisdom) == 0,
            $"a Libram that enters the hand later is reduced too: {string.Join(", ", MechanicProof.Hand(player))}");
    }

    private static void Smoke()
    {
        var run = MechanicProof.Smoke("aldor-attendant", new[] { Id }.Concat(MechanicProof.Classics).ToArray());
        Check(run.Played.GetValueOrDefault(Id) > 0, "Aldor Attendant was played in the smoke games");
        Console.WriteLine("  Aldor Attendant was played " + run.Played.GetValueOrDefault(Id) + " times in the smoke games");
    }

    private static SabberStoneCore.Model.Entities.IPlayable First(Controller player, string id) =>
        player.HandZone.First(c => c.Card.Id == id);

    private static int Cost(Controller player, string id) => First(player, id).Cost;

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
