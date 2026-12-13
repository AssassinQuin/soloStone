using System;
using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;

// 艾瑞达蛮兵（GDB_320，引擎文件 Sets/League/GDB_320.cs）：7 费 5/6 的中立普通恶魔，嘲讽、吸血，
// 「战场上每有一个敌方随从，本牌的法力值消耗便减少（1）点。」
// 一张牌一组断言：卡表数值、手牌里的费用跟着敌方随从的个数走（自己的不算，最低 0）、照减过的费用付钱、冒烟。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class EredarBruteProof
{
    private const string Id = "GDB_320";
    private const string Coin = MechanicProof.Coin, Boar = MechanicProof.Boar, Ogre = MechanicProof.Ogre;

    [GroupProof("card-GDB_320")]
    internal static void Run()
    {
        MechanicProof.Registered(Id);
        Numbers();
        TheCostFollowsTheEnemyBoard();
        ItIsPlayedForTheReducedCost();
        Smoke();
    }

    private static void Numbers()
    {
        var card = Cards.FromId(Id);
        Check(card.Type == CardType.MINION && card.Cost == 7 && card[GameTag.ATK] == 5 && card[GameTag.HEALTH] == 6
            && card.Class == CardClass.NEUTRAL && card.Rarity == Rarity.COMMON && card[GameTag.CARDRACE] == (int)Race.DEMON
            && card[GameTag.TAUNT] == 1 && card[GameTag.LIFESTEAL] == 1,
            $"Eredar Brute is a 7 mana 5/6 neutral common Demon with Taunt and Lifesteal: {card.Cost} mana, {card[GameTag.ATK]}/{card[GameTag.HEALTH]}, race {card[GameTag.CARDRACE]}, taunt {card[GameTag.TAUNT]}, lifesteal {card[GameTag.LIFESTEAL]}");
    }

    // 手牌里的费用：没有敌方随从是 7，每有一个少 1，七个是 0；自己的随从不算。
    private static void TheCostFollowsTheEnemyBoard()
    {
        var game = MechanicProof.NewGame();
        var (player, foe) = (game.Player1, game.Player2);
        MechanicProof.Mana(player, 10);
        MechanicProof.SetHand(player, Id, Coin);
        game.DeathProcessingAndAuraUpdate();
        Check(Cost(player) == 7, $"no minion on the board: {Cost(player)} mana");
        LeagueCardsProof.Summon(player, Ogre);
        game.DeathProcessingAndAuraUpdate();
        Check(Cost(player) == 7, $"a friendly minion changes nothing: {Cost(player)} mana");
        for (int enemies = 1; enemies <= 7; enemies++)
        {
            LeagueCardsProof.Summon(foe, Boar);
            game.DeathProcessingAndAuraUpdate();
            Check(Cost(player) == Math.Max(0, 7 - enemies), $"{enemies} enemy minions: {Cost(player)} mana");
        }
    }

    private static void ItIsPlayedForTheReducedCost()
    {
        var game = MechanicProof.NewGame();
        var (player, foe) = (game.Player1, game.Player2);
        MechanicProof.Mana(player, 10);
        MechanicProof.SetHand(player, Id);
        for (int i = 0; i < 3; i++) LeagueCardsProof.Summon(foe, Boar);
        game.DeathProcessingAndAuraUpdate();
        Check(Cost(player) == 4, "three enemy minions: " + Cost(player) + " mana");
        var brute = (Minion)MechanicProof.InHand(player, Id);
        MechanicProof.Play(player, brute);
        Check(brute.Zone == player.BoardZone && player.RemainingMana == 6 && brute.HasTaunt && brute.Card[GameTag.LIFESTEAL] == 1,
            $"played for 4: {player.RemainingMana} left; in play with Taunt {brute.HasTaunt} and Lifesteal {brute.Card[GameTag.LIFESTEAL]}");
    }

    private static void Smoke()
    {
        var run = MechanicProof.Smoke("eredar-brute", new[] { Id }.Concat(MechanicProof.Classics).ToArray());
        Check(run.Played.GetValueOrDefault(Id) > 0, "Eredar Brute was played in the smoke games");
        Console.WriteLine("  Eredar Brute was played " + run.Played.GetValueOrDefault(Id) + " times in the smoke games");
    }

    private static int Cost(Controller player) => MechanicProof.InHand(player, Id).Cost;

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
