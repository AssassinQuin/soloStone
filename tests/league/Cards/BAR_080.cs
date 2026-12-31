// 暗影猎手沃金（BAR_080，引擎文件 Sets/League/BAR_080.cs）：5 费 3/6 传说随从「战吼：选择一个随从。
// 将其与随机一张牌互换」。一组断言：卡表数值、选自己的随从换自己手里的随从（原位回来）、选对面的随从
// 换对面手里的随从、被选随从的主人手里没有随从就空手弹回（wiki Notes 的裁定）、冒烟。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
using System;
using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

internal static class BAR_080Proof
{
    private const string Id = "BAR_080";

    [GroupProof("card-BAR_080")]
    internal static void Run()
    {
        MechanicProof.Registered(Id);
        Numbers();
        BattlecryNeedsTargetOnlyWhenAvailable();
        SwapsWithMyOwnHandMinion();
        SwapsWithTheOpponentHandMinion();
        NoMinionInHandBouncesItBack();
        Smoke();
    }

    private static void BattlecryNeedsTargetOnlyWhenAvailable()
    {
        var player = MechanicProof.NewGame().Player1;
        MechanicProof.SetHand(player, Id);
        MechanicProof.Mana(player, 5);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        Check(player.BoardZone.Single().Card.Id == Id && player.HandZone.Count == 0,
            "Vol'jin can enter an empty board without bouncing himself");

        var other = MechanicProof.NewGame().Player1;
        var target = LeagueCardsProof.Summon(other, MechanicProof.Ogre);
        MechanicProof.SetHand(other, Id);
        MechanicProof.Mana(other, 5);
        var options = MechanicProof.Finds(other, PlayerTaskType.PLAY_CARD, MechanicProof.InHand(other, Id));
        Check(options.Length > 0 && options.All(task => task.Target == target),
            "an available battlecry target cannot be skipped");
    }

    private static void Numbers()
    {
        var card = Cards.FromId(Id);
        Check(card.Type == CardType.MINION && card.Collectible && card.Cost == 5
                && card[GameTag.ATK] == 3 && card[GameTag.HEALTH] == 6
                && card.Class == CardClass.NEUTRAL && card.Rarity == Rarity.LEGENDARY
                && card[GameTag.ELITE] == 1 && card[GameTag.BATTLECRY] == 1,
            $"Shadow Hunter Vol'jin is a 5 mana 3/6 legendary neutral minion with a Battlecry: {card.Cost} mana, {card[GameTag.ATK]}/{card[GameTag.HEALTH]}");
    }

    // 选自己的随从：它回自己手，手里唯一的随从（野猪）上在它原来的格子上。
    private static void SwapsWithMyOwnHandMinion()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        Minion chosen = LeagueCardsProof.Summon(player, MechanicProof.Ogre);
        MechanicProof.SetHand(player, Id, MechanicProof.Boar);
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id), chosen);
        Check(player.BoardZone.Count == 2 && player.BoardZone.Any(m => m.Card.Id == MechanicProof.Boar)
                && player.HandZone.Any(c => c.Card.Id == MechanicProof.Ogre)
                && player.HandZone.All(c => c.Card.Id != MechanicProof.Boar),
            $"the chosen minion goes to my hand, my hand minion takes the board slot and leaves the hand: "
            + $"board [{Board(player)}], hand [{Hand(player)}]");
    }

    // 选对面的随从：它回对面手，对面手里唯一的随从上到对面的场面。
    private static void SwapsWithTheOpponentHandMinion()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        var foe = game.Player2;
        Minion chosen = LeagueCardsProof.Summon(foe, MechanicProof.Ogre);
        LeagueCardsProof.SetHand(game, foe, MechanicProof.Boar);
        MechanicProof.SetHand(player, Id);
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id), chosen);
        Check(foe.BoardZone.Count == 1 && foe.BoardZone[0].Card.Id == MechanicProof.Boar
                && foe.HandZone.Any(c => c.Card.Id == MechanicProof.Ogre)
                && foe.HandZone.All(c => c.Card.Id != MechanicProof.Boar),
            $"the enemy's chosen minion returns to their hand, their hand minion takes the slot and leaves the hand: "
            + $"foe board [{Board(foe)}], foe hand [{Hand(foe)}]");
    }

    // wiki Notes：被选随从的主人手里没有别的随从——它空手回主人手里、没有替换。
    private static void NoMinionInHandBouncesItBack()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        Minion chosen = LeagueCardsProof.Summon(player, MechanicProof.Ogre);
        MechanicProof.SetHand(player, Id);
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id), chosen);
        Check(player.BoardZone.Count == 1 && player.BoardZone[0].Card.Id == Id
                && player.HandZone.Count == 1 && player.HandZone[0].Card.Id == MechanicProof.Ogre,
            $"with no minion left in hand the chosen minion bounces back alone: board [{Board(player)}], hand [{Hand(player)}]");
    }

    private static void Smoke()
    {
        var run = MechanicProof.Smoke("shadow-hunter-voljin", new[] { Id }.Concat(MechanicProof.Classics).ToArray());
        Check(run.Played.GetValueOrDefault(Id) > 0, "Shadow Hunter Vol'jin was played in the smoke games");
        Console.WriteLine("  Shadow Hunter Vol'jin was played " + run.Played.GetValueOrDefault(Id) + " times in the smoke games");
    }

    private static string Board(Controller player) => string.Join(", ", player.BoardZone.Select(m => m.Card.Id));
    private static string Hand(Controller player) => string.Join(", ", player.HandZone.Select(c => c.Card.Id));

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
