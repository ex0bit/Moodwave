namespace Moodwave.Loops;

using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using Moodwave.Tools;

public sealed class OldName
{
    [JsonPropertyName("name")] public string Name { get; set; } = "";
    [JsonPropertyName("since")] public string Since { get; set; } = "";
    [JsonPropertyName("until")] public string Until { get; set; } = "";
}

/// <summary>One line of pond_names.json: a name, the songs it was given for and the pond's songs when last seen.</summary>
public sealed class NamedPond
{
    [JsonPropertyName("name")] public string Name { get; set; } = "";
    [JsonPropertyName("base")] public string? Base { get; set; }       // the name without a song; null: fun name
    [JsonPropertyName("fun")] public bool Fun { get; set; }
    [JsonPropertyName("since")] public string Since { get; set; } = "";
    [JsonPropertyName("seen")] public string Seen { get; set; } = "";
    [JsonPropertyName("songs")] public List<string[]> Songs { get; set; } = new();
    [JsonPropertyName("named_for")] public List<string[]> NamedFor { get; set; } = new();
    [JsonPropertyName("before")] public List<OldName> Before { get; set; } = new();
}

/// <summary>V-E-T and styles of a song (pond_names.py, Music). Without files both are simply unknown.</summary>
public sealed class Music
{
    private static readonly Regex Several = new(@",\s+|\s+&\s+|\s+x\s+|\s+(?:feat\.?|ft\.?|featuring|with|vs\.?)\s+",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    private readonly Dictionary<string, double[]> _vectors = new(StringComparer.Ordinal);
    private readonly Dictionary<(string, string), (string[] Genres, string[] Styles)> _albums = new();
    private readonly Dictionary<string, (Tally Genres, Tally Styles)> _artists = new(StringComparer.Ordinal);

    public Music(string? vectorsCsv, string? stylesCsv)
    {
        static double Number(string x) => double.Parse(x, NumberStyles.Float, CultureInfo.InvariantCulture);
        if (File.Exists(vectorsCsv))
            foreach (var r in CsvTable.ReadFile(vectorsCsv!))
                _vectors[r["track_key"]] = new[] { Number(r["v"]), Number(r["e"]), Number(r["t"]) };
        if (!File.Exists(stylesCsv)) return;
        foreach (var r in CsvTable.ReadFile(stylesCsv!))
        {
            var genres = r["genres"].Split('|');
            var styles = r["styles"].Split('|').Where(x => x.Length > 0).ToArray();
            var artist = Normalizer.BuildArtistKey(r["artist"]);
            _albums[(artist, Normalizer.Normalize(r["album"]))] = (genres, styles);
            if (!_artists.TryGetValue(artist, out var c)) _artists[artist] = c = (new(), new());
            c.Genres.Add(genres);
            c.Styles.Add(styles);
        }
    }

    public double[]? Vet(string artist, string track)
    {
        var v = _vectors.GetValueOrDefault(Normalizer.BuildTrackKey(artist, track))
                ?? _vectors.GetValueOrDefault(Normalizer.BuildTrackKey(Several.Split(artist)[0], track));
        return v is not null && v.Any(x => x != 0) ? v : null;
    }

    /// <summary>Labels of the album, else the most common ones of the artist. album: Norm v1.</summary>
    public (IReadOnlyList<string> Genres, IReadOnlyList<string> Styles) Labels(string artist, string album)
    {
        if (_albums.TryGetValue((Normalizer.BuildArtistKey(artist), album), out var found)) return found;
        foreach (var a in new[] { artist, Several.Split(artist)[0] })
            if (_artists.TryGetValue(Normalizer.BuildArtistKey(a), out var c)) return (c.Genres.Top(2), c.Styles.Top(3));
        return (Array.Empty<string>(), Array.Empty<string>());
    }
}

/// <summary>Counts words; remembers the order of first appearance, as Python's Counter does.</summary>
public sealed class Tally
{
    private readonly Dictionary<string, int> _count = new(StringComparer.Ordinal);
    private readonly List<string> _order = new();

    public void Add(IEnumerable<string> words)
    {
        foreach (var x in words)
        {
            if (!_count.TryAdd(x, 1)) _count[x]++;
            else _order.Add(x);
        }
    }

    public List<string> Top(int n) => _order.OrderByDescending(x => _count[x]).Take(n).ToList();   // stable

