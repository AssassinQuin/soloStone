using System;
using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;

// 积木魔像（MIS_314，引擎文件 Sets/League/MIS_314.cs）：5 费 6/3 的中立稀有随从，突袭，
// 「亡语：随机召唤三个法力值消耗为（1）的随从。」
// 一张牌一组断言：卡表数值、三只都是 1 费、六个在场时只召唤得下一部分、满场时一只都不召唤、冒烟。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class MIS_314Proof
{
    private const string Id = "MIS_314";

    private static readonly string[] Fillers = { MechanicProof.Ogre, MechanicProof.Wisp, MechanicProof.Boar, MechanicProof.Raptor, MechanicProof.Taunt, MechanicProof.Golem };

    [GroupProof("card-MIS_314")]
    internal static void Run()
    {
        MechanicProof.Registered(Id);
        Numbers();
        ThreeCostOneMinions();
        SixMinionsUp();
        FullBoard();
        Smoke();
    }

    private static void Numbers()
    {
        var card = Cards.FromId(Id);
        Check(card.Type == CardType.MINION && card.Collectible && card.Cost == 5 && card[GameTag.ATK] == 6 && card[GameTag.HEALTH] == 3
            && card.Class == CardClass.NEUTRAL && card.Rarity == Rarity.RARE && card[GameTag.DEATHRATTLE] == 1 && card[GameTag.RUSH] == 1,
            $"Building-Block Golem is a 5 mana 6/3 neutral rare with Rush and a Deathrattle: {card.Cost} mana, {card[GameTag.ATK]}/{card[GameTag.HEALTH]}");
    }

    // 亡语召唤三只：每只都是 1 费随从（整个狂野池）。
    private static void ThreeCostOneMinions()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        MechanicProof.SetHand(player, Id);
        game.DeathProcessingAndAuraUpdate();
        MechanicProof.Mana(player, 5);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        Check(player.BoardZone.Count == 1 && player.BoardZone[0].Card.Id == Id, $"played: {Board(player)}");
        MechanicProof.Damage(game, player.BoardZone[0], 3);
        Check(player.BoardZone.Count == 3 && player.BoardZone.Skip(1).All(m => m.Card.Cost == 1),
            $"three 1-Cost minions answered the Deathrattle: {Board(player)}");
    }

    // 六个随从在场（它和五个填充牌）：它死掉腾出一个位置，只有一只召唤得下。
    private static void SixMinionsUp()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        MechanicProof.SetHand(player, Id);
        game.DeathProcessingAndAuraUpdate();
        MechanicProof.Mana(player, 5);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        foreach (string filler in Fillers.Take(5))
            LeagueCardsProof.Summon(player, filler);
        Check(player.BoardZone.Count == 6 && player.BoardZone[0].Card.Id == Id, $"six minions: {Board(player)}");
        MechanicProof.Damage(game, player.BoardZone[0], 3);
        Check(player.BoardZone.Count == 7 && player.BoardZone.Count(m => m.Card.Cost == 1 && m.Card.Id != MechanicProof.Boar) == 2,
            $"two of the three 1-Cost minions fit (the death freed one slot of six): {Board(player)}");
    }

    // 满场：什么都不召唤，也不崩。
    private static void FullBoard()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        MechanicProof.SetHand(player, Id);
        game.DeathProcessingAndAuraUpdate();
        MechanicProof.Mana(player, 5);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        foreach (string filler in Fillers)
            LeagueCardsProof.Summon(player, filler);
        Check(player.BoardZone.Count == 7 && player.BoardZone.IsFull, $"full board: {Board(player)}");
        MechanicProof.Damage(game, player.BoardZone[0], 3);
        Check(player.BoardZone.Count == 7 && player.BoardZone.Count(m => m.Card.Cost == 1 && m.Card.Id != MechanicProof.Boar) == 1,
            $"the freed slot takes exactly one 1-Cost minion (the Boar filler is one too): {Board(player)}");
    }

    private static void Smoke()
    {
        var run = MechanicProof.Smoke("building-block-golem", new[] { Id }.Concat(MechanicProof.Classics).ToArray());
        Check(run.Played.GetValueOrDefault(Id) > 0, "Building-Block Golem was played in the smoke games");
        Console.WriteLine("  Building-Block Golem was played " + run.Played.GetValueOrDefault(Id) + " times in the smoke games");
    }

    private static string Board(Controller player) => string.Join(", ", player.BoardZone.Select(m => m.Card.Id));

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
