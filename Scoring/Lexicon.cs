namespace Moodwave.Scoring;

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Moodwave.Tools;

/// <summary>
/// V-E-T coefficients of one lexicon tag, plus its tier ("genre" or "mood") and family
/// (e.g. "hiphop:general"; decides the energy lane, parametrics §1.7a). A tag may split its weight between two
/// families: PrimaryWeight to Family, the rest to SecondaryFamily (lexicon v1.6, soft membership).
/// </summary>
public readonly record struct TagCoefficients(double V, double E, double T, string Tier, string Family = "",
    string SecondaryFamily = "", double PrimaryWeight = 1.0)
{
    public double this[Axis axis] => axis switch
    {
        Axis.V => V,
        Axis.E => E,
        _ => T
    };
}

public enum TagResolutionKind
{
    /// <summary>The tag (or its alias target) is in the lexicon.</summary>
    Scored,
    /// <summary>The tag is on the stoplist (artist names, places, formats, meta tags).</summary>
    Stop,
    /// <summary>The tag matches a stoplist pattern (years, decades, "best of", ratings…).</summary>
    Pattern,
    /// <summary>Not in the lexicon, not stopped: ignored for scoring, counted for the review list.</summary>
    Unknown
}

public readonly record struct TagResolution(TagResolutionKind Kind, TagCoefficients Coefficients = default);

/// <summary>
/// The tag lexicon (data/lexicon/, see README-Lexicon.md): tag → V-E-T coefficients, aliases,
/// stoplist and stoplist patterns. All keys are Norm v1 normalized, so lookups take the
/// normalized tags stored by TagStore.
///
/// Lookup order (identical to research/scripts/lexicon/reality_check_v2.py, resolve()):
/// 1. alias: tag → canonical tag
/// 2. stop:  the tag or its canonical form is on the stoplist
/// 3. pattern: the canonical form fully matches a stoplist pattern
/// 4. scored: the canonical form is in the lexicon
/// 5. otherwise unknown
/// </summary>
public sealed class Lexicon
{
    public const string LexiconFile = "lexicon_v1.csv";
    public const string AliasesFile = "aliases_v1.csv";
    public const string StoplistFile = "stoplist_v1.csv";
    public const string PatternsFile = "stoplist_patterns_v1.csv";

    private readonly Dictionary<string, TagCoefficients> _tags;
    private readonly Dictionary<string, string> _aliases;
    private readonly HashSet<string> _stop;
    private readonly IReadOnlyList<Regex> _patterns;

    public Lexicon(
        IReadOnlyDictionary<string, TagCoefficients> tags,
        IReadOnlyDictionary<string, string> aliases,
        IEnumerable<string> stoplist,
        IEnumerable<string> patterns)
    {
        _tags = new Dictionary<string, TagCoefficients>(StringComparer.Ordinal);
        foreach (var (tag, coefficients) in tags)
            _tags[Normalizer.Normalize(tag)] = coefficients;

        _aliases = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var (alias, canonical) in aliases)
            _aliases[Normalizer.Normalize(alias)] = Normalizer.Normalize(canonical);

        _stop = new HashSet<string>(stoplist.Select(Normalizer.Normalize), StringComparer.Ordinal);

        // Python's re.fullmatch: anchor the whole pattern (the files already use ^…$; anchoring twice is harmless).
        _patterns = patterns
            .Select(p => new Regex($"^(?:{p})$", RegexOptions.Compiled | RegexOptions.CultureInvariant))
            .ToList();
    }

    public int TagCount => _tags.Count;
    public int AliasCount => _aliases.Count;
    public int StopCount => _stop.Count;
    public int PatternCount => _patterns.Count;

    /// <summary>Loads the four lexicon files from a directory (usually data/lexicon next to the app).</summary>
    public static Lexicon Load(string directory)
    {
        var tags = new Dictionary<string, TagCoefficients>(StringComparer.Ordinal);
        foreach (var row in CsvTable.ReadFile(Path.Combine(directory, LexiconFile)))
        {
            tags[row["tag"]] = new TagCoefficients(
                ParseDouble(row["valence"]),
                ParseDouble(row["energy"]),
                ParseDouble(row["texture"]),
                row.TryGetValue("tier", out var tier) ? tier : "genre",
                row.TryGetValue("family", out var family) ? family : "",
                row.TryGetValue("secondary_family", out var secondary) ? secondary : "",
                row.TryGetValue("primary_weight", out var pw) && !string.IsNullOrWhiteSpace(pw) ? ParseDouble(pw) : 1.0);
        }

        var aliases = CsvTable.ReadFile(Path.Combine(directory, AliasesFile))
            .ToDictionary(r => r["alias"], r => r["canonical"], StringComparer.Ordinal);

        var stop = CsvTable.ReadFile(Path.Combine(directory, StoplistFile)).Select(r => r["tag"]);
        var patterns = CsvTable.ReadFile(Path.Combine(directory, PatternsFile)).Select(r => r["pattern"]);

        return new Lexicon(tags, aliases, stop, patterns);
    }

    /// <summary>Resolves one normalized tag (see the class summary for the order).</summary>
    public TagResolution Resolve(string tag)
    {
        string canonical = _aliases.TryGetValue(tag, out var target) ? target : tag;

        if (_stop.Contains(tag) || _stop.Contains(canonical))
            return new TagResolution(TagResolutionKind.Stop);

        foreach (var pattern in _patterns)
        {
            if (pattern.IsMatch(canonical))
                return new TagResolution(TagResolutionKind.Pattern);
        }

        if (_tags.TryGetValue(canonical, out var coefficients))
            return new TagResolution(TagResolutionKind.Scored, coefficients);

        return new TagResolution(TagResolutionKind.Unknown);
    }

    /// <summary>
    /// Alias + lexicon lookup without the stoplist and patterns: the lexicon entry a tag stands for.
    /// Used for the energy-lane family (mirrors energy_of/family in merge_sources.py).
    /// </summary>
    public bool TryGetEntry(string tag, out TagCoefficients coefficients)
    {
        string canonical = _aliases.TryGetValue(tag, out var target) ? target : tag;
        return _tags.TryGetValue(canonical, out coefficients);
    }

    private static double ParseDouble(string s) =>
        string.IsNullOrWhiteSpace(s) ? 0.0 : double.Parse(s, NumberStyles.Float, CultureInfo.InvariantCulture);
}
