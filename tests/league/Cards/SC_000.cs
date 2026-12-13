using System;
using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

// 孵化池（SC_000，引擎文件 Sets/League/SC_000.cs）：1 费的场所，耐久 2，多职业普通，异虫，
// 「获取一张1/1的跳虫。亡语：在本回合中，你的异虫随从具有突袭。」
// 一张牌一组断言：卡表数值、启动加一张跳虫且耐久减 1、同一回合不能再启动、耐久用完时场上的异虫随从有了突袭而别的随从没有、
// 回合结束突袭没了、不是最后一次的启动之后跳过拥有者的下一个回合、冒烟。
// 亡语那一段在同一回合里查，第二次启动用的是引擎的重新开启；冷却的规则由 SkipsTheOwnersNextTurn 跨回合查。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class SpawningPoolProof
{
    private const string Id = "SC_000", Rush = "SC_000te", Zergling = "SC_010";
    private const string Raptor = MechanicProof.Raptor;

    [GroupProof("card-SC_000")]
    internal static void Run()
    {
        MechanicProof.Registered(Id, Rush);
        Numbers();
        TapAddsAZergling();
        SkipsTheOwnersNextTurn();
        Smoke();
    }

    private static void Numbers()
    {
        var card = Cards.FromId(Id);
        Check(card.Type == CardType.LOCATION && card.Cost == 1 && card[GameTag.HEALTH] == 2 && card[GameTag.MULTIPLE_CLASSES] == 8453
            && card.Rarity == Rarity.COMMON && card[GameTag.DEATHRATTLE] == 1,
            $"Spawning Pool is a 1 mana Location with Durability 2 and a Deathrattle: {card.Type}, {card.Cost} mana, {card[GameTag.HEALTH]}");
        var rush = Cards.FromId(Rush);
        Check(rush.Type == CardType.ENCHANTMENT && rush.Text.Contains("Zerg minions have") && rush.Text.Contains("Rush") && rush[GameTag.TAG_ONE_TURN_EFFECT] == 1,
            $"Zerg Rush is the enchantment of one turn: {rush.Type}, {rush.Text}, one turn {rush[GameTag.TAG_ONE_TURN_EFFECT]}");
    }

    // 打出孵化池；场上事先有一只跳虫和一只迅猛龙。启动：手牌里多一张跳虫，耐久 2 变 1，这一回合不能再启动。
    // 再启动一次（用引擎的重新开启）：又一张跳虫，耐久用完，孵化池进墓地，跳虫有了突袭，迅猛龙没有。回合结束，突袭没了。
    private static void TapAddsAZergling()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        MechanicProof.Mana(player, 10);
        var zergling = LeagueCardsProof.Summon(player, Zergling);
        var raptor = LeagueCardsProof.Summon(player, Raptor);
        MechanicProof.SetHand(player, Id);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        var pool = player.BoardZone.GetLocations().Single();
        Check(pool.Card.Id == Id && pool.Durability == 2 && pool.Zone == player.BoardZone, "the Spawning Pool is in play with 2 Durability");
        Check(zergling[GameTag.RUSH] == 0 && raptor[GameTag.RUSH] == 0, "no Rush before the Deathrattle");

        var use = MechanicProof.Find(player, PlayerTaskType.ACTIVATE_LOCATION, pool);
        Check(use != null && game.Process(use), "the first activation is accepted");
        Check(MechanicProof.Hand(player).SequenceEqual(new[] { Zergling }) && pool.Durability == 1,
            $"a Zergling is added and one Durability is used: {string.Join(", ", MechanicProof.Hand(player))}, {pool.Durability} left");
        Check(!player.Options().Any(t => t.PlayerTaskType == PlayerTaskType.ACTIVATE_LOCATION && ReferenceEquals(t.Source, pool)),
            "the Spawning Pool cannot be used again this turn");

        // 这里的第二次启动用引擎自己的重新开启（LocationRules.Reopen，同血帆桨手和潮汐之池的做法），为的是在同一回合里查亡语；
        // 「下一次启动在哪个回合」由下面的 SkipsTheOwnersNextTurn 钉住。
        SabberStoneCore.Actions.LocationRules.Reopen(pool);
        use = MechanicProof.Find(player, PlayerTaskType.ACTIVATE_LOCATION, pool);
        Check(use != null && game.Process(use), "the second activation is accepted");
        game.DeathProcessingAndAuraUpdate();
        Check(pool.Zone == player.GraveyardZone && MechanicProof.Hand(player).Count(id => id == Zergling) == 2,
            $"the second Zergling is added and the used-up Spawning Pool is gone: {string.Join(", ", MechanicProof.Hand(player))}");
        Check(zergling[GameTag.RUSH] == 1 && zergling.IsRush && raptor[GameTag.RUSH] == 0 && !raptor.IsRush,
            $"the Deathrattle gives Rush to the Zerg minion only: Zergling {zergling[GameTag.RUSH]}, Raptor {raptor[GameTag.RUSH]}");
        MechanicProof.EndTurn(player);
        Check(zergling[GameTag.RUSH] == 0 && !zergling.IsRush, "the Rush ends with the turn");
    }

    // 冷却一条（2026-12-13 夜定的）：不是最后一次的启动之后，拥有者的下一个回合用不了，隔一个回合才又能用。
    // 出处：wiki 的 Location 页 Notes「When a location's ability is used, it cannot be used in the following turn.」
    // （Songbird 2022-06-27 的推文）；负责人 12-11 的三局对局（维希度斯的窟穴 WON_103）里，启动后
    // LOCATION_ACTION_COOLDOWN=1、EXHAUSTED=1，拥有者下一个回合开始只有冷却回 0，那一回合的选项里它报
    // REQ_NOT_EXHAUSTED_LOCATION。这是所有场所共有的规则，改的是 Actions/LocationRules。
    private static void SkipsTheOwnersNextTurn()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        MechanicProof.Mana(player, 10);
        MechanicProof.SetHand(player, Id);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        var pool = player.BoardZone.GetLocations().Single();
        var use = MechanicProof.Find(player, PlayerTaskType.ACTIVATE_LOCATION, pool);
        Check(use != null && game.Process(use), "the first activation is accepted");
        Check(pool.Durability == 1 && pool[GameTag.LOCATION_ACTION_COOLDOWN] == 1 && pool[GameTag.EXHAUSTED] == 1,
            $"one Durability is used and the location is on its cooldown: {pool.Durability} left, cooldown {pool[GameTag.LOCATION_ACTION_COOLDOWN]}, exhausted {pool[GameTag.EXHAUSTED]}");

        MechanicProof.EndTurn(player);
        MechanicProof.EndTurn(player.Opponent);
        Check(game.CurrentPlayer == player && pool.Zone == player.BoardZone && pool.Durability == 1
              && MechanicProof.Find(player, PlayerTaskType.ACTIVATE_LOCATION, pool) == null,
            "on the owner's next turn the Spawning Pool is still in play with 1 Durability and cannot be used");

        MechanicProof.EndTurn(player);
        MechanicProof.EndTurn(player.Opponent);
        use = MechanicProof.Find(player, PlayerTaskType.ACTIVATE_LOCATION, pool);
        Check(use != null && game.Process(use), "the turn after, the second activation is accepted");
        game.DeathProcessingAndAuraUpdate();
        Check(pool.Zone == player.GraveyardZone && MechanicProof.Hand(player).Count(id => id == Zergling) == 2,
            $"the second Zergling is added and the used-up Spawning Pool is gone: {string.Join(", ", MechanicProof.Hand(player))}");
    }

    private static void Smoke()
    {
        int used = 0;
        var run = MechanicProof.Smoke("spawning-pool", new[] { Id }.Concat(MechanicProof.Classics).ToArray(), (game, task, r) => {
            if (task.PlayerTaskType == PlayerTaskType.ACTIVATE_LOCATION && task.Source?.Card.Id == Id) used++;
        });
        Check(run.Played.GetValueOrDefault(Id) > 0, "Spawning Pool was played in the smoke games");
        Console.WriteLine($"  Spawning Pool was played {run.Played.GetValueOrDefault(Id)} times and used {used} times in the smoke games");
    }

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
