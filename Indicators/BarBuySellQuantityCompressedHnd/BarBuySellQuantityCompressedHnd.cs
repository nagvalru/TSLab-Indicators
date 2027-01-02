using TSLab.DataSource;
using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Объёмный анализ · TT")]
[LocalizedHandlerName("Trade Volume per Compressed Bar", "Объём сделок за сжатый бар")]
[HelperName("Trade Volume per Compressed Bar", Language = Constants.En)]
[HelperName("Объём сделок за сжатый бар", Language = Constants.Ru)]
[BlockDescription(nameof(BarBuySellQuantityCompressedHnd))]
[BlockHelperDescription(nameof(BarBuySellQuantityCompressedHnd), Constants.Ru)]
[BlockHelperDescription(nameof(BarBuySellQuantityCompressedHnd), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(2)]
[Input(0, TemplateTypes.SECURITY, false, "Source")]
[Input(1, TemplateTypes.SECURITY, false, "Compressed")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class BarBuySellQuantityCompressedHnd : IStreamHandler, IContextUses, IDoubleReturns
{
    public IContext Context { private get; set; } = null!;

    [HelperName("Direction", Constants.En)]
    [HelperName("Направление", Constants.Ru)]
    [BlockDescription(nameof(BarBuySellQuantityCompressedHnd) + "." + nameof(Direction))]
    [BlockHelperDescription(nameof(BarBuySellQuantityCompressedHnd) + "." + nameof(Direction), Constants.Ru)]
    [BlockHelperDescription(nameof(BarBuySellQuantityCompressedHnd) + "." + nameof(Direction), Constants.En)]
    [HandlerParameter(true, "Unknown", NotOptimized = true)]
    public TradeDirection Direction { get; set; } = TradeDirection.Unknown;

    public IList<double> Execute(ISecurity source, ISecurity compressed)
    {
        // Share the directional aggregation and input validation with the running
        // volume block. Its last sample in each group is the group's total in lots.
        var running = new BarBuySellQuantityCompressedCumSumHnd
        {
            Context = Context,
            Direction = Direction
        }.Execute(source, compressed);
        if (running.Count == 0) return Array.Empty<double>();

        var result = new double[running.Count];
        var bars = source.Bars;
        var small = source.IntervalInstance;
        var large = compressed.IntervalInstance;
        bool timed = IsTime(source.IntervalBase) && IsTime(compressed.IntervalBase);
        double previous = double.NaN;
        foreach (var group in compressed.Bars)
        {
            int first = group.OriginalFirstIndex, last = group.OriginalLastIndex;
            Array.Fill(result, previous, first, last - first + 1);

            // The aggregate is known on the closing source bar. If that bar is
            // missing, only the arrival of the next group proves completion.
            // Never go back and write a total onto an earlier source bar.
            previous = running[last];
            if (timed && small.AddShift(bars[last].Date) >= large.AddShift(group.Date))
                result[last] = previous;
        }
        return result;
    }

    private static bool IsTime(DataIntervals unit) => unit is DataIntervals.SECONDS
        or DataIntervals.MINUTE or DataIntervals.DAYS or DataIntervals.WEEKS or DataIntervals.MONTHS;
}
