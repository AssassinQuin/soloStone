// 重演报告按整行豁免，匹配前缀和干预分类由剩余差异决定。
using System.Linq;
using LeagueSim;
using static MechanicProof;

internal static class ReplayExemptionsProof
{
    [GroupProof("replay-exemptions")]
    internal static void Run()
    {
        const string file = "game-2026_12_11_08_46_21-07.json";
        const string known = "step 37 (turn 10) after step 36 (turn 10) p2 block/PLAY TTN_903 -> -: "
            + "p2.board[1].atk engine 5 vs record 3; p2.board[1].health engine 7 vs record 4";
        var record = new ReplayRecord
        {
            Steps = Enumerable.Range(1, 38).Select(i => new StepInfo { Turn = i == 38 ? 11 : 10 }).ToList(),
            Final = new StateInfo { Turn = 12 },
        };
        ReplayExemptions.Load(DeckList.FindFile("data/replay-exemptions.json"));
        ReplayReport Apply(string name, params string[] lines)
        {
            var report = new ReplayReport
            {
                RecordedSteps = 38, StepsCompared = 38, StepsMatched = 36,
                FirstMismatchStep = 36, FirstMismatchTurn = 10,
            };
            report.Mismatches.AddRange(lines);
            report.ResyncedSteps.Add(37);
            ReplayExemptions.Apply(report, name, record);
            return report;
        }
        var clean = Apply(file, known);
        Check(clean.FullyMatched && clean.MatchKind == "exempted" && clean.Exempted.Count == 1
            && clean.FirstMismatchTurn == 0 && clean.StepsMatched == 38 && clean.ResyncedSteps.Contains(37),
            "an exact exemption clears the stale mismatch prefix but retains intervention evidence");
        Check(!Apply("other.json", known).FullyMatched && !Apply(file, known.Replace("step 37", "step 38")).FullyMatched
            && !Apply(file, known.Replace("health engine 7", "health engine 8")).FullyMatched,
            "file, step and all fields must match");
        string extra = known + "; p1.mana_left engine 4 vs record 3";
        var changed = Apply(file, extra);
        Check(changed.Mismatches.Single() == extra && changed.Exempted.Count == 0 && changed.MatchKind == "mismatch",
            "an additional field on an otherwise exempt line remains visible");
        var later = Apply(file, known, "step 38 (turn 11): cannot replay: other failure");
        Check(!later.FullyMatched && later.FirstMismatchStep == 37 && later.StepsMatched == 37
            && later.FirstMismatchTurn == 11, "the first remaining mismatch determines the prefix");
        var final = Apply(file, known, "final (turn 12): p1.mana_left engine 4 vs record 3");
        Check(final.Stage == "final" && final.FirstMismatchStep == 38 && final.FirstMismatchTurn == 12,
            "a remaining final difference must be visible");

        var direct = new ReplayReport { HasRecordedDecks = true };
        Check(direct.MatchKind == "empty", "an empty record is not a native replay");
        direct.RecordedSteps = direct.StepsCompared = direct.FirstPassActions = 1;
        Check(direct.MatchKind == "native", "one direct step with both recorded decks");
        direct.Notes.Add("hidden hand aligned");
        Check(direct.MatchKind == "assisted", "a hidden correction precludes native replay");
        direct.Retries.Add("mulligan");
        Check(direct.MatchKind == "retried", "mulligan retries count even without a retried step");
        direct.ResyncedSteps.Add(1);
        Check(direct.MatchKind == "resynced", "resync takes priority over retry");
        direct.SkippedSteps.Add(1);
        Check(direct.MatchKind == "skipped", "skipped actions are not successful retries");
        direct.OpeningFailure = "mulligan";
        Check(direct.MatchKind == "opening-failure", "opening failures cannot be rescued by exemptions");
    }
}
