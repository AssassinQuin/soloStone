using System.Linq;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

// 「刷新英雄技能」（Actions/HeroPowerRefreshRules：技能位上的技能这一回合又能用）的规则场景。规则出处写在规则文件的
// 注释里（陨烬之怒的卡页和 Hero Power 页，2026-12-13 下载原页读过）；卡自己的场景在 Cards/AV_204.cs。
// 样本技能就是陨烬之怒（AV_204p）——第一张带这句话的联赛卡。检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class HeroPowerRefreshProof
{
    private const string Fury = "AV_204p";          // 陨烬之怒：1 费，「+2 Attack this turn. After a friendly minion attacks, refresh this.」
    private const string SteadyShot = "DS1h_292";   // 猎人的基础技能稳固射击（引擎的基础卡）
    private const string Wisp = MechanicProof.Wisp;

    [GroupProof("hero-power-refresh")]
    internal static void Run()
    {
        RefreshesAfterAFriendlyMinionAttack();
        TheHerosOwnAttackDoesNotRefresh();
        RefreshesOnlyWhileInTheSlot();
    }

    // 用掉之后，一个友方随从攻击完，同一回合又能用（用了两次英雄攻击从 2 到 4）。
    private static void RefreshesAfterAFriendlyMinionAttack()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        var foe = game.Player2;
        MechanicProof.Mana(player, 10);
        MechanicProof.HeroPower(player, Fury);
        UsePower(player);
        Check(player.Hero.HeroPower.IsExhausted, "using the power exhausts it");
        var minion = LeagueCardsProof.Summon(player, Wisp);
        minion.IsExhausted = false;   // 刚召唤的随从打不了，当作上一回合就在场上
        Check(game.Process(MinionAttackTask.Any(player, minion, foe.Hero)), "a friendly minion attacks");
        Check(!player.Hero.HeroPower.IsExhausted, "after the friendly minion's attack the power is ready again");
        UsePower(player);
        Check(player.Hero.AttackDamage == 4, $"the second use stacks: +2 twice on the hero this turn, attack {player.Hero.AttackDamage}");
    }

    // 英雄自己的攻击不算「友方随从攻击」：用掉之后英雄攻击，技能还是不能点。
    private static void TheHerosOwnAttackDoesNotRefresh()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        MechanicProof.Mana(player, 10);
        MechanicProof.HeroPower(player, Fury);
        UsePower(player);
        Check(game.Process(HeroAttackTask.Any(player, game.Player2.Hero)), "the hero attacks with its new Attack");
        Check(player.Hero.HeroPower.IsExhausted, "the hero's own attack does not refresh the power");
    }

    // 只刷新技能位上的这一张：技能被换掉之后，旧技能带进旁区的触发再响也是空转，新技能不被刷新。
    private static void RefreshesOnlyWhileInTheSlot()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        var foe = game.Player2;
        MechanicProof.Mana(player, 10);
        MechanicProof.HeroPower(player, Fury);
        UsePower(player);
        MechanicProof.HeroPower(player, SteadyShot);   // 换掉陨烬之怒（引擎自己的替换任务，同换英雄牌）
        var replaced = player.SetasideZone.OfType<HeroPower>().Single(p => p.Card.Id == Fury);
        UsePower(player);
        Check(player.Hero.HeroPower.Card.Id == SteadyShot && player.Hero.HeroPower.IsExhausted, "the power in the slot was used and is exhausted");
        var minion = LeagueCardsProof.Summon(player, Wisp);
        minion.IsExhausted = false;
        Check(game.Process(MinionAttackTask.Any(player, minion, foe.Hero)), "a friendly minion attacks after the swap");
        Check(player.Hero.HeroPower.IsExhausted, "the replaced Fury's listener refreshes nothing: the power in the slot stays used");
        Check(replaced.IsExhausted, "the replaced power itself stays exhausted");
    }

    private static void UsePower(Controller player)
    {
        var task = PowerOption(player);
        Check(task != null, $"the power {player.Hero.HeroPower.Card.Id} is offered");
        Check(player.Game.Process(task), "using the power is accepted");
    }

    // 技能位上的技能以 id 0 出价（任务没有 Source）：按类型找，读技能从 Source ?? 技能位（AGENTS.md 的坑）。
    private static HeroPowerTask PowerOption(Controller player) =>
        player.Options().OfType<HeroPowerTask>().FirstOrDefault(t =>
            (t.Source ?? (IPlayable)player.Hero.HeroPower).Card.Id == player.Hero.HeroPower.Card.Id);

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
