using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Индикаторы · TT")]
[LocalizedHandlerName("Synthetic RSI", "Синтетический RSI")]
[HelperName("Synthetic RSI", Language = Constants.En)]
[HelperName("Синтетический RSI", Language = Constants.Ru)]
[BlockDescription(nameof(SyntheticRSI))]
[BlockHelperDescription(nameof(SyntheticRSI), Constants.Ru)]
[BlockHelperDescription(nameof(SyntheticRSI), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.DOUBLE, false, "Source")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class SyntheticRSI : IStreamHandler, IOneSourceHandler, IDoubleReturns
{
    [HelperName("MA 1 period", Constants.En)]
    [HelperName("Период средней 1", Constants.Ru)]
    [BlockDescription(nameof(SyntheticRSI) + "." + nameof(emaLength1))]
    [BlockHelperDescription(nameof(SyntheticRSI) + "." + nameof(emaLength1), Constants.Ru)]
    [BlockHelperDescription(nameof(SyntheticRSI) + "." + nameof(emaLength1), Constants.En)]
    [HandlerParameter(true, "48", Min = "3", Max = "50", Step = "1", EditorMin = "3", EditorMax = "50", Name = "emaLength1")]
    public int emaLength1 { get; set; } = 48;

    [HelperName("RSI 1 period", Constants.En)]
    [HelperName("Период RSI 1", Constants.Ru)]
    [BlockDescription(nameof(SyntheticRSI) + "." + nameof(rsiLength1))]
    [BlockHelperDescription(nameof(SyntheticRSI) + "." + nameof(rsiLength1), Constants.Ru)]
    [BlockHelperDescription(nameof(SyntheticRSI) + "." + nameof(rsiLength1), Constants.En)]
    [HandlerParameter(true, "32", Min = "3", Max = "50", Step = "1", EditorMin = "3", EditorMax = "50", Name = "rsiLength1")]
    public int rsiLength1 { get; set; } = 32;

    [HelperName("MA 2 period", Constants.En)]
    [HelperName("Период средней 2", Constants.Ru)]
    [BlockDescription(nameof(SyntheticRSI) + "." + nameof(emaLength2))]
    [BlockHelperDescription(nameof(SyntheticRSI) + "." + nameof(emaLength2), Constants.Ru)]
    [BlockHelperDescription(nameof(SyntheticRSI) + "." + nameof(emaLength2), Constants.En)]
    [HandlerParameter(true, "24", Min = "3", Max = "50", Step = "1", EditorMin = "3", EditorMax = "50", Name = "emaLength2")]
    public int emaLength2 { get; set; } = 24;

    [HelperName("RSI 2 period", Constants.En)]
    [HelperName("Период RSI 2", Constants.Ru)]
    [BlockDescription(nameof(SyntheticRSI) + "." + nameof(rsiLength2))]
    [BlockHelperDescription(nameof(SyntheticRSI) + "." + nameof(rsiLength2), Constants.Ru)]
    [BlockHelperDescription(nameof(SyntheticRSI) + "." + nameof(rsiLength2), Constants.En)]
    [HandlerParameter(true, "16", Min = "3", Max = "50", Step = "1", EditorMin = "3", EditorMax = "50", Name = "rsiLength2")]
    public int rsiLength2 { get; set; } = 16;

    [HelperName("MA 3 period", Constants.En)]
    [HelperName("Период средней 3", Constants.Ru)]
    [BlockDescription(nameof(SyntheticRSI) + "." + nameof(emaLength3))]
    [BlockHelperDescription(nameof(SyntheticRSI) + "." + nameof(emaLength3), Constants.Ru)]
    [BlockHelperDescription(nameof(SyntheticRSI) + "." + nameof(emaLength3), Constants.En)]
    [HandlerParameter(true, "12", Min = "3", Max = "50", Step = "1", EditorMin = "3", EditorMax = "50", Name = "emaLength3")]
    public int emaLength3 { get; set; } = 12;

    [HelperName("RSI 3 period", Constants.En)]
    [HelperName("Период RSI 3", Constants.Ru)]
    [BlockDescription(nameof(SyntheticRSI) + "." + nameof(rsiLength3))]
    [BlockHelperDescription(nameof(SyntheticRSI) + "." + nameof(rsiLength3), Constants.Ru)]
    [BlockHelperDescription(nameof(SyntheticRSI) + "." + nameof(rsiLength3), Constants.En)]
    [HandlerParameter(true, "8", Min = "3", Max = "50", Step = "1", EditorMin = "3", EditorMax = "50", Name = "rsiLength3")]
    public int rsiLength3 { get; set; } = 8;

    [HelperName("MA method", Constants.En)]
    [HelperName("Метод усреднения", Constants.Ru)]
    [BlockDescription(nameof(SyntheticRSI) + "." + nameof(maMethod))]
    [BlockHelperDescription(nameof(SyntheticRSI) + "." + nameof(maMethod), Constants.Ru)]
    [BlockHelperDescription(nameof(SyntheticRSI) + "." + nameof(maMethod), Constants.En)]
    [HandlerParameter(true, "1", Min = "0", Max = "5", Step = "1", EditorMin = "0", EditorMax = "5", Name = "maMethod")]
    public int maMethod { get; set; } = 1;

    [HelperName("Output", Constants.En)]
    [HelperName("Выход", Constants.Ru)]
    [BlockDescription(nameof(SyntheticRSI) + "." + nameof(Output))]
    [BlockHelperDescription(nameof(SyntheticRSI) + "." + nameof(Output), Constants.Ru)]
    [BlockHelperDescription(nameof(SyntheticRSI) + "." + nameof(Output), Constants.En)]
    [HandlerParameter(true, "0", Min = "0", Max = "1", Step = "1", EditorMin = "0", EditorMax = "1", Name = "Output")]
    public int Output { get; set; } = 0;

    [HelperName("Main smoothing", Constants.En)]
    [HelperName("Сглаживание основной линии", Constants.Ru)]
    [BlockDescription(nameof(SyntheticRSI) + "." + nameof(postSmooth))]
    [BlockHelperDescription(nameof(SyntheticRSI) + "." + nameof(postSmooth), Constants.Ru)]
    [BlockHelperDescription(nameof(SyntheticRSI) + "." + nameof(postSmooth), Constants.En)]
    [HandlerParameter(true, "5", Min = "0", Max = "20", Step = "1", EditorMin = "0", EditorMax = "20", Name = "postSmooth")]
    public int postSmooth { get; set; } = 5;

    [HelperName("Signal period", Constants.En)]
    [HelperName("Период сигнальной линии", Constants.Ru)]
    [BlockDescription(nameof(SyntheticRSI) + "." + nameof(rsiSignalLength))]
    [BlockHelperDescription(nameof(SyntheticRSI) + "." + nameof(rsiSignalLength), Constants.Ru)]
    [BlockHelperDescription(nameof(SyntheticRSI) + "." + nameof(rsiSignalLength), Constants.En)]
    [HandlerParameter(true, "8", Min = "3", Max = "50", Step = "1", EditorMin = "3", EditorMax = "50", Name = "rsiSignalLength")]
    public int rsiSignalLength { get; set; } = 8;

    public IList<double> Execute(IList<double> source)
    {
        ArgumentNullException.ThrowIfNull(source);
        int method = Math.Clamp(maMethod, 0, 5);
        int first = Math.Clamp(emaLength1, 3, 50), second = Math.Clamp(emaLength2, 3, 50);
        int third = Math.Clamp(emaLength3, 3, 50);
        int n1 = Math.Clamp(rsiLength1, 3, 50), n2 = Math.Clamp(rsiLength2, 3, 50);
        int n3 = Math.Clamp(rsiLength3, 3, 50);
        int signal = Math.Clamp(rsiSignalLength, 3, 50);
        int smooth = Math.Clamp(postSmooth, 0, 20);
        bool showSignal = Output > 0;
        var result = new double[source.Count];
        Span<double> prices = stackalloc double[51];
        Span<double> readings = stackalloc double[51];
        Component a = default, b = default, c = default;
        double previous = 0, speed = 0;
        int start = 0, scale = 0;
        bool haveUnit = false;
        for (int i = 0; i < result.Length; i++)
        {
            double price = source[i];
            int age = i - start + 1;
            if (!double.IsFinite(price))
            {
                if (!showSignal) StepRSI.SmoothRun(result.AsSpan(start, age - 1), smooth);
                result[i] = double.NaN;
                start = i + 1;
                a = b = c = default;
                speed = 0;
                continue;
            }

            // Keep differences and weighted sums finite even for very large prices.
            // A change of units does not change any of the three ratios.
            if (age == 1) haveUnit = false;
            if (price != 0)
            {
                int power = Math.ILogB(price);
                if (!haveUnit)
                {
                    scale = power;
                    haveUnit = true;
                }
                else if (power - scale > 800)
                {
                    int shift = scale - power;
                    for (int k = 0; k < Math.Min(age - 1, prices.Length); k++)
                        prices[k] = Math.ScaleB(prices[k], shift);
                    a.Rescale(shift);
                    b.Rescale(shift);
                    c.Rescale(shift);
                    scale = power;
                }
            }
            int slot = (age - 1) % prices.Length;
            prices[slot] = Math.ScaleB(price, -scale);
            double one = a.Next(prices, slot, age, first, n1, method);
            double two = b.Next(prices, slot, age, second, n2, method);
            double three = c.Next(prices, slot, age, third, n3, method);
            double raw = (3 * one + 2 * two + three) / 6;
            if (!showSignal)
            {
                result[i] = raw;
                continue;
            }

            // The signal follows the raw composite, independently of JMA.
            readings[slot] = raw;
            if (age == 1) previous = raw;
            else if (method is 1 or 2 or 5)
            {
                double k = method == 2 ? 1.0 / Math.Min(age, signal) : 2.0 / (signal + 1);
                double change = k * (raw - previous);
                speed = method == 5 ? (change + speed) / 2 : change;
                previous += speed;
            }
            else
            {
                int size = Math.Min(age, signal);
                previous = Window(readings, slot, size, method);
            }
            result[i] = previous;
        }
        if (!showSignal) StepRSI.SmoothRun(result.AsSpan(start), smooth);
        return result;
    }

    private static double Window(ReadOnlySpan<double> values, int slot, int n, int method)
    {
        double sum = 0, weighted = 0;
        for (int weight = n; weight > 0; weight--)
        {
            double x = values[slot];
            sum += x;
            weighted += weight * x;
            if (--slot < 0) slot = values.Length - 1;
        }
        double mean = sum / n;
        double linear = weighted * 2 / (n * (n + 1));
        return method == 0 ? mean : method == 3 ? linear : 3 * linear - 2 * mean;
    }

    private struct Component
    {
        private double last, older, up, down, value;

        public void Rescale(int shift)
        {
            last = Math.ScaleB(last, shift);
            older = Math.ScaleB(older, shift);
            up = Math.ScaleB(up, shift);
            down = Math.ScaleB(down, shift);
        }

        public double Next(ReadOnlySpan<double> prices, int slot, int age, int n, int period, int method)
        {
            if (age == 1) return value = 50;
            double delta = Change(prices, slot, age, n, method);
            older = last;
            last = delta;
            double alpha = age <= period ? 1.0 / age : 2.0 / (period + 1);
            up += alpha * (Math.Max(delta, 0) - up);
            down += alpha * (Math.Max(-delta, 0) - down);
            // Equal decay leaves the ratio unchanged, even after a long flat tail.
            if (delta != 0) value = 100 * (up / (up + down));
            return value;
        }

        // Calculate the change in each average directly. Subtracting two rounded
        // price levels would lose small moves on a large constant background.
        private readonly double Change(ReadOnlySpan<double> prices, int slot, int age, int n, int method)
        {
            double x = prices[slot];
            int prior = slot == 0 ? prices.Length - 1 : slot - 1;
            if (method is 1 or 5 || method == 2 && age > n)
            {
                double k = method == 2 ? 1.0 / n : 2.0 / (n + 1);
                double adjustment = k * ((x - prices[prior]) - last);
                return last + (method == 5 ? (adjustment + last - older) / 2 : adjustment);
            }
            // In an expanding window the new observation has weight 1/age
            // in the simple mean, and 2/(age+1) in the linear weighted mean.
            int size = Math.Min(n, age - 1);
            double sum = 0, weighted = 0, oldest = 0;
            for (int weight = size; weight > 0; weight--)
            {
                oldest = x - prices[prior];
                sum += oldest;
                weighted += weight * oldest;
                if (--prior < 0) prior = prices.Length - 1;
            }
            double simple = age <= n ? sum / (size * age) : oldest / n;
            if (method is 0 or 2) return simple;
            double linear = age <= n ? 4 * weighted / (size * age * (age + 1))
                : 2 * sum / (n * (n + 1));
            return method == 3 ? linear : 3 * linear - 2 * simple;
        }
    }
}
