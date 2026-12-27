namespace TSLabIndicators;

// Both Navel averages use (5C + 2O + H + L) / 9. Inputs must be finite.
internal static class NavelPrice
{
    internal static double Calculate(double open, double high, double low, double close)
    {
        if (open == close && high == close && low == close) return close;
        double sum = 5 * close + 2 * open + high + low;
        if (double.IsFinite(sum)) return sum / 9;
        // Scale all four inputs by the same power of two before adding.
        // Bound the last rounding step by the range of the finite inputs.
        double scaled = (5 * (close / 16) + open / 8 + high / 16 + low / 16) / 9;
        double min = Math.Min(Math.Min(open, close), Math.Min(high, low));
        double max = Math.Max(Math.Max(open, close), Math.Max(high, low));
        return Math.Clamp(scaled * 16, min, max);
    }
}
