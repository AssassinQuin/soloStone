using System;
using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;

// 淤泥喷射者（WON_128，引擎文件 Sets/League/WON_128.cs）：5 费 3/6 的中立稀有随从，亡灵，
// 「嘲讽，亡语：召唤一个1/2并具有嘲讽的泥浆怪。」
// 一张牌一组断言：卡表数值、腐臭软泥落在它死掉的位置上并带嘲讽、满场时用它腾出的位置、冒烟。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class WON_128Proof
{
    private const string Id = "WON_128", Token = "WON_128t";

    // 摆场面用的填充牌（MechanicProof 里的经典牌）：MechanicProof.Ogre、Wisp、Boar、Raptor、Taunt、Golem。
    private static readonly string[] Fillers = { MechanicProof.Ogre, MechanicProof.Wisp, MechanicProof.Boar, MechanicProof.Raptor, MechanicProof.Taunt, MechanicProof.Golem };

    [GroupProof("card-WON_128")]
    internal static void Run()
    {
        MechanicProof.Registered(Id, Token);
        Numbers();
        SlimeWhereItDied();
        FullBoard();
        Smoke();
    }

    private static void Numbers()
    {
        var card = Cards.FromId(Id);
        Check(card.Type == CardType.MINION && card.Collectible && card.Cost == 5 && card[GameTag.ATK] == 3 && card[GameTag.HEALTH] == 6
            && card.Class == CardClass.NEUTRAL && card.Rarity == Rarity.RARE && card[GameTag.DEATHRATTLE] == 1 && card[GameTag.TAUNT] == 1,
            $"this Sludge Belcher (WON_128) is a 5 mana 3/6 neutral rare with Taunt and a Deathrattle: {card.Cost} mana, {card[GameTag.ATK]}/{card[GameTag.HEALTH]}");
        var token = Cards.FromId(Token);
        Check(token.Type == CardType.MINION && !token.Collectible && token.Cost == 1 && token[GameTag.ATK] == 1 && token[GameTag.HEALTH] == 2
            && token[GameTag.TAUNT] == 1,
            $"Putrid Slime is a 1 mana 1/2 with Taunt: {token[GameTag.ATK]}/{token[GameTag.HEALTH]}, Taunt tag {token[GameTag.TAUNT]}");
    }

    // 场上从左到右是 MechanicProof.Boar、淤泥喷射者、MechanicProof.Ogre、MechanicProof.Wisp：它死在第二个位置，腐臭软泥就落在那里。
    private static void SlimeWhereItDied()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        LeagueCardsProof.Summon(player, MechanicProof.Ogre);
        LeagueCardsProof.Summon(player, MechanicProof.Wisp);
        MechanicProof.SetHand(player, Id, MechanicProof.Boar);
        game.DeathProcessingAndAuraUpdate();
        MechanicProof.Mana(player, 5);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        var belcher = player.BoardZone[0];
        Check(belcher.Card.Id == Id && belcher.HasTaunt, "the Sludge Belcher itself has Taunt");
        MechanicProof.Mana(player, 1);
        MechanicProof.Play(player, MechanicProof.InHand(player, MechanicProof.Boar));
        var minion = player.BoardZone[1];
        Check(player.BoardZone.Count == 4 && minion.Card.Id == Id,
            $"from the left: Boar, Sludge Belcher, Ogre, Wisp: {Board(player)}");
        MechanicProof.Damage(game, minion, 6);
        Check(minion.Zone == player.GraveyardZone && player.BoardZone.Count == 4 && player.BoardZone[1].Card.Id == Token,
            $"the Putrid Slime is summoned where the Sludge Belcher died: {Board(player)}");
        var slime = player.BoardZone[1];
        Check(slime.AttackDamage == 1 && slime.Health == 2 && slime.HasTaunt,
            $"the Putrid Slime is a 1/2 with Taunt: {slime.AttackDamage}/{slime.Health}");
    }

    // 亡语在随从移出战场之后结算：场上七个随从时它死掉，腾出的位置正好给腐臭软泥，场上还是七个。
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
        var minion = player.BoardZone[0];
        Check(player.BoardZone.Count == 7 && player.BoardZone.IsFull && minion.Card.Id == Id,
            $"seven minions with the Sludge Belcher on the left: {Board(player)}");
        MechanicProof.Damage(game, minion, 6);
        Check(player.BoardZone.Count == 7 && player.BoardZone[0].Card.Id == Token,
            $"the Putrid Slime takes the slot the Sludge Belcher left: {Board(player)}");
    }

    private static void Smoke()
    {
        var run = MechanicProof.Smoke("sludge-belcher-wonders", new[] { Id }.Concat(MechanicProof.Classics).ToArray());
        Check(run.Played.GetValueOrDefault(Id) > 0, "Sludge Belcher (WON_128) was played in the smoke games");
        Console.WriteLine("  Sludge Belcher (WON_128) was played " + run.Played.GetValueOrDefault(Id) + " times in the smoke games");
    }

    private static string Board(Controller player) => string.Join(", ", player.BoardZone.Select(m => m.Card.Id));

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
