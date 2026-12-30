using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Индикаторы · TT")]
[LocalizedHandlerName("Noise-Filtered Stochastic", "Стохастик с фильтром шума")]
[HelperName("Noise-Filtered Stochastic", Language = Constants.En)]
[HelperName("Стохастик с фильтром шума", Language = Constants.Ru)]
[BlockDescription(nameof(NoiseFilteredStochastic))]
[BlockHelperDescription(nameof(NoiseFilteredStochastic), Constants.Ru)]
[BlockHelperDescription(nameof(NoiseFilteredStochastic), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.SECURITY, false, "Source")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class NoiseFilteredStochastic : IStreamHandler
{
    [HelperName("Range period", Constants.En)]
    [HelperName("Период диапазона", Constants.Ru)]
    [BlockDescription(nameof(NoiseFilteredStochastic) + "." + nameof(Kperiod))]
    [BlockHelperDescription(nameof(NoiseFilteredStochastic) + "." + nameof(Kperiod), Constants.Ru)]
    [BlockHelperDescription(nameof(NoiseFilteredStochastic) + "." + nameof(Kperiod), Constants.En)]
    [HandlerParameter(true, "10", Min = "1", Max = "30", Step = "1", EditorMin = "1", EditorMax = "30", Name = "Kperiod")]
    public int Kperiod { get; set; } = 10;

    [HelperName("Slowing", Constants.En)]
    [HelperName("Замедление", Constants.Ru)]
    [BlockDescription(nameof(NoiseFilteredStochastic) + "." + nameof(Slowing))]
    [BlockHelperDescription(nameof(NoiseFilteredStochastic) + "." + nameof(Slowing), Constants.Ru)]
    [BlockHelperDescription(nameof(NoiseFilteredStochastic) + "." + nameof(Slowing), Constants.En)]
    [HandlerParameter(true, "3", Min = "1", Max = "50", Step = "1", EditorMin = "1", EditorMax = "50", Name = "Slowing")]
    public int Slowing { get; set; } = 3;

    [HelperName("Signal period", Constants.En)]
    [HelperName("Период сигнальной линии", Constants.Ru)]
    [BlockDescription(nameof(NoiseFilteredStochastic) + "." + nameof(Dperiod))]
    [BlockHelperDescription(nameof(NoiseFilteredStochastic) + "." + nameof(Dperiod), Constants.Ru)]
    [BlockHelperDescription(nameof(NoiseFilteredStochastic) + "." + nameof(Dperiod), Constants.En)]
    [HandlerParameter(true, "3", Min = "1", Max = "50", Step = "1", EditorMin = "1", EditorMax = "50", Name = "Dperiod")]
    public int Dperiod { get; set; } = 3;

    [HelperName("Noise filter", Constants.En)]
    [HelperName("Фильтр шума", Constants.Ru)]
    [BlockDescription(nameof(NoiseFilteredStochastic) + "." + nameof(NoiseFilter))]
    [BlockHelperDescription(nameof(NoiseFilteredStochastic) + "." + nameof(NoiseFilter), Constants.Ru)]
    [BlockHelperDescription(nameof(NoiseFilteredStochastic) + "." + nameof(NoiseFilter), Constants.En)]
    [HandlerParameter(true, "0", Min = "0", Max = "500", Step = "10", EditorMin = "0", EditorMax = "500", Name = "NoiseFilter")]
    public int NoiseFilter { get; set; } = 0;

    [HelperName("JMA period", Constants.En)]
    [HelperName("Период JMA", Constants.Ru)]
    [BlockDescription(nameof(NoiseFilteredStochastic) + "." + nameof(postSmooth))]
    [BlockHelperDescription(nameof(NoiseFilteredStochastic) + "." + nameof(postSmooth), Constants.Ru)]
    [BlockHelperDescription(nameof(NoiseFilteredStochastic) + "." + nameof(postSmooth), Constants.En)]
    [HandlerParameter(true, "2", Min = "1", Max = "15", Step = "1", EditorMin = "1", EditorMax = "15", Name = "postSmooth")]
    public int postSmooth { get; set; } = 2;

    [HelperName("Signal line", Constants.En)]
    [HelperName("Сигнальная линия", Constants.Ru)]
    [BlockDescription(nameof(NoiseFilteredStochastic) + "." + nameof(SignalLine))]
    [BlockHelperDescription(nameof(NoiseFilteredStochastic) + "." + nameof(SignalLine), Constants.Ru)]
    [BlockHelperDescription(nameof(NoiseFilteredStochastic) + "." + nameof(SignalLine), Constants.En)]
    [HandlerParameter(true, "false", NotOptimized = true, Name = "SignalLine")]
    public bool SignalLine { get; set; } = false;

    [HelperName("Use closes only", Constants.En)]
    [HelperName("Только цены закрытия", Constants.Ru)]
    [BlockDescription(nameof(NoiseFilteredStochastic) + "." + nameof(UseCloses))]
    [BlockHelperDescription(nameof(NoiseFilteredStochastic) + "." + nameof(UseCloses), Constants.Ru)]
    [BlockHelperDescription(nameof(NoiseFilteredStochastic) + "." + nameof(UseCloses), Constants.En)]
    [HandlerParameter(true, "false", NotOptimized = true, Name = "UseCloses")]
    public bool UseCloses { get; set; } = false;

    public IList<double> Execute(ISecurity source)
    {
        ArgumentNullException.ThrowIfNull(source);
        var closes = source.ClosePrices;
        return Calculate(UseCloses ? closes : source.HighPrices, UseCloses ? closes : source.LowPrices,
            closes, NoiseFilter > 0 ? source.Tick : 0, Kperiod, Slowing, Dperiod, NoiseFilter,
            postSmooth, SignalLine, UseCloses);
    }

    internal static double[] Calculate(IList<double> highs, IList<double> lows, IList<double> closes,
        double tick, int period, int slowing, int dPeriod, int noiseFilter, int postSmooth,
        bool signalLine, bool useCloses)
    {
        if (period is < 1 or > 30) throw new ArgumentOutOfRangeException(nameof(period));
        if (slowing is < 1 or > 50) throw new ArgumentOutOfRangeException(nameof(slowing));
        if (dPeriod is < 1 or > 50) throw new ArgumentOutOfRangeException(nameof(dPeriod));
        if (noiseFilter is < 0 or > 500) throw new ArgumentOutOfRangeException(nameof(noiseFilter));
        if (postSmooth is < 0 or > 15) throw new ArgumentOutOfRangeException(nameof(postSmooth));
        if (!useCloses && (highs.Count != closes.Count || lows.Count != closes.Count))
            throw new ArgumentException("Price series must have the same length.");
        if (noiseFilter > 0 && (!(tick > 0) || !double.IsFinite(tick)))
            throw new ArgumentOutOfRangeException(nameof(tick));

        var result = new double[closes.Count];
        if (result.Length == 0) return result;
        Span<double> highsK = stackalloc double[period], lowsK = stackalloc double[period];
        Span<double> top = stackalloc double[slowing], bottom = stackalloc double[slowing];
        Span<double> main = stackalloc double[dPeriod];
        int start = 0;
        for (int i = 0; i < result.Length; i++)
        {
            double close = closes[i], high = useCloses ? close : highs[i], low = useCloses ? close : lows[i];
            if (!double.IsFinite(close) || !double.IsFinite(high) || !double.IsFinite(low) ||
                close < low || close > high)
            {
                Smooth(result.AsSpan(start, i - start), postSmooth);
                result[i] = double.NaN;
                start = i + 1;
                continue;
            }

            int n = i - start;
            highsK[n % period] = high;
            lowsK[n % period] = low;
            int k = Math.Min(period, n + 1);
            for (int j = 0; j < k; j++)
            {
                high = Math.Max(high, highsK[j]);
                low = Math.Min(low, lowsK[j]);
            }
            int slot = n % slowing;
            top[slot] = high;
            bottom[slot] = low;
            int count = Math.Min(n + 1, slowing);
            double above = 0, below = 0;
            // Keep each close paired with its own rolling range.
            for (int back = 0; back < count; back++)
            {
                int pos = slot >= back ? slot - back : slot - back + slowing;
                above += closes[i - back] - bottom[pos];
                below += top[pos] - closes[i - back];
            }
            double width = above + below;
            double minWidth = noiseFilter == 0 ? 0 : tick * (noiseFilter * count);
            if (!double.IsFinite(width) || !double.IsFinite(minWidth))
            {
                // Scale only when a finite price, range or tick would overflow in a sum.
                double scale = noiseFilter > 0 ? tick : 0;
                for (int j = 0; j < count; j++)
                    scale = Math.Max(scale, Math.Max(Math.Abs(top[j]), Math.Abs(bottom[j])));
                int shift = -Math.ILogB(scale);
                above = below = 0;
                for (int back = 0; back < count; back++)
                {
                    int pos = slot >= back ? slot - back : slot - back + slowing;
                    double c = Math.ScaleB(closes[i - back], shift);
                    above += c - Math.ScaleB(bottom[pos], shift);
                    below += Math.ScaleB(top[pos], shift) - c;
                }
                width = above + below;
                minWidth = noiseFilter == 0 ? 0 : Math.ScaleB(tick, shift) * (noiseFilter * count);
            }
            // Widen a narrow range symmetrically about its midpoint.
            double value = width == 0 ? 50 : width < minWidth
                ? 50 + 50 * ((above - below) / minWidth)
                : 100 * (above / width);
            if (signalLine)
            {
                main[n % dPeriod] = value;
                int len = Math.Min(n + 1, dPeriod);
                double baseline = main[0], sum = 0;
                for (int j = 1; j < len; j++) sum += main[j] - baseline;
                value = baseline + sum / len;
            }
            result[i] = value;
        }
        Smooth(result.AsSpan(start), postSmooth);
        return result;
    }

    private static void Smooth(Span<double> span, int length)
    {
        if (length == 0 || span.Length <= length + 60) return;
        int flat = 1;
        while (flat < span.Length && span[flat] == span[0]) flat++;
        if (flat == span.Length) return;
        PhaseSmoother.Apply(span, length, 100, seedBars: 0);
        if (flat > length + 60) span[..flat].Fill(span[0]);
    }
}
