using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Индикаторы · TT")]
[LocalizedHandlerName("RSI trend filter", "Фильтр направления по RSI")]
[HelperName("RSI trend filter", Language = Constants.En)]
[HelperName("Фильтр направления по RSI", Language = Constants.Ru)]
[BlockDescription(nameof(RSIFilter))]
[BlockHelperDescription(nameof(RSIFilter), Constants.Ru)]
[BlockHelperDescription(nameof(RSIFilter), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.DOUBLE, false, "Source")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class RSIFilter : IStreamHandler, IOneSourceHandler, IDoubleReturns
{
    [HelperName("RSI period", Constants.En)]
    [HelperName("Период RSI", Constants.Ru)]
    [BlockDescription(nameof(RSIFilter) + "." + nameof(RsiPeriod))]
    [BlockHelperDescription(nameof(RSIFilter) + "." + nameof(RsiPeriod), Constants.Ru)]
    [BlockHelperDescription(nameof(RSIFilter) + "." + nameof(RsiPeriod), Constants.En)]
    [HandlerParameter(true, "9", Min = "1", Max = "60", Step = "1", EditorMin = "1", EditorMax = "60", Name = "RsiPeriod")]
    public int RsiPeriod { get; set; } = 9;

    [HelperName("Smoothing", Constants.En)]
    [HelperName("Сглаживание", Constants.Ru)]
    [BlockDescription(nameof(RSIFilter) + "." + nameof(Smooth))]
    [BlockHelperDescription(nameof(RSIFilter) + "." + nameof(Smooth), Constants.Ru)]
    [BlockHelperDescription(nameof(RSIFilter) + "." + nameof(Smooth), Constants.En)]
    [HandlerParameter(true, "3", Min = "0", Max = "30", Step = "1", EditorMin = "0", EditorMax = "30", Name = "Smooth")]
    public int Smooth { get; set; } = 3;

    [HelperName("Uptrend exit", Constants.En)]
    [HelperName("Отмена роста", Constants.Ru)]
    [BlockDescription(nameof(RSIFilter) + "." + nameof(UpTrendLevel))]
    [BlockHelperDescription(nameof(RSIFilter) + "." + nameof(UpTrendLevel), Constants.Ru)]
    [BlockHelperDescription(nameof(RSIFilter) + "." + nameof(UpTrendLevel), Constants.En)]
    [HandlerParameter(true, "40", Min = "30", Max = "50", Step = "1", EditorMin = "30", EditorMax = "50", Name = "UpTrendLevel")]
    public int UpTrendLevel { get; set; } = 40;

    [HelperName("Downtrend exit", Constants.En)]
    [HelperName("Отмена снижения", Constants.Ru)]
    [BlockDescription(nameof(RSIFilter) + "." + nameof(DnTrendLevel))]
    [BlockHelperDescription(nameof(RSIFilter) + "." + nameof(DnTrendLevel), Constants.Ru)]
    [BlockHelperDescription(nameof(RSIFilter) + "." + nameof(DnTrendLevel), Constants.En)]
    [HandlerParameter(true, "60", Min = "50", Max = "70", Step = "1", EditorMin = "50", EditorMax = "70", Name = "DnTrendLevel")]
    public int DnTrendLevel { get; set; } = 60;

    public IList<double> Execute(IList<double> source)
    {
        ArgumentNullException.ThrowIfNull(source);
        int period = Math.Clamp(RsiPeriod, 1, 60);
        int smooth = Math.Clamp(Smooth, 0, 30);
        int upExit = Math.Clamp(UpTrendLevel, 30, 50);
        int downExit = Math.Clamp(DnTrendLevel, 50, 70);
        var output = new double[source.Count];
        int start = 0;
        for (int i = 0; i < output.Length; ++i)
        {
            double sample = source[i];
            if (double.IsFinite(sample))
            {
                output[i] = sample;
                continue;
            }

            Calculate(output.AsSpan(start, i - start), period, smooth, upExit, downExit);
            output[i] = double.NaN;
            start = i + 1;
        }
        Calculate(output.AsSpan(start), period, smooth, upExit, downExit);
        return output;
    }

    private static void Calculate(Span<double> data, int period, int smooth, int upExit, int downExit)
    {
        if (data.IsEmpty) return;
        // The first observation contributes a zero change to the initial
        // averages. No direction is known until the series has moved.
        double previous = data[0], gain = 0, loss = 0, reading = 50;
        double scale = 1;
        data[0] = reading;
        double alpha = 2.0 / (period + 1);
        for (int i = 1; i < data.Length; ++i)
        {
            double price = data[i];
            // Leave room for opposite signs and the initial sum of 60 changes.
            // Scaling both averages by the same power of two preserves RSI.
            if (scale == 1 && (Math.Abs(price) > 1e300 || Math.Abs(previous) > 1e300))
            {
                scale = 1.0 / 16384;
                gain *= scale;
                loss *= scale;
            }
            double change = price * scale - previous * scale;
            previous = price;
            double up = Math.Max(change, 0), down = Math.Max(-change, 0);
            if (i < period)
            {
                // Both running means have the same divisor. While seeding,
                // only the ratio of the two sums is needed.
                gain += up;
                loss += down;
            }
            else if (period == 1)
            {
                gain = up;
                loss = down;
            }
            else
            {
                gain += alpha * (up - gain);
                loss += alpha * (down - loss);
            }
            // With period > 1 a zero change reduces both averages in the
            // same proportion. Keep the ratio even if they underflow.
            if (change != 0)
                reading = loss == 0 ? 100 : gain == 0 ? 0 : 100 * gain / (gain + loss);
            else if (period == 1)
                reading = 50;
            data[i] = reading;
            // Divide only after comparing the initial sums. E.g. 57/100
            // must reach the 57 exit level on the last bar of the seed.
            if (i == period - 1)
            {
                gain /= period;
                loss /= period;
            }
        }

        // Zero bypasses JMA. The first smooth + 60 samples pass through.
        if (smooth > 0 && data.Length > smooth + 60)
            PhaseSmoother.Apply(data, smooth, 100, seedBars: 0);

        int direction = 0;
        for (int i = 0; i < data.Length; ++i)
        {
            double value = data[i];
            // A jump across both thresholds takes precedence over an exit.
            if (value > 70) direction = 1;
            else if (value < 30) direction = -1;
            else if ((direction > 0 && value <= upExit) || (direction < 0 && value >= downExit))
                direction = 0;
            data[i] = direction;
        }
    }
}
