namespace Moodwave.Scoring;

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using Moodwave.Models;

/// <summary>Where one axis of a merged vector came from (parametrics §2, the seven-step chain).</summary>
public enum MergedSource
{
    None,
    TagsTrack,
    TagsAlbumBlend,
    TagsAlbum,
    DiscogsAlbum,
    TagsArtist,
    DiscogsArtist,
    Override
}

/// <summary>Chain options: the product chain skips the research tags; exceptions replace the result per axis.</summary>
public sealed record MergeOptions(bool NoTags = false, IReadOnlyDictionary<string, AlbumOverride>? Overrides = null)
{
    public static readonly MergeOptions Research = new();
}

/// <summary>
/// A track's final vector, where each axis came from, the energy lane with the largest share (if any lane applied)
/// and the source labels as research writes them ("discogs_album+lanemix_groove:jazz_acoustic(album)", "override_jens").
/// </summary>
public sealed record MergedTrack(
    ScoredTrack Tags,
    Vet<double> Value,
    Vet<MergedSource> Source,
    string? Lane,
    Vet<string> Label);

/// <summary>
/// Merges the tag archive and Discogs per axis (parametrics §2):
///   research chain: tags track → tags album (blend) → Discogs album → tags artist → Discogs artist → none
///   product chain (NoTags): Discogs album → Discogs artist → none
/// then applies the energy lanes v2/v3 (§1.7a; arousal: album, else artist, for the nudge) and finally the album
/// exceptions (§1.6). Mirrors research/scripts/pipeline/merge_sources.py (--no-tags, --overrides).
/// </summary>
public sealed class MergedScoringRun
{
    private readonly DiscogsScoringRun _discogs;
    private readonly EnergyLanes _lanes;
    private readonly DiscogsCatalog _catalog;
    private readonly DiscogsParameters _discogsParameters;

    public MergedScoringRun(DiscogsScoringRun discogs, DiscogsCatalog catalog, EnergyLanes lanes, DiscogsParameters? discogsParameters = null)
    {
        _discogs = discogs;
        _catalog = catalog;
        _lanes = lanes;
        _discogsParameters = discogsParameters ?? DiscogsParameters.Default;
    }

    /// <param name="tagScores">Results of TagScoringRun.Run.</param>
    /// <param name="tagsFor">Archived tags (for the lane family of tag-sourced energy).</param>
    /// <param name="moods">AcousticBrainz moods per track key (only tracks that have audio data).</param>
    public IReadOnlyList<MergedTrack> Run(
        IReadOnlyList<ScoredTrack> tagScores,
        Func<TagLevel, string, IReadOnlyList<EntityTag>?> tagsFor,
        IReadOnlyDictionary<string, AcousticMood> moods,
        MergeOptions? options = null)
    {
        options ??= MergeOptions.Research;
        var (albumArousal, artistArousal) = EnergyLanes.EntityArousal(tagScores, moods);
        var results = new List<MergedTrack>(tagScores.Count);

        foreach (var t in tagScores)
        {
            string artistKey = TagScoringRun.ArtistKey(t.Artist);
            var d = _discogs.Track(t.DominantAlbumKey, artistKey);

            var value = new Vet<double>(0, 0, 0);
            var source = new Vet<MergedSource>(MergedSource.None, MergedSource.None, MergedSource.None);
            foreach (var axis in Axes.All)
            {
                var ls = options.NoTags ? ScoreSource.None : t.Vector.Source[axis];
                double v;
                MergedSource src;
                if (ls is ScoreSource.Track or ScoreSource.AlbumBlend or ScoreSource.Album)
                    (v, src) = (t.Vector.Value[axis], ls switch
                    {
                        ScoreSource.Track => MergedSource.TagsTrack,
                        ScoreSource.AlbumBlend => MergedSource.TagsAlbumBlend,
                        _ => MergedSource.TagsAlbum
                    });
                else if (d.Source[axis] == ScoreSource.Album)
                    (v, src) = (d.Value[axis], MergedSource.DiscogsAlbum);
                else if (ls == ScoreSource.Artist)
                    (v, src) = (t.Vector.Value[axis], MergedSource.TagsArtist);
                else if (d.Source[axis] == ScoreSource.Artist)
                    (v, src) = (d.Value[axis], MergedSource.DiscogsArtist);
                else
                    (v, src) = (0.0, MergedSource.None);
                value = value.With(axis, v);
                source = source.With(axis, src);
            }

            var label = new Vet<string>(Src(source.V), Src(source.E), Src(source.T));

            // energy lanes v2/v3: blend of the lanes the energy entity belongs to; arousal only feeds the nudge
            string? lane = null;
            var shares = _lanes.Shares(EnergyLabels(t, source.E, artistKey, tagsFor));
            if (shares.Count > 0)
            {
                double? arousal = null;
                string level = "(album)";
                if (!string.IsNullOrEmpty(t.DominantAlbumKey) && albumArousal.TryGetValue(t.DominantAlbumKey, out var aa))
                    arousal = aa;
                else
                {
                    level = "(artist)";
                    if (artistArousal.TryGetValue(artistKey, out var ra))
                        arousal = ra;
                }
                var (e, top, majority, nudged) = EnergyLanes.Blend(shares, value.E, arousal);
                value = value.With(Axis.E, e);
                lane = top.Family;
                label = label.With(Axis.E, label.E + (majority ? "+lane_" : "+lanemix_") + top.Family + (nudged ? level : ""));
            }

            // album exceptions: last step, per axis
            if (options.Overrides is not null && t.DominantAlbumKey is not null
                && options.Overrides.TryGetValue(t.DominantAlbumKey, out var ov))
            {
                foreach (var axis in Axes.All)
                    if (ov[axis] is double x)
                    {
                        value = value.With(axis, x);
                        source = source.With(axis, MergedSource.Override);
                        label = label.With(axis, "override_" + ov.Source);
                    }
            }
            results.Add(new MergedTrack(t, value, source, lane, label));
        }
        return results;
    }

