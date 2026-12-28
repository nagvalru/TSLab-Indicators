using System.Globalization;
using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Индикаторы · TT")]
[LocalizedHandlerName("Elliott Wave Oscillator (EWO)", "Волновой осциллятор Эллиотта (EWO)")]
[HelperName("Elliott Wave Oscillator (EWO)", Language = Constants.En)]
[HelperName("Волновой осциллятор Эллиотта (EWO)", Language = Constants.Ru)]
[BlockDescription(nameof(ElliottWaveOscillator))]
[BlockHelperDescription(nameof(ElliottWaveOscillator), Constants.Ru)]
[BlockHelperDescription(nameof(ElliottWaveOscillator), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.SECURITY, false, "Source")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class ElliottWaveOscillator : IStreamHandler
{
    [HelperName("First period", Constants.En)]
    [HelperName("Первый период", Constants.Ru)]
    [BlockDescription(nameof(ElliottWaveOscillator) + "." + nameof(Period1))]
    [BlockHelperDescription(nameof(ElliottWaveOscillator) + "." + nameof(Period1), Constants.Ru)]
    [BlockHelperDescription(nameof(ElliottWaveOscillator) + "." + nameof(Period1), Constants.En)]
    [HandlerParameter(true, "5", Min = "5", Max = "100", Step = "5", EditorMin = "5", EditorMax = "100")]
    public int Period1 { get; set; } = 5;

    [HelperName("Second period", Constants.En)]
    [HelperName("Второй период", Constants.Ru)]
    [BlockDescription(nameof(ElliottWaveOscillator) + "." + nameof(Period2))]
    [BlockHelperDescription(nameof(ElliottWaveOscillator) + "." + nameof(Period2), Constants.Ru)]
    [BlockHelperDescription(nameof(ElliottWaveOscillator) + "." + nameof(Period2), Constants.En)]
    [HandlerParameter(true, "35", Min = "5", Max = "100", Step = "5", EditorMin = "5", EditorMax = "100")]
    public int Period2 { get; set; } = 35;

    public IList<double> Execute(ISecurity source)
    {
        ArgumentNullException.ThrowIfNull(source);
        int p = Period1, q = Period2;
        if (p is < 5 or > 100) throw new ArgumentOutOfRangeException(nameof(Period1));
        if (q is < 5 or > 100) throw new ArgumentOutOfRangeException(nameof(Period2));

        var bars = source.Bars;
        if (bars.Count == 0) return Array.Empty<double>();
        var output = new double[bars.Count];
        int capacity = Math.Max(p, q);
        Span<decimal> ring = stackalloc decimal[capacity];
        decimal first = 0, second = 0;
        int valid = 0, unusual = -capacity;
        for (int i = 0; i < output.Length; ++i)
        {
            var bar = bars[i];
            double high = bar.High, low = bar.Low;
            if (!double.IsFinite(high) || !double.IsFinite(low))
            {
                valid = 0;
                first = second = 0;
                unusual = -capacity;
                output[i] = double.NaN;
                continue;
            }

            // Sum twice the midpoint. Cross multiplication keeps equal
            // averages exactly equal even when their periods differ.
            decimal sample = 0;
            if (IsQuote(high) && IsQuote(low))
                sample = Price(high) + Price(low);
            else
                unusual = i;

            if (valid >= p) first -= ring[(i - p) % capacity];
            if (valid >= q) second -= ring[(i - q) % capacity];
            ring[i % capacity] = sample;
            first += sample;
            second += sample;
            ++valid;

            int a = Math.Min(valid, p), b = Math.Min(valid, q);
            if (a == b) continue;
            output[i] = unusual > i - capacity
                ? ScaledDifference(source, i, a, b)
                : (double)(first * b - second * a) / (2 * a * b);
        }
        return output;
    }

    private static bool IsQuote(double value) =>
        value == 0 || Math.Abs(value) is >= 1e-10 and <= 1e18;

    private static decimal Price(double value)
    {
        decimal price = (decimal)value;
        if ((double)price == value) return price;
        // A direct cast keeps only 15 significant digits. Preserve smaller
        // changes when the feed provides more digits.
        Span<char> text = stackalloc char[32];
        value.TryFormat(text, out int length, "R", CultureInfo.InvariantCulture);
        return decimal.Parse(text[..length], NumberStyles.Float, CultureInfo.InvariantCulture);
    }

    // Only windows outside the quote range need rescaling. Evaluate them
    // locally so they cannot affect subsequent sums after they roll out.
    private static double ScaledDifference(ISecurity source, int i, int a, int b)
    {
        var bars = source.Bars;
        int length = Math.Max(a, b);
        double scale = 0;
        for (int j = 0; j < length; j++)
        {
            var bar = bars[i - j];
            scale = Math.Max(scale, Math.Max(Math.Abs(bar.High), Math.Abs(bar.Low)));
        }
        if (scale == 0) return 0;
        int power = Math.ILogB(scale);
        decimal sum = 0;
        for (int j = 0; j < length; j++)
        {
            var bar = bars[i - j];
            decimal mid2 = Price(Math.ScaleB(bar.High, -power)) + Price(Math.ScaleB(bar.Low, -power));
            sum += mid2 * ((j < a ? b : 0) - (j < b ? a : 0));
        }
        return Math.ScaleB((double)sum / (2 * a * b), power);
    }
}
