namespace Moodwave.Tools;

using System;
using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

/// <summary>
/// Normalization specification v1 implementation as defined in cloud-middle-layer.md §5.5.
/// Provides deterministic Unicode normalization (NFKC + case folding), punctuation unification,
/// packaging-noise alias generation (preserving structural variants), and truncated 64-bit SHA-256 hashing.
/// </summary>
public static class Normalizer
{
    public const int NormVersion = 1;

    // Punctuation replacements
    private static readonly Regex CurlySingleQuotesRegex = new(@"[’‘‚‛`´]", RegexOptions.Compiled);
    private static readonly Regex CurlyDoubleQuotesRegex = new(@"[“”„‟«»]", RegexOptions.Compiled);
    // Hyphens and dashes: U+2010 hyphen and U+2011 non-breaking hyphen (common in MusicBrainz names,
    // e.g. "Man‐Size"), figure/en/em dash, horizontal bar, minus, small and full-width hyphen-minus.
    private static readonly Regex DashesRegex = new(@"[\u2010\u2011\u2012\u2013\u2014\u2015\u2212\uFE63\uFF0D]", RegexOptions.Compiled);
    private static readonly Regex WhitespaceRegex = new(@"\s+", RegexOptions.Compiled);

    // Invisible format characters that NFKC keeps and \s doesn't match: zero-width space,
    // zero-width non-joiner/joiner, word joiner, BOM / zero-width no-break space, soft hyphen.
    // Removed entirely (not replaced by a space), so "\u200bI'm" and "I'm" produce the same key.
    private static readonly Regex InvisibleRegex = new(@"[\u200B\u200C\u200D\u2060\uFEFF\u00AD]", RegexOptions.Compiled);

    // Featured artist removal in artist field: "Artist feat. Other" -> "Artist"
    private static readonly Regex ArtistFeatRegex = new(
        @"\s+(?:feat\.?|ft\.?|featuring)\s+.+$",
        RegexOptions.Compiled | RegexOptions.IgnoreCase);

    // Featured artist removal in track field outside brackets: "Track feat. Other" -> "Track"
    private static readonly Regex TrackTrailingFeatRegex = new(
        @"\s+(?:feat\.?|ft\.?|featuring)\s+.+$",
        RegexOptions.Compiled | RegexOptions.IgnoreCase);

    // Matches brackets: (content) or [content]
    private static readonly Regex BracketsRegex = new(@"([\(\[])([^\)\]]+)([\)\]])", RegexOptions.Compiled);

    // Matches trailing dash noise: " - Remastered 2011"
    private static readonly Regex DashTailRegex = new(@"\s+-\s+([^-]+)$", RegexOptions.Compiled);

    // Packaging noise keywords (remaster, reissue, deluxe, anniversary, bare year, bonus track)
    private static readonly Regex PackagingNoiseRegex = new(
        @"\b(?:remaster(?:ed)?|reissue|deluxe|anniversary|edition|bonus\s+track|bonus\s+version|\d{4})\b",
        RegexOptions.Compiled | RegexOptions.IgnoreCase);

    // Structural variants that must NEVER be stripped in primary or alias keys
    private static readonly Regex StructuralRegex = new(
        @"\b(?:live|acoustic|unplugged|remix|edit|demo|instrumental|orchestral)\b",
        RegexOptions.Compiled | RegexOptions.IgnoreCase);

    private static readonly Regex FeatMarkerRegex = new(
        @"\b(?:feat\.?|ft\.?|featuring)\b",
        RegexOptions.Compiled | RegexOptions.IgnoreCase);

    private static readonly Regex FeatLeadingRegex = new(
        @"^(?:feat\.?|ft\.?|featuring)\b",
        RegexOptions.Compiled | RegexOptions.IgnoreCase);

    private static readonly Regex FeatTailInsideBracketRegex = new(
        @"[\s,/–-]+(?:feat\.?|ft\.?|featuring)\b.*$",
        RegexOptions.Compiled | RegexOptions.IgnoreCase);

    /// <summary>
    /// Normalizes a string according to Norm v1:
    /// 1. Unicode NFKC normalization
    /// 2. Remove invisible format characters (zero-width spaces/joiners, BOM, soft hyphen)
    /// 3. Lowercase: per-character, context-free, length-preserving (invariant culture), with
    ///    U+0130 'İ' mapped to plain 'i' first. No final-sigma rule ('ΟΔΟΣ' -> 'οδοσ'),
    ///    no expansions ('ß' stays 'ß'). Ports to other platforms must reproduce exactly this.
    /// 4. Punctuation unification (curly quotes/apostrophes -> ', curly double quotes -> ", dashes -> -)
    /// 5. Collapse all whitespace runs (including non-breaking spaces) to a single ASCII space and trim.
    /// </summary>
    public static string Normalize(string? input)
    {
        if (string.IsNullOrWhiteSpace(input))
            return string.Empty;

        // 1. Unicode NFKC
        string nfkc = input.Normalize(NormalizationForm.FormKC);

        // 2. Remove invisible format characters
        string visible = InvisibleRegex.Replace(nfkc, string.Empty);

        // 3. Context-free invariant lowercase; pin Turkish dotted capital I to plain i so the
        //    result doesn't depend on runtime casing tables.
        string lowered = visible.Replace('\u0130', 'i').ToLowerInvariant();

        // 4. Punctuation unification
        string punc = CurlySingleQuotesRegex.Replace(lowered, "'");
        punc = CurlyDoubleQuotesRegex.Replace(punc, "\"");
        punc = DashesRegex.Replace(punc, "-");

        // 5. Collapse whitespace
        string collapsed = WhitespaceRegex.Replace(punc, " ").Trim();

        return collapsed;
    }

