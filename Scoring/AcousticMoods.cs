namespace Moodwave.Scoring;

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;

/// <summary>
/// Reads AcousticBrainz moods per track from research's acousticbrainz_top2k.csv
/// (columns artist, track, mood_party, mood_aggressive, mood_relaxed; rows without data are skipped,
/// a later row for the same track key wins). In the app, album/artist arousal will come from the
/// registry snapshot instead (docs/cloud-middle-layer.md §6.1).
/// </summary>
public static class AcousticMoods
{
    public static Dictionary<string, AcousticMood> Load(string path)
    {
        var moods = new Dictionary<string, AcousticMood>(StringComparer.Ordinal);
        if (!File.Exists(path))
            return moods;
        foreach (var r in CsvTable.ReadFile(path))
        {
            if (string.IsNullOrWhiteSpace(r["mood_party"]) || string.IsNullOrWhiteSpace(r["mood_relaxed"]))
                continue;
            moods[TagScoringRun.TrackKey(r["artist"], r["track"])] = new AcousticMood(
                D(r["mood_party"]),
                string.IsNullOrWhiteSpace(r["mood_aggressive"]) ? 0.0 : D(r["mood_aggressive"]),
                D(r["mood_relaxed"]));
        }
        return moods;
    }

    private static double D(string s) => double.Parse(s, NumberStyles.Float, CultureInfo.InvariantCulture);
}
