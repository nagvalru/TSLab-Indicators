namespace TSLabIndicators;

// Both handlers consume the same numeric series. A point belongs to p, but
// nothing can be confirmed before p + right. No state survives a recalculation.
internal static class SwingWindow
{
    internal static IList<double> Calculate(IList<double> source, int left, int right,
        string? mode, bool hold)
    {
        ArgumentNullException.ThrowIfNull(source);
        int n = source.Count;
        if (n == 0) return Array.Empty<double>();
        left = Math.Clamp(left, 1, 50);
        right = Math.Clamp(right, 1, 50);
        string? selection = mode?.Trim();
        // Keep the original fallback to Auto for blank or unknown text.
        bool highs = !string.Equals(selection, "Low", StringComparison.OrdinalIgnoreCase);
        bool lows = !string.Equals(selection, "High", StringComparison.OrdinalIgnoreCase);

        var output = new double[n];
        int first = left + right;
        Array.Fill(output, double.NaN, 0, hold ? Math.Min(first, n) : n);
        double level = double.NaN;
        for (int end = first; end < n; end++)
        {
            int p = end - right;
            double candidate = source[p];
            if (double.IsFinite(candidate) &&
                IsSwing(source, p, candidate, left, right, highs, lows))
            {
                if (hold) level = candidate;
                else output[p] = candidate;
            }
            if (hold) output[end] = level;
        }
        return output;
    }

    private static bool IsSwing(IList<double> source, int p, double x,
        int left, int right, bool high, bool low)
    {
        // Check the nearest bars first. Most candidates fail after a few reads.
        // Ties on the right invalidate the earlier candidate, so a flat top
        // or bottom is marked only at its last bar. A gap invalidates the window.
        for (int j = p + 1; j <= p + right; j++)
        {
            double y = source[j];
            if (!double.IsFinite(y)) return false;
            high &= x > y;
            low &= x < y;
            if (!high && !low) return false;
        }
        for (int j = p - 1; j >= p - left; j--)
        {
            double y = source[j];
            if (!double.IsFinite(y)) return false;
            high &= x >= y;
            low &= x <= y;
            if (!high && !low) return false;
        }
        return true;
    }
}
