// 匿名发现只能从连续手牌格和结算后的同名副本推断黑暗之赐。
using LeagueSim;
using static MechanicProof;

internal static class ReplayNightmareProof
{
    [GroupProof("replay-nightmare")]
    internal static void Run()
    {
        const string pick = "RLK_547";
        var discover = new StepInfo { Actor = 2, Turn = 15, Block = "PLAY", Pick = new() { pick },
            Source = new() { Zone = "HAND", Card = "EDR_856", Player = 2, Kind = "MINION" },
            State = new() { Turn = 15, P2 = new() { Deck = 24 } } };
        var play = new StepInfo { Actor = 2, Turn = 15, Block = "PLAY",
            Source = new() { Zone = "HAND", Card = pick, Player = 2, Kind = "MINION", Pos = 2 },
            State = new() { Turn = 15, P2 = new() { Deck = 23, Hand = new() { null, null },
                Board = new() { new() { Card = "EDR_856" } } } } };
        var copy = new MinionState { Card = pick, Attack = 2, Health = 2 };
        var record = new ReplayRecord { LocalPlayer = 1, Steps = new() { discover, play },
            Final = new() { Turn = 15, P2 = new() { Board = new() {
                new() { Card = "EDR_856" }, new() { Card = pick, Attack = 1, Health = 3 }, copy } } } };
        bool Evidence() => ReplayExecute.HasNightmareEvidence(record, 0);
        Check(Evidence(), "the newly drawn minion is followed by its 2/2 copy");
        copy.Health = 3;
        Check(!Evidence(), "a second ordinary body cannot identify a gift");
        copy.Health = 2;
        play.Source.Pos = 1;
        Check(!Evidence(), "an older copy in hand cannot identify a gift");
        play.Source.Pos = 2;
        record.Source = new SourceInfo { Session = "solostone" };
        Check(!Evidence(), "engine recordings never infer gifts");
    }
}
