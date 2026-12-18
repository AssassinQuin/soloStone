using System;
using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.SimpleTasks;

// 被诅咒的流浪者（BT_703，引擎文件 Sets/League/BT_703.cs）：7 费 7/5 的盗贼普通随从，
// 「亡语：召唤一个7/5并具有潜行的阴影。」
// 一张牌一组断言：卡表数值（本体和阴影）、阴影落在它死掉的位置上、六个在场时召唤得下、满场时正好腾出一个位置、
// 活着时被触发而场已满就不召唤、阴影带潜行、冒烟。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class BT_703Proof
{
    private const string Id = "BT_703", Token = "BT_703t";

    // 摆场面用的填充牌（MechanicProof 里的经典牌）。
    private static readonly string[] Fillers = { MechanicProof.Ogre, MechanicProof.Wisp, MechanicProof.Boar, MechanicProof.Raptor, MechanicProof.Taunt, MechanicProof.Golem };

    [GroupProof("card-BT_703")]
    internal static void Run()
    {
        MechanicProof.Registered(Id, Token);
        Numbers();
        ShadowWhereItDied();
        SixMinionsUp();
        FullBoard();
        AliveOnAFullBoard();
        Smoke();
    }

    private static void Numbers()
    {
        var card = Cards.FromId(Id);
        Check(card.Type == CardType.MINION && card.Collectible && card.Cost == 7 && card[GameTag.ATK] == 7 && card[GameTag.HEALTH] == 5
            && card.Class == CardClass.ROGUE && card.Rarity == Rarity.COMMON && card[GameTag.DEATHRATTLE] == 1,
            $"Cursed Vagrant is a 7 mana 7/5 Rogue common with a Deathrattle: {card.Cost} mana, {card[GameTag.ATK]}/{card[GameTag.HEALTH]}");
        var token = Cards.FromId(Token);
        Check(token.Type == CardType.MINION && !token.Collectible && token[GameTag.STEALTH] == 1
            && token[GameTag.ATK] == 7 && token[GameTag.HEALTH] == 5,
            $"the Cursed Shadow is a 7/5 with Stealth: {token[GameTag.ATK]}/{token[GameTag.HEALTH]}");
    }

    // 它在场，左边再摆一个 MechanicProof.Boar：死掉后阴影落在它的位置上，7/5、带潜行。
    private static void ShadowWhereItDied()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        LeagueCardsProof.Summon(player, MechanicProof.Ogre);
        MechanicProof.SetHand(player, Id, MechanicProof.Boar);
        game.DeathProcessingAndAuraUpdate();
        MechanicProof.Mana(player, 7);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        MechanicProof.Mana(player, 1);
        MechanicProof.Play(player, MechanicProof.InHand(player, MechanicProof.Boar));
        var minion = player.BoardZone[1];
        Check(player.BoardZone.Count == 3 && minion.Card.Id == Id, $"from the left: Boar, Cursed Vagrant, Ogre: {Board(player)}");
        MechanicProof.Damage(game, minion, 5);
        Check(player.BoardZone.Count == 3 && player.BoardZone[1].Card.Id == Token,
            $"the Cursed Shadow is summoned where the Cursed Vagrant died: {Board(player)}");
        var shadow = player.BoardZone[1];
        Check(shadow.AttackDamage == 7 && shadow.Health == 5 && shadow.HasStealth,
            $"the Cursed Shadow is a 7/5 with Stealth: {shadow.AttackDamage}/{shadow.Health}");
    }

    // 六个随从在场（它和五个填充牌）：死掉后腾出一个位置，阴影召唤得下，场上七个。
    private static void SixMinionsUp()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        MechanicProof.SetHand(player, Id);
        game.DeathProcessingAndAuraUpdate();
        MechanicProof.Mana(player, 7);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        foreach (string filler in Fillers.Take(5))
            LeagueCardsProof.Summon(player, filler);
        Check(player.BoardZone.Count == 6 && player.BoardZone[0].Card.Id == Id, $"six minions with the Cursed Vagrant on the left: {Board(player)}");
        MechanicProof.Damage(game, player.BoardZone[0], 5);
        Check(player.BoardZone.Count == 6 && player.BoardZone[0].Card.Id == Token,
            $"the Cursed Shadow fits: {Board(player)}");
    }

    // 亡语在随从移出战场之后结算：七个随从在场时它死掉，只腾出一个位置，阴影正好放得下。
    private static void FullBoard()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        MechanicProof.SetHand(player, Id);
        game.DeathProcessingAndAuraUpdate();
        MechanicProof.Mana(player, 7);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        foreach (string filler in Fillers)
            LeagueCardsProof.Summon(player, filler);
        Check(player.BoardZone.Count == 7 && player.BoardZone.IsFull && player.BoardZone[0].Card.Id == Id,
            $"seven minions with the Cursed Vagrant on the left: {Board(player)}");
        MechanicProof.Damage(game, player.BoardZone[0], 5);
        Check(player.BoardZone.Count == 7 && player.BoardZone[0].Card.Id == Token
            && player.BoardZone.Count(m => m.Card.Id == Token) == 1,
            $"one Cursed Shadow takes the slot the Cursed Vagrant left: {Board(player)}");
    }

    // 本体还在场上、场已满时被触发亡语：不召唤，也不挡后面的动作。
    private static void AliveOnAFullBoard()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        MechanicProof.SetHand(player, Id);
        game.DeathProcessingAndAuraUpdate();
        MechanicProof.Mana(player, 7);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        foreach (string filler in Fillers)
            LeagueCardsProof.Summon(player, filler);
        var minion = player.BoardZone[0];
        new ActivateDeathrattleTask(EntityType.TARGET).Process(game, player, minion, minion);
        game.ProcessTasks();
        Check(player.BoardZone.Count == 7 && ReferenceEquals(player.BoardZone[0], minion)
            && player.BoardZone.All(m => m.Card.Id != Token),
            $"nothing is summoned while the Cursed Vagrant is alive on a full board: {Board(player)}");
        MechanicProof.EndTurn(player);
        Check(ReferenceEquals(game.CurrentPlayer, game.Player2), "the turn passes to player 2 afterwards");
    }

    private static void Smoke()
    {
        var run = MechanicProof.Smoke("cursed-vagrant", new[] { Id }.Concat(MechanicProof.Classics).ToArray());
        Check(run.Played.GetValueOrDefault(Id) > 0, "Cursed Vagrant was played in the smoke games");
        Console.WriteLine("  Cursed Vagrant was played " + run.Played.GetValueOrDefault(Id) + " times in the smoke games");
    }

    private static string Board(Controller player) => string.Join(", ", player.BoardZone.Select(m => m.Card.Id));

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
