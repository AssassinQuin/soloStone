using System;
using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;

// 改进型恐惧魔王（BT_304，引擎文件 Sets/League/BT_304.cs）：8 费 5/7 的稀有随从，恶魔，恶魔猎手和术士的双职业牌，
// 「嘲讽，亡语：召唤一个5/5并具有吸血的恐惧魔王。」
// 一张牌一组断言：卡表数值、绝望的恐惧魔王落在它死掉的位置上并带吸血、满场时用它腾出的位置、冒烟。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class BT_304Proof
{
    private const string Id = "BT_304", Token = "BT_304t";

    // 摆场面用的填充牌（MechanicProof 里的经典牌）：MechanicProof.Ogre、Wisp、Boar、Raptor、Taunt、Golem。
    private static readonly string[] Fillers = { MechanicProof.Ogre, MechanicProof.Wisp, MechanicProof.Boar, MechanicProof.Raptor, MechanicProof.Taunt, MechanicProof.Golem };

    [GroupProof("card-BT_304")]
    internal static void Run()
    {
        MechanicProof.Registered(Id, Token);
        Numbers();
        DreadlordWhereItDied();
        FullBoard();
        Smoke();
    }

    private static void Numbers()
    {
        var card = Cards.FromId(Id);
        Check(card.Type == CardType.MINION && card.Collectible && card.Cost == 8 && card[GameTag.ATK] == 5 && card[GameTag.HEALTH] == 7
            && card.Class == CardClass.WARLOCK && card.Rarity == Rarity.RARE && card[GameTag.DEATHRATTLE] == 1 && card[GameTag.TAUNT] == 1
            && card[GameTag.CARDRACE] == 15,
            $"Enhanced Dreadlord is an 8 mana 5/7 Warlock rare Demon with Taunt and a Deathrattle: {card.Cost} mana, {card[GameTag.ATK]}/{card[GameTag.HEALTH]}");
        var token = Cards.FromId(Token);
        Check(token.Type == CardType.MINION && !token.Collectible && token[GameTag.CARDRACE] == 15 && token.Cost == 5
            && token[GameTag.ATK] == 5 && token[GameTag.HEALTH] == 5 && token[GameTag.LIFESTEAL] == 1,
            $"Desperate Dreadlord is a 5 mana 5/5 Demon with Lifesteal: {token[GameTag.ATK]}/{token[GameTag.HEALTH]}, Lifesteal tag {token[GameTag.LIFESTEAL]}");
    }

    // 场上从左到右是 MechanicProof.Boar、改进型恐惧魔王、MechanicProof.Ogre、MechanicProof.Wisp：它死在第二个位置，绝望的恐惧魔王就落在那里。
    private static void DreadlordWhereItDied()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        LeagueCardsProof.Summon(player, MechanicProof.Ogre);
        LeagueCardsProof.Summon(player, MechanicProof.Wisp);
        MechanicProof.SetHand(player, Id, MechanicProof.Boar);
        game.DeathProcessingAndAuraUpdate();
        MechanicProof.Mana(player, 8);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        var lord = player.BoardZone[0];
        Check(lord.Card.Id == Id && lord.HasTaunt, "the Enhanced Dreadlord itself has Taunt");
        MechanicProof.Mana(player, 1);
        MechanicProof.Play(player, MechanicProof.InHand(player, MechanicProof.Boar));
        var minion = player.BoardZone[1];
        Check(player.BoardZone.Count == 4 && minion.Card.Id == Id,
            $"from the left: Boar, Enhanced Dreadlord, Ogre, Wisp: {Board(player)}");
        MechanicProof.Damage(game, minion, 7);
        Check(minion.Zone == player.GraveyardZone && player.BoardZone.Count == 4 && player.BoardZone[1].Card.Id == Token,
            $"the Desperate Dreadlord is summoned where the Enhanced Dreadlord died: {Board(player)}");
        var dreadlord = player.BoardZone[1];
        Check(dreadlord.AttackDamage == 5 && dreadlord.Health == 5 && dreadlord[GameTag.LIFESTEAL] == 1,
            $"the Desperate Dreadlord is a 5/5 with Lifesteal: {dreadlord.AttackDamage}/{dreadlord.Health}");
    }

    // 亡语在随从移出战场之后结算：场上七个随从时它死掉，腾出的位置正好给绝望的恐惧魔王，场上还是七个。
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
        var minion = player.BoardZone[0];
        Check(player.BoardZone.Count == 7 && player.BoardZone.IsFull && minion.Card.Id == Id,
            $"seven minions with the Enhanced Dreadlord on the left: {Board(player)}");
        MechanicProof.Damage(game, minion, 7);
        Check(player.BoardZone.Count == 7 && player.BoardZone[0].Card.Id == Token,
            $"the Desperate Dreadlord takes the slot the Enhanced Dreadlord left: {Board(player)}");
    }

    private static void Smoke()
    {
        var run = MechanicProof.Smoke("enhanced-dreadlord", new[] { Id }.Concat(MechanicProof.Classics).ToArray());
        Check(run.Played.GetValueOrDefault(Id) > 0, "Enhanced Dreadlord was played in the smoke games");
        Console.WriteLine("  Enhanced Dreadlord was played " + run.Played.GetValueOrDefault(Id) + " times in the smoke games");
    }

    private static string Board(Controller player) => string.Join(", ", player.BoardZone.Select(m => m.Card.Id));

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
