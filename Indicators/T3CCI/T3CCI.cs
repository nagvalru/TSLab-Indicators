using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Индикаторы · TT")]
[LocalizedHandlerName("T3 Smoothed CCI", "CCI со сглаживанием T3")]
[HelperName("T3 Smoothed CCI", Language = Constants.En)]
[HelperName("CCI со сглаживанием T3", Language = Constants.Ru)]
[BlockDescription(nameof(T3CCI))]
[BlockHelperDescription(nameof(T3CCI), Constants.Ru)]
[BlockHelperDescription(nameof(T3CCI), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.SECURITY, false, "Source")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class T3CCI : IBar2DoubleHandler, IStreamHandler
{
    [HelperName("CCI period", Constants.En)]
    [HelperName("Период CCI", Constants.Ru)]
    [BlockDescription(nameof(T3CCI) + "." + nameof(CCI_Period))]
    [BlockHelperDescription(nameof(T3CCI) + "." + nameof(CCI_Period), Constants.Ru)]
    [BlockHelperDescription(nameof(T3CCI) + "." + nameof(CCI_Period), Constants.En)]
    [HandlerParameter(true, "14", Min = "3", Max = "20", Step = "1", EditorMin = "3", EditorMax = "20", Name = "CCI_Period", NotOptimized = false)]
    public int CCI_Period { get; set; } = 14;

    [HelperName("T3 period", Constants.En)]
    [HelperName("Период T3", Constants.Ru)]
    [BlockDescription(nameof(T3CCI) + "." + nameof(T3_Period))]
    [BlockHelperDescription(nameof(T3CCI) + "." + nameof(T3_Period), Constants.Ru)]
    [BlockHelperDescription(nameof(T3CCI) + "." + nameof(T3_Period), Constants.En)]
    [HandlerParameter(true, "3", Min = "3", Max = "20", Step = "1", EditorMin = "3", EditorMax = "20", Name = "T3_Period", NotOptimized = false)]
    public int T3_Period { get; set; } = 3;

    [HelperName("T3 factor", Constants.En)]
    [HelperName("Коэффициент T3", Constants.Ru)]
    [BlockDescription(nameof(T3CCI) + "." + nameof(T3_Hot))]
    [BlockHelperDescription(nameof(T3CCI) + "." + nameof(T3_Hot), Constants.Ru)]
    [BlockHelperDescription(nameof(T3CCI) + "." + nameof(T3_Hot), Constants.En)]
    [HandlerParameter(true, "0.618", Min = "0", Max = "1", Step = "0.01", EditorMin = "0", EditorMax = "1", Name = "T3_Hot", NumberDecimalDigits = 3, NotOptimized = false)]
    public double T3_Hot { get; set; } = 0.618;

    public IList<double> Execute(ISecurity source)
    {
        ArgumentNullException.ThrowIfNull(source);
        var closes = source.ClosePrices;
        if (closes.Count == 0) return Array.Empty<double>();
        var highs = source.HighPrices;
        var lows = source.LowPrices;
        int n = Math.Clamp(CCI_Period, 3, 20);
        // This variant uses (period + 1) / 2, including half bars.
        double alpha = 4.0 / (Math.Clamp(T3_Period, 3, 20) + 3);
        double factor = Math.Clamp(T3_Hot, 0, 1);
        var output = new double[closes.Count];
        Span<Quote> window = stackalloc Quote[n];
        Span<double> levels = stackalloc double[6];
        levels.Clear();
        int start = 0;
        for (int i = 0; i < output.Length; ++i)
        {
            double h = highs[i], l = lows[i], c = closes[i];
            if (!double.IsFinite(h) || !double.IsFinite(l) || !double.IsFinite(c))
            {
                output[i] = double.NaN;
                start = i + 1;
                levels.Clear();
                continue;
            }

            int pos = i % n;
            window[pos] = new Quote(h, l, c, Scale(h, l, c));
            // The first n bars are zero. The first update uses bars 1..n.
            if (i - start < n) continue;
            double x = Cci(window, pos);
            // Three generalized DEMAs. A flat window feeds zero into T3,
            // but past momentum must still decay through all six averages.
            for (int j = 0; j < levels.Length; j += 2)
            {
                ref double e = ref levels[j];
                ref double f = ref levels[j + 1];
                e += alpha * (x - e);
                f += alpha * (e - f);
                x = e + factor * (e - f);
            }
            output[i] = x;
        }
        return output;
    }

    private readonly record struct Quote(double H, double L, double C, double Scale);

    private static double Scale(double h, double l, double c)
    {
        double largest = Math.Max(Math.Abs(h), Math.Max(Math.Abs(l), Math.Abs(c)));
        for (double s = 1; s <= 1e12 && largest * s <= 2e15; s *= 10)
            if (Math.Round(h * s) / s == h && Math.Round(l * s) / s == l && Math.Round(c * s) / s == c)
                return s;
        return double.PositiveInfinity;
    }

    // The factor 1/3 in typical price cancels. Avoid subtracting a rounded
    // mean from a constant fractional price: that can produce a false ±66.67.
    private static double Cci(ReadOnlySpan<Quote> window, int pos)
    {
        double scale = 1;
        foreach (var b in window) scale = Math.Max(scale, b.Scale);
        if (!double.IsFinite(scale)) return FloatingCci(window, pos);

        int n = window.Length;
        Span<long> prices = stackalloc long[n];
        long sum = 0;
        for (int j = 0; j < n; ++j)
        {
            var b = window[j];
            double h = b.H * scale, l = b.L * scale, c = b.C * scale;
            if (Math.Max(Math.Abs(h), Math.Max(Math.Abs(l), Math.Abs(c))) > 2e15)
                return FloatingCci(window, pos);
            sum += prices[j] = (long)Math.Round(h) + (long)Math.Round(l) + (long)Math.Round(c);
        }
        // At n <= 20, sum |n*x - sum| <= 2 * 20² * 3 * 2e15 fits Int64.
        long deviation = 0;
        foreach (long x in prices) deviation += Math.Abs(n * x - sum);
        return deviation == 0 ? 0 : (n * prices[pos] - sum) * (double)n / (0.015 * deviation);
    }

    // For non-quoted data, remove the common level before averaging.
    private static double FloatingCci(ReadOnlySpan<Quote> window, int pos)
    {
        double largest = 0;
        foreach (var b in window)
            largest = Math.Max(largest, Math.Max(Math.Abs(b.H), Math.Max(Math.Abs(b.L), Math.Abs(b.C))));
        int exponent = -Math.ILogB(largest);
        var origin = window[pos];
        double h = Math.ScaleB(origin.H, exponent), l = Math.ScaleB(origin.L, exponent),
            c = Math.ScaleB(origin.C, exponent);
        Span<double> prices = stackalloc double[window.Length];
        double sum = 0;
        for (int j = 0; j < prices.Length; ++j)
        {
            var b = window[j];
            sum += prices[j] = (Math.ScaleB(b.H, exponent) - h) +
                (Math.ScaleB(b.L, exponent) - l) + (Math.ScaleB(b.C, exponent) - c);
        }
        double mean = sum / prices.Length, deviation = 0;
        foreach (double x in prices) deviation += Math.Abs(x - mean);
        return deviation == 0 ? 0 : -sum / (0.015 * deviation);
    }
}