    /// <summary>Labels (with weights) of the entity that supplied the track's energy.</summary>
    private IEnumerable<(string, double)> EnergyLabels(
        ScoredTrack t, MergedSource energySource, string artistKey, Func<TagLevel, string, IReadOnlyList<EntityTag>?> tagsFor)
    {
        IReadOnlyList<EntityTag>? tags = energySource switch
        {
            MergedSource.TagsTrack => tagsFor(TagLevel.Track, t.TrackKey),
            MergedSource.TagsAlbum or MergedSource.TagsAlbumBlend => t.DominantAlbumKey is null ? null : tagsFor(TagLevel.Album, t.DominantAlbumKey),
            MergedSource.TagsArtist => tagsFor(TagLevel.Artist, artistKey),
            _ => null
        };
        if (tags is not null)
            return tags.Select(x => (x.Tag, (double)x.Weight));

        if (energySource is MergedSource.DiscogsAlbum or MergedSource.DiscogsArtist
            && t.DominantAlbumKey is not null && _catalog.AlbumMaster.TryGetValue(t.DominantAlbumKey, out var m))
        {
            var genres = _catalog.GenresOf(m);
            var styles = _catalog.StylesOf(m).Take(_discogsParameters.MaxStyles);
            return genres.Select(g => (g, 1.0 / genres.Count))
                .Concat(styles.Select(s => (s, _discogsParameters.StyleWeight)));
        }
        return Array.Empty<(string, double)>();
    }

    private static string Src(MergedSource s) => s switch
    {
        MergedSource.TagsTrack => "tags_track",
        MergedSource.TagsAlbumBlend => "tags_album_blend",
        MergedSource.TagsAlbum => "tags_album",
        MergedSource.DiscogsAlbum => "discogs_album",
        MergedSource.TagsArtist => "tags_artist",
        MergedSource.DiscogsArtist => "discogs_artist",
        MergedSource.Override => "override",
        _ => "none"
    };

    /// <summary>Writes the merged result in the column layout of research's track_vectors_merged.csv.</summary>
    public static void WriteCsv(string path, IEnumerable<MergedTrack> tracks)
    {
        static string Num(double d) => d.ToString("0.0000", CultureInfo.InvariantCulture);
        static string Field(string s) => s.IndexOfAny(new[] { ',', '"', '\n', '\r' }) >= 0 ? $"\"{s.Replace("\"", "\"\"")}\"" : s;

        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        using var w = new StreamWriter(path, false, new UTF8Encoding(false));
        w.NewLine = "\n";
        w.WriteLine("track_key,artist,track,plays,v,e,t,src_v,src_e,src_t,dominant_album");
        foreach (var m in tracks)
        {
            var t = m.Tags;
            w.WriteLine(string.Join(",",
                Field(t.TrackKey), Field(t.Artist), Field(t.Track), t.Plays.ToString(CultureInfo.InvariantCulture),
                Num(m.Value.V), Num(m.Value.E), Num(m.Value.T),
                Field(m.Label.V), Field(m.Label.E), Field(m.Label.T),
                Field(t.DominantAlbumKey ?? "")));
        }
    }
}
