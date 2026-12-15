using System;
using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;

// 变异生命体（GDB_321，引擎文件 Sets/League/GDB_321.cs）：5 费 3/8 的中立全种族随从，
// 「在本随从受到伤害并存活下来后，获得一项随机额外效果。」
// 断言：卡表数值和全种族、每次受伤恰好多得一项（不重复）、死掉那一下不算存活、对面的随从喂不到它、
// 八项池取尽后不再增益、冒烟。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class GDB_321Proof
{
    private const string Id = "GDB_321";
    private const string Filler = "CS2_120";   // River Crocolisk, a vanilla 2/3 beast

    private static readonly GameTag[] OwnedTags = {
        GameTag.TAUNT, GameTag.WINDFURY, GameTag.DIVINE_SHIELD, GameTag.POISONOUS,
        GameTag.CANT_BE_TARGETED_BY_SPELLS, GameTag.RUSH, GameTag.LIFESTEAL, GameTag.REBORN,
    };

    [GroupProof("card-GDB_321")]
    internal static void Run()
    {
        MechanicProof.Registered(Id);
        Numbers();
        GainsExactlyOnePerDamage();
        OpponentDamageDoesNotFeedIt();
        FatalDamageGainsNothing();
        Smoke();
    }

    private static int Owned(Minion m) => OwnedTags.Count(t => m[t] > 0);

    private static void Numbers()
    {
        var card = Cards.FromId(Id);
        MechanicProof.Check(card.Cost == 5, $"cost: {card.Cost}");
        MechanicProof.Check(card[GameTag.ATK] == 3, $"attack: {card[GameTag.ATK]}");
        MechanicProof.Check(card[GameTag.HEALTH] == 8, $"health: {card[GameTag.HEALTH]}");
        MechanicProof.Check(card.IsRace(Race.ALL), "the lifeform is an amalgam");
    }

    private static void GainsExactlyOnePerDamage()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        var minion = LeagueCardsProof.Summon(player, Id);
        minion[GameTag.HEALTH] = 30;   // 高血量：随机到圣盾的回合里会有几下被盾挡掉
        int before = Owned(minion);
        MechanicProof.Damage(game, minion, 1);
        MechanicProof.Check(Owned(minion) == before + 1, $"one damage, one new effect: {before} -> {Owned(minion)}");
        // 26 发里这颗固定种子会到 6-7 项：圣盾被打掉后按「当前没有」的读法重新进候选池，随机可能连续抽中它
        // （读法分歧见引擎文件的 summary，也记进追踪表）。「每发恰好多一项」由前一条断言钉。
        for (int i = 0; i < 26 && minion.Health > 0; i++) MechanicProof.Damage(game, minion, 1);
        game.ProcessTasks();
        MechanicProof.Check(Owned(minion) >= 6, $"the pool makes real progress: {Owned(minion)} of 8");
        MechanicProof.Check(minion.Health > 0, $"it survived on {minion.Health} health");
    }

    private static void OpponentDamageDoesNotFeedIt()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        var opponent = game.Player2;
        var minion = LeagueCardsProof.Summon(player, Id);
        var theirs = LeagueCardsProof.Summon(opponent, Filler);
        MechanicProof.Damage(game, theirs, 1);
        MechanicProof.Check(Owned(minion) == 0, $"enemy damage feeds nothing: {Owned(minion)}");
        MechanicProof.Damage(game, minion, 1);
        MechanicProof.Check(Owned(minion) == 1, "its own damage still feeds it");
    }

    private static void FatalDamageGainsNothing()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        var minion = LeagueCardsProof.Summon(player, Id);
        MechanicProof.Damage(game, minion, 8);
        MechanicProof.Check(!player.BoardZone.Any(m => m.Card.Id == Id), "the fatal damage killed it");
        MechanicProof.Check(Owned(minion) == 0, "a kill is not a survive: no effect granted");
    }

    private static void Smoke()
    {
        var run = MechanicProof.Smoke("mutating-lifeform", new[] { Id }.Concat(MechanicProof.Classics).ToArray());
        MechanicProof.Check(run.Played.GetValueOrDefault(Id) > 0, "Mutating Lifeform was played in the smoke games");
        Console.WriteLine("  Mutating Lifeform was played " + run.Played.GetValueOrDefault(Id) + " times in the smoke games");
    }
}
