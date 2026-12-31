// 校正法力上限须保留首个差异，且不得由单方跳费或未知抽牌推断。
using LeagueSim;
using System.Linq;
using SabberStoneCore.Tasks.PlayerTasks;
using static MechanicProof;

internal static class ReplayManaProof
{
    [GroupProof("replay-mana-cap")]
    internal static void Run()
    {
        var step = new StepInfo { Draws = new() { new DrawEntry(2, "EDR_000") } };
        var record = new ReplayRecord { Steps = new() { step } };
        var state = new StateInfo { P1 = new() { Mana = 11 }, P2 = new() { Mana = 11 } };
        var report = new ReplayReport();
        int Cap(int mana = 11) => ReplayMana.RestoredCap(record, state, 1, mana, report);
        Check(Cap() == 15 && report.Notes.Count == 1, "the shared opening effect restores the cap after resync");
        Check(Cap(18) == 18, "a higher cap is preserved");
        state.P2.Mana = 10;
        Check(Cap() == 11, "one player's ramp alone is insufficient");
        state.P2.Mana = 11;
        step.Draws[0] = new DrawEntry(2, null);
        Check(Cap() == 11, "an unknown draw does not identify the opening effect");
        step.Draws[0] = new DrawEntry(2, "EDR_000");
        record.Source = new SourceInfo { Session = "solostone" };
        Check(Cap() == 11, "engine records never borrow a cap from the log");
        RestoredSword();
    }

    private static void RestoredSword()
    {
        var game = LeagueCardsProof.NewGame(true, "SW_075");
        var player = game.Player1;
        var sword = new WeaponState { Card = "SW_075t", Attack = 15, Durability = 0 };
        game.Player2.BaseMana = 7;
        ReplayResync.ResyncWeapon(player, sword, true, new ReplayReport());
        var first = player.Hero.Weapon;
        ReplayResync.ResyncWeapon(player, sword, true, new ReplayReport());
        Check(first != null && player.Hero.Weapon == first && game.Player2.BaseMana == 7,
            "repeated weapon resync preserves the equipped sword and does not fire its attack trigger");
        var attack = player.Options().FirstOrDefault(t => t.PlayerTaskType == PlayerTaskType.HERO_ATTACK
            && t.Controller == player && t.Target == game.Player2.Hero);
        Check(attack != null && game.Process(attack), "the hero can attack with the restored sword");
        Check(game.Player2.BaseMana == 0 && game.Player2.RemainingMana == 0,
            "a restored sword destroys the opposing crystals after the attack");
    }
}
