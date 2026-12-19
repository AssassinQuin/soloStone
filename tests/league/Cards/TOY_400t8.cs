using System;
using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

// 眼棱（TOY_400t8，引擎文件 Sets/League/TOY_400t8.cs）：3 费法术，初版印刷，
// 「Lifesteal. Deal 3 damage to a minion. Outcast: This costs (0).」（流放 0 费是初版，现代是 (1)）。
// 一张牌一组断言：卡表数值（3 费、流放、吸血标签、目标只认随从）、流放位在手时费用 0、
// 打出打死 1/1 并给英雄回 3、非流放位费用 3、照价付 3、没有随从可打时这张牌不出、冒烟。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class TOY_400t8Proof
{
    private const string Id = "TOY_400t8";
    private const string Boar = MechanicProof.Boar;

    [GroupProof("card-TOY_400t8")]
    internal static void Run()
    {
        MechanicProof.Registered(Id);
        Numbers();
        FreeAtTheEdgeAndLifesteals();
        FullPriceInTheMiddle();
        NoMinionNoPlay();
        Smoke();
    }

    private static void Numbers()
    {
        var card = Cards.FromId(Id);
        Check(card.Type == CardType.SPELL && card.Cost == 3 && card.Class == CardClass.DEMONHUNTER
            && card.Rarity == Rarity.EPIC && !card.Collectible
            && card[GameTag.OUTCAST] == 1 && card[GameTag.LIFESTEAL] == 1,
            $"Eye Beam (first edition) is a 3 mana Outcast Lifesteal spell: {card.Cost} mana, "
            + $"outcast {card[GameTag.OUTCAST]}, lifesteal {card[GameTag.LIFESTEAL]}");
    }

    // 手牌最左（流放位）：费用 0；打死对面 1/1，吸血给自己回 3。
    private static void FreeAtTheEdgeAndLifesteals()
    {
        var game = MechanicProof.NewGame();
        var (player, foe) = (game.Player1, game.Player2);
        var boar = LeagueCardsProof.Summon(foe, Boar);
        MechanicProof.Damage(game, player.Hero, 10);
        Check(player.Hero.Health == 20, $"the hero took 10 first: {player.Hero.Health} health");
        MechanicProof.Mana(player, 10);
        MechanicProof.SetHand(player, Id, MechanicProof.Wisp);
        game.DeathProcessingAndAuraUpdate();
        Check(MechanicProof.InHand(player, Id).Cost == 0,
            $"at the left edge (Outcast) it costs 0: {MechanicProof.InHand(player, Id).Cost}");
        var source = MechanicProof.InHand(player, Id);
        var offered = MechanicProof.Finds(player, PlayerTaskType.PLAY_CARD, source);
        Check(offered.Length == 1 && offered[0].Target?.Id == boar.Id,
            "only the enemy minion is offered as a target");
        MechanicProof.Play(player, source, boar);
        Check(boar.Zone.Type == Zone.GRAVEYARD, "the 1/1 Boar died to the beam");
        Check(player.Hero.Health == 23, $"Lifesteal healed the hero for 3: {player.Hero.Health} health");
        Check(player.RemainingMana == 10, $"the Outcast price was 0: {player.RemainingMana} left");
    }

    // 手牌中间（非流放位）：费用回到 3，照价付掉。
    private static void FullPriceInTheMiddle()
    {
        var game = MechanicProof.NewGame();
        var (player, foe) = (game.Player1, game.Player2);
        var boar = LeagueCardsProof.Summon(foe, Boar);
        MechanicProof.Mana(player, 10);
        MechanicProof.SetHand(player, MechanicProof.Wisp, Id, MechanicProof.Raptor);
        game.DeathProcessingAndAuraUpdate();
        Check(MechanicProof.InHand(player, Id).Cost == 3,
            $"in the middle of the hand it costs 3: {MechanicProof.InHand(player, Id).Cost}");
        MechanicProof.Mana(player, 3);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id), boar);
        Check(boar.Zone.Type == Zone.GRAVEYARD, "the beam killed the Boar all the same");
        Check(player.RemainingMana == 0, $"the full price was paid: {player.RemainingMana} left");
    }

    // 场上没有随从可打（双方都没有）：这张牌打不出来。
    private static void NoMinionNoPlay()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        MechanicProof.Mana(player, 10);
        MechanicProof.SetHand(player, Id, MechanicProof.Wisp);
        game.DeathProcessingAndAuraUpdate();
        Check(MechanicProof.InHand(player, Id).Cost == 0, "it still reads 0 at the edge");
        Check(MechanicProof.Finds(player, PlayerTaskType.PLAY_CARD, MechanicProof.InHand(player, Id)).Length == 0,
            "with no minion on either board the spell is not offered");
    }

    private static void Smoke()
    {
        var run = MechanicProof.Smoke("eye-beam-fe", new[] { Id }.Concat(MechanicProof.Classics).ToArray());
        Check(run.Played.GetValueOrDefault(Id) > 0, "Eye Beam was played in the smoke games");
        Console.WriteLine("  Eye Beam was played " + run.Played.GetValueOrDefault(Id) + " times in the smoke games");
    }

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
