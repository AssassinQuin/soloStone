// 水晶海湾。
using System.Linq;
using SabberStoneCore.Tasks.PlayerTasks;
using static MechanicProof;

// 水晶海湾（TOY_512）的待用效果由一次成功的本方召唤消耗，并在回合结束时过期。
internal static class TOY_512Proof
{
    [GroupProof("card-TOY_512", "audit-missing")]
    internal static void Run()
    {
        const string id = "TOY_512";
        Registered(id);
        var game = NewGame();
        var player = game.Player1;
        SetHand(player, id, Wisp);
        Mana(player, 10);
        Play(player, InHand(player, id));
        var location = player.BoardZone.GetLocations().Single();
        var activate = Find(player, PlayerTaskType.ACTIVATE_LOCATION, location);
        Check(activate != null && game.Process(activate), "Crystal Cove can be activated");
        Check(Find(player, PlayerTaskType.ACTIVATE_LOCATION, location) == null, "the location enters cooldown");

        var enemy = LeagueCardsProof.Summon(player.Opponent, Golem);
        Check(enemy.AttackDamage == 7 && enemy.Health == 7, "an enemy summon leaves the pending effect intact");
        Play(player, InHand(player, Wisp));
        var buffed = player.BoardZone.Single();
        Check(buffed.AttackDamage == 4 && buffed.Health == 4, "the next played minion enters as a 4/4");
        var second = LeagueCardsProof.Summon(player, Golem);
        Check(second.AttackDamage == 7 && second.Health == 7, "a second summon does not reuse the activation");

        EndTurn(player);
        EndTurn(player.Opponent);
        Check(Find(player, PlayerTaskType.ACTIVATE_LOCATION, location) == null, "the next friendly turn is still on cooldown");
        EndTurn(player);
        EndTurn(player.Opponent);
        activate = Find(player, PlayerTaskType.ACTIVATE_LOCATION, location);
        Check(activate != null && game.Process(activate), "Crystal Cove reopens after cooldown");
        EndTurn(player);
        EndTurn(player.Opponent);
        var late = LeagueCardsProof.Summon(player, Golem);
        Check(late.AttackDamage == 7 && late.Health == 7 && buffed.AttackDamage == 4 && buffed.Health == 4,
            "an unused activation expires and a resolved buff persists");

        EndTurn(player);
        EndTurn(player.Opponent);
        activate = Find(player, PlayerTaskType.ACTIVATE_LOCATION, location);
        Check(activate != null && game.Process(activate) && location.Zone == player.GraveyardZone,
            "the third activation retires the location");
        var summoned = LeagueCardsProof.Summon(player, Golem);
        Check(summoned.AttackDamage == 4 && summoned.Health == 4,
            "an effect summon still receives the final charge after the location leaves the board");
    }
}
