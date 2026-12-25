namespace TSLabIndicators;

// Each bar owns one fitted point. Sliding sums and a rebuild once per window
// keep the total cost linear in the input length, without state across calls.
internal static class RollingLinearRegression
{
    internal static IList<double> Fit(IList<double> source, int window, int offset)
    {
        ArgumentNullException.ThrowIfNull(source);

        int count = source.Count;
        if (count == 0) return Array.Empty<double>();

        int period = Math.Max(2, window);
        double n = period;
        double center = (n - 1) / 2;
        double sumSquares = n * (n * n - 1) / 12;
        // The fit uses x = 0 .. n-1. Only its evaluation point moves, never the input window.
        double distance = center + offset;
        var result = new double[count];
        int valid = 0;
        double origin = 0, sum = 0, moment = 0;
        for (int bar = 0; bar < count; bar++)
        {
            double value = source[bar];
            valid = double.IsFinite(value) ? valid + 1 : 0;
            if (bar < period - 1)
            {
                result[bar] = value; // Preserve the original warm-up for short histories.
                continue;
            }

            // A non-finite value invalidates just the windows that contain it.
            if (valid < period)
            {
                result[bar] = double.NaN;
                continue;
            }

            int first = bar - period + 1;
            if (valid % period == 0)
            {
                // Rebuild every n shifts, also on the first complete window after a gap.
                // Center prices around a nearby value to keep small changes in a high-priced series.
                origin = source[first];
                sum = moment = 0;
                for (int j = 0; j < period; j++)
                {
                    double y = source[first + j] - origin;
                    sum += y;
                    moment += (j - center) * y;
                }
            }
            else
            {
                // Each retained x loses one. Shift its weight using the OLD sum before updating it.
                double leaving = source[first - 1] - origin;
                double entering = value - origin;
                moment += (center + 1) * leaving + center * entering - sum;
                sum += entering - leaving;
            }

            double slope = moment / sumSquares;
            result[bar] = origin + (sum / n + slope * distance);
        }
        return result;
    }
}
