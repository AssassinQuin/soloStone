using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

// 「你的英雄本局对战攻击过几次」（Actions/GameCountersRules.HeroAttacks，记在每个玩家身上）的规则场景。规则出处写在
// GameCountersRules 的注释里（裂魔者库尔特鲁斯的卡页补丁记录，2026-12-13 下载原页读过）；卡自己的场景在 Cards/AV_204.cs。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class HeroAttackCounterProof
{
    private const string Wisp = MechanicProof.Wisp;

    [GroupProof("hero-attack-counter")]
    internal static void Run()
    {
        StartsAtZeroAndCountsEachAttack();
        AttackWithoutDamageCounts();
        BeingAttackedIsNotAttacking();
    }

    // 数自己的英雄攻击：跨回合累加；随从的攻击不算进这个数。
    private static void StartsAtZeroAndCountsEachAttack()
    {
        var game = MechanicProof.NewGame();
        var (player, foe) = (game.Player1, game.Player2);
        Check(GameCounters(player) == 0, "the count starts at zero");
        var minion = LeagueCardsProof.Summon(player, Wisp);
        minion.IsExhausted = false;   // 刚召唤的随从打不了，当作上一回合就在场上
        Check(game.Process(MinionAttackTask.Any(player, minion, foe.Hero)), "the minion attacks the enemy hero");
        Check(GameCounters(player) == 0, "a minion's attack is not a hero attack");

        HeroAttack(player, foe.Hero);
        Check(GameCounters(player) == 1, "the hero's own attack is one");
        MechanicProof.EndTurn(player);
        MechanicProof.EndTurn(foe);
        HeroAttack(player, foe.Hero);
        Check(GameCounters(player) == 2, "the count carries over the turns: two attacks by turn two");
        Check(GameCounters(foe) == 0, "the other player's count does not move");
    }

    // 没造成伤害的攻击也算：打圣盾（补丁 22.2.0 的那一条）和打带护甲的英雄（补丁 23.0.0 的 Bulwark 一类）。
    // 英雄一回合只攻击一次，两下分在两个回合。
    private static void AttackWithoutDamageCounts()
    {
        var game = MechanicProof.NewGame();
        var (player, foe) = (game.Player1, game.Player2);
        var shielded = LeagueCardsProof.Summon(foe, Wisp);
        shielded[GameTag.DIVINE_SHIELD] = 1;
        HeroAttack(player, shielded);
        Check(shielded.Health == 1 && shielded.Zone == foe.BoardZone, "the Divine Shield absorbed the whole attack");
        Check(GameCounters(player) == 1, "an attack that dealt no damage (into a Divine Shield) is still one");

        MechanicProof.EndTurn(player);
        MechanicProof.Armor(foe, 10);
        MechanicProof.EndTurn(foe);
        Check(foe.Hero.Armor == 10, "the enemy hero still wears Armor");
        HeroAttack(player, foe.Hero);
        Check(foe.Hero.Armor == 9 && foe.Hero.Damage == 0, "the Armor absorbed the whole attack");
        Check(GameCounters(player) == 2, "an attack that only ate Armor is still one");
    }

    // 被攻击不算（2022-04-08 修正的那条）：对面英雄打我的英雄，记的是对面的数，我的不动；对面随从打我，谁都不动。
    private static void BeingAttackedIsNotAttacking()
    {
        var game = MechanicProof.NewGame();
        var (player, foe) = (game.Player1, game.Player2);
        MechanicProof.EndTurn(player);
        foe.Hero.AttackDamage = 1;
        Check(game.Process(HeroAttackTask.Any(foe, player.Hero)), "the enemy hero attacks my hero");
        Check(GameCounters(foe) == 1 && GameCounters(player) == 0,
            $"being attacked is the other side's count only: foe {GameCounters(foe)}, mine {GameCounters(player)}");

        var theirMinion = LeagueCardsProof.Summon(foe, Wisp);
        theirMinion.IsExhausted = false;
        Check(game.Process(MinionAttackTask.Any(foe, theirMinion, player.Hero)), "the enemy minion attacks my hero");
        Check(GameCounters(foe) == 1 && GameCounters(player) == 0, "an enemy minion attacking moves neither count");
    }

    private static void HeroAttack(Controller player, ICharacter target)
    {
        player.Hero.AttackDamage = 1;   // 摆攻击力：本来要走武器或英雄技能，这里直接给属性（同 Mana、Armor 的摆法）
        Check(player.Game.Process(HeroAttackTask.Any(player, target)), "the hero attack was accepted");
    }

    private static int GameCounters(Controller player) => GameCountersRules.Of(player, GameCountersRules.HeroAttacks);

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
