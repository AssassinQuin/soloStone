using System;
using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;

// 龙喉巡天者（BT_726，引擎文件 Sets/League/BT_726.cs）：6 费 5/6 的中立普通随从，龙，
// 「亡语：召唤一个3/4的龙骑士。」
// 一张牌一组断言：卡表数值、龙骑士落在它死掉的位置上、满场时用它腾出的位置、冒烟。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class BT_726Proof
{
    private const string Id = "BT_726", Token = "BT_726t";

    // 摆场面用的填充牌（MechanicProof 里的经典牌）：MechanicProof.Ogre、Wisp、Boar、Raptor、Taunt、Golem。
    private static readonly string[] Fillers = { MechanicProof.Ogre, MechanicProof.Wisp, MechanicProof.Boar, MechanicProof.Raptor, MechanicProof.Taunt, MechanicProof.Golem };

    [GroupProof("card-BT_726")]
    internal static void Run()
    {
        MechanicProof.Registered(Id, Token);
        Numbers();
        DragonriderWhereItDied();
        FullBoard();
        Smoke();
    }

    private static void Numbers()
    {
        var card = Cards.FromId(Id);
        Check(card.Type == CardType.MINION && card.Collectible && card.Cost == 6 && card[GameTag.ATK] == 5 && card[GameTag.HEALTH] == 6
            && card.Class == CardClass.NEUTRAL && card.Rarity == Rarity.COMMON && card[GameTag.DEATHRATTLE] == 1,
            $"Dragonmaw Sky Stalker is a 6 mana 5/6 neutral common with a Deathrattle: {card.Cost} mana, {card[GameTag.ATK]}/{card[GameTag.HEALTH]}");
        var token = Cards.FromId(Token);
        Check(token.Type == CardType.MINION && !token.Collectible && token.Cost == 3 && token[GameTag.ATK] == 3 && token[GameTag.HEALTH] == 4,
            $"Dragonrider is a 3 mana 3/4: {token[GameTag.ATK]}/{token[GameTag.HEALTH]}");
    }

    // 场上从左到右是 MechanicProof.Boar、龙喉巡天者、MechanicProof.Ogre、MechanicProof.Wisp：它死在第二个位置，龙骑士就落在那里。
    private static void DragonriderWhereItDied()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        LeagueCardsProof.Summon(player, MechanicProof.Ogre);
        LeagueCardsProof.Summon(player, MechanicProof.Wisp);
        MechanicProof.SetHand(player, Id, MechanicProof.Boar);
        game.DeathProcessingAndAuraUpdate();
        MechanicProof.Mana(player, 6);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        MechanicProof.Mana(player, 1);
        MechanicProof.Play(player, MechanicProof.InHand(player, MechanicProof.Boar));
        var minion = player.BoardZone[1];
        Check(player.BoardZone.Count == 4 && minion.Card.Id == Id,
            $"from the left: Boar, Dragonmaw Sky Stalker, Ogre, Wisp: {Board(player)}");
        MechanicProof.Damage(game, minion, 6);
        Check(minion.Zone == player.GraveyardZone && player.BoardZone.Count == 4 && player.BoardZone[1].Card.Id == Token,
            $"the Dragonrider is summoned where the Sky Stalker died: {Board(player)}");
        var rider = player.BoardZone[1];
        Check(rider.AttackDamage == 3 && rider.Health == 4, $"the Dragonrider is a 3/4: {rider.AttackDamage}/{rider.Health}");
    }

    // 亡语在随从移出战场之后结算：场上七个随从时它死掉，腾出的位置正好给龙骑士，场上还是七个。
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
            $"seven minions with the Sky Stalker on the left: {Board(player)}");
        MechanicProof.Damage(game, minion, 6);
        Check(player.BoardZone.Count == 7 && player.BoardZone[0].Card.Id == Token,
            $"the Dragonrider takes the slot the Sky Stalker left: {Board(player)}");
    }

    private static void Smoke()
    {
        var run = MechanicProof.Smoke("dragonmaw-sky-stalker", new[] { Id }.Concat(MechanicProof.Classics).ToArray());
        Check(run.Played.GetValueOrDefault(Id) > 0, "Dragonmaw Sky Stalker was played in the smoke games");
        Console.WriteLine("  Dragonmaw Sky Stalker was played " + run.Played.GetValueOrDefault(Id) + " times in the smoke games");
    }

    private static string Board(Controller player) => string.Join(", ", player.BoardZone.Select(m => m.Card.Id));

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
