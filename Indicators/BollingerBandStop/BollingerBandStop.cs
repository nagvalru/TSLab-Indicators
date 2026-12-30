using System.Numerics;
using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Позиция · TT")]
[LocalizedHandlerName("Bollinger Band Stop", "Стоп по полосам Боллинджера")]
[HelperName("Bollinger Band Stop", Language = Constants.En)]
[HelperName("Стоп по полосам Боллинджера", Language = Constants.Ru)]
[BlockDescription(nameof(BollingerBandStop))]
[BlockHelperDescription(nameof(BollingerBandStop), Constants.Ru)]
[BlockHelperDescription(nameof(BollingerBandStop), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.DOUBLE, false, "Source")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class BollingerBandStop : IStreamHandler
{
    [BlockParameterName(nameof(BollingerBandStop) + "." + nameof(BBPeriod))]
    [HelperName("Band period", Constants.En)]
    [HelperName("Период полос", Constants.Ru)]
    [BlockDescription(nameof(BollingerBandStop) + "." + nameof(BBPeriod))]
    [BlockHelperDescription(nameof(BollingerBandStop) + "." + nameof(BBPeriod), Constants.Ru)]
    [BlockHelperDescription(nameof(BollingerBandStop) + "." + nameof(BBPeriod), Constants.En)]
    [HandlerParameter(true, "20", Min = "10", Max = "40", Step = "1", Name = "BBPeriod")]
    public int BBPeriod { get; set; } = 20;

    [BlockParameterName(nameof(BollingerBandStop) + "." + nameof(StdDeviation))]
    [HelperName("Deviation multiplier", Constants.En)]
    [HelperName("Множитель отклонения", Constants.Ru)]
    [BlockDescription(nameof(BollingerBandStop) + "." + nameof(StdDeviation))]
    [BlockHelperDescription(nameof(BollingerBandStop) + "." + nameof(StdDeviation), Constants.Ru)]
    [BlockHelperDescription(nameof(BollingerBandStop) + "." + nameof(StdDeviation), Constants.En)]
    [HandlerParameter(true, "2", Min = "1", Max = "5", Step = "1", Name = "StdDeviation")]
    public double StdDeviation { get; set; } = 2;

    [BlockParameterName(nameof(BollingerBandStop) + "." + nameof(MoneyRisk))]
    [HelperName("Stop offset factor", Constants.En)]
    [HelperName("Смещение стопа", Constants.Ru)]
    [BlockDescription(nameof(BollingerBandStop) + "." + nameof(MoneyRisk))]
    [BlockHelperDescription(nameof(BollingerBandStop) + "." + nameof(MoneyRisk), Constants.Ru)]
    [BlockHelperDescription(nameof(BollingerBandStop) + "." + nameof(MoneyRisk), Constants.En)]
    [HandlerParameter(true, "1", Min = "0.1", Max = "3", Step = "0.1", Name = "MoneyRisk")]
    public double MoneyRisk { get; set; } = 1;

    [BlockParameterName(nameof(BollingerBandStop) + "." + nameof(Output))]
    [HelperName("Output", Constants.En)]
    [HelperName("Вывод", Constants.Ru)]
    [BlockDescription(nameof(BollingerBandStop) + "." + nameof(Output))]
    [BlockHelperDescription(nameof(BollingerBandStop) + "." + nameof(Output), Constants.Ru)]
    [BlockHelperDescription(nameof(BollingerBandStop) + "." + nameof(Output), Constants.En)]
    [HandlerParameter(true, "0", EditorMin = "0", EditorMax = "2", NotOptimized = true, Name = "Output")]
    public int Output { get; set; } = 0;

    public IList<double> Execute(IList<double> source)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentOutOfRangeException.ThrowIfLessThan(BBPeriod, 1);
        if (!double.IsFinite(StdDeviation) || StdDeviation <= 0)
            throw new ArgumentOutOfRangeException(nameof(StdDeviation));
        if (Output is < 0 or > 2)
            throw new ArgumentOutOfRangeException(nameof(Output));

        // Repeated increments of 0.1 in the control pane can drift past 3.
        // Leave values deliberately set between two grid points unchanged.
        double risk = MoneyRisk;
        double tick = Math.Round(risk * 10) / 10;
        if (Math.Abs(risk - tick) <= 2e-15)
            risk = tick;
        if (!double.IsFinite(risk) || risk < 0.1 || risk > 3)
            throw new ArgumentOutOfRangeException(nameof(MoneyRisk));

        var result = new double[source.Count];
        int first = 0, direction = 0;
        Band upper = default, lower = default;
        double topStop = 0, bottomStop = 0;
        for (int i = 0; i < result.Length; i++)
        {
            double price = source[i];
            if (!double.IsFinite(price))
            {
                result[i] = double.NaN;
                first = i + 1;
                direction = 0;
                continue;
            }

            if (i - first < BBPeriod - 1)
                continue;

            // The first complete window seeds both boundaries. Only a
            // subsequent break can set the initial direction.
            bool seeded = i - first >= BBPeriod;
            if (seeded)
            {
                if (Crossed(source, price, upper, 1)) direction = 1;
                if (Crossed(source, price, lower, -1)) direction = -1;
            }

            var (mean, width) = Window(source, i);
            var high = new Band(mean + width, i, width);
            var low = new Band(mean - width, i, width);
            if (direction > 0 && low.Value < lower.Value) low = lower;
            if (direction < 0 && high.Value > upper.Value) high = upper;
            upper = high;
            lower = low;

            // Only the unscaled boundaries decide the direction. Adjust
            // the stop by half the remaining channel width, then trail it.
            double shift = (risk - 1) * (0.5 * upper.Value - 0.5 * lower.Value);
            double top = upper.Value + shift;
            double bottom = lower.Value - shift;
            topStop = direction < 0 ? Math.Min(topStop, top) : top;
            bottomStop = direction > 0 ? Math.Max(bottomStop, bottom) : bottom;
            if (direction > 0 && Output != 2) result[i] = bottomStop;
            if (direction < 0 && Output != 1) result[i] = topStop;
        }
        return result;
    }

    private readonly record struct Band(double Value, int Last, double Width);

    private (double Mean, double Width) Window(IList<double> source, int last)
    {
        int start = last - BBPeriod + 1;
        double largest = 0;
        for (int j = start; j <= last; ++j)
            largest = Math.Max(largest, Math.Abs(source[j]));
        if (largest == 0) return (0, 0);

        // A power of two prevents overflow or underflow in the squares
        // without rounding ordinary prices to an arbitrary decimal grid.
        int scale = Math.Clamp(-Math.ILogB(largest), -1022, 1022);
        double factor = Math.ScaleB(1, scale);
        double origin = source[start] * factor;
        double sum = 0, correction = 0;
        for (int j = start; j <= last; ++j)
            Add(ref sum, ref correction, source[j] * factor - origin);
        double offset = sum / BBPeriod;
        sum = correction = 0;
        for (int j = start; j <= last; ++j)
        {
            double d = (source[j] * factor - origin) - offset;
            Add(ref sum, ref correction, d * d);
        }
        return (Math.ScaleB(origin + offset, -scale),
            Math.ScaleB(StdDeviation * Math.Sqrt(sum / BBPeriod), -scale));
    }

    private static void Add(ref double sum, ref double correction, double value)
    {
        double adjusted = value - correction;
        double total = sum + adjusted;
        correction = (total - sum) - adjusted;
        sum = total;
    }

    private bool Crossed(IList<double> source, double price, Band band, int side)
    {
        double distance = side * (price - band.Value);
        if (band.Width == 0 || Math.Abs(distance) > 8e-15 * (Math.Abs(band.Value) + band.Width))
            return distance > 0;

        // A rounded square root can turn a touch into a break. Near the
        // boundary, compare the squared distances as exact binary fractions.
        // A held band keeps the index of the window that produced it.
        int start = band.Last - BBPeriod + 1;
        int exponent = Exponent(price);
        for (int i = start; i <= band.Last; ++i)
            exponent = Math.Min(exponent, Exponent(source[i]));
        BigInteger sum = 0, squares = 0;
        for (int i = start; i <= band.Last; ++i)
        {
            BigInteger v = Units(source[i], exponent);
            sum += v;
            squares += v * v;
        }
        BigInteger diff = side * (BBPeriod * Units(price, exponent) - sum);
        if (diff.Sign <= 0) return false;
        int scale = Math.Min(0, Exponent(StdDeviation));
        BigInteger k = Units(StdDeviation, scale);
        return (diff * diff << (-2 * scale)) > k * k * (BBPeriod * squares - sum * sum);
    }

    private static int Exponent(double value) =>
        value == 0 ? int.MaxValue : Math.Max(-1074, Math.ILogB(value) - 52);

    private static BigInteger Units(double value, int exponent)
    {
        if (value == 0) return BigInteger.Zero;
        int e = Exponent(value);
        return new BigInteger(Math.ScaleB(value, -e)) << (e - exponent);
    }
}
