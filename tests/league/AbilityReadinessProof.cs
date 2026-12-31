// 泰坦技能和普通攻击的疲惫在回合交接时分开处理，古神入场即能激活。
using System.Linq;
using SabberStoneCore.Tasks.PlayerTasks;
using SabberStoneCore.Tasks.SimpleTasks;
using static MechanicProof;

internal static class AbilityReadinessProof
{
    [GroupProof("ability-readiness")]
    internal static void Run()
    {
        var game = NewGame();
        var me = game.Player1;
        var titan = LeagueCardsProof.Summon(me, "TTN_960");
        Check(!titan.CanAttack && !titan.IsExhausted, "an unused ability blocks ordinary attacks even for a ready titan");
        var ability = me.Options().OfType<TitanTask>().Single(t => t.Ability.Id == "TTN_960t2");
        Check(game.Process(ability) && titan.IsExhausted, "a titan ability consumes this turn's action");
        var ordinary = LeagueCardsProof.Summon(me, Wisp);
        EndTurn(me);
        Check(!titan.IsExhausted && titan.HasUsedTitanAbility && !titan.CanAttack && ordinary.IsExhausted,
            "only ability exhaustion clears on the opposing turn, and spent abilities stay spent");
        var foe = game.Player2;
        Check(!foe.Options().Any(t => t.Source?.Id == titan.Id), "the opponent cannot activate a ready enemy titan");
        new ControlTask(EntityType.TARGET).Process(game, foe, foe.Hero, titan);
        var left = foe.Options().OfType<TitanTask>().Where(t => t.Source.Id == titan.Id).ToArray();
        Check(titan.Controller == foe && left.Length == 2 && left.All(t => t.Ability.Id != ability.Ability.Id)
            && !titan.CanAttack, "control changes preserve the remaining abilities and the attack restriction");

        game = NewGame();
        var god = LeagueCardsProof.Summon(game, "BE_013");
        Check(!god.IsExhausted && !god.CanAttack && Find(game.Player1, PlayerTaskType.ACTIVATE_OLD_GOD, god) != null,
            "a freshly summoned Old God can activate immediately without an ordinary attack");
    }
}
