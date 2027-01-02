using TSLab.DataSource;
using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Кластерный анализ · TT")]
[LocalizedHandlerName("Price of the Extreme Delta Cluster per Bar", "Цена кластера с экстремальной дельтой на баре")]
[HelperName("Price of the Extreme Delta Cluster per Bar", Language = Constants.En)]
[HelperName("Цена кластера с экстремальной дельтой на баре", Language = Constants.Ru)]
[BlockDescription(nameof(MaxBarQuantDeltaPriceHnd))]
[BlockHelperDescription(nameof(MaxBarQuantDeltaPriceHnd), Constants.Ru)]
[BlockHelperDescription(nameof(MaxBarQuantDeltaPriceHnd), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(2)]
[Input(0, TemplateTypes.SECURITY, false, "Source")]
[Input(1, TemplateTypes.DOUBLE, false, "Width")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class MaxBarQuantDeltaPriceHnd : IStreamHandler, IContextUses, IDoubleReturns
{
    public IContext Context { private get; set; } = null!;

    [HelperName("Direction", Constants.En)]
    [HelperName("Направление", Constants.Ru)]
    [BlockDescription(nameof(MaxBarQuantDeltaPriceHnd) + "." + nameof(Direction))]
    [BlockHelperDescription(nameof(MaxBarQuantDeltaPriceHnd) + "." + nameof(Direction), Constants.Ru)]
    [BlockHelperDescription(nameof(MaxBarQuantDeltaPriceHnd) + "." + nameof(Direction), Constants.En)]
    [HandlerParameter(true, "Unknown", NotOptimized = true)]
    public TradeDirection Direction { get; set; } = TradeDirection.Unknown;

    public IList<double> Execute(ISecurity source, IList<double> widths)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(widths);
        ArgumentNullException.ThrowIfNull(Context);
        var side = Direction;
        if (side is not (TradeDirection.Unknown or TradeDirection.Buy or TradeDirection.Sell))
            throw new ArgumentOutOfRangeException(nameof(Direction));

        // Use the writer's width normalization and reject a table for different bars.
        var rows = ClasteredBarsHnd.Read(Context, source, widths.Count == 0 ? 1 : widths[0]);
        var bars = source.Bars;
        if (rows == null || rows.Count != bars.Count)
            throw new InvalidOperationException("Calculate cluster volumes for this instrument and width first.");

        var result = new double[rows.Count];
        for (int i = 0; i < result.Length; i++)
        {
            var row = rows[i];
            if (row.Date != bars[i].Date)
                throw new InvalidOperationException("Cluster timestamps do not match the input bars.");

            decimal best = 0, price = 0;
            foreach (var (level, volume) in row.Levels)
            {
                decimal delta = volume.Buy - volume.Sell;
                if (delta == 0 || (side == TradeDirection.Buy && delta < 0)
                    || (side == TradeDirection.Sell && delta > 0))
                    continue;

                // As in the accumulated delta block, positive wins an exact tie in
                // magnitude. For equal signed deltas use the lower cluster boundary.
                int order = Math.Abs(delta).CompareTo(Math.Abs(best));
                if (order > 0 || (order == 0 && (delta > best || (delta == best && level < price))))
                {
                    best = delta;
                    price = level;
                }
            }
            result[i] = best == 0 ? double.NaN : (double)price;
        }
        return result;
    }
}
