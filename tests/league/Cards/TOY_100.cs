// 侏儒飞行员诺莉亚：按攻击时实体结算溅射。
using System;
using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;
using SabberStoneCore.Tasks.SimpleTasks;

// 侏儒飞行员诺莉亚（TOY_100，引擎文件 Sets/League/TOY_100.cs）：6 费 4/2 的中立传说随从，突袭，
// 「同时对其攻击目标相邻的随从造成伤害。亡语：对所有敌人造成2点伤害。」断言：卡表数值、
// 攻击时相邻随从各吃它攻击力那么多的伤害、亡语对全部敌人 2 点（含英雄）、冒烟。
internal static class TOY_100Proof
{
    private const string Id = "TOY_100";

    [GroupProof("card-TOY_100")]
    internal static void Run()
    {
        MechanicProof.Registered(Id);
        Numbers();
        SplashesTheNeighbours();
        LethalCleave();
        DeathrattleHitsAllEnemies();
        Smoke();
    }

    private static void Numbers()
    {
        var card = Cards.FromId(Id);
        Check(card.Type == CardType.MINION && card.Collectible && card.Cost == 6 && card[GameTag.ATK] == 4 && card[GameTag.HEALTH] == 2
            && card.Class == CardClass.NEUTRAL && card.Rarity == Rarity.LEGENDARY && card[GameTag.DEATHRATTLE] == 1 && card[GameTag.RUSH] == 1,
            $"Gnomelia, S.A.F.E. Pilot is a 6 mana 4/2 neutral legendary with Rush and a Deathrattle: {card.Cost} mana, {card[GameTag.ATK]}/{card[GameTag.HEALTH]}");
    }

    private const string Dummy = "OG_248";

    private static void SplashesTheNeighbours()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        var opponent = game.Player2;
        MechanicProof.SetHand(player, Id);
        game.DeathProcessingAndAuraUpdate();
        MechanicProof.Mana(player, 6);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        var pilot = player.BoardZone[0];
        // 对面摆两只：Golem(7/7) 磨石机甲人 OG_248(1/5)，打机甲人（1 攻，飞行员挨 1 活下来）：
        // 机甲人吃 4 还活着（1 血），它左边的 Golem 吃一次 4 点飞溅；飞溅不打目标本身。
        LeagueCardsProof.Summon(opponent, MechanicProof.Golem);
        LeagueCardsProof.Summon(opponent, Dummy);
        var golem = opponent.BoardZone[0];
        var dummy = opponent.BoardZone[1];
        Check(game.Process(MinionAttackTask.Any(player, pilot, dummy)), "the pilot attacks the Am'gam Rager");
        Check(dummy.Health == 5 - 4 && dummy.Zone == opponent.BoardZone, $"the Am'gam Rager survived: {dummy.Health} left");
        Check(golem.Health == 7 - 4, $"the neighbour took the splash: {golem.Health} left");
    }

    [GroupProof("audit-adjacent")]
    internal static void LethalCleave()
    {
        foreach (int middle in new[] { 0, 2, 4 })
        {
            var game = MechanicProof.NewGame();
            var player = game.Player1;
            var opponent = game.Player2;
            MechanicProof.SetHand(player, Id);
            MechanicProof.Mana(player, 6);
            MechanicProof.Play(player, MechanicProof.InHand(player, Id));
            var pilot = player.BoardZone[0];
            // 保证飞行员存活，避免其亡语伤害混进溅射读数。麦田傀儡死亡后会补进一个新实体。
            pilot.Health = 7;
            var before = Enumerable.Range(0, 5).Select(i =>
                LeagueCardsProof.Summon(opponent, i == middle ? "EX1_556" : MechanicProof.Golem)).ToArray();
            Check(game.Process(MinionAttackTask.Any(player, pilot, before[middle])), "attack the deathrattle minion");
            Check(before[middle].Zone == opponent.GraveyardZone && pilot.Zone == player.BoardZone,
                "the defender dies while the pilot survives");
            for (int i = 0; i < before.Length; i++)
                if (i != middle)
                    Check(before[i].Health == (Math.Abs(i - middle) == 1 ? 3 : 7),
                        $"only original neighbours take four damage: target {middle}, slot {i}, health {before[i].Health}");
            var summoned = opponent.BoardZone.Single(m => !before.Contains(m));
            Check(summoned.Damage == 0, "a deathrattle summon is outside the original damage wave");
        }
    }

    private static void DeathrattleHitsAllEnemies()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        var opponent = game.Player2;
        MechanicProof.SetHand(player, Id);
        game.DeathProcessingAndAuraUpdate();
        MechanicProof.Mana(player, 6);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        LeagueCardsProof.Summon(opponent, MechanicProof.Golem);
        var foe = opponent.BoardZone[0];
        int heroHealth = opponent.Hero.Health;
        MechanicProof.Damage(game, player.BoardZone[0], 2);
        Check(foe.Health == 7 - 2 && opponent.Hero.Health == heroHealth - 2,
            $"the Deathrattle hit all enemies for 2: minion {foe.Health}, hero {opponent.Hero.Health}");
    }

    private static void Smoke()
    {
        var run = MechanicProof.Smoke("gnomelia-safe-pilot", new[] { Id }.Concat(MechanicProof.Classics).ToArray());
        Check(run.Played.GetValueOrDefault(Id) > 0, "Gnomelia was played in the smoke games");
        Console.WriteLine("  Gnomelia was played " + run.Played.GetValueOrDefault(Id) + " times in the smoke games");
    }

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
