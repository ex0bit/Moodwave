namespace Moodwave.Scoring;

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Moodwave.Tools;

/// <summary>Constants of the Discogs scorer (parametrics §1.6, Eq. 3e–3h). Defaults = research baseline merged_v1.8.</summary>
public sealed record DiscogsParameters
{
    /// <summary>Eq. 3e: total weight shared by an album's genres.</summary>
    public double GenreTotal { get; init; } = 1.0;
    /// <summary>Eq. 3e: weight per style.</summary>
    public double StyleWeight { get; init; } = 0.5;
    /// <summary>Eq. 3e: only the first styles count (Discogs lists them roughly by importance).</summary>
    public int MaxStyles { get; init; } = 3;
    /// <summary>Eq. 3f: labels within this span of each other agree.</summary>
    public double ConsensusSpan { get; init; } = 0.30;
    /// <summary>Eq. 3f: weight factor of labels outside the agreeing group.</summary>
    public double OutlierFactor { get; init; } = 0.5;
    /// <summary>Eq. 3g: β_D.</summary>
    public double Beta { get; init; } = 30.0;
    /// <summary>Eq. 3b on the 0–100 scale.</summary>
    public double WMin { get; init; } = 10.0;
    /// <summary>Eq. 3g: q_D with at least one scored style / with genres only.</summary>
    public double QWithStyle { get; init; } = 1.0;
    public double QGenreOnly { get; init; } = 0.5;
    /// <summary>Eq. 3d: Discogs zero point per axis.</summary>
    public Vet<double> Offset { get; init; } = new(0.05, 0.40, 0.0);

    public static DiscogsParameters Default { get; } = new();
}

/// <summary>
/// Discogs label → V-E-T: data/lexicon/discogs_v1.csv first (Discogs-only styles, aliases into the
/// lexicon, stop entries), then the main lexicon for styles/genres that share a name with a tag.
/// Mirrors load_lookup() in research/scripts/discogs/discogs_score.py.
/// </summary>
public sealed class DiscogsLexicon
{
    public const string File = "discogs_v1.csv";

    private readonly Lexicon _lexicon;
    // value null = stop entry
    private readonly Dictionary<string, TagCoefficients?> _own = new(StringComparer.Ordinal);

    public DiscogsLexicon(Lexicon lexicon, IEnumerable<IReadOnlyDictionary<string, string>> rows)
    {
        _lexicon = lexicon;
        foreach (var r in rows)
        {
            string key = Normalizer.Normalize(r["style"]);
            switch (r["kind"])
            {
                case "stop":
                    _own[key] = null;
                    break;
                case "alias":
                    if (!lexicon.TryGetEntry(Normalizer.Normalize(r["maps_to"]), out var target))
                        throw new InvalidDataException($"discogs_v1.csv: alias '{r["style"]}' points to '{r["maps_to"]}', which is not in the lexicon.");
                    _own[key] = target;
                    break;
                default:
                    _own[key] = new TagCoefficients(Parse(r["valence"]), Parse(r["energy"]), Parse(r["texture"]), "genre");
                    break;
            }
        }
    }

    public static DiscogsLexicon Load(Lexicon lexicon, string directory) =>
        new(lexicon, CsvTable.ReadFile(Path.Combine(directory, File)));

    /// <summary>Coefficients of a Discogs genre or style, or null if it is stopped or unknown.</summary>
    public TagCoefficients? Lookup(string label)
    {
        string key = Normalizer.Normalize(label);
        if (_own.TryGetValue(key, out var own))
            return own;
        var r = _lexicon.Resolve(key);
        return r.Kind == TagResolutionKind.Scored ? r.Coefficients : null;
    }

    private static double Parse(string s) =>
        string.IsNullOrWhiteSpace(s) ? 0.0 : double.Parse(s, NumberStyles.Float, CultureInfo.InvariantCulture);
}

/// <summary>Uncalibrated Discogs album score (Eq. 3g without q and δ), its coverage and q_D.</summary>
public sealed record DiscogsAlbumScore(Vet<double> Unscaled, Vet<bool> Covered, double Q)
{
    /// <summary>Eq. 3g with the offset: q_D · (s − δ_D) per axis.</summary>
    public EntityScore Calibrated(Vet<double> offset) => new(
        new Vet<double>(Q * (Unscaled.V - offset.V), Q * (Unscaled.E - offset.E), Q * (Unscaled.T - offset.T)),
        Covered);
}

