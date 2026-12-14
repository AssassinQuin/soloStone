using System;
using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.SimpleTasks;

// 火刃侍僧（BAR_072，引擎文件 Sets/League/BAR_072.cs）：5 费 1/1 的中立稀有随从，
// 「亡语：召唤一个5/8并具有嘲讽的恶魔生物。」
// 一张牌一组断言：卡表数值、恶魔生物落在它死掉的位置上、满场时用它腾出的位置、活着时被触发而场已满就不召唤、冒烟。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class BAR_072Proof
{
    private const string Id = "BAR_072", Token = "BAR_072t";

    // 摆场面用的填充牌（MechanicProof 里的经典牌）：MechanicProof.Ogre、Wisp、Boar、Raptor、Taunt、Golem。
    private static readonly string[] Fillers = { MechanicProof.Ogre, MechanicProof.Wisp, MechanicProof.Boar, MechanicProof.Raptor, MechanicProof.Taunt, MechanicProof.Golem };

    [GroupProof("card-BAR_072")]
    internal static void Run()
    {
        MechanicProof.Registered(Id, Token);
        Numbers();
        DemonspawnWhereItDied();
        FullBoard();
        AliveOnAFullBoard();
        Smoke();
    }

    private static void Numbers()
    {
        var card = Cards.FromId(Id);
        Check(card.Type == CardType.MINION && card.Collectible && card.Cost == 5 && card[GameTag.ATK] == 1 && card[GameTag.HEALTH] == 1
            && card.Class == CardClass.NEUTRAL && card.Rarity == Rarity.RARE && card[GameTag.DEATHRATTLE] == 1,
            $"Burning Blade Acolyte is a 5 mana 1/1 neutral rare with a Deathrattle: {card.Cost} mana, {card[GameTag.ATK]}/{card[GameTag.HEALTH]}");
        var token = Cards.FromId(Token);
        Check(token.Type == CardType.MINION && !token.Collectible && token[GameTag.CARDRACE] == 15 && token.Cost == 6
            && token[GameTag.ATK] == 5 && token[GameTag.HEALTH] == 8 && token[GameTag.TAUNT] == 1,
            $"Demonspawn is a 6 mana 5/8 Demon with Taunt: {token[GameTag.ATK]}/{token[GameTag.HEALTH]}, Taunt tag {token[GameTag.TAUNT]}");
    }

    // 场上从左到右是 MechanicProof.Boar、火刃侍僧、MechanicProof.Ogre、MechanicProof.Wisp：它死在第二个位置，恶魔生物就落在那里。
    private static void DemonspawnWhereItDied()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        LeagueCardsProof.Summon(player, MechanicProof.Ogre);
        LeagueCardsProof.Summon(player, MechanicProof.Wisp);
        MechanicProof.SetHand(player, Id, MechanicProof.Boar);
        game.DeathProcessingAndAuraUpdate();
        MechanicProof.Mana(player, 5);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        MechanicProof.Mana(player, 1);
        MechanicProof.Play(player, MechanicProof.InHand(player, MechanicProof.Boar));
        var minion = player.BoardZone[1];
        Check(player.BoardZone.Count == 4 && minion.Card.Id == Id,
            $"from the left: Boar, Burning Blade Acolyte, Ogre, Wisp: {Board(player)}");
        MechanicProof.Damage(game, minion, 1);
        Check(minion.Zone == player.GraveyardZone && player.BoardZone.Count == 4 && player.BoardZone[1].Card.Id == Token,
            $"the Demonspawn is summoned where the Acolyte died: {Board(player)}");
        var demon = player.BoardZone[1];
        Check(demon.AttackDamage == 5 && demon.Health == 8 && demon.HasTaunt,
            $"the Demonspawn is a 5/8 with Taunt: {demon.AttackDamage}/{demon.Health}");
    }

    // 亡语在随从移出战场之后结算：场上七个随从时它死掉，腾出的位置正好给恶魔生物，场上还是七个。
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
            $"seven minions with the Acolyte on the left: {Board(player)}");
        MechanicProof.Damage(game, minion, 1);
        Check(player.BoardZone.Count == 7 && player.BoardZone[0].Card.Id == Token,
            $"the Demonspawn takes the slot the Acolyte left: {Board(player)}");
    }

    // 本体还在场上、场已满时被触发亡语（恩佐斯的操纵 BE_017t4 那样的触发）：不召唤，也不挡住后面的动作。
    private static void AliveOnAFullBoard()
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
        new ActivateDeathrattleTask(EntityType.TARGET).Process(game, player, minion, minion);
        game.ProcessTasks();
        Check(player.BoardZone.Count == 7 && ReferenceEquals(player.BoardZone[0], minion) && player.BoardZone.All(m => m.Card.Id != Token),
            $"nothing is summoned while the Acolyte is alive on a full board: {Board(player)}");
        MechanicProof.EndTurn(player);
        Check(ReferenceEquals(game.CurrentPlayer, game.Player2), "the turn passes to player 2 afterwards");
    }

    private static void Smoke()
    {
        var run = MechanicProof.Smoke("burning-blade-acolyte", new[] { Id }.Concat(MechanicProof.Classics).ToArray());
        Check(run.Played.GetValueOrDefault(Id) > 0, "Burning Blade Acolyte was played in the smoke games");
        Console.WriteLine("  Burning Blade Acolyte was played " + run.Played.GetValueOrDefault(Id) + " times in the smoke games");
    }

    private static string Board(Controller player) => string.Join(", ", player.BoardZone.Select(m => m.Card.Id));

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
