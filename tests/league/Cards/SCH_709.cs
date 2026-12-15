using System;
using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;

// 浮夸的大四学长（SCH_709，引擎文件 Sets/League/SCH_709.cs）：6 费 5/7 的中立普通随从，嘲讽，
// 「亡语：将一个5/7并具有嘲讽的幽灵置入你的手牌。」断言：卡表数值、进手的鬼影学长是 5/7 带嘲讽、
// 满手牌时烧掉（手里还是 10 张）、冒烟。
internal static class SCH_709Proof
{
    private const string Id = "SCH_709";
    private const string Token = "SCH_709t";

    [GroupProof("card-SCH_709")]
    internal static void Run()
    {
        MechanicProof.Registered(Id, Token);
        Numbers();
        GhostGoesToHand();
        FullHandBurns();
        Smoke();
    }

    private static void Numbers()
    {
        var card = Cards.FromId(Id);
        Check(card.Type == CardType.MINION && card.Collectible && card.Cost == 6 && card[GameTag.ATK] == 5 && card[GameTag.HEALTH] == 7
            && card.Class == CardClass.NEUTRAL && card.Rarity == Rarity.COMMON && card[GameTag.DEATHRATTLE] == 1 && card[GameTag.TAUNT] == 1,
            $"Smug Senior is a 6 mana 5/7 neutral common with Taunt and a Deathrattle: {card.Cost} mana, {card[GameTag.ATK]}/{card[GameTag.HEALTH]}");
        var token = Cards.FromId(Token);
        Check(token.Type == CardType.MINION && !token.Collectible && token.Cost == 6
            && token[GameTag.ATK] == 5 && token[GameTag.HEALTH] == 7 && token[GameTag.TAUNT] == 1,
            $"Spectral Senior is a 6 mana 5/7 with Taunt: {token[GameTag.ATK]}/{token[GameTag.HEALTH]}, Taunt {token[GameTag.TAUNT]}");
    }

    private static void GhostGoesToHand()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        MechanicProof.SetHand(player, Id);
        game.DeathProcessingAndAuraUpdate();
        MechanicProof.Mana(player, 6);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        MechanicProof.Damage(game, player.BoardZone[0], 7);
        var ghost = MechanicProof.InHand(player, Token);
        Check(ghost[GameTag.ATK] == 5 && ghost[GameTag.HEALTH] == 7,
            $"the Spectral Senior (5/7 Taunt) is in hand: {ghost[GameTag.ATK]}/{ghost[GameTag.HEALTH]}");
    }

    private static void FullHandBurns()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        // 打出学长（手里 9 张），抽一张补满到 10，再打死它：鬼影学长在进手路上被烧掉。
        MechanicProof.SetHand(player, Id);
        game.DeathProcessingAndAuraUpdate();
        MechanicProof.Mana(player, 6);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        new SabberStoneCore.Tasks.SimpleTasks.DrawTask(10).Process(game, player, null, null, null);
        Check(player.HandZone.Count == 10 && player.HandZone.Count(p => p.Card.Id == Token) == 0,
            $"hand refilled to {player.HandZone.Count} before the death");
        MechanicProof.Damage(game, player.BoardZone[0], 7);
        Check(player.HandZone.Count == 10 && player.HandZone.Count(p => p.Card.Id == Token) == 0,
            $"full hand burns the Spectral Senior on its way in: hand stays at {player.HandZone.Count}");
    }

    private static void Smoke()
    {
        var run = MechanicProof.Smoke("smug-senior", new[] { Id }.Concat(MechanicProof.Classics).ToArray());
        Check(run.Played.GetValueOrDefault(Id) > 0, "Smug Senior was played in the smoke games");
        Console.WriteLine("  Smug Senior was played " + run.Played.GetValueOrDefault(Id) + " times in the smoke games");
    }

    private static string Board(Controller player) => string.Join(", ", player.BoardZone.Select(m => m.Card.Id));

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
