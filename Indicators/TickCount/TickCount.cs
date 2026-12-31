using TSLab.DataSource;
using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Объёмный анализ · TT")]
[LocalizedHandlerName("Trade Count by Direction", "Число сделок по направлению")]
[HelperName("Trade Count by Direction", Language = Constants.En)]
[HelperName("Число сделок по направлению", Language = Constants.Ru)]
[BlockDescription(nameof(TickCount))]
[BlockHelperDescription(nameof(TickCount), Constants.Ru)]
[BlockHelperDescription(nameof(TickCount), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.SECURITY, false, "Source")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class TickCount : IBar2DoubleHandler
{
    [HelperName("Direction", Constants.En)]
    [HelperName("Direction", Constants.Ru)]
    [BlockDescription(nameof(TickCount) + "." + nameof(Direction))]
    [BlockHelperDescription(nameof(TickCount) + "." + nameof(Direction), Constants.Ru)]
    [BlockHelperDescription(nameof(TickCount) + "." + nameof(Direction), Constants.En)]
    [HandlerParameter(true, "Unknown", NotOptimized = true)]
    public TradeDirection Direction { get; set; } = TradeDirection.Unknown;

    public IList<double> Execute(ISecurity source)
    {
        ArgumentNullException.ThrowIfNull(source);
        var result = new double[source.Bars.Count];
        for (int i = 0; i < result.Length; i++)
        {
            var trades = source.GetTrades(i);
            // Unknown matches only trades with no reported direction.
            int count = 0;
            for (int j = 0; j < trades.Count; j++)
                if (trades[j].Direction == Direction) count++;

            result[i] = count;
        }
        return result;
    }
}
