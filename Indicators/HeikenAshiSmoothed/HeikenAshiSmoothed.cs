using TSLab.DataSource;
using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Торговая математика · TT")]
[LocalizedHandlerName("Smoothed Heikin-Ashi Candles", "Сглаженные свечи Хейкен Аши")]
[HelperName("Smoothed Heikin-Ashi Candles", Language = Constants.En)]
[HelperName("Сглаженные свечи Хейкен Аши", Language = Constants.Ru)]
[BlockDescription(nameof(HeikenAshiSmoothed))]
[BlockHelperDescription(nameof(HeikenAshiSmoothed), Constants.Ru)]
[BlockHelperDescription(nameof(HeikenAshiSmoothed), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.SECURITY, false, "Source")]
[OutputsCount(1)]
[OutputType(TemplateTypes.SECURITY)]
public sealed class HeikenAshiSmoothed : IBar2BarHandler
{
    [HelperName("First period", Constants.En)]
    [HelperName("Первый период", Constants.Ru)]
    [BlockDescription(nameof(HeikenAshiSmoothed) + "." + nameof(MaPeriod))]
    [BlockHelperDescription(nameof(HeikenAshiSmoothed) + "." + nameof(MaPeriod), Constants.Ru)]
    [BlockHelperDescription(nameof(HeikenAshiSmoothed) + "." + nameof(MaPeriod), Constants.En)]
    [HandlerParameter(true, "6", Min = "2", Max = "20", Step = "1", EditorMin = "2", EditorMax = "20")]
    public int MaPeriod { get; set; } = 6;

    [HelperName("Smoothing method", Constants.En)]
    [HelperName("Метод сглаживания", Constants.Ru)]
    [BlockDescription(nameof(HeikenAshiSmoothed) + "." + nameof(MaMethod))]
    [BlockHelperDescription(nameof(HeikenAshiSmoothed) + "." + nameof(MaMethod), Constants.Ru)]
    [BlockHelperDescription(nameof(HeikenAshiSmoothed) + "." + nameof(MaMethod), Constants.En)]
    [HandlerParameter(true, "3", Min = "0", Max = "4", Step = "1", EditorMin = "0", EditorMax = "4")]
    public int MaMethod { get; set; } = 3;

    [HelperName("Second period", Constants.En)]
    [HelperName("Второй период", Constants.Ru)]
    [BlockDescription(nameof(HeikenAshiSmoothed) + "." + nameof(MaPeriod2))]
    [BlockHelperDescription(nameof(HeikenAshiSmoothed) + "." + nameof(MaPeriod2), Constants.Ru)]
    [BlockHelperDescription(nameof(HeikenAshiSmoothed) + "." + nameof(MaPeriod2), Constants.En)]
    [HandlerParameter(true, "2", Min = "2", Max = "20", Step = "1", EditorMin = "2", EditorMax = "20")]
    public int MaPeriod2 { get; set; } = 2;

    public ISecurity Execute(ISecurity source)
    {
        if (MaPeriod is < 2 or > 20) throw new ArgumentOutOfRangeException(nameof(MaPeriod));
        if (MaPeriod2 is < 2 or > 20) throw new ArgumentOutOfRangeException(nameof(MaPeriod2));
        if (MaMethod is < 0 or > 4) throw new ArgumentOutOfRangeException(nameof(MaMethod));

        var bars = source.Bars;
        var result = new IDataBar[bars.Count];
        Span<Prices> original = stackalloc Prices[MaPeriod];
        Span<Prices> candles = stackalloc Prices[MaPeriod2];
        Prices ha = default, filtered = default;
        for (int i = 0; i < result.Length; ++i)
        {
            var bar = bars[i];
            var raw = new Prices(bar.Open, bar.High, bar.Low, bar.Close);
            var first = Smooth(original, i, raw, 3, default);
            // The recurrence uses the previous intermediate body, never the final output.
            double open = i == 0 ? Midpoint(first.O, first.C) : Midpoint(ha.O, ha.C);
            double close = Midpoint(Midpoint(first.O, first.C), Midpoint(first.H, first.L));
            ha = new Prices(open, Math.Max(first.H, Math.Max(open, close)),
                Math.Min(first.L, Math.Min(open, close)), close);

            filtered = Smooth(candles, i, ha, MaMethod, filtered);
            // Regression weights can be negative. Keep the final range around the body.
            double high = Math.Max(filtered.H, Math.Max(filtered.O, filtered.C));
            double low = Math.Min(filtered.L, Math.Min(filtered.O, filtered.C));
            result[i] = new DataBar(bar.Date, filtered.O, high, low, filtered.C,
                bar.Volume, bar.Interest, bar.FirstTradeId)
            {
                OriginalFirstIndex = bar.OriginalFirstIndex,
                OriginalLastIndex = bar.OriginalLastIndex,
                IsAdditional = bar.IsAdditional,
                IsReadonly = bar.IsReadonly
            };
        }
        try
        {
            return source.CloneAndReplaceBars(result);
        }
        catch (NotSupportedException)
        {
            // Some constructed inputs expose their bars but cannot clone the security.
            return SyntheticBars.Create(result, source);
        }
    }

    private readonly record struct Prices(double O, double H, double L, double C)
    {
        public static Prices operator +(Prices x, Prices y) =>
            new(x.O + y.O, x.H + y.H, x.L + y.L, x.C + y.C);
        public static Prices operator -(Prices x, Prices y) =>
            new(x.O - y.O, x.H - y.H, x.L - y.L, x.C - y.C);
        public static Prices operator *(Prices x, double k) =>
            new(x.O * k, x.H * k, x.L * k, x.C * k);
    }

    private static Prices Smooth(Span<Prices> window, int i, Prices value, int method, Prices previous)
    {
        int n = window.Length;
        window[i % n] = value;
        if (i == 0) return value;
        if (method == 1) return previous + (value - previous) * (2.0 / (n + 1));
        if (method == 2 && i >= n) return previous + (value - previous) * (1.0 / n);

        // SMA also seeds SMMA. Subtract the latest price so flat inputs stay exact.
        int count = Math.Min(i + 1, n);
        double scale = method is 3 or 4 ? 1.0 / (count * (count + 1)) : 1.0 / count;
        Prices delta = default;
        for (int age = 1; age < count; ++age)
        {
            int rank = count - age;
            int weight = method switch
            {
                3 => 2 * rank,
                4 => 6 * rank - 2 * (count + 1), // Least-squares fit at the newest bar.
                _ => 1
            };
            delta += (window[(i - age) % n] - value) * (weight * scale);
        }
        return value + delta;
    }

    private static double Midpoint(double a, double b)
    {
        // Avoid overflow for large, same-sign finite prices.
        double sum = a + b;
        return double.IsInfinity(sum) ? a * 0.5 + b * 0.5 : sum * 0.5;
    }

    private abstract class SyntheticBars : BarsConstructorBase
    {
        public static ISecurity Create(IReadOnlyList<IDataBar> bars, ISecurity source)
            => new Security(bars, $"{source.Symbol}.HeikenAshiSmoothed", source);
    }
}