/// <summary>Scores one Discogs master from its genres and styles (parametrics Eq. 3e–3g).</summary>
public sealed class DiscogsScorer
{
    private readonly DiscogsLexicon _lexicon;
    private readonly DiscogsParameters _p;

    public DiscogsScorer(DiscogsLexicon lexicon, DiscogsParameters? parameters = null)
    {
        _lexicon = lexicon;
        _p = parameters ?? DiscogsParameters.Default;
    }

    public DiscogsParameters Parameters => _p;

    /// <summary>Null when neither a genre nor a style can be scored.</summary>
    public DiscogsAlbumScore? ScoreAlbum(IReadOnlyList<string> genres, IReadOnlyList<string> styles)
    {
        var scoredGenres = genres.Select(_lexicon.Lookup).Where(c => c is not null).Select(c => c!.Value).ToList();
        var scoredStyles = styles.Select(_lexicon.Lookup).Where(c => c is not null).Select(c => c!.Value).Take(_p.MaxStyles).ToList();

        var labels = new List<(TagCoefficients C, double W)>();
        foreach (var g in scoredGenres)
            labels.Add((g, _p.GenreTotal / scoredGenres.Count));
        foreach (var s in scoredStyles)
            labels.Add((s, _p.StyleWeight));
        if (labels.Count == 0)
            return null;

        double q = scoredStyles.Count > 0 ? _p.QWithStyle : _p.QGenreOnly;
        var unscaled = new double[3];
        var covered = new bool[3];
        foreach (var axis in Axes.All)
        {
            var values = labels.Select(l => l.C[axis]).ToList();
            var f = ConsensusFactors(values, _p.ConsensusSpan, _p.OutlierFactor);
            // compensated sums, like the research reference (Python's sum())
            double wp = PreciseSum.Of(labels.Select((l, i) => 100 * l.W * f[i] * Math.Max(0.0, l.C[axis])));
            double wn = PreciseSum.Of(labels.Select((l, i) => 100 * l.W * f[i] * Math.Max(0.0, -l.C[axis])));
            unscaled[(int)axis] = (wp - wn) / (wp + wn + _p.Beta);
            covered[(int)axis] = wp + wn >= _p.WMin;
        }
        return new DiscogsAlbumScore(
            new Vet<double>(unscaled[0], unscaled[1], unscaled[2]),
            new Vet<bool>(covered[0], covered[1], covered[2]), q);
    }

    /// <summary>
    /// Eq. 3f, per axis: the largest group of labels whose values lie within `span` keeps weight 1,
    /// the others get `outlier`. Equally large groups: the tightest wins; still tied (or every group
    /// has one label, or all agree): nothing is damped. Mirrors consensus_factors() in discogs_score.py.
    /// </summary>
    public static double[] ConsensusFactors(IReadOnlyList<double> values, double span = 0.30, double outlier = 0.5)
    {
        int n = values.Count;
        var ones = Enumerable.Repeat(1.0, n).ToArray();
        if (n <= 2 && (n < 2 || Math.Abs(values[0] - values[1]) > span))
            return ones;

        var order = Enumerable.Range(0, n).OrderBy(i => values[i]).ToArray();   // stable, like Python's sorted
        var groups = new List<(HashSet<int> Members, double Span)>();
        for (int i = 0; i < n; i++)
        {
            var members = new HashSet<int>();
            for (int j = i; j < n; j++)
            {
                if (values[order[j]] - values[order[i]] <= span + 1e-9)
                    members.Add(order[j]);
            }
            double width = Math.Round(members.Max(k => values[k]) - members.Min(k => values[k]), 9);
            if (!groups.Any(g => g.Members.SetEquals(members)))
                groups.Add((members, width));
        }

        int best = groups.Max(g => g.Members.Count);
        if (best == n || best == 1)
            return ones;
        var top = groups.Where(g => g.Members.Count == best).ToList();
        double tight = top.Min(g => g.Span);
        top = top.Where(g => g.Span == tight).ToList();
        if (top.Count > 1)
            return ones;

        var keep = top[0].Members;
        return Enumerable.Range(0, n).Select(i => keep.Contains(i) ? 1.0 : outlier).ToArray();
    }
}

