namespace Moodwave.Loops;

using Moodwave.Models;
using Moodwave.Tools;

/// <summary>Plays in time order as song numbers, with day (starting at 4:00 UTC) and session of each play (loops.py, History).</summary>
public sealed class History
{
    private const long Pause = 1800;                       // seconds of silence that end a session

    public List<(string Artist, string Track)> Names { get; } = new();     // as first played
    public List<(string Artist, string Album)> Albums { get; } = new();    // Norm v1
    public List<long> Uts { get; } = new();
    public List<int> Song { get; } = new();
    public List<int> Day { get; } = new();
    public List<int> Session { get; } = new();
    public List<int> Start { get; } = new();               // first play of each session

    public History(IEnumerable<ScrobbleRow> rows)
    {
        var ids = new Dictionary<string, int>(StringComparer.Ordinal);
        var spelled = new Dictionary<(string, string), string>();
        long lastUts = 0;
        int lastSong = -1;
        foreach (var r in rows)
        {
            if (!spelled.TryGetValue((r.Artist, r.Track), out var key))
                spelled[(r.Artist, r.Track)] = key = Normalizer.BuildTrackKey(r.Artist, r.Track);
            if (!ids.TryGetValue(key, out var k))
            {
                ids[key] = k = Names.Count;
                Names.Add((r.Artist, r.Track));
                Albums.Add((Normalizer.BuildArtistKey(r.Artist), Normalizer.Normalize(r.Album ?? "")));
            }
            if (lastSong == k && r.Uts - lastUts < 30)     // the same play sent twice
                continue;
            if (Uts.Count == 0 || r.Uts - Uts[^1] > Pause)
                Start.Add(Uts.Count);
            Uts.Add(r.Uts);
            Song.Add(k);
            Day.Add((int)Math.Floor((r.Uts - 4 * 3600) / 86400.0));
            Session.Add(Start.Count - 1);
            (lastUts, lastSong) = (r.Uts, k);
        }
    }

    public static string Iso(int day) => DateOnly.FromDateTime(DateTime.UnixEpoch).AddDays(day).ToString("yyyy-MM-dd");

    /// <summary>Order of songs by name, as Python orders (artist, track).</summary>
    public int CompareNames(int a, int b) => CompareNames(Names[a], Names[b]);

    public static int CompareNames((string, string) a, (string, string) b)
    {
        int c = string.CompareOrdinal(a.Item1, b.Item1);
        return c != 0 ? c : string.CompareOrdinal(a.Item2, b.Item2);
    }
}
