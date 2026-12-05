namespace Moodwave.Scoring;

using System;
using System.Collections.Generic;

/// <summary>The three axes: valence (dark ↔ bright), energy (calm ↔ energetic), texture (tactile ↔ ethereal).</summary>
public enum Axis
{
    V = 0,
    E = 1,
    T = 2
}

/// <summary>Where one axis of a track's vector came from (parametrics §2).</summary>
public enum ScoreSource
{
    None,
    Track,
    AlbumBlend,
    Album,
    Artist
}

/// <summary>All axes in V, E, T order.</summary>
public static class Axes
{
    public static readonly IReadOnlyList<Axis> All = new[] { Axis.V, Axis.E, Axis.T };
}

/// <summary>A value per axis.</summary>
public readonly record struct Vet<TValue>(TValue V, TValue E, TValue T)
{
    public TValue this[Axis axis] => axis switch
    {
        Axis.V => V,
        Axis.E => E,
        _ => T
    };

    public Vet<TValue> With(Axis axis, TValue value) => axis switch
    {
        Axis.V => this with { V = value },
        Axis.E => this with { E = value },
        _ => this with { T = value }
    };
}

/// <summary>
/// Score of one entity (artist, album or track) from its tags (parametrics Eq. 2–3, 3a, 3b, 3j).
/// Score is the axis score before any offset; Covered says whether the entity has enough tag
/// evidence on that axis (Eq. 3b). An uncovered axis is unknown, not neutral.
/// </summary>
public sealed record EntityScore(Vet<double> Score, Vet<bool> Covered)
{
    /// <summary>Share of the tag mass carried by mood-tier tags (diagnostics only).</summary>
    public double MoodMass { get; init; }
    public double GenreMass { get; init; }
}

/// <summary>A track's final vector after the per-axis fallback and the zero-point offset (Eq. 3d).</summary>
public sealed record TrackVector(Vet<double> Value, Vet<ScoreSource> Source, double RawEnergy);

/// <summary>One scrobble as the scorer needs it.</summary>
public readonly record struct ScrobbleRow(long Uts, string Artist, string? Album, string Track);

/// <summary>One track's scoring result plus the identifiers needed to report it.</summary>
public sealed record ScoredTrack(
    string TrackKey,
    string Artist,
    string Track,
    long Plays,
    string? DominantAlbumKey,
    TrackVector Vector);
