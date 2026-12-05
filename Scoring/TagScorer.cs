namespace Moodwave.Scoring;

using System;
using System.Collections.Generic;
using Moodwave.Models;

/// <summary>
/// Scores one entity from its tags (tag archive) (docs/continuous-vet-parametrics.md §1).
///
/// Per axis a:
///   W⁺ₐ = Σ cᵢ·max(0, lᵢₐ),  W⁻ₐ = Σ cᵢ·max(0, −lᵢₐ)        (cᵢ = tag weight 0–100, lᵢₐ = lexicon value)
///   covered = W⁺ₐ + W⁻ₐ ≥ W_min                               (Eq. 3b, decided on the original weights)
///   Eq. 3j (V and T): if covered and the strongest tag with evidence on the axis has weight
///          c_max &lt; 100, multiply W⁺ₐ and W⁻ₐ by min(cap, 100 / c_max)
///   sₐ = q_meta · (W⁺ₐ − W⁻ₐ) / (W⁺ₐ + W⁻ₐ + β)              (Eq. 3, q_meta = min(1, n/4), Eq. 3a)
///
/// n counts tags with a non-zero value on at least one axis. Must stay numerically identical to
/// score() in research/scripts/lexicon/reality_check_v2.py; ScoringTests pins golden values.
/// </summary>
public sealed class TagScorer
{
    private readonly Lexicon _lexicon;
    private readonly ScoringParameters _p;

    public TagScorer(Lexicon lexicon, ScoringParameters? parameters = null)
    {
        _lexicon = lexicon;
        _p = parameters ?? ScoringParameters.Default;
    }

    /// <summary>Returns null when the entity has no tags at all.</summary>
    public EntityScore? Score(IReadOnlyList<EntityTag>? tags)
    {
        if (tags is null || tags.Count == 0)
            return null;

        var wp = new double[3];
        var wn = new double[3];
        var top = new double[3];
        var relevant = new HashSet<string>(StringComparer.Ordinal);
        double moodMass = 0, genreMass = 0;

        foreach (var tag in tags)
        {
            var resolution = _lexicon.Resolve(tag.Tag);
            if (resolution.Kind != TagResolutionKind.Scored)
                continue;

            var l = resolution.Coefficients;
            if (l.V != 0 || l.E != 0 || l.T != 0)
                relevant.Add(tag.Tag);

            double c = tag.Weight;
            foreach (var axis in Axes.All)
            {
                int i = (int)axis;
                double value = l[axis];
                if (value != 0)
                    top[i] = Math.Max(top[i], c);
                wp[i] += c * Math.Max(0.0, value);
                wn[i] += c * Math.Max(0.0, -value);

                double mass = c * Math.Abs(value);
                if (l.Tier == "mood")
                    moodMass += mass;
                else
                    genreMass += mass;
            }
        }

        double q = Math.Min(1.0, relevant.Count / (double)_p.QMetaTags);
        var covered = new bool[3];
        foreach (var axis in Axes.All)
        {
            int i = (int)axis;
            covered[i] = wp[i] + wn[i] >= _p.WMin;
        }

        foreach (var axis in _p.RenormAxes)
        {
            int i = (int)axis;
            if (covered[i] && top[i] > 0 && top[i] < 100)
            {
                double f = Math.Min(_p.RenormCap, 100.0 / top[i]);
                wp[i] *= f;
                wn[i] *= f;
            }
        }

        var s = new double[3];
        foreach (var axis in Axes.All)
        {
            int i = (int)axis;
            s[i] = q * (wp[i] - wn[i]) / (wp[i] + wn[i] + _p.Beta);
        }

        return new EntityScore(new Vet<double>(s[0], s[1], s[2]), new Vet<bool>(covered[0], covered[1], covered[2]))
        {
            MoodMass = moodMass,
            GenreMass = genreMass
        };
    }
}
