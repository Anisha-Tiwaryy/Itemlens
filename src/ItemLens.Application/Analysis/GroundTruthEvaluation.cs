using ItemLens.Application.Psychometrics;
using ItemLens.Application.Simulation;

namespace ItemLens.Application.Analysis;

public sealed record DetectionScore(string Check, int Planted, int Flagged, int TruePositives)
{
    public int FalsePositives => Flagged - TruePositives;
    public double Recall => Planted == 0 ? 1 : (double)TruePositives / Planted;
    public double Precision => Flagged == 0 ? 1 : (double)TruePositives / Flagged;
}

/// <summary>Scores each detector against what the simulator planted. The detectors never see this truth.</summary>
public static class GroundTruthEvaluation
{
    public static List<DetectionScore> Evaluate(PilotDataset data, PilotAnalysisResult result)
    {
        var scores = new List<DetectionScore>();

        var plantedDif = data.ItemTruth.Where(t => t.HasDif).Select(t => t.Position).ToHashSet();
        var flaggedDif = result.Items.Where(i => i.Dif.Category != DifCategory.A).Select(i => i.Position).ToHashSet();
        scores.Add(Score("DIF items (ETS B or C)", plantedDif, flaggedDif));

        var flaggedDifC = result.Items.Where(i => i.Dif.Category == DifCategory.C).Select(i => i.Position).ToHashSet();
        scores.Add(Score("DIF items (ETS C only)", plantedDif, flaggedDifC));

        var plantedMiskey = data.ItemTruth.Where(t => t.IsMiskeyed).Select(t => t.Position).ToHashSet();
        var flaggedMiskey = result.Items.Where(i => i.MiskeySuspected).Select(i => i.Position).ToHashSet();
        scores.Add(Score("Miskeyed items", plantedMiskey, flaggedMiskey));
        int rightSuggestion = result.Items.Count(i => i.MiskeySuspected && data.ItemTruth[i.Position - 1].IsMiskeyed
                                                      && i.SuggestedKey == data.ItemTruth[i.Position - 1].TrueKey);
        scores.Add(new DetectionScore("Miskeys with the correct key suggested", plantedMiskey.Count, flaggedMiskey.Count, rightSuggestion));

        var plantedLeak = data.ItemTruth.Where(t => t.IsLeaked).Select(t => t.Position).ToHashSet();
        var flaggedLeak = result.Integrity.CompromisedItems.Select(c => c.Position).ToHashSet();
        scores.Add(Score("Leaked items", plantedLeak, flaggedLeak));

        var plantedRapid = data.Candidates.Where(c => c.IsRapidGuesser).Select(c => c.Index).ToHashSet();
        var flaggedRapid = result.Integrity.Candidates.Where(c => c.LowEffort).Select(c => c.Candidate).ToHashSet();
        scores.Add(Score("Rapid-guessing candidates", plantedRapid, flaggedRapid));

        var plantedPre = data.Candidates.Where(c => c.HasPreknowledge).Select(c => c.Index).ToHashSet();
        var flaggedPre = result.Integrity.Candidates.Where(c => c.PreknowledgeSuspected).Select(c => c.Candidate).ToHashSet();
        scores.Add(Score("Pre-knowledge candidates", plantedPre, flaggedPre));

        return scores;
    }

    private static DetectionScore Score(string name, HashSet<int> planted, HashSet<int> flagged) =>
        new(name, planted.Count, flagged.Count, flagged.Count(planted.Contains));
}
