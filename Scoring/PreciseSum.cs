namespace Moodwave.Scoring;

using System.Collections.Generic;

/// <summary>
/// Compensated (Neumaier) summation, as Python's built-in sum() does for floats since 3.12.
/// Used where the research reference sums with sum(): without it, borderline cases like a
/// coverage weight of 1/3·(5 + 15 + 10) = 10 land on different sides of W_min (9.999… vs 10.0).
/// </summary>
public static class PreciseSum
{
    public static double Of(IEnumerable<double> values)
    {
        double sum = 0.0, c = 0.0;
        foreach (double x in values)
        {
            double t = sum + x;
            if (System.Math.Abs(sum) >= System.Math.Abs(x))
                c += (sum - t) + x;
            else
                c += (x - t) + sum;
            sum = t;
        }
        return sum + c;
    }
}
