using System;
using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.SimpleTasks;

// 火圈鬼母（DMF_533，引擎文件 Sets/League/DMF_533.cs）：6 费 6/4 的术士普通随从，恶魔，
// 「嘲讽，亡语：召唤两个3/2的小鬼。」
// 一张牌一组断言：卡表数值、两个火焰小鬼落在它死掉的位置上、六个在场时两个都召唤得下、满场时只召唤得下一个、
// 活着时被触发而场已满就不召唤、冒烟。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class DMF_533Proof
{
    private const string Id = "DMF_533", Token = "DMF_533t";

    // 摆场面用的填充牌（MechanicProof 里的经典牌）：MechanicProof.Ogre、Wisp、Boar、Raptor、Taunt、Golem。
    private static readonly string[] Fillers = { MechanicProof.Ogre, MechanicProof.Wisp, MechanicProof.Boar, MechanicProof.Raptor, MechanicProof.Taunt, MechanicProof.Golem };

    [GroupProof("card-DMF_533")]
    internal static void Run()
    {
        MechanicProof.Registered(Id, Token);
        Numbers();
        TwoImpsWhereItDied();
        SixMinionsUp();
        FullBoard();
        AliveOnAFullBoard();
        Smoke();
    }

    private static void Numbers()
    {
        var card = Cards.FromId(Id);
        Check(card.Type == CardType.MINION && card.Collectible && card.Cost == 6 && card[GameTag.ATK] == 6 && card[GameTag.HEALTH] == 4
            && card.Class == CardClass.WARLOCK && card.Rarity == Rarity.COMMON && card[GameTag.DEATHRATTLE] == 1 && card[GameTag.TAUNT] == 1
            && card[GameTag.CARDRACE] == 15,
            $"Ring Matron is a 6 mana 6/4 Warlock common Demon with Taunt and a Deathrattle: {card.Cost} mana, {card[GameTag.ATK]}/{card[GameTag.HEALTH]}");
        var token = Cards.FromId(Token);
        Check(token.Type == CardType.MINION && !token.Collectible && token[GameTag.CARDRACE] == 15 && token.Cost == 2
            && token[GameTag.ATK] == 3 && token[GameTag.HEALTH] == 2,
            $"Fiery Imp is a 2 mana 3/2 Demon: {token[GameTag.ATK]}/{token[GameTag.HEALTH]}");
    }

    // 它在场，左边再摆一个 MechanicProof.Boar：死掉后两个火焰小鬼都落在它的位置上。
    private static void TwoImpsWhereItDied()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        LeagueCardsProof.Summon(player, MechanicProof.Ogre);
        MechanicProof.SetHand(player, Id, MechanicProof.Boar);
        game.DeathProcessingAndAuraUpdate();
        MechanicProof.Mana(player, 6);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        var matron = player.BoardZone[0];
        Check(matron.Card.Id == Id && matron.HasTaunt, "the Ring Matron itself has Taunt");
        MechanicProof.Mana(player, 1);
        MechanicProof.Play(player, MechanicProof.InHand(player, MechanicProof.Boar));
        var minion = player.BoardZone[1];
        Check(player.BoardZone.Count == 3 && minion.Card.Id == Id, $"from the left: Boar, Ring Matron, Ogre: {Board(player)}");
        MechanicProof.Damage(game, minion, 4);
        Check(minion.Zone == player.GraveyardZone && player.BoardZone.Count == 4
            && player.BoardZone[1].Card.Id == Token && player.BoardZone[2].Card.Id == Token,
            $"two Fiery Imps are summoned where the Ring Matron died: {Board(player)}");
        var imp = player.BoardZone[1];
        Check(imp.AttackDamage == 3 && imp.Health == 2, $"the Fiery Imp is a 3/2: {imp.AttackDamage}/{imp.Health}");
    }

    // 六个随从在场（它和五个填充牌）：死掉后腾出一个位置，两个都召唤得下，场上七个。
    private static void SixMinionsUp()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        MechanicProof.SetHand(player, Id);
        game.DeathProcessingAndAuraUpdate();
        MechanicProof.Mana(player, 6);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        foreach (string filler in Fillers.Take(5))
            LeagueCardsProof.Summon(player, filler);
        Check(player.BoardZone.Count == 6 && player.BoardZone[0].Card.Id == Id, $"six minions with the Ring Matron on the left: {Board(player)}");
        MechanicProof.Damage(game, player.BoardZone[0], 4);
        Check(player.BoardZone.Count == 7 && player.BoardZone[0].Card.Id == Token && player.BoardZone[1].Card.Id == Token,
            $"both Fiery Imps fit: {Board(player)}");
    }

    // 亡语在随从移出战场之后结算：七个随从在场时它死掉，只腾出一个位置，只召唤得下一个火焰小鬼。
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
        Check(player.BoardZone.Count == 7 && player.BoardZone.IsFull && player.BoardZone[0].Card.Id == Id,
            $"seven minions with the Ring Matron on the left: {Board(player)}");
        MechanicProof.Damage(game, player.BoardZone[0], 4);
        Check(player.BoardZone.Count == 7 && player.BoardZone.Count(m => m.Card.Id == Token) == 1 && player.BoardZone[0].Card.Id == Token,
            $"one Fiery Imp takes the slot the Ring Matron left: {Board(player)}");
    }

    // 本体还在场上、场已满时被触发亡语（恩佐斯的操纵 BE_017t4 那样的触发）：不召唤，也不挡住后面的动作。
    private static void AliveOnAFullBoard()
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
        new ActivateDeathrattleTask(EntityType.TARGET).Process(game, player, minion, minion);
        game.ProcessTasks();
        Check(player.BoardZone.Count == 7 && ReferenceEquals(player.BoardZone[0], minion) && player.BoardZone.All(m => m.Card.Id != Token),
            $"nothing is summoned while the Ring Matron is alive on a full board: {Board(player)}");
        MechanicProof.EndTurn(player);
        Check(ReferenceEquals(game.CurrentPlayer, game.Player2), "the turn passes to player 2 afterwards");
    }

    private static void Smoke()
    {
        var run = MechanicProof.Smoke("ring-matron", new[] { Id }.Concat(MechanicProof.Classics).ToArray());
        Check(run.Played.GetValueOrDefault(Id) > 0, "Ring Matron was played in the smoke games");
        Console.WriteLine("  Ring Matron was played " + run.Played.GetValueOrDefault(Id) + " times in the smoke games");
    }

    private static string Board(Controller player) => string.Join(", ", player.BoardZone.Select(m => m.Card.Id));

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