    /// <summary>The most common word; ties by the word itself.</summary>
    public string? Most() => _order.OrderByDescending(x => _count[x]).ThenBy(x => x, StringComparer.Ordinal).FirstOrDefault();
}

/// <summary>Names for the ponds from their mood and style, kept for good (docs/loops-and-ponds.md; Python reference: scripts/loops/pond_names.py).</summary>
public static class PondNames
{
    private const double Far = 0.5, Known = 0.5;
    private const int Visit = 25;

    // adjectives of the River's sector names: octant V, E, T: inner, core, outer
    private static readonly string[][] Mood =
    {
        new[] { "Hazy", "Melancholic", "Sorrowful" }, new[] { "Fading", "Deep", "Bottomless" },
        new[] { "Calm", "Defiant", "Relentless" }, new[] { "Mellow", "Anxious", "Frantic" },
        new[] { "Vivid", "Cozy", "Velvet" }, new[] { "Bittersweet", "Dreamy", "Hypnotic" },
        new[] { "Cautious", "Candid", "Pure" }, new[] { "Reluctant", "Resonant", "Anthemic" },
    };
    private static readonly string[][] Words =
    {
        "velvet tilted cozy grumpy midnight wobbly electric sleepy golden crooked silent spicy dusty random white perhaps".Split(' '),
        "swinging jiffy shiny whispering barefoot tipsy dancing drowsy rusty humming flying stubborn purple aunty jabber lucky".Split(' '),
        "comet otter teapot lantern badger trombone puddle walrus pickle heron moustache accordion knight jab wook kettle".Split(' '),
    };
    private static readonly Regex Guests = new(@"\s*[(\[](?:feat|ft|with)\b[^)\]]*[)\]]", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    public static string MoodOf(double[] vet)
    {
        int octant = 0, steps = 0;
        foreach (double x in vet)
        {
            int cell = Math.Min(7, Math.Max(0, (int)((x + 1.0) / 0.25)));
            octant = 2 * octant + (cell >= 4 ? 1 : 0);
            steps += cell >= 4 ? cell - 3 : 4 - cell;
        }
        return Mood[octant][steps <= 4 ? 0 : steps >= 11 ? 2 : 1];
    }

    private static double[]? Middle(List<double[]> v) =>
        v.Count == 0 ? null : Enumerable.Range(0, 3).Select(i => PreciseSum.Of(v.Select(x => x[i])) / v.Count).ToArray();

    private static double Distance(double[] a, double[] b) =>
        Math.Sqrt((a[0] - b[0]) * (a[0] - b[0]) + (a[1] - b[1]) * (a[1] - b[1]) + (a[2] - b[2]) * (a[2] - b[2]));

    private static double Median(List<double> x)
    {
        x.Sort();
        return (x[(x.Count - 1) / 2] + x[x.Count / 2]) / 2;
    }

    public static string FunName((string Artist, string Track) founder, HashSet<string> taken)
    {
        for (int n = 0; ; n++)
        {
            var x = SHA256.HashData(Encoding.UTF8.GetBytes($"{Normalizer.BuildTrackKey(founder.Artist, founder.Track)}|{n}"));
            var name = string.Join("-", Words.Select((w, i) => w[x[i] % w.Length]));
            if (!taken.Contains(Normalizer.Normalize(name))) return name;
        }
    }

    private static string Short(string title)
    {
        var s = Guests.Replace(title, "").Trim();
        return s.Length > 0 ? s : title;
    }

    /// <summary>The song in the brackets of a pond's name, "" without one.</summary>
    private static string TitleIn(string name) => name.IndexOf(" (", StringComparison.Ordinal) is >= 0 and var i ? name[(i + 2)..^1] : "";

    /// <summary>{pond: line of the store}: the pairs that share the largest part of their songs first, each used once.</summary>
    private static Dictionary<int, NamedPond> Recognise(List<HashSet<(string, string)>> ponds, List<NamedPond> store)
    {
        var where = new Dictionary<(string, string), List<int>>();
        for (int n = 0; n < store.Count; n++)
            foreach (var s in store[n].Songs)
            {
                if (!where.TryGetValue((s[0], s[1]), out var list)) where[(s[0], s[1])] = list = new();
                list.Add(n);
            }
        var pairs = new List<(double Share, int Line, int Pond)>();
        for (int i = 0; i < ponds.Count; i++)
            foreach (var g in ponds[i].SelectMany(s => where.GetValueOrDefault(s) ?? new()).GroupBy(n => n))
            {
                double share = (double)g.Count() / (ponds[i].Count + store[g.Key].Songs.Count - g.Count());
                if (share >= Known) pairs.Add((-share, g.Key, i));
            }
        pairs.Sort();
        var found = new Dictionary<int, NamedPond>();
        var used = new HashSet<int>();
        foreach (var (_, n, i) in pairs)
            if (!found.ContainsKey(i) && used.Add(n)) found[i] = store[n];
        return found;
    }

    /// <summary>One name per pond. Changes and extends the store.</summary>
    public static string[] Give(History h, List<(int Founder, HashSet<int> Songs)> ponds, List<NamedPond> store, Music music)
    {
        var today = History.Iso(h.Day[^1]);
        int[] plays = new int[h.Names.Count], first = Enumerable.Repeat(-1, h.Names.Count).ToArray();
        for (int i = 0; i < h.Song.Count; i++)
        {
            plays[h.Song[i]]++;
            if (first[h.Song[i]] < 0) first[h.Song[i]] = i;
        }
        var where = new Dictionary<int, List<int>>();
        for (int i = 0; i < ponds.Count; i++)
            foreach (int k in ponds[i].Songs)
            {
                if (!where.TryGetValue(k, out var list)) where[k] = list = new();
                list.Add(i);
            }
        var visits = new int[ponds.Count];
        for (int s = 0; s < h.Start.Count; s++)
        {
            int a = h.Start[s], b = s + 1 < h.Start.Count ? h.Start[s + 1] : h.Song.Count;
            foreach (var g in h.Song.GetRange(a, b - a).Distinct().SelectMany(k => where.GetValueOrDefault(k) ?? new()).GroupBy(i => i))
                if (100 * g.Count() >= Visit * ponds[g.Key].Songs.Count) visits[g.Key]++;
        }

        var bases = new string?[ponds.Count];
        var keys = new List<HashSet<(string, string)>>();
        for (int i = 0; i < ponds.Count; i++)
        {
            Tally genres = new(), styles = new();
            foreach (int k in ponds[i].Songs)
            {
                var (g, s) = music.Labels(h.Names[k].Artist, h.Albums[k].Album);
                genres.Add(g.Distinct());
                styles.Add(s.Distinct());
            }
            var vectors = ponds[i].Songs.Order().Select(k => music.Vet(h.Names[k].Artist, h.Names[k].Track)).OfType<double[]>().ToList();
            var m = Middle(vectors);
            var style = styles.Most() ?? genres.Most();
            if (m is not null && !string.IsNullOrEmpty(style))
                bases[i] = $"{(Median(vectors.ConvertAll(v => Distance(v, m))) > Far ? "Swirl" : MoodOf(m))} {style}";
            keys.Add(ponds[i].Songs.Select(k => h.Names[k]).ToHashSet());
        }

        double[]? MiddleOf(IEnumerable<(string, string)> songs) =>
            Middle(songs.Order(Comparer<(string, string)>.Create(History.CompareNames)).Select(s => music.Vet(s.Item1, s.Item2)).OfType<double[]>().ToList());
        List<string[]> Listed(HashSet<(string, string)> songs) =>
            songs.Order(Comparer<(string, string)>.Create(History.CompareNames)).Select(s => new[] { s.Item1, s.Item2 }).ToList();

        var known = Recognise(keys, store);
        var names = new string[ponds.Count];
        var fresh = new List<int>();
        for (int i = 0; i < ponds.Count; i++)
        {
            if (known.TryGetValue(i, out var line))
            {
                double[]? now = MiddleOf(keys[i]), then = MiddleOf(line.NamedFor.Select(s => (s[0], s[1])));
                bool moved = now is not null && then is not null && Distance(now, then) > Far;
                if (!moved && !(line.Fun && bases[i] is not null))
                {
                    names[i] = line.Name;
                    (line.Songs, line.Seen) = (Listed(keys[i]), today);
                    continue;
                }
            }
            fresh.Add(i);
        }

        // a name once given is never given to another pond, not even an old one
        var taken = store.SelectMany(e => e.Before.Select(b => b.Name).Prepend(e.Name)).Select(Normalizer.Normalize).ToHashSet(StringComparer.Ordinal);
        var used = store.SelectMany(e => e.Before.Select(b => b.Name).Prepend(e.Name)).Select(n => Normalizer.Normalize(TitleIn(n))).ToHashSet(StringComparer.Ordinal);
        var inUse = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var b in store.Select(e => e.Base).Concat(fresh.Select(i => bases[i])))
            if (b is not null) inUse[b] = inUse.GetValueOrDefault(b) + 1;
        var appeared = ponds.Select(p => p.Songs.Select(k => first[k]).Order().ToArray()).ToArray();
        var artists = ponds.Select(p => p.Songs.Select(k => Normalizer.BuildArtistKey(h.Names[k].Artist)).Distinct().Count()).ToArray();
        fresh.Sort((a, b) =>                               // who chooses first
        {
            int c = visits[b].CompareTo(visits[a]);
            if (c == 0) c = ponds[a].Songs.Count.CompareTo(ponds[b].Songs.Count);
            if (c == 0) c = artists[b].CompareTo(artists[a]);
            for (int j = 0; c == 0 && j < appeared[a].Length; j++) c = appeared[a][j].CompareTo(appeared[b][j]);
            return c != 0 ? c : a.CompareTo(b);
        });
        foreach (int i in fresh)
        {
            var name = bases[i];
            if (name is null)
                name = FunName(h.Names[ponds[i].Founder], taken);
            else if (inUse[name] > 1 || taken.Contains(Normalizer.Normalize(name)))
            {
                var songs = ponds[i].Songs.ToList();
                // a song names only one pond, as long as there is another
                var again = songs.ToDictionary(k => k, k => used.Contains(Normalizer.Normalize(Short(h.Names[k].Track))));
                songs.Sort((a, b) => again[a] != again[b] ? again[a].CompareTo(again[b]) : plays[a] != plays[b] ? plays[b].CompareTo(plays[a]) : h.CompareNames(a, b));
                name = songs.Select(k => $"{bases[i]} ({Short(h.Names[k].Track)})").FirstOrDefault(x => !taken.Contains(Normalizer.Normalize(x)))
                       ?? $"{bases[i]} ({FunName(h.Names[ponds[i].Founder], taken)})";
            }
            taken.Add(Normalizer.Normalize(name));
            used.Add(Normalizer.Normalize(TitleIn(name)));
            names[i] = name;
            if (!known.TryGetValue(i, out var line))
                store.Add(line = new NamedPond());
            else
                line.Before.Add(new OldName { Name = line.Name, Since = line.Since, Until = today });
            (line.Name, line.Base, line.Fun, line.Since, line.Seen) = (name, bases[i], bases[i] is null, today, today);
            (line.Songs, line.NamedFor) = (Listed(keys[i]), Listed(keys[i]));
        }
        return names;
    }