/// <summary>
/// The Discogs data a library needs: genres and styles per master, the main artist of each master,
/// which library album maps to which master, and Discogs artist names for artist resolution.
/// Filled from research's subsets (Tools/DiscogsStore) or, later, from the registry snapshot.
/// </summary>
public sealed class DiscogsCatalog
{
    public IReadOnlyDictionary<long, IReadOnlyList<string>> Genres { get; }
    /// <summary>Styles per master in Discogs order.</summary>
    public IReadOnlyDictionary<long, IReadOnlyList<string>> Styles { get; }
    public IReadOnlyDictionary<long, long> MainArtist { get; }
    /// <summary>Library album key (Norm v1) → master id, first match wins.</summary>
    public IReadOnlyDictionary<string, long> AlbumMaster { get; }

    private readonly Dictionary<string, long> _artistByVotes;
    private readonly Dictionary<string, long> _artistByUniqueName;
    private readonly Dictionary<long, List<long>> _mastersOf;

    /// <param name="albumMatches">(album key, master id) in file order.</param>
    /// <param name="names">(Discogs artist id, kind name|variation|alias, Norm v1 name key).</param>
    /// <param name="artistsWithMasters">Discogs artist ids that are the main artist of at least one master.</param>
    public DiscogsCatalog(
        IReadOnlyDictionary<long, IReadOnlyList<string>> genres,
        IReadOnlyDictionary<long, IReadOnlyList<string>> styles,
        IEnumerable<(long Master, long Artist)> mainArtists,
        IEnumerable<(string AlbumKey, long Master)> albumMatches,
        IEnumerable<(long Artist, string Kind, string NameKey)> names,
        IEnumerable<long> artistsWithMasters)
    {
        Genres = genres;
        Styles = styles;

        var main = new Dictionary<long, long>();
        _mastersOf = new Dictionary<long, List<long>>();
        foreach (var (m, a) in mainArtists)
        {
            main[m] = a;
            if (!_mastersOf.TryGetValue(a, out var list))
                _mastersOf[a] = list = new List<long>();
            list.Add(m);
        }
        MainArtist = main;

        var albumMaster = new Dictionary<string, long>(StringComparer.Ordinal);
        var order = new List<(string, long)>();
        foreach (var (key, m) in albumMatches)
        {
            if (albumMaster.TryAdd(key, m))
                order.Add((key, m));
        }
        AlbumMaster = albumMaster;

        // Votes: the Discogs artist credited first on most of a library artist's matched albums.
        // Ties go to the artist counted first (file order), like Python's Counter.most_common.
        var votes = new Dictionary<string, Dictionary<long, (int Count, int FirstSeen)>>(StringComparer.Ordinal);
        int seq = 0;
        foreach (var (key, m) in order)
        {
            if (!main.TryGetValue(m, out var aid))
                continue;
            string artistKey = key.Split(":::", 2)[0];
            if (!votes.TryGetValue(artistKey, out var perArtist))
                votes[artistKey] = perArtist = new Dictionary<long, (int, int)>();
            perArtist[aid] = perArtist.TryGetValue(aid, out var v) ? (v.Count + 1, v.FirstSeen) : (1, seq);
            seq++;
        }
        _artistByVotes = votes.ToDictionary(
            kv => kv.Key,
            kv => kv.Value.OrderByDescending(x => x.Value.Count).ThenBy(x => x.Value.FirstSeen).First().Key,
            StringComparer.Ordinal);

        var withMasters = new HashSet<long>(artistsWithMasters);
        _artistByUniqueName = names
            .Where(n => n.Kind == "name" && withMasters.Contains(n.Artist))
            .GroupBy(n => n.NameKey, StringComparer.Ordinal)
            .Select(g => (g.Key, Ids: g.Select(n => n.Artist).Distinct().ToList()))
            .Where(x => x.Ids.Count == 1)
            .ToDictionary(x => x.Key, x => x.Ids[0], StringComparer.Ordinal);
    }

