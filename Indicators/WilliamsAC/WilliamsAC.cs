using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Индикаторы · TT")]
[LocalizedHandlerName("Accelerator Oscillator", "Осциллятор ускорения Вильямса")]
[HelperName("Accelerator Oscillator", Language = Constants.En)]
[HelperName("Осциллятор ускорения Вильямса", Language = Constants.Ru)]
[BlockDescription(nameof(WilliamsAC))]
[BlockHelperDescription(nameof(WilliamsAC), Constants.Ru)]
[BlockHelperDescription(nameof(WilliamsAC), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.SECURITY, false, "Source")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class WilliamsAC : IStreamHandler
{
    [HelperName("Fast period", Constants.En)]
    [HelperName("Быстрый период", Constants.Ru)]
    [BlockDescription(nameof(WilliamsAC) + "." + nameof(PeriodFast))]
    [BlockHelperDescription(nameof(WilliamsAC) + "." + nameof(PeriodFast), Constants.Ru)]
    [BlockHelperDescription(nameof(WilliamsAC) + "." + nameof(PeriodFast), Constants.En)]
    [HandlerParameter(true, "5", Min = "5", Max = "5", Step = "0", EditorMin = "1", Name = "PeriodFast")]
    public int PeriodFast { get; set; } = 5;

    [HelperName("Slow period", Constants.En)]
    [HelperName("Медленный период", Constants.Ru)]
    [BlockDescription(nameof(WilliamsAC) + "." + nameof(PeriodSlow))]
    [BlockHelperDescription(nameof(WilliamsAC) + "." + nameof(PeriodSlow), Constants.Ru)]
    [BlockHelperDescription(nameof(WilliamsAC) + "." + nameof(PeriodSlow), Constants.En)]
    [HandlerParameter(true, "34", Min = "34", Max = "34", Step = "0", EditorMin = "1", Name = "PeriodSlow")]
    public int PeriodSlow { get; set; } = 34;

    [HelperName("AO averaging period", Constants.En)]
    [HelperName("Период средней AO", Constants.Ru)]
    [BlockDescription(nameof(WilliamsAC) + "." + nameof(SmaPeriod))]
    [BlockHelperDescription(nameof(WilliamsAC) + "." + nameof(SmaPeriod), Constants.Ru)]
    [BlockHelperDescription(nameof(WilliamsAC) + "." + nameof(SmaPeriod), Constants.En)]
    [HandlerParameter(true, "5", Min = "5", Max = "5", Step = "0", EditorMin = "1", Name = "SmaPeriod")]
    public int SmaPeriod { get; set; } = 5;

    public IList<double> Execute(ISecurity source)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(PeriodFast);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(PeriodSlow);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(SmaPeriod);

        var high = source.HighPrices;
        var low = source.LowPrices;
        if (high.Count != low.Count) throw new ArgumentException("Inconsistent price series.", nameof(source));
        if (high.Count == 0) return Array.Empty<double>();
        // A power of two leaves quote precision intact and allows even the
        // largest finite prices to be added and multiplied by three int periods.
        const double scale = 1.0 / (1L << 50) / (1L << 50);
        var output = new double[high.Count];
        var history = new Sum[Math.Min(output.Length, SmaPeriod)];
        Sum fast = default, slow = default, signal = default;
        int valid = 0;
        for (int i = 0; i < output.Length; i++)
        {
            double h = high[i], l = low[i];
            if (!double.IsFinite(h) || !double.IsFinite(l) || h < l)
            {
                output[i] = double.NaN;
                fast = slow = signal = default;
                valid = 0;
                continue;
            }

            // Accumulate High and Low separately. Rounding each midpoint to a
            // double first can discard a real one-tick change in just one side.
            if (valid >= PeriodFast) fast.Add(-high[i - PeriodFast] * scale, -low[i - PeriodFast] * scale);
            if (valid >= PeriodSlow) slow.Add(-high[i - PeriodSlow] * scale, -low[i - PeriodSlow] * scale);
            fast.Add(h * scale, l * scale);
            slow.Add(h * scale, l * scale);
            int f = Math.Min(PeriodFast, valid + 1), s = Math.Min(PeriodSlow, valid + 1);
            // AO = SMA(mid, fast) - SMA(mid, slow). Form one numerator
            // before division, so a flat price produces exactly zero.
            Sum ao = default;
            if (f != s)
            {
                ao.AddProduct(fast, s);
                ao.AddProduct(slow, -f);
                if (f != PeriodFast || s != PeriodSlow)
                {
                    // Partial windows have different denominators. Convert
                    // them to the same units as a full-window numerator.
                    Sum partial = ao.Divide((double)f * s);
                    ao = default;
                    ao.AddProduct(partial, PeriodFast);
                    partial = ao;
                    ao = default;
                    ao.AddProduct(partial, PeriodSlow);
                }
            }

            int slot = i % history.Length;
            if (valid >= SmaPeriod) signal.Add(-history[slot].Main, -history[slot].Rest);
            history[slot] = ao;
            signal.Add(ao.Main, ao.Rest);
            int n = Math.Min(++valid, SmaPeriod);
            if (valid - n + 1 == Math.Max(PeriodFast, PeriodSlow) && n == SmaPeriod)
            {
                // Drop all rounding residuals from the startup divisions
                // once the last partial AO leaves the signal window.
                signal = default;
                foreach (var value in history) signal.Add(value.Main, value.Rest);
            }
            if (n == 1) continue;
            Sum delta = default;
            delta.AddProduct(ao, n);
            delta.Add(-signal.Main, -signal.Rest);
            output[i] = (delta.Main + delta.Rest) / n / (2.0 * PeriodFast * PeriodSlow) / scale;
        }
        return output;
    }

    // Keep the low-order part when adding to or removing from a sliding
    // window. FusedMultiplyAdd recovers the rounding error of a product.
    private struct Sum
    {
        public double Main, Rest;

        public void Add(double x, double y)
        {
            Add(x);
            Add(y);
        }

        private void Add(double x)
        {
            double next = Main + x;
            double part = next - Main;
            double tail = Rest + ((Main - (next - part)) + (x - part));
            Main = next + tail;
            Rest = tail - (Main - next);
        }

        public void AddProduct(Sum value, int factor)
        {
            double product = value.Main * factor;
            Add(product, Math.FusedMultiplyAdd(value.Main, factor, -product) + value.Rest * factor);
        }

        public readonly Sum Divide(double divisor)
        {
            double q = Main / divisor;
            return new Sum { Main = q, Rest = (Math.FusedMultiplyAdd(-q, divisor, Main) + Rest) / divisor };
        }
    }
}
