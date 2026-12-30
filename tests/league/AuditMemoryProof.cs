using System;
using System.Linq;
using System.Runtime.CompilerServices;
using LeagueSim;
using SabberStoneCore.Model;

// 保留整轮统计时，正常终局和中途抛异常的搜索都应释放对局。
internal static class AuditMemoryProof
{
    [GroupProof("audit-memory")]
    internal static void Run()
    {
        string meta = DeckList.FindFile("data/league/wild-meta-2026-12.json");
        Archetypes.Load(meta);
        string model = DeckList.FindFile("tests/league-tools/data/tiny-evaluator.onnx");
        var options = CommandLine.Parse(new[] { "--policy", "mcts", "--model", model, "--mcts-simulations", "2" });
        var deck = DeckList.AllFromMetaFile(meta).First(d => d.Id == CommandLine.Boarlock);
        using var seats = SeatPolicies.Open(options, "audit-memory");
        var games = Enumerable.Range(1, 4).Select(seed => Play(seats, deck, seed)).ToArray();
        var decisions = seats.MctsSeats.Sum(m => m.Decisions);
        MechanicProof.Check(decisions >= games.Length && seats.MctsSeats.Count == 2 * games.Length,
            "the summary includes all seats before collection");
        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();
        MechanicProof.Check(games.All(g => !g.TryGetTarget(out _)), "historical MCTS seats must not retain their games");
        MechanicProof.Check(seats.MctsSeats.Sum(m => m.Decisions) == decisions, "summary survives collection");
        GC.KeepAlive(seats);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static WeakReference<Game> Play(SeatPolicies seats, DeckList deck, int seed)
    {
        var game = Runner.NewGame(new GameSpec(deck, deck, seed));
        var one = seats.Seat(1, deck, seed);
        var two = seats.Seat(2, deck, seed);
        bool abort = seed % 2 == 0;
        var result = Runner.Play(game, one, two, afterStep: (_, _, _) =>
        {
            if (abort && seats.MctsSeats.TakeLast(2).Any(m => m.Decisions > 0))
                throw new InvalidOperationException("stop after search");
        });
        MechanicProof.Check(abort ? result.Crashed && result.Error.Contains("stop after search") : result.Finished,
            $"expected a completed game or the deliberate failure: {result.Error}");
        return new WeakReference<Game>(game);
    }
}
