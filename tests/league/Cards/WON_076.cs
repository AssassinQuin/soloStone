using System;
using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.SimpleTasks;

// 阿努巴拉克（WON_076，引擎文件 Sets/League/WON_076.cs）：8 费 8/4 的盗贼传说亡灵随从，
// 「亡语：召唤一个4/4并具有“亡语：召唤阿努巴拉克”的蛛魔。」蛛魔 WON_076t 是它的衍生。
// 一张牌一组断言：卡表数值（本体和蛛魔）、蛛魔落在它死掉的位置、蛛魔死了召唤一个全新的 8/4 阿努巴拉克、
// 循环再走一轮、六个在场时召唤得下、满场时正好腾出一个位置、本体活着时被触发而场已满就不召唤、
// 蛛魔活着时被触发而场已满也不召唤、冒烟。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class WON_076Proof
{
    private const string Id = "WON_076", Token = "WON_076t";

    private static readonly string[] Fillers = { MechanicProof.Ogre, MechanicProof.Wisp, MechanicProof.Boar, MechanicProof.Raptor, MechanicProof.Taunt, MechanicProof.Golem };

    [GroupProof("card-WON_076")]
    internal static void Run()
    {
        MechanicProof.Registered(Id, Token);
        Numbers();
        NerubianTakesTheDeadSpot();
        TheNerubianSummonsAnubarakBack();
        SixMinionsUp();
        FullBoard();
        AliveAnubarakOnAFullBoard();
        AliveNerubianOnAFullBoard();
        Smoke();
    }

    private static void Numbers()
    {
        var card = Cards.FromId(Id);
        Check(card.Type == CardType.MINION && card.Collectible && card.Cost == 8 && card[GameTag.ATK] == 8 && card[GameTag.HEALTH] == 4
            && card.Class == CardClass.ROGUE && card.Rarity == Rarity.LEGENDARY
            && card[GameTag.CARDRACE] == (int)Race.UNDEAD && card[GameTag.DEATHRATTLE] == 1,
            $"Anub'arak is an 8 mana 8/4 Rogue legendary Undead with a Deathrattle: {card.Cost} mana, "
            + $"{card[GameTag.ATK]}/{card[GameTag.HEALTH]}, class {card.Class}, rarity {card.Rarity}, race {card[GameTag.CARDRACE]}");
        var token = Cards.FromId(Token);
        Check(token.Type == CardType.MINION && !token.Collectible && token.Cost == 4
            && token[GameTag.ATK] == 4 && token[GameTag.HEALTH] == 4
            && token[GameTag.CARDRACE] == (int)Race.UNDEAD && token[GameTag.DEATHRATTLE] == 1,
            $"the Nerubian is a 4 mana 4/4 Undead with a Deathrattle: {token.Cost} mana, {token[GameTag.ATK]}/{token[GameTag.HEALTH]}");
    }

    // 它在场（食人魔先摆，打出的本体落在最左）：死掉后蛛魔落在它原来的位置上，4/4 亡灵。
    private static void NerubianTakesTheDeadSpot()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        LeagueCardsProof.Summon(player, MechanicProof.Ogre);
        MechanicProof.SetHand(player, Id);
        game.DeathProcessingAndAuraUpdate();
        MechanicProof.Mana(player, 8);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        Check(player.BoardZone.Count == 2 && player.BoardZone[0].Card.Id == Id,
            $"from the left: Anub'arak, Ogre: {Board(player)}");
        MechanicProof.Damage(game, player.BoardZone[0], 4);
        Check(player.BoardZone.Count == 2 && player.BoardZone[0].Card.Id == Token,
            $"the Nerubian is summoned where Anub'arak died: {Board(player)}");
        var nerubian = player.BoardZone[0];
        Check(nerubian.AttackDamage == 4 && nerubian.Health == 4 && nerubian[GameTag.CARDRACE] == (int)Race.UNDEAD,
            $"the Nerubian is a 4/4 Undead: {nerubian.AttackDamage}/{nerubian.Health}, race {nerubian[GameTag.CARDRACE]}");
    }

    // 蛛魔死掉：召唤一个全新的阿努巴拉克（8/4，按定义），循环再走一轮。
    private static void TheNerubianSummonsAnubarakBack()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        LeagueCardsProof.Summon(player, MechanicProof.Ogre);
        MechanicProof.SetHand(player, Id);
        game.DeathProcessingAndAuraUpdate();
        MechanicProof.Mana(player, 8);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        MechanicProof.Damage(game, player.BoardZone[0], 4);            // 本体死 → 蛛魔
        var nerubian = player.BoardZone[0];
        MechanicProof.Damage(game, nerubian, 4);                       // 蛛魔死 → 阿努巴拉克
        Check(player.BoardZone.Count == 2 && player.BoardZone[0].Card.Id == Id,
            $"a fresh Anub'arak is summoned where the Nerubian died: {Board(player)}");
        var back = player.BoardZone[0];
        Check(back.AttackDamage == 8 && back.Health == 4 && back[GameTag.DEATHRATTLE] == 1 && back != nerubian,
            $"the summoned Anub'arak is an 8/4 with its Deathrattle: {back.AttackDamage}/{back.Health}");
        MechanicProof.Damage(game, back, 4);                           // 再死 → 蛛魔又来
        Check(player.BoardZone.Count == 2 && player.BoardZone[0].Card.Id == Token,
            $"the cycle runs again: {Board(player)}");
    }

    // 六个随从在场（它和五个填充牌）：死掉后腾出一个位置，蛛魔召唤得下，场上六个。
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
        Check(player.BoardZone.Count == 6 && player.BoardZone[0].Card.Id == Id,
            $"six minions with Anub'arak on the left: {Board(player)}");
        MechanicProof.Damage(game, player.BoardZone[0], 4);
        Check(player.BoardZone.Count == 6 && player.BoardZone[0].Card.Id == Token,
            $"the Nerubian fits: {Board(player)}");
    }

    // 七个随从在场时它死掉：只腾出一个位置，蛛魔正好放得下。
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
            $"seven minions with Anub'arak on the left: {Board(player)}");
        MechanicProof.Damage(game, player.BoardZone[0], 4);
        Check(player.BoardZone.Count == 7 && player.BoardZone[0].Card.Id == Token
            && player.BoardZone.Count(m => m.Card.Id == Token) == 1,
            $"one Nerubian takes the slot Anub'arak left: {Board(player)}");
    }

    // 本体还在场上、场已满时被触发亡语：不召唤，也不挡后面的动作。
    private static void AliveAnubarakOnAFullBoard()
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
        new ActivateDeathrattleTask(EntityType.TARGET).Process(game, player, minion, minion);
        game.ProcessTasks();
        Check(player.BoardZone.Count == 7 && ReferenceEquals(player.BoardZone[0], minion)
            && player.BoardZone.All(m => m.Card.Id != Token),
            $"nothing is summoned while Anub'arak is alive on a full board: {Board(player)}");
        MechanicProof.EndTurn(player);
        Check(ReferenceEquals(game.CurrentPlayer, game.Player2), "the turn passes to player 2 afterwards");
    }

    // 蛛魔活着、场已满时被触发亡语：同样不召唤。
    private static void AliveNerubianOnAFullBoard()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        LeagueCardsProof.Summon(player, MechanicProof.Ogre);
        MechanicProof.SetHand(player, Id);
        game.DeathProcessingAndAuraUpdate();
        MechanicProof.Mana(player, 8);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        MechanicProof.Damage(game, player.BoardZone[0], 4);            // 本体死 → 蛛魔（2 个在场）
        foreach (string filler in Fillers.Take(5))
            LeagueCardsProof.Summon(player, filler);
        Check(player.BoardZone.Count == 7 && player.BoardZone.IsFull && player.BoardZone.Count(m => m.Card.Id == Token) == 1,
            $"a full board with a living Nerubian: {Board(player)}");
        var nerubian = player.BoardZone.First(m => m.Card.Id == Token);
        new ActivateDeathrattleTask(EntityType.TARGET).Process(game, player, nerubian, nerubian);
        game.ProcessTasks();
        Check(player.BoardZone.Count == 7 && !player.BoardZone.Any(m => m.Card.Id == Id),
            $"the living Nerubian summons no Anub'arak on a full board: {Board(player)}");
        MechanicProof.EndTurn(player);
        Check(ReferenceEquals(game.CurrentPlayer, game.Player2), "the turn passes to player 2 afterwards");
    }

    private static void Smoke()
    {
        var run = MechanicProof.Smoke("anubarak-wonders", new[] { Id }.Concat(MechanicProof.Classics).ToArray());
        Check(run.Played.GetValueOrDefault(Id) > 0, "Anub'arak was played in the smoke games");
        Console.WriteLine("  Anub'arak was played " + run.Played.GetValueOrDefault(Id) + " times in the smoke games");
    }

    private static string Board(Controller player) => string.Join(", ", player.BoardZone.Select(m => m.Card.Id));

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
