// 镂骨恶犬。
using SabberStoneCore.Enums;
using SabberStoneCore.Tasks.PlayerTasks;
using static MechanicProof;

// 镂骨恶犬（JAM_004）：验证当回合突袭、战斗溅射及各次伤害的吸血。
internal static class JAM_004Proof
{
    private const string Id = "JAM_004";

    [GroupProof("card-JAM_004", "audit-missing")]
    internal static void Run()
    {
        var game = NewGame();
        var player = game.Player1;
        var opponent = game.Player2;
        var left = LeagueCardsProof.Summon(opponent, Golem);
        var defender = LeagueCardsProof.Summon(opponent, Wisp);
        var right = LeagueCardsProof.Summon(opponent, Golem);
        var distant = LeagueCardsProof.Summon(opponent, Golem);
        int fullHealth = player.Hero.Health;
        Damage(game, player.Hero, 12);

        SetHand(player, Id);
        Mana(player, 6);
        Play(player, InHand(player, Id));
        var hound = player.BoardZone[0];
        Check(Find(player, PlayerTaskType.MINION_ATTACK, hound, opponent.Hero) == null,
            "Rush does not allow an attack on the opposing hero on the turn played");
        Check(game.Process(MinionAttackTask.Any(player, hound, defender)),
            "Rush allows an attack on a minion on the turn played");
        Check(defender.Zone.Type == Zone.GRAVEYARD, "the main defender dies");
        Check(left.Health == 4 && right.Health == 4 && distant.Health == 7,
            "only the two minions adjacent to the original defender take 3 damage");
        Check(hound.Health == 3, "only the main defender retaliates");
        Check(player.Hero.Health == fullHealth - 3,
            "Lifesteal heals for all three hits, including the overkill and both adjacent hits");
        Registered(Id);
    }
}
