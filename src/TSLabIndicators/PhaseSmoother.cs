namespace TSLabIndicators;

// Adaptive smoothing of a contiguous finite series. The optional constant
// seed is internal to the FATL calculation and never backfills its output.
internal static class PhaseSmoother
{
    internal static void Apply(Span<double> data, int length, int phase, int seedBars)
    {
        double half = Math.Max(1e-10, (length - 1) / 2.0);
        double ceiling = Math.Max(0, Math.Log(Math.Sqrt(half)) / Math.Log(2) + 2);
        double power = Math.Max(0.5, ceiling - 2);
        double lag = Math.Sqrt(half) * ceiling;
        double decay = lag / (lag + 1);
        double beta = 0.9 * half / (0.9 * half + 2);
        double gain = 1.5 + phase / 100.0;
        double high = 0, low = 0, filtered = 0, residual = 0, speed = 0, line = 0;
        Span<double> window = stackalloc double[10];
        Span<double> past = stackalloc double[127];
        Span<double> ordered = stackalloc double[127];
        window.Clear();
        ordered.Clear();
        double total = 0, middle = 0;
        // First 30 samples after Length are passed through. Another 30
        // samples train the envelope and supply the initial velocity.
        for (int i = length + 30; i < data.Length; ++i)
        {
            int age = i - length - 30;
            double value = data[Math.Max(i, seedBars - 1)];
            double up = value - high, down = value - low;
            double gap = Math.Max(Math.Abs(up), Math.Abs(down));
            int slot = age % 10;
            double amplitude = gap + 1e-10;
            total = total + amplitude - window[slot];
            window[slot] = amplitude;
            double mean = total / Math.Min(10, age + 1);
            int k = age % 127;
            int remove = age < 127 ? age : Rank(ordered, past[k], false);
            past[k] = mean;
            int insert = Rank(ordered, mean, true);
            if (insert > remove) insert--;
            // Keep the historical rank convention, including the zero-filled
            // warm-up buffer. The central 65 ranks include 32 through 96.
            if (age >= 127)
            {
                if (insert >= 31 && insert <= 95) middle += mean;
                else if (insert < 31 && remove >= 31) middle += ordered[30];
                else if (insert > 95 && remove <= 95) middle += ordered[96];

                if (remove >= 31 && remove <= 95) middle -= ordered[remove];
                else if (remove < 31 && insert >= 31) middle -= ordered[31];
                else if (remove > 95 && insert <= 95) middle -= ordered[95];
            }
            if (remove < insert)
                ordered.Slice(remove + 1, insert - remove).CopyTo(ordered[remove..]);
            else if (insert < remove)
                ordered.Slice(insert, remove - insert).CopyTo(ordered[(insert + 1)..]);
            ordered[insert] = mean;
            if (age < 127)
            {
                middle = 0;
                for (int j = 31; j <= Math.Min(95, age); j++) middle += ordered[j];
            }

            double exponent = 1;
            double factor = decay;
            if (age >= 30)
            {
                double normal = middle / Math.Max(1, Math.Min(65, age - 30));
                double ratio = normal > 0 ? Math.Pow(gap / normal, power) : ceiling;
                exponent = Math.Max(1, Math.Min(ceiling, ratio));
                factor = Math.Pow(decay, Math.Sqrt(exponent));
            }
            high = up > 0 ? value : value - up * factor;
            low = down < 0 ? value : value - down * factor;
            if (age < 30)
            {
                if (age == 29)
                {
                    filtered = line = value;
                    int a = Math.Max(1, (int)Math.Floor(lag));
                    int b = Math.Max(1, (int)Math.Ceiling(lag));
                    double mix = a == b ? 1 : lag - a;
                    double near = data[Math.Max(seedBars - 1, i - Math.Min(a, 29))];
                    double far = data[Math.Max(seedBars - 1, i - Math.Min(b, 29))];
                    speed = (value - near) * (1 - mix) / a + (value - far) * mix / b;
                }
                continue;
            }

            double alpha = Math.Pow(beta, exponent);
            filtered = (1 - alpha) * value + alpha * filtered;
            residual = (value - filtered) * (1 - beta) + beta * residual;
            double target = filtered + gain * residual;
            double square = alpha * alpha;
            speed = (target - line) * (1 - 2 * alpha + square) + square * speed;
            line += speed;
            data[i] = line;
        }
    }

    // Binary rank search in the 127-slot window. Equal values are
    // interchangeable. On insertion the upper end may be one past the array.
    private static int Rank(ReadOnlySpan<double> values, double key, bool inserting)
    {
        int position = 63;
        for (int step = 32; step != 0; step >>= 1)
        {
            if (values[position] < key) position += step;
            else if (inserting ? values[position - 1] > key : values[position] > key)
                position -= step;
            else break;
        }
        return inserting && position == 126 && values[position] < key ? 127 : position;
    }
}
