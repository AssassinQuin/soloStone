using System;
using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;

// 沼泽兽（REV_012，引擎文件 Sets/League/REV_012.cs）：6 费 3/6 的中立普通随从，
// 「嘲讽，亡语：召唤一滩2/4并具有嘲讽的泥浆。」
// 一张牌一组断言：卡表数值、泥浆落在它死掉的位置上并带嘲讽、满场时用它腾出的位置、冒烟。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class REV_012Proof
{
    private const string Id = "REV_012", Token = "REV_012t";

    // 摆场面用的填充牌（MechanicProof 里的经典牌）：MechanicProof.Ogre、Wisp、Boar、Raptor、Taunt、Golem。
    private static readonly string[] Fillers = { MechanicProof.Ogre, MechanicProof.Wisp, MechanicProof.Boar, MechanicProof.Raptor, MechanicProof.Taunt, MechanicProof.Golem };

    [GroupProof("card-REV_012")]
    internal static void Run()
    {
        MechanicProof.Registered(Id, Token);
        Numbers();
        MuckmareWhereItDied();
        FullBoard();
        Smoke();
    }

    private static void Numbers()
    {
        var card = Cards.FromId(Id);
        Check(card.Type == CardType.MINION && card.Collectible && card.Cost == 6 && card[GameTag.ATK] == 3 && card[GameTag.HEALTH] == 6
            && card.Class == CardClass.NEUTRAL && card.Rarity == Rarity.COMMON && card[GameTag.DEATHRATTLE] == 1 && card[GameTag.TAUNT] == 1,
            $"Bog Beast is a 6 mana 3/6 neutral common with Taunt and a Deathrattle: {card.Cost} mana, {card[GameTag.ATK]}/{card[GameTag.HEALTH]}");
        var token = Cards.FromId(Token);
        Check(token.Type == CardType.MINION && !token.Collectible && token.Cost == 3 && token[GameTag.ATK] == 2 && token[GameTag.HEALTH] == 4
            && token[GameTag.TAUNT] == 1,
            $"Muckmare is a 3 mana 2/4 with Taunt: {token[GameTag.ATK]}/{token[GameTag.HEALTH]}, Taunt tag {token[GameTag.TAUNT]}");
    }

    // 场上从左到右是 MechanicProof.Boar、沼泽兽、MechanicProof.Ogre、MechanicProof.Wisp：它死在第二个位置，泥浆就落在那里。
    private static void MuckmareWhereItDied()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        LeagueCardsProof.Summon(player, MechanicProof.Ogre);
        LeagueCardsProof.Summon(player, MechanicProof.Wisp);
        MechanicProof.SetHand(player, Id, MechanicProof.Boar);
        game.DeathProcessingAndAuraUpdate();
        MechanicProof.Mana(player, 6);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        var beast = player.BoardZone[0];
        Check(beast.Card.Id == Id && beast.HasTaunt, "the Bog Beast itself has Taunt");
        MechanicProof.Mana(player, 1);
        MechanicProof.Play(player, MechanicProof.InHand(player, MechanicProof.Boar));
        var minion = player.BoardZone[1];
        Check(player.BoardZone.Count == 4 && minion.Card.Id == Id,
            $"from the left: Boar, Bog Beast, Ogre, Wisp: {Board(player)}");
        MechanicProof.Damage(game, minion, 6);
        Check(minion.Zone == player.GraveyardZone && player.BoardZone.Count == 4 && player.BoardZone[1].Card.Id == Token,
            $"the Muckmare is summoned where the Bog Beast died: {Board(player)}");
        var muck = player.BoardZone[1];
        Check(muck.AttackDamage == 2 && muck.Health == 4 && muck.HasTaunt,
            $"the Muckmare is a 2/4 with Taunt: {muck.AttackDamage}/{muck.Health}");
    }

    // 亡语在随从移出战场之后结算：场上七个随从时它死掉，腾出的位置正好给泥浆，场上还是七个。
    private static void FullBoard()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        MechanicProof.SetHand(player, Id);
        game.DeathProcessingAndAuraUpdate();
        MechanicProof.Mana(player, 6);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        foreach (string filler in Fillers)
            LeagueCardsProof.Summon(player, filler);
        var minion = player.BoardZone[0];
        Check(player.BoardZone.Count == 7 && player.BoardZone.IsFull && minion.Card.Id == Id,
            $"seven minions with the Bog Beast on the left: {Board(player)}");
        MechanicProof.Damage(game, minion, 6);
        Check(player.BoardZone.Count == 7 && player.BoardZone[0].Card.Id == Token,
            $"the Muckmare takes the slot the Bog Beast left: {Board(player)}");
    }

    private static void Smoke()
    {
        var run = MechanicProof.Smoke("bog-beast", new[] { Id }.Concat(MechanicProof.Classics).ToArray());
        Check(run.Played.GetValueOrDefault(Id) > 0, "Bog Beast was played in the smoke games");
        Console.WriteLine("  Bog Beast was played " + run.Played.GetValueOrDefault(Id) + " times in the smoke games");
    }

    private static string Board(Controller player) => string.Join(", ", player.BoardZone.Select(m => m.Card.Id));

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
