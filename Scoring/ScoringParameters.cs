namespace Moodwave.Scoring;

using System.Collections.Generic;

/// <summary>
/// Constants of the tag scorer (docs/continuous-vet-parametrics.md). Defaults are the
/// values of baseline lastfm_v1.5 / research/scripts/lexicon/reality_check_v2.py. All of them are
/// provisional (see the spec for how each was set).
/// </summary>
public sealed record ScoringParameters
{
    /// <summary>β in Eq. 3: brake against thin evidence.</summary>
    public double Beta { get; init; } = 30.0;

    /// <summary>W_min in Eq. 3b: minimum tag evidence (0–100 weight scale) for an axis to count as covered.</summary>
    public double WMin { get; init; } = 10.0;

    /// <summary>Eq. 3a: q_meta = min(1, relevant tags / QMetaTags).</summary>
    public int QMetaTags { get; init; } = 4;

    /// <summary>Below this |s| a track-level axis is blended with the album (Eq. 6).</summary>
    public double BlendCutoff { get; init; } = 0.20;

    /// <summary>Eq. 6 blend weights.</summary>
    public double BlendTrackWeight { get; init; } = 0.60;
    public double BlendAlbumWeight { get; init; } = 0.40;

    /// <summary>Artist-level fallback scale (§2 step 5).</summary>
    public double ArtistScale { get; init; } = 0.50;

    /// <summary>Eq. 3d: zero-point offset per axis for the tag source, applied per entity before the artist scaling.</summary>
    public Vet<double> Offset { get; init; } = new(0.0, 0.30, 0.0);

    /// <summary>Eq. 3j: axes whose evidence is renormalized so the strongest evidence tag counts 100.</summary>
    public IReadOnlyCollection<Axis> RenormAxes { get; init; } = new[] { Axis.V, Axis.T };

    /// <summary>Eq. 3j: maximum renormalization factor.</summary>
    public double RenormCap { get; init; } = 8.0;

    public static ScoringParameters Default { get; } = new();
}
