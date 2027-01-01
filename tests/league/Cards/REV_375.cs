using System;
using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;

// 石裔干将（REV_375，引擎文件 Sets/League/REV_375.cs）：10 费 8/8 的中立普通随从，
// 「突袭，亡语：召唤一只8/8并具有突袭的墓翼蝠。」
// 一张牌一组断言：卡表数值、墓翼蝠落在它死掉的位置上并带突袭、满场时用它腾出的位置、冒烟。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class REV_375Proof
{
    private const string Id = "REV_375", Token = "REV_375t";

    // 摆场面用的填充牌（MechanicProof 里的经典牌）：MechanicProof.Ogre、Wisp、Boar、Raptor、Taunt、Golem。
    private static readonly string[] Fillers = { MechanicProof.Ogre, MechanicProof.Wisp, MechanicProof.Boar, MechanicProof.Raptor, MechanicProof.Taunt, MechanicProof.Golem };

    [GroupProof("card-REV_375")]
    internal static void Run()
    {
        MechanicProof.Registered(Id, Token);
        Numbers();
        GravewingWhereItDied();
        FullBoard();
        Smoke();
    }

    private static void Numbers()
    {
        var card = Cards.FromId(Id);
        Check(card.Type == CardType.MINION && card.Collectible && card.Cost == 10 && card[GameTag.ATK] == 8 && card[GameTag.HEALTH] == 8
            && card.Class == CardClass.NEUTRAL && card.Rarity == Rarity.COMMON && card[GameTag.DEATHRATTLE] == 1 && card[GameTag.RUSH] == 1,
            $"Stoneborn General is a 10 mana 8/8 neutral common with Rush and a Deathrattle: {card.Cost} mana, {card[GameTag.ATK]}/{card[GameTag.HEALTH]}");
        var token = Cards.FromId(Token);
        Check(token.Type == CardType.MINION && !token.Collectible && token.Cost == 8 && token[GameTag.ATK] == 8 && token[GameTag.HEALTH] == 8
            && token[GameTag.RUSH] == 1,
            $"Gravewing is an 8 mana 8/8 with Rush: {token[GameTag.ATK]}/{token[GameTag.HEALTH]}, Rush tag {token[GameTag.RUSH]}");
    }

    // 场上从左到右是 MechanicProof.Boar、石裔干将、MechanicProof.Ogre、MechanicProof.Wisp：它死在第二个位置，墓翼蝠就落在那里。
    private static void GravewingWhereItDied()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        LeagueCardsProof.Summon(player, MechanicProof.Ogre);
        LeagueCardsProof.Summon(player, MechanicProof.Wisp);
        MechanicProof.SetHand(player, Id, MechanicProof.Boar);
        game.DeathProcessingAndAuraUpdate();
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        var general = player.BoardZone[0];
        Check(general.Card.Id == Id && general[GameTag.RUSH] == 1, "the Stoneborn General itself has Rush");
        MechanicProof.Mana(player, 1);
        MechanicProof.Play(player, MechanicProof.InHand(player, MechanicProof.Boar));
        var minion = player.BoardZone[1];
        Check(player.BoardZone.Count == 4 && minion.Card.Id == Id,
            $"from the left: Boar, Stoneborn General, Ogre, Wisp: {Board(player)}");
        MechanicProof.Damage(game, minion, 8);
        Check(minion.Zone == player.GraveyardZone && player.BoardZone.Count == 4 && player.BoardZone[1].Card.Id == Token,
            $"the Gravewing is summoned where the Stoneborn General died: {Board(player)}");
        var wing = player.BoardZone[1];
        Check(wing.AttackDamage == 8 && wing.Health == 8 && wing[GameTag.RUSH] == 1,
            $"the Gravewing is an 8/8 with Rush: {wing.AttackDamage}/{wing.Health}");
    }

    // 亡语在随从移出战场之后结算：场上七个随从时它死掉，腾出的位置正好给墓翼蝠，场上还是七个。
    private static void FullBoard()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        MechanicProof.SetHand(player, Id);
        game.DeathProcessingAndAuraUpdate();
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        foreach (string filler in Fillers)
            LeagueCardsProof.Summon(player, filler);
        var minion = player.BoardZone[0];
        Check(player.BoardZone.Count == 7 && player.BoardZone.IsFull && minion.Card.Id == Id,
            $"seven minions with the Stoneborn General on the left: {Board(player)}");
        MechanicProof.Damage(game, minion, 8);
        Check(player.BoardZone.Count == 7 && player.BoardZone[0].Card.Id == Token,
            $"the Gravewing takes the slot the Stoneborn General left: {Board(player)}");
    }

    private static void Smoke()
    {
        var run = MechanicProof.Smoke("stoneborn-general", new[] { Id }.Concat(MechanicProof.Classics).ToArray(), seeds: 32);
        Check(run.Played.GetValueOrDefault(Id) > 0, "Stoneborn General was played in the smoke games");
        Console.WriteLine("  Stoneborn General was played " + run.Played.GetValueOrDefault(Id) + " times in the smoke games");
    }

    private static string Board(Controller player) => string.Join(", ", player.BoardZone.Select(m => m.Card.Id));

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
