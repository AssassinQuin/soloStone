using System;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

// 法力渴求（Actions/KeywordRules 的 Manathirst）的规则，一条一个场景；规则出处写在 KeywordRules 的说明里，最后一段是冒烟局。
// 三张阿斯塔洛的数值在 tests/league/Cards/RLK_222.cs。检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class ManathirstProof
{
    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);

    private const string Astalor = "RLK_222";           // 2 费 2/2：加护卫；法力渴求（5）：造成 2 点伤害
    private const string Protector = "RLK_222t1";       // 5 费 5/5：加火焰使者；法力渴求（8）：获得 5 点护甲值
    private const string Flamebringer = "RLK_222t2";    // 8 费 8/8：7 点伤害随机分摊；法力渴求（10）：改为 14 点

    [GroupProof("manathirst")]
    internal static void Run()
    {
        AtTheThreshold();
        BelowTheThreshold();
        TemporaryManaDoesNotCount();
        LockedCrystalsCount();
        NoTargetBelowTheThreshold();
        TargetNeededAtTheThreshold();
        TheChain();
        Smoke();
    }

    private static void AtTheThreshold()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        var enemy = game.Player2;
        MechanicProof.SetHand(player, Astalor);
        var astalor = MechanicProof.InHand(player, Astalor);
        MechanicProof.Mana(player, 5);
        Check(MechanicProof.Finds(player, PlayerTaskType.PLAY_CARD, astalor).Any(t => t.Target != null), "at 5 crystals the card offers a target");
        MechanicProof.Play(player, astalor, enemy.Hero);
        Check(enemy.Hero.Health == 28, $"Manathirst (5) at 5 crystals: 2 damage, enemy hero at {enemy.Hero.Health}");
        Check(MechanicProof.Hand(player).SequenceEqual(new[] { Protector }), "the Protector is added to hand: " + string.Join(",", MechanicProof.Hand(player)));
    }

    private static void BelowTheThreshold()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        var enemy = game.Player2;
        MechanicProof.SetHand(player, Astalor);
        MechanicProof.Mana(player, 4);
        MechanicProof.Play(player, MechanicProof.InHand(player, Astalor));
        Check(enemy.Hero.Health == 30, "no Manathirst: no damage");
        Check(MechanicProof.Hand(player).SequenceEqual(new[] { Protector }), "the part before Manathirst still happens: the Protector is added");
    }

    // 临时法力不算。
    private static void TemporaryManaDoesNotCount()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        var enemy = game.Player2;
        MechanicProof.SetHand(player, Astalor);
        var astalor = MechanicProof.InHand(player, Astalor);
        MechanicProof.Mana(player, 4);
        Generic.AddTempMana(player, 1);
        Check(player.RemainingMana == 5, $"set up: 4 crystals and one temporary, {player.RemainingMana} mana");
        Check(!MechanicProof.Finds(player, PlayerTaskType.PLAY_CARD, astalor).Any(t => t.Target != null), "4 permanent crystals and a temporary one: no target is offered");
        MechanicProof.Play(player, astalor);
        Check(enemy.Hero.Health == 30, "temporary mana does not count for Manathirst: no damage");
    }

    // 被锁住的（过载的）水晶也算。
    private static void LockedCrystalsCount()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        var enemy = game.Player2;
        MechanicProof.SetHand(player, Astalor);
        var astalor = MechanicProof.InHand(player, Astalor);
        MechanicProof.Mana(player, 5);
        player.OverloadLocked = 3;
        Check(player.RemainingMana == 2, $"set up: 5 crystals with 3 locked, {player.RemainingMana} mana");
        Check(MechanicProof.Finds(player, PlayerTaskType.PLAY_CARD, astalor).Any(t => t.Target != null), "locked crystals still count: a target is offered");
        MechanicProof.Play(player, astalor, enemy.Hero);
        Check(enemy.Hero.Health == 28, "locked crystals still count: 2 damage");
    }

    // 渴求没满足时这张牌没有目标：列出来的动作都不带目标，带目标的那种打法被拒。
    private static void NoTargetBelowTheThreshold()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        var enemy = game.Player2;
        MechanicProof.SetHand(player, Astalor);
        var astalor = MechanicProof.InHand(player, Astalor);
        MechanicProof.Mana(player, 3);
        var options = MechanicProof.Finds(player, PlayerTaskType.PLAY_CARD, astalor);
        Check(options.Length > 0 && options.All(t => t.Target == null), "below 5 crystals every play of the card has no target");
        Check(!game.Process(PlayCardTask.Any(player, astalor, enemy.Hero, 0)), "below 5 crystals a play with a target is rejected");
        Check(astalor.Zone.Type == Zone.HAND && enemy.Hero.Health == 30, "the rejected play changed nothing");
    }

    // 渴求满足、场上有合法目标：每一次打法都带目标，不带目标的被拒。
    private static void TargetNeededAtTheThreshold()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        MechanicProof.SetHand(player, Astalor);
        var astalor = MechanicProof.InHand(player, Astalor);
        MechanicProof.Mana(player, 10);
        var options = MechanicProof.Finds(player, PlayerTaskType.PLAY_CARD, astalor);
        Check(options.Length > 0 && options.All(t => t.Target != null), "at 10 crystals every play of the card has a target");
        Check(!game.Process(PlayCardTask.Any(player, astalor)), "at 10 crystals a play without a target is rejected");
    }

    // 三段连着走：血誓加护卫，护卫加火焰使者；渴求没满足的段落什么都不做，满足的照做。
    private static void TheChain()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        var enemy = game.Player2;
        MechanicProof.SetHand(player, Astalor);
        MechanicProof.Mana(player, 5);
        MechanicProof.Play(player, MechanicProof.InHand(player, Astalor), enemy.Hero);
        MechanicProof.Mana(player, 7);                     // 不到 8：护卫的护甲没有
        MechanicProof.Play(player, MechanicProof.InHand(player, Protector));
        Check(MechanicProof.Hand(player).SequenceEqual(new[] { Flamebringer }) && player.Hero.Armor == 0,
            $"the Protector adds the Flamebringer; below 8 crystals no Armor: hand {string.Join(",", MechanicProof.Hand(player))}, armor {player.Hero.Armor}");

        var again = MechanicProof.NewGame();
        var holder = again.Player1;
        MechanicProof.SetHand(holder, Protector);
        MechanicProof.Mana(holder, 9);
        MechanicProof.Play(holder, MechanicProof.InHand(holder, Protector));
        Check(holder.Hero.Armor == 5 && MechanicProof.Hand(holder).SequenceEqual(new[] { Flamebringer }),
            $"the Protector at 9 crystals: Manathirst (8) gives 5 Armor: armor {holder.Hero.Armor}");
        Split(8, 7);
        Split(10, 14);
    }

    // 火焰使者的伤害随机分给所有敌人：对面两个石拳食人魔和英雄，加起来正好是那么多。
    private static void Split(int crystals, int expected)
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        var enemy = game.Player2;
        for (int i = 0; i < 2; i++) LeagueCardsProof.Summon(enemy, MechanicProof.Ogre);
        int before = enemy.BoardZone.Count;
        MechanicProof.SetHand(player, Flamebringer);
        MechanicProof.Mana(player, crystals);
        MechanicProof.Play(player, MechanicProof.InHand(player, Flamebringer));
        int lost = (30 - enemy.Hero.Health) + enemy.BoardZone.Sum(m => m.Damage) + 7 * (before - enemy.BoardZone.Count);
        Check(lost == expected, $"the Flamebringer at {crystals} crystals deals {expected} in all: {lost}");
    }

    // 冒烟：阿斯塔洛·血誓加经典牌，贪心策略打对镜子。局局打完；血誓被打出过，数一下三段各被打出几次。
    private static void Smoke()
    {
        var run = MechanicProof.Smoke("manathirst", new[] { Astalor }.Concat(MechanicProof.Classics).ToArray());
        Check(run.Played.GetValueOrDefault(Astalor) > 0, "Astalor Bloodsworn was played");
        Console.WriteLine($"  chain plays: Protector {run.Played.GetValueOrDefault(Protector)}, Flamebringer {run.Played.GetValueOrDefault(Flamebringer)}");
    }
}
