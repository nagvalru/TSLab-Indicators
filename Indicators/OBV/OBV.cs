using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Индикаторы · TT")]
[LocalizedHandlerName("On-Balance Volume (OBV)", "Балансовый объём (OBV)")]
[HelperName("On-Balance Volume (OBV)", Language = Constants.En)]
[HelperName("Балансовый объём (OBV)", Language = Constants.Ru)]
[BlockDescription(nameof(OBV))]
[BlockHelperDescription(nameof(OBV), Constants.Ru)]
[BlockHelperDescription(nameof(OBV), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.SECURITY, false, "Source")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class OBV : IBar2DoubleHandler, IStreamHandler
{
    public IList<double> Execute(ISecurity source)
    {
        ArgumentNullException.ThrowIfNull(source);
        var closes = source.ClosePrices;
        if (closes.Count == 0) return Array.Empty<double>();
        var volumes = source.Volumes;
        var result = new double[closes.Count];
        double sum = 0, correction = 0, previous = double.NaN;

        for (int i = 0; i < result.Length; ++i)
        {
            double close = closes[i], volume = volumes[i];
            if (!double.IsFinite(close) || !double.IsFinite(volume))
            {
                result[i] = previous = double.NaN;
                continue;
            }

            // Start each continuous segment with the first bar's volume.
            if (double.IsNaN(previous))
            {
                sum = volume;
                correction = 0;
            }
            else if (close != previous)
            {
                // Neumaier summation keeps small trades when large volumes cancel.
                double change = close > previous ? volume : -volume;
                double next = sum + change;
                correction += Math.Abs(sum) >= Math.Abs(change)
                    ? (sum - next) + change
                    : (change - next) + sum;
                sum = next;
            }

            previous = close;
            result[i] = sum + correction;
        }
        return result;
    }
}
