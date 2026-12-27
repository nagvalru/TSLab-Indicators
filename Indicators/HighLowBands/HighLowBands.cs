using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Индикаторы · TT")]
[LocalizedHandlerName("High-Low Bands (BBand HL)", "Канал по размаху свечей (BBand HL)")]
[HelperName("High-Low Bands (BBand HL)", Language = Constants.En)]
[HelperName("Канал по размаху свечей (BBand HL)", Language = Constants.Ru)]
[BlockDescription(nameof(HighLowBands))]
[BlockHelperDescription(nameof(HighLowBands), Constants.Ru)]
[BlockHelperDescription(nameof(HighLowBands), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(3)]
[Input(0, TemplateTypes.DOUBLE, false, "High")]
[Input(1, TemplateTypes.DOUBLE, false, "Low")]
[Input(2, TemplateTypes.DOUBLE, false, "Close")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class HighLowBands : IStreamHandler
{
    [HelperName("Line", Constants.En)]
    [HelperName("Линия", Constants.Ru)]
    [BlockDescription(nameof(HighLowBands) + "." + nameof(BandMode))]
    [BlockHelperDescription(nameof(HighLowBands) + "." + nameof(BandMode), Constants.Ru)]
    [BlockHelperDescription(nameof(HighLowBands) + "." + nameof(BandMode), Constants.En)]
    [HandlerParameter(true, "1", Min = "0", Max = "2", Step = "1", NotOptimized = true)]
    public int BandMode { get; set; } = 1;

    [HelperName("Price period", Constants.En)]
    [HelperName("Период цены", Constants.Ru)]
    [BlockDescription(nameof(HighLowBands) + "." + nameof(BaseMaPeriod))]
    [BlockHelperDescription(nameof(HighLowBands) + "." + nameof(BaseMaPeriod), Constants.Ru)]
    [BlockHelperDescription(nameof(HighLowBands) + "." + nameof(BaseMaPeriod), Constants.En)]
    [HandlerParameter(true, "10", Min = "10", Max = "20", Step = "1")]
    public int BaseMaPeriod { get; set; } = 10;

    [HelperName("Range period", Constants.En)]
    [HelperName("Период размаха", Constants.Ru)]
    [BlockDescription(nameof(HighLowBands) + "." + nameof(HLvoltyMAperiod))]
    [BlockHelperDescription(nameof(HighLowBands) + "." + nameof(HLvoltyMAperiod), Constants.Ru)]
    [BlockHelperDescription(nameof(HighLowBands) + "." + nameof(HLvoltyMAperiod), Constants.En)]
    [HandlerParameter(true, "30", Min = "10", Max = "40", Step = "1")]
    public int HLvoltyMAperiod { get; set; } = 30;

    [HelperName("Width factor", Constants.En)]
    [HelperName("Множитель ширины", Constants.Ru)]
    [BlockDescription(nameof(HighLowBands) + "." + nameof(Factor))]
    [BlockHelperDescription(nameof(HighLowBands) + "." + nameof(Factor), Constants.Ru)]
    [BlockHelperDescription(nameof(HighLowBands) + "." + nameof(Factor), Constants.En)]
    [HandlerParameter(true, "0.002", Min = "0.001", Max = "0.01", Step = "0.001")]
    public double Factor { get; set; } = 0.002;

    [HelperName("Average type", Constants.En)]
    [HelperName("Метод усреднения", Constants.Ru)]
    [BlockDescription(nameof(HighLowBands) + "." + nameof(MaMode))]
    [BlockHelperDescription(nameof(HighLowBands) + "." + nameof(MaMode), Constants.Ru)]
    [BlockHelperDescription(nameof(HighLowBands) + "." + nameof(MaMode), Constants.En)]
    [HandlerParameter(true, "1", Min = "0", Max = "1", Step = "1")]
    public int MaMode { get; set; } = 1;

    public IList<double> Execute(IList<double> high, IList<double> low, IList<double> close)
    {
        if (high is null || low is null || close is null || close.Count == 0)
            return Array.Empty<double>();

        int n = close.Count, p = BaseMaPeriod, q = HLvoltyMAperiod;
        var result = new double[n];
        if (high.Count != n || low.Count != n || p <= 0 || q <= 0 ||
            MaMode is not (0 or 1) || BandMode is < 0 or > 2 ||
            !double.IsFinite(Factor) || Factor < 0)
        {
            Array.Fill(result, double.NaN);
            return result;
        }

        // Both the price and the H-L range use the selected averaging method.
        int capacity = Math.Min(q, n);
        Span<double> window = capacity <= 256 ? stackalloc double[capacity] : new double[capacity];
        int size = MaMode == 0 ? Math.Min(Math.Max(p, q), n) : 0;
        Span<double> closes = size <= 256 ? stackalloc double[size] : new double[size];
        Span<double> ranges = size <= 256 ? stackalloc double[size] : new double[size];
        double price = 0, range = 0;
        double alpha = 2.0 / (p + 1.0), beta = 2.0 / (q + 1.0);
        int valid = 0, next = 0;
        for (int i = 0; i < n; ++i)
        {
            double c = close[i], r = high[i] - low[i];
            if (!double.IsFinite(c) || !double.IsFinite(r))
            {
                result[i] = double.NaN;
                valid = next = 0;
                continue;
            }

            ++valid;
            int length = Math.Min(valid, q);
            if (MaMode == 1)
            {
                price = valid == 1 ? c : price + alpha * (c - price);
                range = valid == 1 ? r : range + beta * (r - range);
            }
            else
            {
                // Buffer each input once. Summing newest first avoids long-term drift.
                int head = (valid - 1) % size;
                closes[head] = c;
                ranges[head] = r;
                price = Average(closes, head, Math.Min(valid, p));
                range = Average(ranges, head, length);
            }

            if (BandMode == 0)
            {
                result[i] = price;
                continue;
            }

            window[next] = range;
            if (++next == capacity) next = 0;
            // BBand HL uses the current average CLOSE as the reference for
            // every smoothed range in the window. It does not center on mean H-L.
            double squares = 0;
            for (int j = 0; j < length; ++j)
            {
                double d = price - window[j];
                squares += d * d;
            }
            double offset = Factor * Math.Sqrt(squares / length);
            result[i] = BandMode == 1 ? price + offset : price - offset;
        }
        return result;
    }

    private static double Average(ReadOnlySpan<double> data, int index, int count)
    {
        double sum = 0;
        for (int i = 0; i < count; ++i)
        {
            sum += data[index];
            if (--index < 0) index = data.Length - 1;
        }
        return sum / count;
    }
}
