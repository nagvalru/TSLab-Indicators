using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Индикаторы · TT")]
[LocalizedHandlerName("Daily VWAP Using Closing Prices", "Дневной VWAP по ценам закрытия")]
[HelperName("Daily VWAP Using Closing Prices", Language = Constants.En)]
[HelperName("Дневной VWAP по ценам закрытия", Language = Constants.Ru)]
[BlockDescription(nameof(DailyCloseVWAP))]
[BlockHelperDescription(nameof(DailyCloseVWAP), Constants.Ru)]
[BlockHelperDescription(nameof(DailyCloseVWAP), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.SECURITY, false, "Source")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class DailyCloseVWAP : IStreamHandler
{
    public IList<double> Execute(ISecurity source)
    {
        ArgumentNullException.ThrowIfNull(source);
        var bars = source.Bars;
        if (bars.Count == 0) return Array.Empty<double>();

        var close = source.ClosePrices;
        var result = new double[bars.Count];
        double valueSum = 0, volumeSum = 0;
        DateTime previousDay = default;
        for (int i = 0; i < result.Length; i++)
        {
            var bar = bars[i];
            DateTime day = bar.Date.Date;
            double volume = bar.Volume;
            double value = close[i] * volume;
            // Start with the first available bar, even on a partial day.
            // Compare calendar dates in the source's own time scale.
            if (i == 0 || day > previousDay)
            {
                valueSum = value;
                volumeSum = volume;
            }
            else
            {
                valueSum += value;
                volumeSum += volume;
            }

            // Preserve 0/0 (NaN) before the day's first nonzero volume.
            result[i] = valueSum / volumeSum;
            previousDay = day;
        }
        return result;
    }
}
