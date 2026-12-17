using System;
using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.PlayerTasks;

// 幽影猫头鹰（DMF_060，引擎文件 Sets/League/DMF_060.cs）：7 费 4/4 野兽的德鲁伊随从，突袭，
// 「在本局对战中，你每施放一个法术，本牌的法力值消耗便减少（1）点。」
// 断言：卡表数值与突袭标签、手牌里的费用随自己施放的法术当场降价（0→1→2 张）、对面的施放不降自己的、
// 突袭进场当回合只能打随从、冒烟。
internal static class DMF_060Proof
{
    private const string Id = "DMF_060";
    private const string Fireball = "CS2_029";   // 4 费法术，要目标
    private const string HolyLight = "CS2_023";  // 2 费法术，不要目标

    [GroupProof("card-DMF_060")]
    internal static void Run()
    {
        Registered();
        Numbers();
        CostFollowsOwnSpells();
        OpponentSpellsDoNotCount();
        RushAttacksMinionsOnly();
        Smoke();
    }

    private static void Registered() => MechanicProof.Registered(Id);

    private static void Numbers()
    {
        var card = Cards.FromId(Id);
        Check(card.Type == CardType.MINION && card.Collectible && card.Cost == 7 && card[GameTag.ATK] == 4
            && card[GameTag.HEALTH] == 4 && card.Class == CardClass.DRUID && card.IsRace(Race.BEAST)
            && card[GameTag.RUSH] == 1,
            $"Umbral Owl is a 7 mana 4/4 Druid Beast with Rush: {card.Cost} mana, {card[GameTag.ATK]}/{card[GameTag.HEALTH]}, rush {card[GameTag.RUSH]}");
    }

    private static int Cost(Game game, Controller player) => MechanicProof.InHand(player, Id).Cost;

    private static void CostFollowsOwnSpells()
    {
        var game = MechanicProof.NewGame(MechanicProof.Deck(), MechanicProof.Deck());
        var player = game.Player1;
        MechanicProof.SetHand(player, Id, Fireball, HolyLight);
        game.DeathProcessingAndAuraUpdate();
        Check(Cost(game, player) == 7, $"base cost is 7: {Cost(game, player)}");
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, MechanicProof.InHand(player, Fireball), game.Player2.Hero);
        game.DeathProcessingAndAuraUpdate();
        Check(Cost(game, player) == 6, $"one spell cast lowers the cost to 6: {Cost(game, player)}");
        MechanicProof.Play(player, MechanicProof.InHand(player, HolyLight));
        game.DeathProcessingAndAuraUpdate();
        Check(Cost(game, player) == 5, $"a second spell cast lowers the cost to 5: {Cost(game, player)}");
    }

    private static void OpponentSpellsDoNotCount()
    {
        var game = MechanicProof.NewGame(MechanicProof.Deck(), MechanicProof.Deck(Fireball));
        var player = game.Player1;
        var opponent = game.Player2;
        MechanicProof.SetHand(player, Id);
        MechanicProof.SetHand(opponent, Fireball);
        game.DeathProcessingAndAuraUpdate();
        Check(Cost(game, player) == 7, "base cost is 7");
        MechanicProof.Mana(player, 10);
        MechanicProof.Mana(opponent, 10);
        MechanicProof.EndTurn(player);
        MechanicProof.Play(opponent, MechanicProof.InHand(opponent, Fireball), player.Hero);
        MechanicProof.EndTurn(opponent);
        game.DeathProcessingAndAuraUpdate();
        Check(Cost(game, player) == 7, $"the opponent's casts do not lower my cost: {Cost(game, player)}");
    }

    private static void RushAttacksMinionsOnly()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        var opponent = game.Player2;
        MechanicProof.SetHand(player, Id);
        game.DeathProcessingAndAuraUpdate();
        MechanicProof.Mana(player, 7);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        var owl = player.BoardZone[0];
        LeagueCardsProof.Summon(opponent, MechanicProof.Boar);
        game.DeathProcessingAndAuraUpdate();
        var boar = opponent.BoardZone[0];
        Check(MechanicProof.Find(player, PlayerTaskType.MINION_ATTACK, owl, boar) != null,
            "Rush lets the Owl attack a minion on the entry turn");
        Check(!player.Options().Any(t => t.PlayerTaskType == PlayerTaskType.MINION_ATTACK
            && t.Source?.Id == owl.Id && t.Target?.Id == opponent.Hero.Id),
            "Rush denies attacking the hero on the entry turn");
    }

    private static void Smoke()
    {
        var run = MechanicProof.Smoke("umbral-owl", new[] { Id }.Concat(MechanicProof.Classics).ToArray());
        Console.WriteLine("  Umbral Owl was played " + run.Played.GetValueOrDefault(Id) + " times in the smoke games");
    }

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
