// 混乱吞噬。
using System.Collections.Generic;
using System.Linq;
using LeagueSim;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

// 混乱吞噬（TTN_932）先选敌方，再从友方选祭品。两种目标都必须存在。
internal static class TTN_932Proof
{
    private const string Id = "TTN_932";

    [GroupProof("card-TTN_932")]
    internal static void Card() => Run();

    [GroupProof("audit-dual")]
    internal static void Run()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        MechanicProof.SetHand(player, Id);
        MechanicProof.Mana(player, 10);
        var spell = MechanicProof.InHand(player, Id);
        bool Offered() => Runner.Legal(game).OfType<PlayCardTask>().Any(t => t.Source == spell);
        var enemy = LeagueCardsProof.Summon(game.Player2, "CS2_168");
        MechanicProof.Check(!Offered(), "an enemy alone does not make the spell playable");
        var ally = LeagueCardsProof.Summon(player, "CS2_172");
        ally.CantBeTargetedBySpells = true;
        MechanicProof.Check(!Offered(), "a spell-untargetable ally cannot be sacrificed");
        ally.CantBeTargetedBySpells = false;
        enemy.CantBeTargetedBySpells = true;
        MechanicProof.Check(!Offered(), "a spell-untargetable enemy cannot be targeted");
        enemy.CantBeTargetedBySpells = false;
        MechanicProof.Check(Offered(), "both targets are available");
        Replay();
        foreach (int a in new[] { 0, 1 })
        foreach (int b in new[] { 0, 1 }) Pair(a, b);
    }

    private static void Replay()
    {
        var deck = ProofScaffold.SmokeDeck("HERO_07", "dual", ("CS2_168", 3), (Id, 3));
        var policy = new Script();
        var result = RecordedGame.Play(new GameSpec(deck, deck, 29) { Shuffled = false }, policy, policy, out var record);
        var replay = ReplayPlayer.Replay(record, verbose: false);
        int index = record.Steps.FindIndex(t => t.Source?.Card == Id);
        MechanicProof.Check(result.Finished && index >= 0 && record.Steps[index + 1].Kind == "choice"
            && replay.FullyMatched && replay.LegalFindings.Count == 0, $"two-step replay: {result.Error} {replay}");
    }

    private sealed class Script : IPolicy
    {
        public string Name => "dual";
        public PlayerTask Choose(Game game, Controller player, IReadOnlyList<PlayerTask> legal)
        {
            if (legal[0] is ChooseTask) return legal[^1];
            return legal.OfType<PlayCardTask>().Where(t => t.Source.Card.Id is Id or "CS2_168")
                .OrderByDescending(t => t.Source.Card.Id == Id).FirstOrDefault() as PlayerTask
                ?? legal.OfType<EndTurnTask>().Single();
        }
    }

    private static void Pair(int friendly, int opposing)
    {
        var game = MechanicProof.NewGame();
        var p = game.Player1;
        MechanicProof.SetHand(p, Id);
        MechanicProof.Mana(p, 10);
        Minion[] Make(Controller c) => new[] { LeagueCardsProof.Summon(c, "CS2_168"), LeagueCardsProof.Summon(c, "CS2_172") };
        var mine = Make(p);
        var theirs = Make(game.Player2);
        var protectedAlly = LeagueCardsProof.Summon(p, "CS2_200");
        protectedAlly.CantBeTargetedBySpells = true;
        var plays = Runner.Legal(game).OfType<PlayCardTask>().Where(t => t.Source.Card.Id == Id).ToArray();
        MechanicProof.Check(plays.Length == 2 && plays.All(t => theirs.Any(m => m == t.Target)), "only enemy targets");
        var first = RecordedGame.RecordStep(game, plays.Single(t => t.Target == theirs[opposing]));
        var choices = Runner.Legal(game).OfType<ChooseTask>().ToArray();
        MechanicProof.Check(choices.Length == 2 && mine.All(m => choices.Any(t => t.Choices.Single() == m.Id))
            && mine.All(m => !m.IsDead) && theirs.All(m => !m.IsDead), "only eligible allies are offered and both sides remain alive before the answer");
        var second = RecordedGame.RecordStep(game, choices.Single(t => t.Choices.Single() == mine[friendly].Id));
        game.DeathProcessingAndAuraUpdate();
        MechanicProof.Check(first.Target.Card == theirs[opposing].Card.Id && second.Pick.Single() == mine[friendly].Card.Id
            && p.GraveyardZone.Contains(mine[friendly]) && game.Player2.GraveyardZone.Contains(theirs[opposing])
            && p.BoardZone.Contains(mine[1 - friendly]) && game.Player2.BoardZone.Contains(theirs[1 - opposing])
            && p.BoardZone.Contains(protectedAlly), "both recorded choices resolve exactly once");
    }
}