    /// <summary>
    /// Discogs artist for a library artist key: the one credited on most of their matched albums,
    /// else a unique exact-name match that has masters, else null (ambiguous or unknown).
    /// </summary>
    public long? ResolveArtist(string artistKey) =>
        _artistByVotes.TryGetValue(artistKey, out var a) ? a
        : _artistByUniqueName.TryGetValue(artistKey, out var b) ? b
        : null;

    public IReadOnlyList<long> MastersOf(long artistId) =>
        _mastersOf.TryGetValue(artistId, out var l) ? l : Array.Empty<long>();

    public IReadOnlyList<string> GenresOf(long master) =>
        Genres.TryGetValue(master, out var g) ? g : Array.Empty<string>();

    public IReadOnlyList<string> StylesOf(long master) =>
        Styles.TryGetValue(master, out var s) ? s : Array.Empty<string>();
}

/// <summary>A track's Discogs vector: dominant album's master, else the artist (×0.5), per axis.</summary>
public sealed record DiscogsTrackVector(Vet<double> Value, Vet<ScoreSource> Source);

/// <summary>Per-track Discogs scores (parametrics §1.6, Eq. 3h). Mirrors score_tracks() in discogs_score.py.</summary>
public sealed class DiscogsScoringRun
{
    private readonly DiscogsCatalog _catalog;
    private readonly DiscogsScorer _scorer;
    private readonly double _artistScale;
    private readonly Dictionary<long, EntityScore?> _albums = new();
    private readonly Dictionary<long, EntityScore?> _artists = new();

    public DiscogsScoringRun(DiscogsCatalog catalog, DiscogsScorer scorer, double artistScale = 0.5)
    {
        _catalog = catalog;
        _scorer = scorer;
        _artistScale = artistScale;
    }

    /// <summary>Calibrated album score q·(s − δ), cached.</summary>
    public EntityScore? Album(long master)
    {
        if (!_albums.TryGetValue(master, out var score))
        {
            var raw = _scorer.ScoreAlbum(_catalog.GenresOf(master), _catalog.StylesOf(master));
            _albums[master] = score = raw?.Calibrated(_scorer.Parameters.Offset);
        }
        return score;
    }

    /// <summary>Eq. 3h: mean of the artist's calibrated album scores, per covered axis.</summary>
    public EntityScore? Artist(long artistId)
    {
        if (_artists.TryGetValue(artistId, out var cached))
            return cached;

        var sums = new double[3];
        var counts = new int[3];
        foreach (var m in _catalog.MastersOf(artistId))
        {
            var s = Album(m);
            if (s is null)
                continue;
            foreach (var axis in Axes.All)
            {
                if (s.Covered[axis])
                {
                    sums[(int)axis] += s.Score[axis];
                    counts[(int)axis]++;
                }
            }
        }
        EntityScore? result = counts.All(c => c == 0) ? null : new EntityScore(
            new Vet<double>(Mean(0), Mean(1), Mean(2)),
            new Vet<bool>(counts[0] > 0, counts[1] > 0, counts[2] > 0));
        _artists[artistId] = result;
        return result;

        double Mean(int i) => counts[i] > 0 ? sums[i] / counts[i] : 0.0;
    }

    public DiscogsTrackVector Track(string? dominantAlbumKey, string artistKey)
    {
        EntityScore? album = dominantAlbumKey is not null && _catalog.AlbumMaster.TryGetValue(dominantAlbumKey, out var m) ? Album(m) : null;
        long? aid = _catalog.ResolveArtist(artistKey);
        EntityScore? artist = aid is null ? null : Artist(aid.Value);

        var value = new Vet<double>(0, 0, 0);
        var source = new Vet<ScoreSource>(ScoreSource.None, ScoreSource.None, ScoreSource.None);
        foreach (var axis in Axes.All)
        {
            if (album is not null && album.Covered[axis])
            {
                value = value.With(axis, album.Score[axis]);
                source = source.With(axis, ScoreSource.Album);
            }
            else if (artist is not null && artist.Covered[axis])
            {
                value = value.With(axis, _artistScale * artist.Score[axis]);
                source = source.With(axis, ScoreSource.Artist);
            }
        }
        return new DiscogsTrackVector(value, source);
    }
}