    /// <summary>Names of the one or two ponds a loop's plays mostly come from (at least a quarter each).</summary>
    public static List<string> Of(List<(string Name, HashSet<int> Songs)> named, Dictionary<int, int> plays)
    {
        var left = new Dictionary<int, int>(plays);
        int total = plays.Values.Sum();
        var result = new List<string>();
        for (int round = 0; round < 2; round++)
        {
            (int Share, string Name, HashSet<int> Songs) best = (0, "", new());
            foreach (var (name, songs) in named)
            {
                int share = left.Where(x => songs.Contains(x.Key)).Sum(x => x.Value);
                if (share > best.Share || (share == best.Share && string.CompareOrdinal(name, best.Name) > 0)) best = (share, name, songs);
            }
            if (best.Share == 0 || best.Share < 0.25 * total) break;
            result.Add(best.Name);
            foreach (int k in best.Songs) left.Remove(k);
        }
        return result;
    }

    private static readonly JsonSerializerOptions Options = new() { WriteIndented = true, IndentSize = 1, Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    public static List<NamedPond> Load(string path) =>
        File.Exists(path) ? JsonSerializer.Deserialize<List<NamedPond>>(File.ReadAllText(path))! : new();

    /// <summary>Writes a new file first, so a crash can't leave half a list.</summary>
    public static void Save(string path, List<NamedPond> store)
    {
        File.WriteAllText(path + ".part", JsonSerializer.Serialize(store, Options));
        File.Move(path + ".part", path, overwrite: true);
    }
}
