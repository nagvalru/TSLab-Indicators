using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Индикаторы · TT")]
[LocalizedHandlerName("STARC Bands", "Полосы STARC")]
[HelperName("STARC Bands", Language = Constants.En)]
[HelperName("Полосы STARC", Language = Constants.Ru)]
[BlockDescription(nameof(StarcBands))]
[BlockHelperDescription(nameof(StarcBands), Constants.Ru)]
[BlockHelperDescription(nameof(StarcBands), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.SECURITY, false, "Source")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class StarcBands : IStreamHandler
{
    [HelperName("ATR period", Constants.En)]
    [HelperName("Период ATR", Constants.Ru)]
    [BlockDescription(nameof(StarcBands) + "." + nameof(ATRperiod))]
    [BlockHelperDescription(nameof(StarcBands) + "." + nameof(ATRperiod), Constants.Ru)]
    [BlockHelperDescription(nameof(StarcBands) + "." + nameof(ATRperiod), Constants.En)]
    [HandlerParameter(true, "15", Min = "5", Max = "20", Step = "1")]
    public int ATRperiod { get; set; } = 15;

    [HelperName("Line", Constants.En)]
    [HelperName("Линия", Constants.Ru)]
    [BlockDescription(nameof(StarcBands) + "." + nameof(BandMode))]
    [BlockHelperDescription(nameof(StarcBands) + "." + nameof(BandMode), Constants.Ru)]
    [BlockHelperDescription(nameof(StarcBands) + "." + nameof(BandMode), Constants.En)]
    [HandlerParameter(true, "1", Min = "0", Max = "2", Step = "1", NotOptimized = true)]
    public int BandMode { get; set; } = 1;

    [HelperName("EMA period", Constants.En)]
    [HelperName("Период EMA", Constants.Ru)]
    [BlockDescription(nameof(StarcBands) + "." + nameof(BandsPeriod))]
    [BlockHelperDescription(nameof(StarcBands) + "." + nameof(BandsPeriod), Constants.Ru)]
    [BlockHelperDescription(nameof(StarcBands) + "." + nameof(BandsPeriod), Constants.En)]
    [HandlerParameter(true, "10", Min = "5", Max = "20", Step = "1")]
    public int BandsPeriod { get; set; } = 10;

    [HelperName("ATR multiplier", Constants.En)]
    [HelperName("Множитель ATR", Constants.Ru)]
    [BlockDescription(nameof(StarcBands) + "." + nameof(Multiplier))]
    [BlockHelperDescription(nameof(StarcBands) + "." + nameof(Multiplier), Constants.Ru)]
    [BlockHelperDescription(nameof(StarcBands) + "." + nameof(Multiplier), Constants.En)]
    [HandlerParameter(true, "2", Min = "1", Max = "2", Step = "0.1")]
    public double Multiplier { get; set; } = 2;

    public IList<double> Execute(ISecurity source)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentOutOfRangeException.ThrowIfLessThan(ATRperiod, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(BandsPeriod, 1);
        ArgumentOutOfRangeException.ThrowIfNegative(BandMode);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(BandMode, 2);
        if (!double.IsFinite(Multiplier) || Multiplier < 0)
            throw new ArgumentOutOfRangeException(nameof(Multiplier));

        var bars = source.Bars;
        var result = new double[bars.Count];
        double alpha = 2.0 / (BandsPeriod + 1.0);
        double factor = BandMode == 1 ? Multiplier : -Multiplier;
        double ema = 0, atr = 0, previous = double.NaN;
        int ranges = 0;

        for (int i = 0; i < result.Length; i++)
        {
            var bar = bars[i];
            double close = bar.Close;
            if (!double.IsFinite(close))
            {
                result[i] = previous = double.NaN;
                ranges = 0;
                continue;
            }

            // This STARC variant uses an EMA of closes, seeded with the first close.
            bool first = !double.IsFinite(previous);
            ema = first ? close : ema + alpha * (close - ema);
            result[i] = ema;
            if (BandMode != 0 && factor != 0)
            {
                double high = bar.High, low = bar.Low;
                double tr = first ? high - low : Math.Max(high, previous) - Math.Min(low, previous);
                if (!double.IsFinite(tr) || high < low)
                {
                    result[i] = double.NaN;
                    ranges = 0;
                }
                else
                {
                    // TSLab's legacy ATR averages the first n + 1 true ranges.
                    // Wilder's update starts on the next bar, with weight 1/n.
                    int weight = ranges <= ATRperiod ? ranges + 1 : ATRperiod;
                    atr = ranges == 0 ? tr : (atr * (weight - 1) + tr) / weight;
                    ranges++;
                    result[i] = ema + factor * atr;
                }
            }
            previous = close;
        }
        return result;
    }
}