    /// <summary>
    /// Generates an alias normalization by stripping packaging noise (remasters, reissues, deluxe, bare years,
    /// featured-artist credits) while STRICTLY PRESERVING structural variants (live, acoustic, unplugged, remix, etc.).
    /// </summary>
    public static string NormalizeAlias(string? input, bool isArtist = false)
    {
        string baseNorm = Normalize(input);
        if (string.IsNullOrEmpty(baseNorm))
            return string.Empty;

        string result = baseNorm;

        if (isArtist)
        {
            // Strip featured artist in artist field
            result = ArtistFeatRegex.Replace(result, string.Empty);
        }
        else
        {
            // 1. Clean featured artist inside brackets
            result = CleanFeatInsideBrackets(result);

            // 2. Clean trailing featured artist outside brackets
            result = TrackTrailingFeatRegex.Replace(result, string.Empty);

            // 3. Clean packaging noise inside brackets (unless structural)
            result = BracketsRegex.Replace(result, m =>
            {
                string content = m.Groups[2].Value.Trim();
                // Never strip if it contains structural keywords
                if (StructuralRegex.IsMatch(content))
                    return m.Value;

                if (PackagingNoiseRegex.IsMatch(content))
                    return string.Empty;

                return m.Value;
            });

            // 4. Clean trailing packaging noise separated by dash
            result = DashTailRegex.Replace(result, m =>
            {
                string tail = m.Groups[1].Value.Trim();
                if (StructuralRegex.IsMatch(tail))
                    return m.Value;

                if (PackagingNoiseRegex.IsMatch(tail))
                    return string.Empty;

                return m.Value;
            });
        }

        return WhitespaceRegex.Replace(result, " ").Trim();
    }

    /// <summary>
    /// Builds the primary track key: norm(artist) + ":::" + norm(track)
    /// </summary>
    public static string BuildTrackKey(string artist, string track)
    {
        return $"{Normalize(artist)}:::{Normalize(track)}";
    }

    /// <summary>
    /// Builds the alias track key with packaging noise stripped, or null if identical to primary key.
    /// </summary>
    public static string? BuildTrackAliasKey(string artist, string track)
    {
        string primaryKey = BuildTrackKey(artist, track);
        string aliasKey = $"{NormalizeAlias(artist, isArtist: true)}:::{NormalizeAlias(track, isArtist: false)}";

        return string.Equals(aliasKey, primaryKey, StringComparison.Ordinal) ? null : aliasKey;
    }

    /// <summary>
    /// Builds the primary album key: norm(artist) + ":::" + norm(album)
    /// </summary>
    public static string BuildAlbumKey(string artist, string album)
    {
        return $"{Normalize(artist)}:::{Normalize(album)}";
    }

    /// <summary>
    /// Builds the primary artist key: norm(artist)
    /// </summary>
    public static string BuildArtistKey(string artist)
    {
        return Normalize(artist);
    }

    /// <summary>
    /// Computes the 64-bit truncated SHA-256 hash (first 8 bytes, big-endian uint64) for a key.
    /// </summary>
    public static ulong ComputeHash(string normalizedKey)
    {
        byte[] bytes = Encoding.UTF8.GetBytes(normalizedKey);
        byte[] hash = SHA256.HashData(bytes);
        return BinaryPrimitives.ReadUInt64BigEndian(hash.AsSpan(0, 8));
    }

    /// <summary>
    /// Computes the 64-bit truncated SHA-256 hash as signed Int64 for SQLite INTEGER storage.
    /// </summary>
    public static long ComputeHashInt64(string normalizedKey)
    {
        byte[] bytes = Encoding.UTF8.GetBytes(normalizedKey);
        byte[] hash = SHA256.HashData(bytes);
        return BinaryPrimitives.ReadInt64BigEndian(hash.AsSpan(0, 8));
    }

    /// <summary>
    /// Computes the 16-character lowercase hex representation of the 64-bit truncated SHA-256 hash.
    /// </summary>
    public static string ComputeHashHex(string normalizedKey)
    {
        byte[] bytes = Encoding.UTF8.GetBytes(normalizedKey);
        byte[] hash = SHA256.HashData(bytes);
        return Convert.ToHexString(hash, 0, 8).ToLowerInvariant();
    }

    /// <summary>
    /// Checks whether the text contains a structural recording variant (live, acoustic, unplugged, remix, etc.).
    /// </summary>
    public static bool ContainsStructuralVariant(string? text)
    {
        return !string.IsNullOrWhiteSpace(text) && StructuralRegex.IsMatch(text);
    }

    private static string CleanFeatInsideBrackets(string text)
    {
        return BracketsRegex.Replace(text, m =>
        {
            string openBracket = m.Groups[1].Value;
            string content = m.Groups[2].Value.Trim();
            string closeBracket = m.Groups[3].Value;

            if (FeatMarkerRegex.IsMatch(content))
            {
                // If the entire bracket content starts with feat: strip entire bracket
                if (FeatLeadingRegex.IsMatch(content))
                    return string.Empty;

                // Otherwise, strip only the feat tail (e.g. "Unplugged feat. Amy Lee" -> "Unplugged")
                string cleaned = FeatTailInsideBracketRegex.Replace(content, string.Empty).Trim();
                if (!string.IsNullOrEmpty(cleaned))
                    return $"{openBracket}{cleaned}{closeBracket}";

                return string.Empty;
            }

            return m.Value;
        });
    }
}
