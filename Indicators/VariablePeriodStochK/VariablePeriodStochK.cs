using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Индикаторы · TT")]
[LocalizedHandlerName("Variable-Period Stochastic %K", "Стохастик %K с переменным периодом")]
[HelperName("Variable-Period Stochastic %K", Language = Constants.En)]
[HelperName("Стохастик %K с переменным периодом", Language = Constants.Ru)]
[BlockDescription(nameof(VariablePeriodStochK))]
[BlockHelperDescription(nameof(VariablePeriodStochK), Constants.Ru)]
[BlockHelperDescription(nameof(VariablePeriodStochK), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(2)]
[Input(0, TemplateTypes.SECURITY, false, "Source")]
[Input(1, TemplateTypes.DOUBLE, false, "Period")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class VariablePeriodStochK : IStreamHandler, ITwoSourcesHandler, IDoubleReturns, IValuesHandlerWithNumber
{
    public IList<double> Execute(ISecurity source, IList<double> period)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(period);
        var bars = source.Bars;
        int count = bars.Count;
        if (count != period.Count || source.ClosePrices.Count != count)
            throw new ArgumentException("The instrument and the period series must have the same number of bars.", nameof(period));
        if (count == 0) return Array.Empty<double>();

        // An older extreme can become relevant again when the period increases.
        // Store the low and high of each segment once, regardless of the period series.
        var tree = new Range[checked(2 * count)];
        for (int i = 0; i < count; i++)
        {
            var bar = bars[i];
            tree[count + i] = new Range(bar.Low, bar.High);
        }
        for (int i = count - 1; i > 0; i--)
            tree[i] = Merge(tree[2 * i], tree[2 * i + 1]);

        var output = new double[count];
        for (int i = 0; i < count; i++)
        {
            int left = count + Start(i, period[i]);
            int right = count + i;
            // Start with the current candle, then add [start, i), never later bars.
            var range = tree[right];
            while (left < right)
            {
                if ((left & 1) != 0) range = Merge(range, tree[left++]);
                if ((right & 1) != 0) range = Merge(range, tree[--right]);
                left >>= 1;
                right >>= 1;
            }
            output[i] = Position(bars[i].Close, range);
        }
        return output;
    }

    // Reading the requested slice directly also handles corrections and out-of-order calls.
    public double Execute(ISecurity source, double period, int barNum)
    {
        ArgumentNullException.ThrowIfNull(source);
        var bars = source.Bars;
        if ((uint)barNum >= (uint)bars.Count) throw new ArgumentOutOfRangeException(nameof(barNum));
        int start = Start(barNum, period);
        var current = bars[barNum];
        var range = new Range(current.Low, current.High);
        for (int i = start; i < barNum; i++)
        {
            var bar = bars[i];
            range = Merge(range, new Range(bar.Low, bar.High));
        }
        return Position(current.Close, range);
    }

    private readonly record struct Range(double Low, double High);

    private static Range Merge(Range a, Range b) =>
        new(Math.Min(a.Low, b.Low), Math.Max(a.High, b.High));

    private static int Start(int index, double period) =>
        Math.Max(0, index + 1 - Math.Max(1, Convert.ToInt32(period)));

    private static double Position(double close, Range range) =>
        range.High == range.Low ? 0 : 100 * (close - range.Low) / (range.High - range.Low);
}
