using TSLab.Script;

namespace TSLabIndicators;

internal static class FisherCalculation
{
    internal static IList<double> Calculate(ISecurity source, int n, double a, double b, bool clipFeedback)
    {
        var bars = source.Bars;
        if (bars.Count == 0) return Array.Empty<double>();
        var output = new double[bars.Count];
        // The first complete window starts both recurrences from zero.
        if (n > bars.Count)
        {
            Array.Fill(output, double.NaN);
            return output;
        }

        // Circular monotone queues hold the two extrema of the midpoints.
        Span<double> window = n <= 256 ? stackalloc double[n] : new double[n];
        Span<int> highs = n <= 256 ? stackalloc int[n] : new int[n];
        Span<int> lows = n <= 256 ? stackalloc int[n] : new int[n];
        int highStart = 0, highEnd = 0, lowStart = 0, lowEnd = 0, valid = 0;
        double position = 0, index = 0;
        for (int i = 0; i < output.Length; i++)
        {
            var bar = bars[i];
            double h = bar.High, l = bar.Low;
            if (!double.IsFinite(h) || !double.IsFinite(l))
            {
                highStart = highEnd = lowStart = lowEnd = valid = 0;
                position = index = 0;
                output[i] = double.NaN;
                continue;
            }

            double sum = h + l;
            double mid = double.IsFinite(sum) ? sum * 0.5 : h * 0.5 + l * 0.5;
            if (highStart < highEnd && highs[highStart % n] <= i - n) ++highStart;
            if (lowStart < lowEnd && lows[lowStart % n] <= i - n) ++lowStart;
            while (highStart < highEnd && window[highs[(highEnd - 1) % n] % n] <= mid) --highEnd;
            while (lowStart < lowEnd && window[lows[(lowEnd - 1) % n] % n] >= mid) --lowEnd;
            highs[highEnd++ % n] = lows[lowEnd++ % n] = i;
            window[i % n] = mid;
            if (++valid < n)
            {
                output[i] = double.NaN;
                continue;
            }

            double top = window[highs[highStart % n] % n], bottom = window[lows[lowStart % n] % n];
            // A zero range supplies neutral input. Previous readings decay normally.
            double z = 0;
            if (top != bottom)
            {
                double scale = double.IsFinite(top - bottom) ? 1 : 0.5;
                z = 2 * ((mid * scale - bottom * scale) / (top * scale - bottom * scale)) - 1;
            }
            position = a * position + (1 - a) * z;
            // Both variants protect the logarithm, but m11 retains the raw state.
            double x = Math.Clamp(position, -0.999, 0.999);
            if (clipFeedback) position = x;
            index = b * index + (1 - b) * Math.Log((1 + x) / (1 - x));
            output[i] = index;
        }
        return output;
    }
}
