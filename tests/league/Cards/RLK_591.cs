using System;
using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.SimpleTasks;

// 白骨领主霜语（RLK_591，引擎文件 Sets/League/RLK_591.cs）：6 费 6/6 的中立传说亡灵随从，
// 「亡语：在本局对战的剩余时间内，每回合中你的第一张牌法力值消耗为（0）点。你的英雄会在3回合后死亡。」
// 断言：卡表数值和亡灵、亡语落地后手里的牌变 0 费、打出第一张后剩下的恢复原价、自己的回合结束才计数
// （落地那回合和对手的回合都不算，第三个自己的回合结束英雄死）、第一张打出之后抽到的牌不免费、冒烟。
internal static class RLK_591Proof
{
    private const string Id = "RLK_591";

    [GroupProof("card-RLK_591")]
    internal static void Run()
    {
        MechanicProof.Registered(Id, "RLK_591e", "RLK_591e1", "RLK_591e2");
        Numbers();
        FirstCardEachTurnFree();
        ThreeOwnTurnsThenDeath();
        Smoke();
    }

    private static void Numbers()
    {
        var card = Cards.FromId(Id);
        Check(card.Type == CardType.MINION && card.Collectible && card.Cost == 6 && card[GameTag.ATK] == 6 && card[GameTag.HEALTH] == 6
            && card.Class == CardClass.NEUTRAL && card.Rarity == Rarity.LEGENDARY && card[GameTag.DEATHRATTLE] == 1
            && card.IsRace(Race.UNDEAD),
            $"Bonelord Frostwhisper is a 6 mana 6/6 neutral legendary Undead with a Deathrattle: {card.Cost} mana, {card[GameTag.ATK]}/{card[GameTag.HEALTH]}");
    }

    private static void FirstCardEachTurnFree()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        var opponent = game.Player2;
        MechanicProof.SetHand(player, MechanicProof.Ogre, Id, MechanicProof.Boar);
        game.DeathProcessingAndAuraUpdate();
        MechanicProof.Mana(player, 6);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        MechanicProof.Damage(game, player.BoardZone[0], 6);
        Check(player.Hero.IsDead == false, "the death curse is armed, the hero lives for now");
        // 落地那回合已经打出过牌（这张霜语自己）：手里的牌还是原价。
        var ogre = MechanicProof.InHand(player, MechanicProof.Ogre);
        var boar = MechanicProof.InHand(player, MechanicProof.Boar);
        Check(ogre.Cost == 6 && boar.Cost == 1, $"the landing turn already had its first card: Ogre {ogre.Cost}, Boar {boar.Cost}");
        // 走一整圈到我的下一个回合开始：手里的牌变 0 费；打出第一张（0 费）之后恢复原价。
        MechanicProof.EndTurn(player);
        MechanicProof.EndTurn(opponent);
        ogre = MechanicProof.InHand(player, MechanicProof.Ogre);
        boar = MechanicProof.InHand(player, MechanicProof.Boar);
        Check(ogre.Cost == 0 && boar.Cost == 0, $"at my next turn start the first card is free: Ogre {ogre.Cost}, Boar {boar.Cost}");
        MechanicProof.Mana(player, 8);
        int remaining = player.RemainingMana;
        MechanicProof.Play(player, ogre);
        Check(player.RemainingMana == remaining, $"the first card cost (0): mana {remaining} -> {player.RemainingMana}");
        Check(MechanicProof.InHand(player, MechanicProof.Boar).Cost == 1, $"after the first play the rest cost normal again: Boar {MechanicProof.InHand(player, MechanicProof.Boar).Cost}");
        // 第一张打出之后抽到的牌不免费。
        new DrawTask(1).Process(game, player, null, null, null);
        var drawn = player.HandZone.Last();
        Check(drawn.Cost == drawn.Card.Cost, $"a card drawn after the first play costs normal: {drawn.Card.Id} {drawn.Cost}");
    }

    private static void ThreeOwnTurnsThenDeath()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        var opponent = game.Player2;
        MechanicProof.SetHand(player, Id);
        game.DeathProcessingAndAuraUpdate();
        MechanicProof.Mana(player, 6);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        MechanicProof.Damage(game, player.BoardZone[0], 6);
        // 落地那回合不计；对手的回合不计。之后数三个自己的回合：第三个的回合结束英雄死。
        MechanicProof.EndTurn(player);   // 落地回合结束：不计
        MechanicProof.EndTurn(opponent); // 对手的回合结束：不计
        Check(player.Hero.IsDead == false, "alive after the landing turn and the opponent's turn");
        MechanicProof.EndTurn(player);   // 第 1 个自己的回合结束：3-1
        MechanicProof.EndTurn(opponent);
        Check(player.Hero.IsDead == false, "alive after my first counted turn");
        MechanicProof.EndTurn(player);   // 第 2 个：2-1
        MechanicProof.EndTurn(opponent);
        Check(player.Hero.IsDead == false, "alive after my second counted turn");
        MechanicProof.EndTurn(player);   // 第 3 个：0 -> 死
        Check(player.Hero.IsDead || player.Hero.Health == 0,
            $"my hero dies at the end of the third counted turn of mine: {player.Hero.Health}");
    }

    private static void Smoke()
    {
        var run = MechanicProof.Smoke("bonelord-frostwhisper", new[] { Id }.Concat(MechanicProof.Classics).ToArray());
        Check(run.Played.GetValueOrDefault(Id) > 0, "Bonelord Frostwhisper was played in the smoke games");
        Console.WriteLine("  Bonelord Frostwhisper was played " + run.Played.GetValueOrDefault(Id) + " times in the smoke games");
    }

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
