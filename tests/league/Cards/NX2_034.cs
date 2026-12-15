using System;
using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;

// 战争之骑士瑞文戴尔（NX2_034，引擎文件 Sets/League/NX2_034.cs）：6 费 6/6 的中立传说亡灵随从，
// 「亡语：将其他3位骑士洗入你的牌库。」三位骑士各带「四位都死过就消灭敌方英雄」的亡语（含它自己——补丁记录）。
// 断言：卡表数值、三位骑士的关键字（吸血/突袭/嘲讽）、亡语把三位洗进牌库、三位各死一次不够、四位都死过敌方英雄死、
// 它自己死也算四位之一（瑞文戴尔+三位骑士都死光）、冒烟。
internal static class NX2_034Proof
{
    private const string Id = "NX2_034";
    private static readonly string[] Horsemen = { "NX2_034t", "NX2_034t1", "NX2_034t2" };

    [GroupProof("card-NX2_034")]
    internal static void Run()
    {
        MechanicProof.Registered(new[] { Id }.Concat(Horsemen).ToArray());
        Numbers();
        ShufflesTheOtherThree();
        ThreeDeathsAreNotEnough();
        AllFourDeathsKillTheEnemyHero();
        Smoke();
    }

    private static void Numbers()
    {
        var card = Cards.FromId(Id);
        Check(card.Type == CardType.MINION && card.Collectible && card.Cost == 6 && card[GameTag.ATK] == 6 && card[GameTag.HEALTH] == 6
            && card.Class == CardClass.NEUTRAL && card.Rarity == Rarity.LEGENDARY && card[GameTag.DEATHRATTLE] == 1
            && card.IsRace(Race.UNDEAD),
            $"Rivendare, Warrider is a 6 mana 6/6 neutral legendary Undead with a Deathrattle: {card.Cost} mana, {card[GameTag.ATK]}/{card[GameTag.HEALTH]}");
        Check(Cards.FromId("NX2_034t")[GameTag.LIFESTEAL] == 1, "Blaumeux has Lifesteal from its definition");
        Check(Cards.FromId("NX2_034t1")[GameTag.RUSH] == 1, "Korth'azz has Rush from its definition");
        Check(Cards.FromId("NX2_034t2")[GameTag.TAUNT] == 1, "Zeliek has Taunt from its definition");
    }

    private static void ShufflesTheOtherThree()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        MechanicProof.SetHand(player, Id);
        game.DeathProcessingAndAuraUpdate();
        MechanicProof.Mana(player, 6);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        int deckBefore = player.DeckZone.Count;
        MechanicProof.Damage(game, player.BoardZone[0], 6);
        Check(player.DeckZone.Count == deckBefore + 3 && player.DeckZone.Count(c => Horsemen.Contains(c.Card.Id)) == 3,
            $"the other three Horsemen shuffled into the deck ({deckBefore} -> {player.DeckZone.Count})");
    }

    private static void ThreeDeathsAreNotEnough()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        var opponent = game.Player2;
        int healthBefore = opponent.Hero.Health;
        // 三位骑士都死过（瑞文戴尔没死）：敌方英雄还活着。
        foreach (string horseman in Horsemen)
            LeagueCardsProof.Summon(player, horseman);
        game.DeathProcessingAndAuraUpdate();
        foreach (string _ in Horsemen)
            MechanicProof.Damage(game, player.BoardZone[0], 6);
        Check(player.BoardZone.Count == 0, $"three Horsemen died: {Board(player)}");
        Check(opponent.Hero.Health == healthBefore, "the enemy hero survives with three of four deaths");
    }

    private static void AllFourDeathsKillTheEnemyHero()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        var opponent = game.Player2;
        int healthBefore = opponent.Hero.Health;
        // 瑞文戴尔先死（记上自己），洗入三位；三位从牌库里抽出来（直接召唤同等：从牌库抽是正常路径，这里用 SetHand+Play 太绕，
        // 召唤实体同样触发它们的亡语——死过就记）。
        MechanicProof.SetHand(player, Id);
        game.DeathProcessingAndAuraUpdate();
        MechanicProof.Mana(player, 6);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        MechanicProof.Damage(game, player.BoardZone[0], 6);
        Check(player.DeckZone.Count >= 3, "the three Horsemen are in the deck");
        foreach (string horseman in Horsemen)
            LeagueCardsProof.Summon(player, horseman);
        game.DeathProcessingAndAuraUpdate();
        while (player.BoardZone.Count > 0)
            MechanicProof.Damage(game, player.BoardZone[0], 6);
        Check(player.BoardZone.Count == 0, "all four Horsemen have died now");
        Check(opponent.Hero.Health == 0 || opponent.Hero.IsDead,
            $"the enemy hero dies when all four Horsemen have died: {healthBefore} -> {opponent.Hero.Health}");
    }

    private static void Smoke()
    {
        var run = MechanicProof.Smoke("rivendare-warrider", new[] { Id }.Concat(MechanicProof.Classics).ToArray());
        Check(run.Played.GetValueOrDefault(Id) > 0, "Rivendare, Warrider was played in the smoke games");
        Console.WriteLine("  Rivendare, Warrider was played " + run.Played.GetValueOrDefault(Id) + " times in the smoke games");
    }

    private static string Board(Controller player) => string.Join(", ", player.BoardZone.Select(m => m.Card.Id));

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
