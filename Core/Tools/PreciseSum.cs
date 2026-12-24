namespace Moodwave.Tools;

using System.Collections.Generic;

/// <summary>
/// Compensated (Neumaier) summation, as Python's built-in sum() does for floats since 3.12.
/// Used where the Python reference sums with sum(): a plain loop can land on the other side of a threshold (9.999… vs 10.0).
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
