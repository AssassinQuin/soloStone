using System;
using System.Linq;
using SabberStoneCore.CardSets.Client;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;

// 土狼头领（ULD_154，引擎文件 Sets/League/ULD_154.cs，登记在 LeagueCards.cs）：4 费 3/3 的猎人野兽随从，
// 「战吼：如果你控制一个奥秘，便召唤两只2/2的土狼。」
// 一张牌一组断言：有行为、卡表数值（本体和土狼代币）、没有奥秘不召唤、手里的奥秘不算、
// 控制一个奥秘时召唤两只 2/2 的野兽土狼、场满不召唤、冒烟。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class ULD_154Proof
{
    private const string Id = "ULD_154";
    private const string Hyena = "ULD_154t";
    private const string IceBlock = "EX1_295";   // 冰箱（3 费奥秘）：MechanicProof 无奥秘帮手，直接打出一张

    [GroupProof("card-ULD_154")]
    internal static void Run()
    {
        Check(Cards.FromId(Id).Implemented && Cards.FromId(Id).Power?.PowerTask != null,
            "Hyena Alpha has a behaviour: a Battlecry");
        Numbers();
        NoSecretNoHyenas();
        SecretInHandDoesNotCount();
        SecretSummonsTwoHyenas();
        FullBoardNoHyenas();
        Smoke();
    }

    private static void Numbers()
    {
        var card = Cards.FromId(Id);
        Check(card.Type == CardType.MINION && card.Collectible && card.Cost == 4 && card[GameTag.ATK] == 3
            && card[GameTag.HEALTH] == 3 && card.Class == CardClass.HUNTER && card.Rarity == Rarity.RARE
            && card[GameTag.BATTLECRY] == 1 && card.IsRace(Race.BEAST),
            $"Hyena Alpha is a 4 mana 3/3 Beast Hunter Rare with a Battlecry: {card.Cost} mana, {card[GameTag.ATK]}/{card[GameTag.HEALTH]}");
        var hyena = Cards.FromId(Hyena);
        Check(hyena.Type == CardType.MINION && !hyena.Collectible && hyena.Cost == 2 && hyena[GameTag.ATK] == 2
            && hyena[GameTag.HEALTH] == 2 && hyena.IsRace(Race.BEAST),
            $"the Hyena token is a 2 mana 2/2 Beast: {hyena.Cost} mana, {hyena[GameTag.ATK]}/{hyena[GameTag.HEALTH]}");
    }

    private static void NoSecretNoHyenas()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        MechanicProof.SetHand(player, Id);
        game.DeathProcessingAndAuraUpdate();
        Check(player.SecretZone.Count == 0, "no secret is in play");
        MechanicProof.Mana(player, 4);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        Check(player.BoardZone.Count(m => m.Card.Id == "ULD_154t") == 0, "without a secret no Hyena token is summoned");
    }

    // 奥秘在手牌里、还没打出去：不算「控制一个奥秘」。
    private static void SecretInHandDoesNotCount()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        MechanicProof.SetHand(player, Id, IceBlock);
        game.DeathProcessingAndAuraUpdate();
        Check(player.HandZone.Count(c => c.Card.Id == IceBlock) == 1, "the Ice Block is still in the hand");
        MechanicProof.Mana(player, 4);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        Check(player.BoardZone.Count(m => m.Card.Id == "ULD_154t") == 0, "a secret in the hand does not count as controlling one (no Hyena token)");
    }

    private static void SecretSummonsTwoHyenas()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        MechanicProof.SetHand(player, Id, IceBlock);
        game.DeathProcessingAndAuraUpdate();
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, MechanicProof.InHand(player, IceBlock));
        Check(player.SecretZone.Count == 1, "the Ice Block is played as a Secret");
        MechanicProof.Mana(player, 4);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        Check(player.BoardZone.Count(m => m.Card.Id == Hyena) == 2,
            $"two Hyenas are summoned: {player.BoardZone.Count} minions");
        Check(player.BoardZone.Where(m => m.Card.Id == Hyena).All(m => m.AttackDamage == 2 && m.Health == 2 && m.Card.IsRace(Race.BEAST)),
            "each Hyena is a 2/2 Beast in play");
    }

    // 场上七个随从：条件满足也召唤不进（引擎的召唤在场满时 STOP），场上还是七只无赖。
    private static void FullBoardNoHyenas()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        MechanicProof.SetHand(player, Id, IceBlock);
        game.DeathProcessingAndAuraUpdate();
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, MechanicProof.InHand(player, IceBlock));
        Check(player.SecretZone.Count == 1, "the Ice Block is played as a Secret");
        // 先占六个位置再打本体：本体吃掉最后一个空位，亡语的两只土狼就完全没有空位可进了。
        for (int i = 0; i < 6; i++)
            LeagueCardsProof.Summon(player, MechanicProof.Ogre);
        game.DeathProcessingAndAuraUpdate();
        Check(player.BoardZone.Count == 6, "six Ogres on the board");
        MechanicProof.Mana(player, 4);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        Check(player.BoardZone.Count == 7 && player.BoardZone.IsFull
            && player.BoardZone.Count(m => m.Card.Id == Hyena) == 0,
            "the body took the last slot: no Hyena is summoned");
    }

    private static void Smoke()
    {
        var run = MechanicProof.Smoke("hyena-alpha", new[] { Id }.Concat(MechanicProof.Classics).ToArray());
        Check(run.Played.GetValueOrDefault(Id) > 0, "Hyena Alpha was played in the smoke games");
        Console.WriteLine("  Hyena Alpha was played " + run.Played.GetValueOrDefault(Id) + " times in the smoke games");
    }

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
