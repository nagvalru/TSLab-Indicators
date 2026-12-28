using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Индикаторы · TT")]
[LocalizedHandlerName("Direct and Inverse RSI (MARSICD)", "Прямой и обратный RSI (MARSICD)")]
[HelperName("Direct and Inverse RSI (MARSICD)", Language = Constants.En)]
[HelperName("Прямой и обратный RSI (MARSICD)", Language = Constants.Ru)]
[BlockDescription(nameof(MARSICD))]
[BlockHelperDescription(nameof(MARSICD), Constants.Ru)]
[BlockHelperDescription(nameof(MARSICD), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.SECURITY, false, "Source")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class MARSICD : IStreamHandler
{
    [HelperName("Direct RSI period", Constants.En)]
    [HelperName("Период прямого RSI", Constants.Ru)]
    [BlockDescription(nameof(MARSICD) + "." + nameof(DirectPeriod))]
    [BlockHelperDescription(nameof(MARSICD) + "." + nameof(DirectPeriod), Constants.Ru)]
    [BlockHelperDescription(nameof(MARSICD) + "." + nameof(DirectPeriod), Constants.En)]
    [HandlerParameter(true, "14", Min = "1", Max = "30", Step = "1", EditorMin = "1", EditorMax = "30", Name = "DirectPeriod", NotOptimized = false)]
    public int DirectPeriod { get; set; } = 14;

    [HelperName("Inverse RSI period", Constants.En)]
    [HelperName("Период обратного RSI", Constants.Ru)]
    [BlockDescription(nameof(MARSICD) + "." + nameof(InversePeriod))]
    [BlockHelperDescription(nameof(MARSICD) + "." + nameof(InversePeriod), Constants.Ru)]
    [BlockHelperDescription(nameof(MARSICD) + "." + nameof(InversePeriod), Constants.En)]
    [HandlerParameter(true, "14", Min = "1", Max = "30", Step = "1", EditorMin = "1", EditorMax = "30", Name = "InversePeriod", NotOptimized = false)]
    public int InversePeriod { get; set; } = 14;

    [HelperName("Direct RSI smoothing", Constants.En)]
    [HelperName("Сглаживание прямого RSI", Constants.Ru)]
    [BlockDescription(nameof(MARSICD) + "." + nameof(DirectAverage))]
    [BlockHelperDescription(nameof(MARSICD) + "." + nameof(DirectAverage), Constants.Ru)]
    [BlockHelperDescription(nameof(MARSICD) + "." + nameof(DirectAverage), Constants.En)]
    [HandlerParameter(true, "5", Min = "1", Max = "30", Step = "1", EditorMin = "1", EditorMax = "30", Name = "DirectAverage", NotOptimized = false)]
    public int DirectAverage { get; set; } = 5;

    [HelperName("Inverse RSI smoothing", Constants.En)]
    [HelperName("Сглаживание обратного RSI", Constants.Ru)]
    [BlockDescription(nameof(MARSICD) + "." + nameof(InverseAverage))]
    [BlockHelperDescription(nameof(MARSICD) + "." + nameof(InverseAverage), Constants.Ru)]
    [BlockHelperDescription(nameof(MARSICD) + "." + nameof(InverseAverage), Constants.En)]
    [HandlerParameter(true, "5", Min = "1", Max = "30", Step = "1", EditorMin = "1", EditorMax = "30", Name = "InverseAverage", NotOptimized = false)]
    public int InverseAverage { get; set; } = 5;

    [HelperName("Difference smoothing", Constants.En)]
    [HelperName("Сглаживание разности", Constants.Ru)]
    [BlockDescription(nameof(MARSICD) + "." + nameof(DeltaAverage))]
    [BlockHelperDescription(nameof(MARSICD) + "." + nameof(DeltaAverage), Constants.Ru)]
    [BlockHelperDescription(nameof(MARSICD) + "." + nameof(DeltaAverage), Constants.En)]
    [HandlerParameter(true, "5", Min = "1", Max = "30", Step = "1", EditorMin = "1", EditorMax = "30", Name = "DeltaAverage", NotOptimized = false)]
    public int DeltaAverage { get; set; } = 5;

    [HelperName("Output", Constants.En)]
    [HelperName("Выход", Constants.Ru)]
    [BlockDescription(nameof(MARSICD) + "." + nameof(Output))]
    [BlockHelperDescription(nameof(MARSICD) + "." + nameof(Output), Constants.Ru)]
    [BlockHelperDescription(nameof(MARSICD) + "." + nameof(Output), Constants.En)]
    [HandlerParameter(true, "0", Min = "0", Max = "6", Step = "1", EditorMin = "0", EditorMax = "6", Name = "Output", NotOptimized = true)]
    public int Output { get; set; } = 0;

    public IList<double> Execute(ISecurity source)
    {
        ArgumentNullException.ThrowIfNull(source);
        int count = source.Bars.Count;
        if (count == 0) return Array.Empty<double>();

        int output = Output is >= 0 and <= 6 ? Output : 0;
        var high = source.HighPrices;
        var low = source.LowPrices;
        var close = source.ClosePrices;
        var result = new double[count];
        var direct = new Strength(DirectPeriod);
        var inverse = new Strength(InversePeriod);
        var first = new Weighted(stackalloc double[Math.Clamp(DirectAverage, 1, 30)]);
        var second = new Weighted(stackalloc double[Math.Clamp(InverseAverage, 1, 30)]);
        var difference = new Weighted(stackalloc double[Math.Clamp(DeltaAverage, 1, 30)]);
        double previousPrice = 0, previousDelta = 0;
        int length = 0;
        int start = Math.Max(first.Period, second.Period);
        for (int i = 0; i < count; ++i)
        {
            double price = (2 * close[i] + high[i] + low[i]) / 4;
            if (!double.IsFinite(price))
            {
                result[i] = double.NaN;
                length = 0;
                previousDelta = 0;
                direct.Reset();
                inverse.Reset();
                continue;
            }

            double move = length == 0 ? 0 : price - previousPrice;
            previousPrice = price;
            ++length;
            if (output <= 1)
            {
                double rsi = direct.Next(move);
                result[i] = output == 0 ? rsi : first.Next(rsi, length);
                continue;
            }
            double reverse = 100 - inverse.Next(move);
            if (output <= 3)
            {
                result[i] = output == 2 ? reverse : second.Next(reverse, length);
                continue;
            }

            double a = first.Next(direct.Next(move), length);
            double b = second.Next(reverse, length);
            // Never compare a completed average with a warm-up zero.
            if (length < start) continue;
            double delta = a - b;
            result[i] = output switch
            {
                4 => delta,
                5 => difference.Next(delta, length - start + 1),
                _ => previousDelta < 0 && delta > 0 ? 1 :
                     previousDelta > 0 && delta < 0 ? -1 : 0
            };
            previousDelta = delta;
        }
        return result;
    }

    private struct Strength(int period)
    {
        private readonly double _alpha = 2.0 / (Math.Clamp(period, 1, 30) + 1);
        private double _gain, _loss;

        public void Reset() => _gain = _loss = 0;

        public double Next(double change)
        {
            _gain += _alpha * (Math.Max(0, change) - _gain);
            _loss += _alpha * (Math.Max(0, -change) - _loss);
            return _loss == 0 ? 100 : 100 - 100 / (1 + _gain / _loss);
        }
    }

    private readonly ref struct Weighted(Span<double> buffer)
    {
        private readonly Span<double> window = buffer;
        public int Period => window.Length;

        public double Next(double value, int length)
        {
            window[(length - 1) % Period] = value;
            if (length < Period) return 0;

            // Recompute the small window to avoid accumulated drift at crossovers.
            int index = length % Period;
            double sum = 0;
            for (int weight = 1; weight <= Period; ++weight)
            {
                sum += weight * window[index];
                if (++index == Period) index = 0;
            }
            return 2 * sum / (Period * (Period + 1));
        }
    }
}
