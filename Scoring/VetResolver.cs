namespace Moodwave.Scoring;

using System;

/// <summary>
/// Per-axis fallback for one track (docs/continuous-vet-parametrics.md §2, tag steps) followed
/// by the zero-point offset (Eq. 3d). For each axis independently:
///   1. track covers the axis and |s| ≥ blend cutoff  → track
///   2. track covers it weakly and the album covers it → 0.6·track + 0.4·album (album_blend)
///   3. track covers it weakly, album doesn't         → track
///   4. album covers it                                → album
///   5. artist covers it                               → 0.5·artist
///   6. otherwise                                      → 0 (none)
/// Offset: value − δ, and for the artist step 0.5·(s − δ), i.e. δ is applied before the artist
/// scaling. Uncovered axes stay 0 and are not shifted.
/// Mirrors fill() and the offset line in research/scripts/lexicon/reality_check_v2.py.
/// The Discogs steps of the chain (§2 steps 4 and 6) and the energy lanes (§1.7) come later.
/// </summary>
public sealed class VetResolver
{
    private readonly ScoringParameters _p;

    public VetResolver(ScoringParameters? parameters = null) => _p = parameters ?? ScoringParameters.Default;

    public TrackVector Resolve(EntityScore? track, EntityScore? album, EntityScore? artist)
    {
        var value = new Vet<double>(0, 0, 0);
        var source = new Vet<ScoreSource>(ScoreSource.None, ScoreSource.None, ScoreSource.None);

        foreach (var axis in Axes.All)
        {
            bool t = track is not null && track.Covered[axis];
            bool al = album is not null && album.Covered[axis];
            bool ar = artist is not null && artist.Covered[axis];

            double v;
            ScoreSource src;
            if (t && Math.Abs(track!.Score[axis]) >= _p.BlendCutoff)
            {
                (v, src) = (track.Score[axis], ScoreSource.Track);
            }
            else if (t && al)
            {
                (v, src) = (_p.BlendTrackWeight * track!.Score[axis] + _p.BlendAlbumWeight * album!.Score[axis], ScoreSource.AlbumBlend);
            }
            else if (t)
            {
                (v, src) = (track!.Score[axis], ScoreSource.Track);
            }
            else if (al)
            {
                (v, src) = (album!.Score[axis], ScoreSource.Album);
            }
            else if (ar)
            {
                (v, src) = (_p.ArtistScale * artist!.Score[axis], ScoreSource.Artist);
            }
            else
            {
                (v, src) = (0.0, ScoreSource.None);
            }

            value = value.With(axis, v);
            source = source.With(axis, src);
        }

        double rawEnergy = value.E;

        foreach (var axis in Axes.All)
        {
            var src = source[axis];
            if (src == ScoreSource.None)
                continue;
            double scale = src == ScoreSource.Artist ? _p.ArtistScale : 1.0;
            value = value.With(axis, value[axis] - _p.Offset[axis] * scale);
        }

        return new TrackVector(value, source, rawEnergy);
    }
}
