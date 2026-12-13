using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.CardSets.Client.Sets.League;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Model.Zones;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.PlayerTasks;
using SabberStoneCore.Tasks.SimpleTasks;

// 荣誉击杀（Actions/HonorableKillRules.cs，判定在 Character.TakeDamage 的伤害结算处；奥术爆裂 AV_200p2 是现在
// 唯一带它的牌，这张 proof 的来源都是它）：刚好打死触发、过度击杀不触发、没打死不触发、不在来源控制者的回合
// 不触发；+2 跨回合留着；一个效果打到几个目标各判一次；英雄被正好打到 0 也触发（出不过度的那一下才算）。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class HonorableKillProof
{
    private const string Burst = "AV_200p2";
    private const string Taunt = MechanicProof.Taunt;    // 4 费 3/5 嘲讽
    private const string Raptor = MechanicProof.Raptor;  // 2 费 3/2

    [GroupProof("honorable-kill")]
    internal static void Run()
    {
        MechanicProof.Registered(Burst);
        ExactKillGrowsAcrossTurns();
        OverkillAndNonLethalDoNotTrigger();
        NotOnTheOwnersTurn();
        TwoTargetsJudgedSeparately();
        HeroAtExactlyZeroTriggers();
    }

    // 两边都是小精灵的牌表，给一号玩家装上奥术爆裂（引擎自己的替换任务）。
    private static (Game Game, Controller Player, Controller Foe) BurstGame()
    {
        var game = MechanicProof.NewGame();
        MechanicProof.HeroPower(game.Player1, Burst);
        return (game, game.Player1, game.Player2);
    }

    // 本局的荣誉击杀加成（记在技能实体自己的标签上，奥术爆裂的任务读它）。
    private static int Bonus(Controller player) => player.Hero.HeroPower[MagisterDawngrasp.HonorableKillBonus];

    // 用 player 技能位上的技能打 target：技能位的选项不带来源（Controller.Options 给它编号 0），按类型和目标找。
    private static void UseBurst(Controller player, ICharacter target)
    {
        var task = player.Options().FirstOrDefault(t =>
            t.PlayerTaskType == PlayerTaskType.HERO_POWER && t.Target?.Id == target.Id);
        Check(task != null, "the Hero Power is offered with the target " + target.Id);
        Check(player.Game.Process(task), "the Hero Power is accepted");
    }

    // 刚好打死：2 血的随从吃 2 点，死了，加成 +2；过了一整个回合还在，下一职业技能打 4 点。
    private static void ExactKillGrowsAcrossTurns()
    {
        var (game, player, foe) = BurstGame();
        var minion = LeagueCardsProof.Summon(foe, Taunt);
        MechanicProof.Damage(game, minion, 3);
        Check(minion.Health == 2, "the setup puts the minion at exactly 2 Health");
        MechanicProof.Mana(player, 10);
        UseBurst(player, minion);
        game.DeathProcessingAndAuraUpdate();
        Check(minion.Zone.Type == Zone.GRAVEYARD, "the minion died to the exact hit");
        Check(Bonus(player) == 2, $"the Honorable Kill granted +2 damage: {Bonus(player)}");
        MechanicProof.EndTurn(player);
        MechanicProof.EndTurn(foe);
        MechanicProof.Mana(player, 10);
        UseBurst(player, foe.Hero);
        Check(foe.Hero.Damage == 4, $"after a full round the burst deals 4 damage: {foe.Hero.Damage}");
    }

    // 过度击杀（2 点打到剩 1 血的随从）和没打死（2 点打到 5 血的随从）都不给加成；后来一击还是 2 点。
    private static void OverkillAndNonLethalDoNotTrigger()
    {
        var (game, player, foe) = BurstGame();
        var minion = LeagueCardsProof.Summon(foe, Taunt);
        MechanicProof.Damage(game, minion, 4);
        Check(minion.Health == 1, "the setup puts the minion at 1 Health");
        MechanicProof.Mana(player, 10);
        UseBurst(player, minion);
        game.DeathProcessingAndAuraUpdate();
        Check(minion.Zone.Type == Zone.GRAVEYARD, "the minion died to the overkill");
        Check(Bonus(player) == 0, $"an overkill grants nothing: {Bonus(player)}");
        MechanicProof.EndTurn(player);
        MechanicProof.EndTurn(foe);
        var fresh = LeagueCardsProof.Summon(foe, Taunt);
        MechanicProof.Mana(player, 10);
        UseBurst(player, fresh);
        Check(fresh.Zone.Type == Zone.PLAY && fresh.Health == 3, "a non-lethal hit leaves the minion alive");
        Check(Bonus(player) == 0, $"a non-lethal hit grants nothing: {Bonus(player)}");
    }

    // 不在来源控制者的回合不触发：对方回合里用一号玩家的涌爆实体走引擎的伤害路径打死一个随从，加成不动；
    // 自己回合里的同一机制照常 +2。
    private static void NotOnTheOwnersTurn()
    {
        var (game, player, foe) = BurstGame();
        var power = player.Hero.HeroPower;
        MechanicProof.EndTurn(player);
        var minion = LeagueCardsProof.Summon(foe, Raptor);   // 对方的回合，2 血
        Generic.DamageCharFunc.Invoke((IPlayable)power, minion, 2, false);
        game.DeathProcessingAndAuraUpdate();
        Check(minion.Zone.Type == Zone.GRAVEYARD, "the off-turn hit still killed the minion exactly");
        Check(Bonus(player) == 0, $"a kill on the opponent's turn grants nothing: {Bonus(player)}");
        MechanicProof.EndTurn(foe);
        var minion2 = LeagueCardsProof.Summon(foe, Raptor);
        MechanicProof.Mana(player, 10);
        UseBurst(player, minion2);
        game.DeathProcessingAndAuraUpdate();
        Check(minion2.Zone.Type == Zone.GRAVEYARD && Bonus(player) == 2,
            $"the same kill on the owner's turn grants +2: {Bonus(player)}");
    }

    // 同一个效果打到几个目标各判一次：一次 2 点的全体伤害打死对方两只 2 血随从，各给各的 +2，下一击 6 点。
    private static void TwoTargetsJudgedSeparately()
    {
        var (game, player, foe) = BurstGame();
        var power = player.Hero.HeroPower;
        LeagueCardsProof.Summon(foe, Raptor);
        LeagueCardsProof.Summon(foe, Raptor);
        new DamageTask(2, EntityType.OP_MINIONS).Process(game, player, power, null, new TaskStack());
        game.DeathProcessingAndAuraUpdate();
        Check(foe.BoardZone.IsEmpty, "both 2-Health minions died to the area hit");
        Check(Bonus(player) == 4, $"each of the two exact kills granted its own +2: {Bonus(player)}");
        MechanicProof.EndTurn(player);
        MechanicProof.EndTurn(foe);
        MechanicProof.Mana(player, 10);
        UseBurst(player, foe.Hero);
        Check(foe.Hero.Damage == 6, $"the next burst deals 6 damage: {foe.Hero.Damage}");
    }

    // 英雄被正好打到 0 也触发（Honorable Kill 页的备注）：英雄剩 2 血吃 2 点，加成 +2，之后对局结束。
    private static void HeroAtExactlyZeroTriggers()
    {
        var (game, player, foe) = BurstGame();
        MechanicProof.Damage(game, foe.Hero, 28);
        Check(foe.Hero.Health == 2, "the setup puts the hero at exactly 2 Health");
        MechanicProof.Mana(player, 10);
        UseBurst(player, foe.Hero);
        Check(Bonus(player) == 2, $"the Honorable Kill on the hero granted +2 before the game ended: {Bonus(player)}");
        Check(game.State == State.COMPLETE, "the game is over");
    }

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
