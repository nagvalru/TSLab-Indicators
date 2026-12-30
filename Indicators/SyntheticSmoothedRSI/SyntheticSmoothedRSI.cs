using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Индикаторы · TT")]
[LocalizedHandlerName("Synthetic Smoothed RSI", "Сглаженный синтетический RSI")]
[HelperName("Synthetic Smoothed RSI", Language = Constants.En)]
[HelperName("Сглаженный синтетический RSI", Language = Constants.Ru)]
[BlockDescription(nameof(SyntheticSmoothedRSI))]
[BlockHelperDescription(nameof(SyntheticSmoothedRSI), Constants.Ru)]
[BlockHelperDescription(nameof(SyntheticSmoothedRSI), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.DOUBLE, false, "Source")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class SyntheticSmoothedRSI : IStreamHandler, IOneSourceHandler, IDoubleReturns
{
    [HelperName("EMA 1 period", Constants.En)]
    [HelperName("Период EMA 1", Constants.Ru)]
    [BlockDescription(nameof(SyntheticSmoothedRSI) + "." + nameof(emaLength1))]
    [BlockHelperDescription(nameof(SyntheticSmoothedRSI) + "." + nameof(emaLength1), Constants.Ru)]
    [BlockHelperDescription(nameof(SyntheticSmoothedRSI) + "." + nameof(emaLength1), Constants.En)]
    [HandlerParameter(true, "48", Min = "3", Max = "50", Step = "1", EditorMin = "3", EditorMax = "50", Name = "emaLength1")]
    public int emaLength1 { get; set; } = 48;

    [HelperName("RSI 1 period", Constants.En)]
    [HelperName("Период RSI 1", Constants.Ru)]
    [BlockDescription(nameof(SyntheticSmoothedRSI) + "." + nameof(rsiLength1))]
    [BlockHelperDescription(nameof(SyntheticSmoothedRSI) + "." + nameof(rsiLength1), Constants.Ru)]
    [BlockHelperDescription(nameof(SyntheticSmoothedRSI) + "." + nameof(rsiLength1), Constants.En)]
    [HandlerParameter(true, "32", Min = "3", Max = "50", Step = "1", EditorMin = "3", EditorMax = "50", Name = "rsiLength1")]
    public int rsiLength1 { get; set; } = 32;

    [HelperName("EMA 2 period", Constants.En)]
    [HelperName("Период EMA 2", Constants.Ru)]
    [BlockDescription(nameof(SyntheticSmoothedRSI) + "." + nameof(emaLength2))]
    [BlockHelperDescription(nameof(SyntheticSmoothedRSI) + "." + nameof(emaLength2), Constants.Ru)]
    [BlockHelperDescription(nameof(SyntheticSmoothedRSI) + "." + nameof(emaLength2), Constants.En)]
    [HandlerParameter(true, "24", Min = "3", Max = "50", Step = "1", EditorMin = "3", EditorMax = "50", Name = "emaLength2")]
    public int emaLength2 { get; set; } = 24;

    [HelperName("RSI 2 period", Constants.En)]
    [HelperName("Период RSI 2", Constants.Ru)]
    [BlockDescription(nameof(SyntheticSmoothedRSI) + "." + nameof(rsiLength2))]
    [BlockHelperDescription(nameof(SyntheticSmoothedRSI) + "." + nameof(rsiLength2), Constants.Ru)]
    [BlockHelperDescription(nameof(SyntheticSmoothedRSI) + "." + nameof(rsiLength2), Constants.En)]
    [HandlerParameter(true, "16", Min = "3", Max = "50", Step = "1", EditorMin = "3", EditorMax = "50", Name = "rsiLength2")]
    public int rsiLength2 { get; set; } = 16;

    [HelperName("EMA 3 period", Constants.En)]
    [HelperName("Период EMA 3", Constants.Ru)]
    [BlockDescription(nameof(SyntheticSmoothedRSI) + "." + nameof(emaLength3))]
    [BlockHelperDescription(nameof(SyntheticSmoothedRSI) + "." + nameof(emaLength3), Constants.Ru)]
    [BlockHelperDescription(nameof(SyntheticSmoothedRSI) + "." + nameof(emaLength3), Constants.En)]
    [HandlerParameter(true, "12", Min = "3", Max = "50", Step = "1", EditorMin = "3", EditorMax = "50", Name = "emaLength3")]
    public int emaLength3 { get; set; } = 12;

    [HelperName("RSI 3 period", Constants.En)]
    [HelperName("Период RSI 3", Constants.Ru)]
    [BlockDescription(nameof(SyntheticSmoothedRSI) + "." + nameof(rsiLength3))]
    [BlockHelperDescription(nameof(SyntheticSmoothedRSI) + "." + nameof(rsiLength3), Constants.Ru)]
    [BlockHelperDescription(nameof(SyntheticSmoothedRSI) + "." + nameof(rsiLength3), Constants.En)]
    [HandlerParameter(true, "8", Min = "3", Max = "50", Step = "1", EditorMin = "3", EditorMax = "50", Name = "rsiLength3")]
    public int rsiLength3 { get; set; } = 8;

    [HelperName("Output", Constants.En)]
    [HelperName("Выход", Constants.Ru)]
    [BlockDescription(nameof(SyntheticSmoothedRSI) + "." + nameof(Output))]
    [BlockHelperDescription(nameof(SyntheticSmoothedRSI) + "." + nameof(Output), Constants.Ru)]
    [BlockHelperDescription(nameof(SyntheticSmoothedRSI) + "." + nameof(Output), Constants.En)]
    [HandlerParameter(true, "0", Min = "0", Max = "2", Step = "1", EditorMin = "0", EditorMax = "2", Name = "Output")]
    public int Output { get; set; } = 0;

    [HelperName("Smoothing", Constants.En)]
    [HelperName("Сглаживание", Constants.Ru)]
    [BlockDescription(nameof(SyntheticSmoothedRSI) + "." + nameof(postSmooth))]
    [BlockHelperDescription(nameof(SyntheticSmoothedRSI) + "." + nameof(postSmooth), Constants.Ru)]
    [BlockHelperDescription(nameof(SyntheticSmoothedRSI) + "." + nameof(postSmooth), Constants.En)]
    [HandlerParameter(true, "1", Min = "0", Max = "1", Step = "1", EditorMin = "0", EditorMax = "1", Name = "postSmooth")]
    public int postSmooth { get; set; } = 1;

    [HelperName("Signal period", Constants.En)]
    [HelperName("Период сигнальной линии", Constants.Ru)]
    [BlockDescription(nameof(SyntheticSmoothedRSI) + "." + nameof(rsiSignalLength))]
    [BlockHelperDescription(nameof(SyntheticSmoothedRSI) + "." + nameof(rsiSignalLength), Constants.Ru)]
    [BlockHelperDescription(nameof(SyntheticSmoothedRSI) + "." + nameof(rsiSignalLength), Constants.En)]
    [HandlerParameter(true, "8", Min = "3", Max = "50", Step = "1", EditorMin = "3", EditorMax = "50", Name = "rsiSignalLength")]
    public int rsiSignalLength { get; set; } = 8;

    public IList<double> Execute(IList<double> source)
    {
        ArgumentNullException.ThrowIfNull(source);
        double k1 = 2.0 / (Math.Clamp(emaLength1, 3, 50) + 1);
        double k2 = 2.0 / (Math.Clamp(emaLength2, 3, 50) + 1);
        double k3 = 2.0 / (Math.Clamp(emaLength3, 3, 50) + 1);
        double factor = 2.0 / (Math.Clamp(rsiSignalLength, 3, 50) + 1);
        int n1 = Math.Clamp(rsiLength1, 3, 50);
        int n2 = Math.Clamp(rsiLength2, 3, 50);
        int n3 = Math.Clamp(rsiLength3, 3, 50);
        bool smooth = postSmooth > 0;
        int mode = Output;
        var result = new double[source.Count];
        Span<double> first = stackalloc double[50];
        Span<double> second = stackalloc double[50];
        Span<double> third = stackalloc double[50];
        int age = 0, unit = 0;
        double previous = 0, d1 = 0, d2 = 0, d3 = 0;
        double raw1 = 50, raw2 = 50, last = 50, signal = 50;
        bool haveUnit = false;

        for (int i = 0; i < result.Length; ++i)
        {
            double price = source[i];
            if (!double.IsFinite(price))
            {
                result[i] = double.NaN;
                age = 0;
                continue;
            }

            if (age == 0)
            {
                previous = d1 = d2 = d3 = 0;
                raw1 = raw2 = last = signal = 50;
                haveUnit = false;
                unit = 0;
            }

            // A common binary scale keeps differences and sums finite. Only
            // observations available on the current bar determine that scale.
            if (price != 0)
            {
                int power = Math.ILogB(price);
                if (!haveUnit)
                {
                    unit = power;
                    haveUnit = true;
                }
                else if (power - unit > 800)
                {
                    int shift = unit - power;
                    previous = Math.ScaleB(previous, shift);
                    d1 = Rescale(first, age, d1, shift);
                    d2 = Rescale(second, age, d2, shift);
                    d3 = Rescale(third, age, d3, shift);
                    unit = power;
                }
            }

            double current = Math.ScaleB(price, -unit);
            double move = age == 0 ? 0 : current - previous;
            previous = current;
            int slot = age % 50;
            ++age;
            // Taking the first difference commutes with the EMA when the
            // first price seeds the average and the first change is zero.
            d1 += k1 * (move - d1);
            d2 += k2 * (move - d2);
            d3 += k3 * (move - d3);
            first[slot] = d1;
            second[slot] = d2;
            third[slot] = d3;
            double raw = (3 * Index(first, slot, Math.Min(n1, age))
                + 2 * Index(second, slot, Math.Min(n2, age))
                + Index(third, slot, Math.Min(n3, age))) / 6;

            // The same three-bar filter applies to all components, so apply
            // it once to their weighted sum. The signal follows this result.
            double main = smooth ? (raw + 2 * raw1 + raw2) / 4 : raw;
            raw2 = raw1;
            raw1 = raw;
            double priorSignal = signal;
            signal += factor * (main - signal);
            result[i] = mode switch
            {
                1 => signal,
                2 => last < priorSignal && main > signal ? 1
                    : last > priorSignal && main < signal ? -1 : 0,
                _ => main
            };
            last = main;
        }
        return result;
    }

    private static double Rescale(Span<double> window, int age, double last, int shift)
    {
        for (int i = 0; i < Math.Min(age, window.Length); ++i)
            window[i] = Math.ScaleB(window[i], shift);
        return Math.ScaleB(last, shift);
    }

    private static double Index(ReadOnlySpan<double> changes, int slot, int length)
    {
        // Rebuild these short sums so an expired move can leave no residue.
        double gain = 0, loss = 0;
        for (int j = 0; j < length; j++)
        {
            double change = changes[slot];
            if (change > 0) gain += change;
            else loss -= change;
            if (--slot < 0) slot = changes.Length - 1;
        }
        if (gain == loss) return 50;
        return 100 * (gain / (gain + loss));
    }
}
