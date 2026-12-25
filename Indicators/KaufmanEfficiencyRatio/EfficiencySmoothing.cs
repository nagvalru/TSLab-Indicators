namespace TSLabIndicators;

// Post-filter for the efficiency ratio and volatility. Phase is fixed at +100.
// All state is per calculation. A gap must not contaminate the rest of the chart.
internal static class EfficiencySmoothing
{
    public static void Apply(Span<double> data, int length)
    {
        while (!data.IsEmpty)
        {
            int n = 0;
            while (n < data.Length && double.IsFinite(data[n])) ++n;
            if (n > length && n - length > 60) Filter(data[..n], length);
            if (n == data.Length) break;
            data = data[(n + 1)..];
        }
    }

    private static void Filter(Span<double> values, int length)
    {
        // The first length + 30 values pass through. The next 30 initialize
        // the envelopes and slope, still returning the unsmoothed input.
        double half = length == 1 ? 1e-10 : (length - 1) * 0.5;
        double scale = Math.Max(0, Math.Log(Math.Sqrt(half)) / Math.Log(2) + 2);
        double exponent = Math.Max(0.5, scale - 2);
        double lag = Math.Sqrt(half) * scale;
        double decay = lag / (lag + 1);
        double beta = (half * 0.9) / (half * 0.9 + 2);
        double high = 0, low = 0, sum = 0, middle = 0;
        double level = 0, drift = 0, slope = 0, output = 0;
        Span<double> recent = stackalloc double[10];
        Span<double> history = stackalloc double[127];
        Span<double> ranks = stackalloc double[128]; // rank zero is a sentinel
        recent.Clear();
        ranks.Clear();

        int start = length + 30;
        for (int i = start; i < values.Length; ++i)
        {
            int step = i - start;
            double v = values[i], above = v - high, below = v - low;
            double amplitude = Math.Max(Math.Abs(above), Math.Abs(below));
            int slot = step % recent.Length;
            double sample = amplitude + 1e-10;
            sum = (sum + sample) - recent[slot];
            recent[slot] = sample;
            double average = sum / Math.Min(step + 1, recent.Length);
            double reference = UpdateRanks(history, ranks, step, average, ref middle);

            double power = 1;
            if (step >= 30)
            {
                double relative = Math.Pow(amplitude / reference, exponent);
                power = Math.Max(1, relative <= scale ? relative : scale);
            }
            double weight = step < 30 ? decay : Math.Pow(decay, Math.Sqrt(power));
            high = above > 0 ? v : v - above * weight;
            low = below < 0 ? v : v - below * weight;
            if (step < 29) continue;
            if (step == 29)
            {
                level = output = v;
                double left = Math.Max(1, Math.Floor(lag)), right = Math.Max(1, Math.Ceiling(lag));
                double part = left == right ? 1 : (lag - left) / (right - left);
                slope = (v - values[i - (int)Math.Min(29, left)]) * (1 - part) / left
                      + (v - values[i - (int)Math.Min(29, right)]) * part / right;
                continue;
            }

            double a = Math.Pow(beta, power);
            level = (1 - a) * v + a * level;
            drift = (v - level) * (1 - beta) + beta * drift;
            double target = 2.5 * drift + level;
            slope = (target - output) * ((-2 * a + a * a) + 1) + a * a * slope;
            output += slope;
            values[i] = output;
        }
    }

    // Reproduce the original 1-based rank window. Its middle band starts at
    // rank 32 even before 32 samples exist. Keep the same empty-band behavior.
    private static double UpdateRanks(Span<double> history, Span<double> ranks,
                                      int step, double value, ref double middle)
    {
        int slot = step % history.Length;
        bool full = step >= history.Length;
        int remove = full ? Locate(ranks, history[slot], false) : step + 1;
        history[slot] = value;
        int insert = Locate(ranks, value, true);
        const int first = 32;
        int last = Math.Min(96, step + 1);
        if (full)
        {
            // Moving one sample can only change the values at the band edges.
            if (remove >= insert)
            {
                if (insert >= first && insert <= last) middle += value;
                else if (insert < first && remove >= first) middle += ranks[first - 1];
            }
            else if (insert > first && insert <= last + 1) middle += value;
            else if (insert > last + 1 && remove <= last) middle += ranks[last + 1];

            if (remove >= first && remove <= last) middle -= ranks[remove];
            else if (remove > last && insert <= last) middle -= ranks[last];
            else if (remove < first && insert > first) middle -= ranks[first];
        }

        if (remove < insert)
        {
            ranks[(remove + 1)..insert].CopyTo(ranks[remove..]);
            --insert;
        }
        else if (remove > insert)
            ranks[insert..remove].CopyTo(ranks[(insert + 1)..]);
        ranks[insert] = value;
        if (!full)
        {
            middle = 0;
            for (int j = first; j <= last; ++j) middle += ranks[j];
        }
        return middle / (last - first + 1);
    }

    private static int Locate(ReadOnlySpan<double> ranks, double value, bool inserting)
    {
        int rank = 64;
        for (int stride = 32; stride > 0; stride >>= 1)
        {
            if (ranks[rank] < value) rank += stride;
            else if (inserting ? ranks[rank - 1] <= value : ranks[rank] == value) break;
            else rank -= stride;
        }
        return inserting && rank == 127 && value > ranks[127] ? 128 : rank;
    }
}
