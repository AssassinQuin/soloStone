// 安息。
using System.Linq;
using LeagueSim;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks.PlayerTasks;
using static MechanicProof;

// 安息（VAC_457）：从真实死亡结算验证动作列表的施放条件。
internal static class VAC_457Proof
{
    private const string RestInPeace = "VAC_457";

    [GroupProof("card-VAC_457")]
    internal static void CardProof()
    {
        Registered(RestInPeace);
        Run();
    }

    [GroupProof("audit-legal")]
    internal static void Run()
    {
        CheckDeathGate(opponentDeath: true);
        CheckDeathGate(opponentDeath: false);
    }

    private static void CheckDeathGate(bool opponentDeath)
    {
        var game = NewGame();
        var player = game.CurrentPlayer;
        var owner = opponentDeath ? player.Opponent : player;
        Mana(player, 3);
        SetHand(player, Coin);
        var ordinaryActions = Runner.Legal(game).Select(Signature).ToArray();
        SetHand(player, Coin, RestInPeace);
        var spell = InHand(player, RestInPeace);

        Check(spell.Cost == player.RemainingMana && !game.HistoryFacts.Query.Deaths().Any(),
            "the spell is affordable and neither player has lost a minion");
        Check(Runner.Legal(game).Select(Signature).SequenceEqual(ordinaryActions),
            "with no minion deaths, the complete action list excludes only Rest in Peace");
        Check(!game.Process(PlayCardTask.Spell(player, spell)) && player.RemainingMana == 3
            && InHand(player, RestInPeace).Id == spell.Id && player.BoardZone.IsEmpty && player.Opponent.BoardZone.IsEmpty,
            "a direct play attempt is rejected without spending mana or moving any card");

        var minion = LeagueCardsProof.Summon(owner, Raptor);
        Check(!Runner.Legal(game).Any(task => task.Source?.Id == spell.Id),
            "a living minion does not unlock Rest in Peace");
        Damage(game, minion, minion.Health);
        var death = game.HistoryFacts.Query.Deaths().Single();
        Check(death.ControllerId == owner.Id && owner.BoardZone.IsEmpty && player.RemainingMana == 3
            && InHand(player, RestInPeace).Id == spell.Id,
            "before acting, the only death belongs to the expected player and the spell is still affordable");

        var legal = Runner.Legal(game);
        var plays = legal.Where(task => task.Source?.Id == spell.Id).ToArray();
        Check(plays.Length == 1 && plays[0].PlayerTaskType == PlayerTaskType.PLAY_CARD && plays[0].Target == null
            && legal.Where(task => task.Source?.Id != spell.Id).Select(Signature).SequenceEqual(ordinaryActions),
            "a single death on either side adds exactly one untargeted play to the complete action list");
        Check(game.Process(plays[0]), "the offered action is accepted");
        Check(player.RemainingMana == 0 && Hand(player).SequenceEqual(new[] { Coin })
            && owner.BoardZone.Single().Card.Id == Raptor && owner.Opponent.BoardZone.IsEmpty,
            "the spell spends its mana and summons only for the player with a death");
    }

    private static (PlayerTaskType Type, string Source, int? Target, int? Position, int Choice) Signature(PlayerTask task) =>
        (task.PlayerTaskType, task.Source?.Card.Id, task.Target?.Id, (task as PlayCardTask)?.ZonePosition, task.ChooseOne);
}
