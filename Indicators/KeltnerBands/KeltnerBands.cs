using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Индикаторы · TT")]
[LocalizedHandlerName("Keltner Channels", "Канал Кельтнера")]
[HelperName("Keltner Channels", Language = Constants.En)]
[HelperName("Канал Кельтнера", Language = Constants.Ru)]
[BlockDescription(nameof(KeltnerBands))]
[BlockHelperDescription(nameof(KeltnerBands), Constants.Ru)]
[BlockHelperDescription(nameof(KeltnerBands), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.SECURITY, false, "Source")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class KeltnerBands : IStreamHandler
{
    [HelperName("ATR multiplier", Constants.En)]
    [HelperName("Множитель ATR", Constants.Ru)]
    [BlockDescription(nameof(KeltnerBands) + "." + nameof(AtrCoeff))]
    [BlockHelperDescription(nameof(KeltnerBands) + "." + nameof(AtrCoeff), Constants.Ru)]
    [BlockHelperDescription(nameof(KeltnerBands) + "." + nameof(AtrCoeff), Constants.En)]
    [HandlerParameter(true, "2", Min = "1", Max = "3", Step = "1")]
    public double AtrCoeff { get; set; } = 2;

    [HelperName("ATR period", Constants.En)]
    [HelperName("Период ATR", Constants.Ru)]
    [BlockDescription(nameof(KeltnerBands) + "." + nameof(AtrPeriod))]
    [BlockHelperDescription(nameof(KeltnerBands) + "." + nameof(AtrPeriod), Constants.Ru)]
    [BlockHelperDescription(nameof(KeltnerBands) + "." + nameof(AtrPeriod), Constants.En)]
    [HandlerParameter(true, "10", Min = "10", Max = "20", Step = "1")]
    public int AtrPeriod { get; set; } = 10;

    [HelperName("Line", Constants.En)]
    [HelperName("Линия", Constants.Ru)]
    [BlockDescription(nameof(KeltnerBands) + "." + nameof(BandMode))]
    [BlockHelperDescription(nameof(KeltnerBands) + "." + nameof(BandMode), Constants.Ru)]
    [BlockHelperDescription(nameof(KeltnerBands) + "." + nameof(BandMode), Constants.En)]
    [HandlerParameter(true, "1", Min = "0", Max = "2", Step = "1", NotOptimized = true)]
    public int BandMode { get; set; } = 1;

    [HelperName("Average type", Constants.En)]
    [HelperName("Метод усреднения", Constants.Ru)]
    [BlockDescription(nameof(KeltnerBands) + "." + nameof(MaMode))]
    [BlockHelperDescription(nameof(KeltnerBands) + "." + nameof(MaMode), Constants.Ru)]
    [BlockHelperDescription(nameof(KeltnerBands) + "." + nameof(MaMode), Constants.En)]
    [HandlerParameter(true, "2", Min = "0", Max = "7", Step = "1")]
    public int MaMode { get; set; } = 2;

    [HelperName("Average period", Constants.En)]
    [HelperName("Период средней", Constants.Ru)]
    [BlockDescription(nameof(KeltnerBands) + "." + nameof(MaPeriod))]
    [BlockHelperDescription(nameof(KeltnerBands) + "." + nameof(MaPeriod), Constants.Ru)]
    [BlockHelperDescription(nameof(KeltnerBands) + "." + nameof(MaPeriod), Constants.En)]
    [HandlerParameter(true, "20", Min = "10", Max = "20", Step = "1")]
    public int MaPeriod { get; set; } = 20;

    public IList<double> Execute(ISecurity source) =>
        Calculate(source, AtrPeriod, MaPeriod, MaMode, AtrCoeff, BandMode);

    internal static IList<double> Calculate(ISecurity source, int period, int n, int mode, double multiplier, int line)
    {
        var bars = source?.Bars;
        if (bars is null || bars.Count == 0) return Array.Empty<double>();
        var price = new double[bars.Count];
        if (period <= 0 || n <= 0 || mode is < 0 or > 7 || line is < 0 or > 2 || !double.IsFinite(multiplier))
        {
            Array.Fill(price, double.NaN);
            return price;
        }

        for (int i = 0; i < price.Length; ++i)
        {
            var b = bars[i];
            price[i] = (b.High + b.Low + b.Close) / 3;
        }
        var result = Middle(price, n, mode);
        if (line == 0) return result;

        // The first zero participates in the running mean through index 'period'.
        double atr = 0, scale = line == 1 ? multiplier : -multiplier;
        for (int i = 1; i < price.Length; ++i)
        {
            var b = bars[i];
            atr = NextAtr(i, period, atr, b.High, b.Low, bars[i - 1].Close);
            result[i] += scale * atr;
        }
        return result;
    }

    internal static double NextAtr(int i, int period, double atr, double high, double low, double close)
    {
        double range = Math.Max(high, close) - Math.Min(low, close);
        double weight = i <= period ? i + 1.0 : period;
        return (atr * (weight - 1) + range) / weight;
    }

    private static IList<double> Middle(double[] x, int n, int mode)
    {
        if (mode == 5) return new HullMA { Period = n }.Execute(x);
        if (mode == 4) return Jurik(x, n);
        if (mode == 2)
        {
            double k = 2 / (n + 1.0);
            for (int i = 1; i < x.Length; ++i)
                x[i] = x[i - 1] + k * (x[i] - x[i - 1]);
            return x;
        }

        var y = new double[x.Length];
        if (mode == 6)
        {
            int start = (int)Math.Min(x.Length, n + 2L);
            Array.Copy(x, y, start);
            for (int i = start; i < x.Length; ++i)
            {
                double path = 1e-9;
                for (int j = i; j > i - n; --j) path += Math.Abs(x[j] - x[j - 1]);
                double ratio = Math.Abs(x[i] - x[i - n]) / path;
                double k = ratio * 0.60215 + 0.06452;
                y[i] = y[i - 1] + k * k * (x[i] - y[i - 1]);
            }
            return y;
        }

        // Delayed SMA has no observations before its delay. Weighted windows
        // start at the second bar, as in the original LWMA and LRMA.
        int delay = mode == 1 ? n / 2 : 0;
        Array.Fill(y, double.NaN, 0, Math.Min(y.Length, mode is 3 or 7 ? n : delay));
        double mean = 0;
        for (int i = 0; i < x.Length - delay; ++i)
        {
            mean += i < n ? (x[i] - mean) / (i + 1) : (x[i] - x[i - n]) / n;
            if (mode is 0 or 1)
            {
                y[i + delay] = mean;
                continue;
            }
            if (i < n) continue;
            double sum = 0;
            for (int j = 1; j <= n; ++j) sum += j * x[i - n + j];
            double weighted = sum / (n * (n + 1.0) / 2);
            y[i] = mode == 3 ? weighted : 3 * weighted - 2 * mean;
        }
        return y;
    }

    // Reproduce the JMA branch used by this channel, including the original
    // initial envelope at zero, two 30-bar stages and integer phase 1 / 100.
    // KBWidth uses phase 0, equivalent to phase 1 after integer division.
    internal static double[] Jurik(double[] x, int n)
    {
        if (x.Length <= n + 60L) return x;
        double half = Math.Max(1e-10, (n - 1) / 2.0);
        double cap = Math.Max(0, Math.Log2(Math.Sqrt(half)) + 2);
        double power = Math.Max(.5, cap - 2);
        double length = Math.Sqrt(half) * cap;
        double decay = length / (length + 1), beta = .9 * half / (.9 * half + 2);
        double high = 0, low = 0, trend = 0, level = 0, residual = 0;
        double[] recent = new double[10], history = new double[127], sorted = new double[128];
        double sum = 0;
        for (int i = n + 30; i < x.Length; ++i)
        {
            double value = x[i];
            int t = i - n - 30;
            double delta = Math.Max(Math.Abs(value - high), Math.Abs(value - low));
            double volatility = delta + 1e-10;
            sum = sum + volatility - recent[t % 10];
            recent[t % 10] = volatility;
            double sample = sum / Math.Min(t + 1, 10);
            int slot = t % 127;
            // Initially the legacy rank buffer contains 127 zeros. It replaces
            // rank 1, then rank 2, etc., before switching to a rolling history.
            int remove = t < 127 ? t + 1 : Rank(sorted, history[slot], false);
            history[slot] = sample;
            int insert = Rank(sorted, sample, true);
            if (remove < insert)
            {
                --insert;
                Array.Copy(sorted, remove + 1, sorted, remove, insert - remove);
            }
            else Array.Copy(sorted, insert, sorted, insert + 1, remove - insert);
            sorted[insert] = sample;

            double speed = 1;
            if (t >= 30)
            {
                int end = Math.Min(96, t + 1);
                double baseline = 0;
                for (int j = 32; j <= end; ++j) baseline += sorted[j];
                baseline /= end - 31;
                double ratio = Math.Pow(delta / baseline, power);
                speed = Math.Max(1, cap >= ratio ? ratio : cap);
            }
            double k = t < 30 ? decay : Math.Pow(decay, Math.Sqrt(speed));
            high = value > high ? value : value - (value - high) * k;
            low = value < low ? value : value - (value - low) * k;
            if (t < 29) continue;
            if (t == 29)
            {
                level = value;
                double a = Math.Max(1, Math.Floor(length)), b = Math.Max(1, Math.Ceiling(length));
                double part = a == b ? 1 : length - a;
                trend = (value - x[i - (int)Math.Min(29, a)]) * (1 - part) / a
                      + (value - x[i - (int)Math.Min(29, b)]) * part / b;
                continue;
            }
            double alpha = Math.Pow(beta, speed);
            level = (1 - alpha) * value + alpha * level;
            residual = (value - level) * (1 - beta) + beta * residual;
            double square = alpha * alpha;
            trend = (level + 1.5 * residual - x[i - 1]) * (1 - 2 * alpha + square) + square * trend;
            x[i] = x[i - 1] + trend;
        }
        return x;
    }

    private static int Rank(double[] sorted, double value, bool insert)
    {
        int pos = 64;
        for (int step = 32; step >= 1; step /= 2)
        {
            if (sorted[pos] < value) pos += step;
            else if (insert ? sorted[pos - 1] <= value : sorted[pos] == value) break;
            else pos -= step;
        }
        return insert && pos == 127 && value > sorted[pos] ? 128 : pos;
    }
}
