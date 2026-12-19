using System;
using System.Linq;
using SabberStoneCore.CardSets.Client;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

// 菲里克·飞刺（DRG_037，引擎文件 Sets/League/DRG_037.cs，登记在 LeagueCards.cs）：6 费 4/4 的潜行者传说随从，
// 「战吼：消灭一个随从及其所有的复制（无论它们在哪）。」
// 一张牌一组断言：有行为、卡表数值、没有随从在场就出不了牌、点名后双方手牌/牌库/战场上的同名复制全部进各自的墓地
// （墓地里原有的不动——页面备注「does not affect the graveyard」）、冒烟。
// 休眠的随从不消灭这条按近似声明（引擎文件的头注释），没有摆休眠局面的断言。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class DRG_037Proof
{
    private const string Id = "DRG_037";
    private const string Boar = MechanicProof.Boar;   // 1 费 1/1 野兽（冲锋，无亡语）

    [GroupProof("card-DRG_037")]
    internal static void Run()
    {
        Check(Cards.FromId(Id).Implemented && Cards.FromId(Id).Power?.PowerTask != null,
            "Flik Skyshiv has a behaviour: a Battlecry");
        Numbers();
        NeedsAMinionTarget();
        DestroysCopiesEverywhere();
        Smoke();
    }

    private static void Numbers()
    {
        var card = Cards.FromId(Id);
        Check(card.Type == CardType.MINION && card.Collectible && card.Cost == 6 && card[GameTag.ATK] == 4
            && card[GameTag.HEALTH] == 4 && card.Class == CardClass.ROGUE && card.Rarity == Rarity.LEGENDARY
            && card[GameTag.BATTLECRY] == 1,
            $"Flik Skyshiv is a 6 mana 4/4 Rogue Legendary with a Battlecry: {card.Cost} mana, {card[GameTag.ATK]}/{card[GameTag.HEALTH]}");
    }

    // 战吼要求一个随从目标：双方场上没有随从时没有出牌动作；对面场上有随从时，带目标的动作出现。
    private static void NeedsAMinionTarget()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        MechanicProof.SetHand(player, Id);
        MechanicProof.Mana(player, 6);   // 菲里克 6 费：法力给足（量具口径——断言的是目标合法性，不是费用）
        game.DeathProcessingAndAuraUpdate();
        Check(MechanicProof.Finds(player, PlayerTaskType.PLAY_CARD, MechanicProof.InHand(player, Id)).Length == 0,
            "with no minion on either board Flik Skyshiv has no legal play");

        LeagueCardsProof.Summon(game.Player2, MechanicProof.Wisp);
        game.DeathProcessingAndAuraUpdate();
        var target = game.Player2.BoardZone[0];
        Check(MechanicProof.Find(player, PlayerTaskType.PLAY_CARD, MechanicProof.InHand(player, Id), target) != null,
            "an enemy minion on the board offers the play with that target");
    }

    // 双方牌库全是野猪，手牌各塞一张野猪，场上各一只野猪（己方那只先打死一只进墓地，另一只在场）。
    // 打出飞刺点名对面场上的野猪：目标死；双方的牌库野猪（各 30）、手牌野猪（各 1）、场上野猪（各 1）全部
    // 进各自的墓地；先打死进墓地的那只不动；飞刺自己活着。
    private static void DestroysCopiesEverywhere()
    {
        var deck = Enumerable.Repeat(Cards.FromId(Boar), 30).ToList();
        var game = MechanicProof.NewGame(deck, deck);
        var player = game.Player1;
        var opponent = game.Player2;
        MechanicProof.SetHand(player, Id);
        MechanicProof.SetHand(opponent, Boar);   // 二号玩家被发到的硬币也随 SetHand 回到牌库底
        LeagueCardsProof.Summon(opponent, Boar);
        LeagueCardsProof.Summon(player, Boar);
        LeagueCardsProof.Summon(player, Boar);
        game.DeathProcessingAndAuraUpdate();
        var graveBoar = player.BoardZone[0];
        MechanicProof.Damage(game, graveBoar, 1);   // 先送一只进墓地：飞刺的战吼不得再动它
        Check(graveBoar.Zone == player.GraveyardZone && player.BoardZone.Count == 1
            && opponent.BoardZone.Count == 1,
            "one friendly Boar died into the graveyard, one friendly and one enemy Boar are on the boards");
        int grave1 = player.GraveyardZone.Count, grave2 = opponent.GraveyardZone.Count;
        int boars1 = player.DeckZone.Count(c => c.Card.Id == Boar);
        int boars2 = opponent.DeckZone.Count(c => c.Card.Id == Boar);
        Check(boars1 == player.DeckZone.Count && boars2 >= 1,
            $"player 1's deck is all Boars ({boars1}); player 2's deck holds {boars2} Boars plus the Coin");

        MechanicProof.Mana(player, 6);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id), opponent.BoardZone[0]);
        game.DeathProcessingAndAuraUpdate();

        Check(opponent.BoardZone.IsEmpty, "the target Boar is dead");
        Check(player.BoardZone.Count == 1 && player.BoardZone[0].Card.Id == Id,
            "Flik Skyshiv himself survives the Battlecry");
        Check(player.HandZone.IsEmpty && opponent.HandZone.IsEmpty,
            "the copy in each hand is destroyed (Flik Skyshiv itself was played)");
        Check(player.DeckZone.IsEmpty && opponent.DeckZone.Count == 1
            && opponent.DeckZone[0].Card.Id == MechanicProof.Coin,
            $"every Boar copy in both decks is destroyed ({boars1} and {boars2}); only the Coin survives in player 2's deck");
        Check(player.GraveyardZone.Count(c => c.Card.Id == Boar) == grave1 + boars1 + 1
            && opponent.GraveyardZone.Count(c => c.Card.Id == Boar) == grave2 + boars2 + 2,
            $"each graveyard holds the Boars that were in its player's deck, hand and board plus what was already"
            + $" there: {player.GraveyardZone.Count(c => c.Card.Id == Boar)} and {opponent.GraveyardZone.Count(c => c.Card.Id == Boar)};"
            + " the Boar that died before the Battlecry stays put");
    }

    private static void Smoke()
    {
        var run = MechanicProof.Smoke("flik-skyshiv", new[] { Id }.Concat(MechanicProof.Classics).ToArray());
        Check(run.Played.GetValueOrDefault(Id) > 0, "Flik Skyshiv was played in the smoke games");
        Console.WriteLine("  Flik Skyshiv was played " + run.Played.GetValueOrDefault(Id) + " times in the smoke games");
    }

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
