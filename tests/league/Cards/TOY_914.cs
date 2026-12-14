using System;
using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;

// 邪鬼皇后（TOY_914，引擎文件 Sets/League/TOY_914.cs）：8 费 4/4 的术士普通随从，恶魔，
// 「嘲讽，亡语：召唤两个4/6并具有嘲讽的骑士。」
// 一张牌一组断言：卡表数值、两个卑劣骑士落在它死掉的位置上并带嘲讽、六个在场时两个都召唤得下、满场时只召唤得下一个、冒烟。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class TOY_914Proof
{
    private const string Id = "TOY_914", Token = "TOY_914t";

    // 摆场面用的填充牌（MechanicProof 里的经典牌）：MechanicProof.Ogre、Wisp、Boar、Raptor、Taunt、Golem。
    private static readonly string[] Fillers = { MechanicProof.Ogre, MechanicProof.Wisp, MechanicProof.Boar, MechanicProof.Raptor, MechanicProof.Taunt, MechanicProof.Golem };

    [GroupProof("card-TOY_914")]
    internal static void Run()
    {
        MechanicProof.Registered(Id, Token);
        Numbers();
        TwoKnightsWhereItDied();
        SixMinionsUp();
        FullBoard();
        Smoke();
    }

    private static void Numbers()
    {
        var card = Cards.FromId(Id);
        Check(card.Type == CardType.MINION && card.Collectible && card.Cost == 8 && card[GameTag.ATK] == 4 && card[GameTag.HEALTH] == 4
            && card.Class == CardClass.WARLOCK && card.Rarity == Rarity.COMMON && card[GameTag.DEATHRATTLE] == 1 && card[GameTag.TAUNT] == 1
            && card[GameTag.CARDRACE] == 15,
            $"Wretched Queen is an 8 mana 4/4 Warlock common Demon with Taunt and a Deathrattle: {card.Cost} mana, {card[GameTag.ATK]}/{card[GameTag.HEALTH]}");
        var token = Cards.FromId(Token);
        Check(token.Type == CardType.MINION && !token.Collectible && token[GameTag.CARDRACE] == 15 && token.Cost == 5
            && token[GameTag.ATK] == 4 && token[GameTag.HEALTH] == 6 && token[GameTag.TAUNT] == 1,
            $"Ignoble Knight is a 5 mana 4/6 Demon with Taunt: {token[GameTag.ATK]}/{token[GameTag.HEALTH]}, Taunt tag {token[GameTag.TAUNT]}");
    }

    // 它在场，左边再摆一个 MechanicProof.Boar：死掉后两个卑劣骑士都落在它的位置上。
    private static void TwoKnightsWhereItDied()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        LeagueCardsProof.Summon(player, MechanicProof.Ogre);
        MechanicProof.SetHand(player, Id, MechanicProof.Boar);
        game.DeathProcessingAndAuraUpdate();
        MechanicProof.Mana(player, 8);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        var queen = player.BoardZone[0];
        Check(queen.Card.Id == Id && queen.HasTaunt, "the Wretched Queen itself has Taunt");
        MechanicProof.Mana(player, 1);
        MechanicProof.Play(player, MechanicProof.InHand(player, MechanicProof.Boar));
        var minion = player.BoardZone[1];
        Check(player.BoardZone.Count == 3 && minion.Card.Id == Id, $"from the left: Boar, Wretched Queen, Ogre: {Board(player)}");
        MechanicProof.Damage(game, minion, 4);
        Check(minion.Zone == player.GraveyardZone && player.BoardZone.Count == 4
            && player.BoardZone[1].Card.Id == Token && player.BoardZone[2].Card.Id == Token,
            $"two Ignoble Knights are summoned where the Wretched Queen died: {Board(player)}");
        var knight = player.BoardZone[1];
        Check(knight.AttackDamage == 4 && knight.Health == 6 && knight.HasTaunt,
            $"the Ignoble Knight is a 4/6 with Taunt: {knight.AttackDamage}/{knight.Health}");
    }

    // 六个随从在场（它和五个填充牌）：死掉后腾出一个位置，两个都召唤得下，场上七个。
    private static void SixMinionsUp()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        MechanicProof.SetHand(player, Id);
        game.DeathProcessingAndAuraUpdate();
        MechanicProof.Mana(player, 8);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        foreach (string filler in Fillers.Take(5))
            LeagueCardsProof.Summon(player, filler);
        Check(player.BoardZone.Count == 6 && player.BoardZone[0].Card.Id == Id, $"six minions with the Wretched Queen on the left: {Board(player)}");
        MechanicProof.Damage(game, player.BoardZone[0], 4);
        Check(player.BoardZone.Count == 7 && player.BoardZone[0].Card.Id == Token && player.BoardZone[1].Card.Id == Token,
            $"both Ignoble Knights fit: {Board(player)}");
    }

    // 亡语在随从移出战场之后结算：七个随从在场时它死掉，只腾出一个位置，只召唤得下一个卑劣骑士。
    private static void FullBoard()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        MechanicProof.SetHand(player, Id);
        game.DeathProcessingAndAuraUpdate();
        MechanicProof.Mana(player, 8);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        foreach (string filler in Fillers)
            LeagueCardsProof.Summon(player, filler);
        Check(player.BoardZone.Count == 7 && player.BoardZone.IsFull && player.BoardZone[0].Card.Id == Id,
            $"seven minions with the Wretched Queen on the left: {Board(player)}");
        MechanicProof.Damage(game, player.BoardZone[0], 4);
        Check(player.BoardZone.Count == 7 && player.BoardZone.Count(m => m.Card.Id == Token) == 1 && player.BoardZone[0].Card.Id == Token,
            $"one Ignoble Knight takes the slot the Wretched Queen left: {Board(player)}");
    }

    private static void Smoke()
    {
        var run = MechanicProof.Smoke("wretched-queen", new[] { Id }.Concat(MechanicProof.Classics).ToArray());
        Check(run.Played.GetValueOrDefault(Id) > 0, "Wretched Queen was played in the smoke games");
        Console.WriteLine("  Wretched Queen was played " + run.Played.GetValueOrDefault(Id) + " times in the smoke games");
    }

    private static string Board(Controller player) => string.Join(", ", player.BoardZone.Select(m => m.Card.Id));

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
