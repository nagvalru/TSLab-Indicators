using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Торговая математика · TT")]
[LocalizedHandlerName("Current Update Time", "Время обновления по текущему снимку FinInfo")]
[HelperName("Current Update Time", Language = Constants.En)]
[HelperName("Время обновления по текущему снимку FinInfo", Language = Constants.Ru)]
[BlockDescription(nameof(FinInfoRtLastUpdate))]
[BlockHelperDescription(nameof(FinInfoRtLastUpdate), Constants.Ru)]
[BlockHelperDescription(nameof(FinInfoRtLastUpdate), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.SECURITY, false, "Instrument")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class FinInfoRtLastUpdate : IBar2DoubleHandler
{
    public IList<double> Execute(ISecurity source)
    {
        ArgumentNullException.ThrowIfNull(source);
        var values = new double[source.Bars.Count];
        if (values.Length == 0)
            return values;

        if (source.FinInfo?.LastUpdate is DateTime time)
            Array.Fill(values, Milliseconds(time.Ticks));

        return values;
    }

    private static double Milliseconds(long ticks)
    {
        const long scale = TimeSpan.TicksPerMillisecond;
        if (ticks <= (1L << 53))
            return ticks / (double)scale;

        // A modern timestamp loses ticks when converted directly to double.
        // Its whole milliseconds fit exactly. Only the sub-millisecond part needs division.
        long whole = Math.DivRem(ticks, scale, out long remainder);
        return whole + remainder / (double)scale;
    }
}
