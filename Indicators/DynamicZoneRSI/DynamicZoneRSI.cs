using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Индикаторы · TT")]
[LocalizedHandlerName("T3 RSI with Dynamic Bands", "RSI с фильтром T3 и динамическими границами")]
[HelperName("T3 RSI with Dynamic Bands", Language = Constants.En)]
[HelperName("RSI с фильтром T3 и динамическими границами", Language = Constants.Ru)]
[BlockDescription(nameof(DynamicZoneRSI))]
[BlockHelperDescription(nameof(DynamicZoneRSI), Constants.Ru)]
[BlockHelperDescription(nameof(DynamicZoneRSI), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.DOUBLE, false, "Source")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class DynamicZoneRSI : IStreamHandler
{
    [HelperName("RSI period", Constants.En)]
    [HelperName("Период RSI", Constants.Ru)]
    [BlockDescription(nameof(DynamicZoneRSI) + "." + nameof(rsiPeriod))]
    [BlockHelperDescription(nameof(DynamicZoneRSI) + "." + nameof(rsiPeriod), Constants.Ru)]
    [BlockHelperDescription(nameof(DynamicZoneRSI) + "." + nameof(rsiPeriod), Constants.En)]
    [HandlerParameter(true, "13", Min = "5", Max = "30", Step = "1", EditorMin = "5", EditorMax = "30", Name = "rsiPeriod")]
    public int rsiPeriod { get; set; } = 13;

    [HelperName("T3 period", Constants.En)]
    [HelperName("Период T3", Constants.Ru)]
    [BlockDescription(nameof(DynamicZoneRSI) + "." + nameof(T3period))]
    [BlockHelperDescription(nameof(DynamicZoneRSI) + "." + nameof(T3period), Constants.Ru)]
    [BlockHelperDescription(nameof(DynamicZoneRSI) + "." + nameof(T3period), Constants.En)]
    [HandlerParameter(true, "3", Min = "1", Max = "8", Step = "1", EditorMin = "1", EditorMax = "8", Name = "T3period")]
    public int T3period { get; set; } = 3;

    [HelperName("T3 factor", Constants.En)]
    [HelperName("Коэффициент T3", Constants.Ru)]
    [BlockDescription(nameof(DynamicZoneRSI) + "." + nameof(T3Hot))]
    [BlockHelperDescription(nameof(DynamicZoneRSI) + "." + nameof(T3Hot), Constants.Ru)]
    [BlockHelperDescription(nameof(DynamicZoneRSI) + "." + nameof(T3Hot), Constants.En)]
    [HandlerParameter(true, "0.618", Min = "0.1", Max = "1", Step = "0.05", EditorMin = "0.1", EditorMax = "1", NumberDecimalDigits = 3, Name = "T3Hot")]
    public double T3Hot { get; set; } = 0.618;

    [HelperName("Band period", Constants.En)]
    [HelperName("Период границ", Constants.Ru)]
    [BlockDescription(nameof(DynamicZoneRSI) + "." + nameof(BandsPeriod))]
    [BlockHelperDescription(nameof(DynamicZoneRSI) + "." + nameof(BandsPeriod), Constants.Ru)]
    [BlockHelperDescription(nameof(DynamicZoneRSI) + "." + nameof(BandsPeriod), Constants.En)]
    [HandlerParameter(true, "18", Min = "8", Max = "25", Step = "1", EditorMin = "8", EditorMax = "25", Name = "BandsPeriod")]
    public int BandsPeriod { get; set; } = 18;

    [HelperName("Band multiplier", Constants.En)]
    [HelperName("Ширина полосы", Constants.Ru)]
    [BlockDescription(nameof(DynamicZoneRSI) + "." + nameof(BandsShift))]
    [BlockHelperDescription(nameof(DynamicZoneRSI) + "." + nameof(BandsShift), Constants.Ru)]
    [BlockHelperDescription(nameof(DynamicZoneRSI) + "." + nameof(BandsShift), Constants.En)]
    [HandlerParameter(true, "1.3185", Min = "1", Max = "3", Step = "0.1", EditorMin = "1", EditorMax = "3", NumberDecimalDigits = 4, Name = "BandsShift")]
    public double BandsShift { get; set; } = 1.3185;

    [HelperName("EMA period", Constants.En)]
    [HelperName("Период EMA", Constants.Ru)]
    [BlockDescription(nameof(DynamicZoneRSI) + "." + nameof(EmaPeriod))]
    [BlockHelperDescription(nameof(DynamicZoneRSI) + "." + nameof(EmaPeriod), Constants.Ru)]
    [BlockHelperDescription(nameof(DynamicZoneRSI) + "." + nameof(EmaPeriod), Constants.En)]
    [HandlerParameter(true, "5", Min = "1", Max = "25", Step = "1", EditorMin = "1", EditorMax = "25", Name = "EmaPeriod")]
    public int EmaPeriod { get; set; } = 5;

    [HelperName("Output series", Constants.En)]
    [HelperName("Выходной ряд", Constants.Ru)]
    [BlockDescription(nameof(DynamicZoneRSI) + "." + nameof(Output))]
    [BlockHelperDescription(nameof(DynamicZoneRSI) + "." + nameof(Output), Constants.Ru)]
    [BlockHelperDescription(nameof(DynamicZoneRSI) + "." + nameof(Output), Constants.En)]
    [HandlerParameter(true, "0", Min = "0", Max = "4", Step = "1", EditorMin = "0", EditorMax = "4", NotOptimized = true, Name = "Output")]
    public int Output { get; set; } = 0;

    public IList<double> Execute(IList<double> source)
    {
        ArgumentNullException.ThrowIfNull(source);
        if (rsiPeriod is < 5 or > 30) throw new ArgumentOutOfRangeException(nameof(rsiPeriod));
        if (T3period is < 1 or > 8) throw new ArgumentOutOfRangeException(nameof(T3period));
        if (BandsPeriod is < 8 or > 25) throw new ArgumentOutOfRangeException(nameof(BandsPeriod));
        if (EmaPeriod is < 1 or > 25) throw new ArgumentOutOfRangeException(nameof(EmaPeriod));
        if (Output is < 0 or > 4) throw new ArgumentOutOfRangeException(nameof(Output));

        // Use the precision of the two editor fields. Their defaults are
        // deliberately off the optimization grid (0.618 and 1.3185).
        double factor = Math.Round(T3Hot, 3);
        double width = Math.Round(BandsShift, 4);
        if (!double.IsFinite(factor) || factor is < 0.1 or > 1)
            throw new ArgumentOutOfRangeException(nameof(T3Hot));
        if (!double.IsFinite(width) || width is < 1 or > 3)
            throw new ArgumentOutOfRangeException(nameof(BandsShift));

        int count = source.Count;
        if (count == 0) return Array.Empty<double>();
        var rsi = new double[count];
        CalculateRsi(source, rsi, rsiPeriod);
        // The faster Tillson variant uses the effective length (N+1)/2.
        // Keep the half bar for even N. The first valid RSI seeds all stages.
        double[] line = TillsonT3.Calculate(rsi, (T3period + 1) / 2.0, factor);
        if (Output == 0) return line;

        // Reuse the RSI buffer. No state survives between instruments or runs.
        double[] result = rsi;
        double alpha = 2.0 / (EmaPeriod + 1);
        int length = BandsPeriod, age = 0;
        for (int i = 0; i < count; i++)
        {
            double value = line[i];
            if (!double.IsFinite(value))
            {
                result[i] = double.NaN;
                age = 0;
                continue;
            }

            age++;
            if (Output == 4)
            {
                result[i] = age == 1 || EmaPeriod == 1 ? value :
                    result[i - 1] + alpha * (value - result[i - 1]);
                continue;
            }
            if (age < length)
            {
                result[i] = double.NaN;
                continue;
            }

            // Work relative to the newest reading. The naive difference of
            // squared sums can become negative even on a flat price history.
            int first = i - length + 1;
            double offset = 0;
            for (int j = first; j < i; j++) offset += line[j] - value;
            offset /= length;
            double center = value + offset;
            if (Output == 3)
            {
                result[i] = center;
                continue;
            }

            double sum = 0;
            for (int j = first; j <= i; j++)
            {
                double deviation = (line[j] - value) - offset;
                sum += deviation * deviation;
            }
            // Sample standard deviation, including the current observation.
            double distance = width * Math.Sqrt(sum / (length - 1));
            result[i] = Output == 1 ? center + distance : center - distance;
        }
        return result;
    }

    internal static void CalculateRsi(IList<double> source, double[] result, int period)
    {
        // Net and total are proportional to the difference and sum of the
        // gain/loss EMAs. Their common input weight cancels in the ratio.
        double decay = (period - 1.0) / (period + 1.0);
        double previous = 0, net = 0, total = 0, rsi = 50;
        int power = 0;
        bool seed = true;
        for (int i = 0; i < result.Length; i++)
        {
            double price = source[i];
            if (!double.IsFinite(price))
            {
                result[i] = double.NaN;
                seed = true;
                continue;
            }
            if (seed)
            {
                previous = price;
                net = total = 0;
                rsi = 50;
                power = 0;
                seed = false;
            }
            double delta = price - previous;
            net *= decay;
            total *= decay;
            if (power != 0 || !double.IsFinite(delta) ||
                Math.Abs(delta) > 1e150 || (delta != 0 && Math.Abs(delta) < 1e-150) ||
                total is > 0 and < 1e-150)
                delta = Align(price, previous, ref net, ref total, ref power);
            previous = price;
            net += delta;
            total += Math.Abs(delta);
            // Equal averages give 50. On flat bars both EMAs decay at the
            // same rate, so their ratio must not drift or collapse to zero.
            if (delta != 0) rsi = 50 + 50 * Math.Clamp(net / total, -1, 1);
            result[i] = rsi;
        }
    }



    // One binary scale keeps both sums finite for extreme moves and prevents
    // underflow from freezing their decay on long runs of equal values.
    private static double Align(double current, double previous, ref double net, ref double total, ref int power)
    {
        double delta = current - previous;
        int offset = 0;
        if (!double.IsFinite(delta))
        {
            delta = current * 0.5 - previous * 0.5;
            offset = 1;
        }
        if (delta == 0 && total == 0) return 0;
        int next = Math.Max(total == 0 ? int.MinValue : Math.ILogB(total) + power,
                            delta == 0 ? int.MinValue : Math.ILogB(Math.Abs(delta)) + offset);
        if (next is >= -400 and <= 400) next = 0;
        // Beyond this point a new nonzero double dominates either sum.
        next = Math.Max(next, -2400);
        total = Math.ScaleB(total, power - next);
        net = Math.ScaleB(net, power - next);
        power = next;
        return Math.ScaleB(delta, offset - next);
    }
}
