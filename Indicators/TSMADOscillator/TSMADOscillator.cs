using System;
using System.Collections.Generic;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;
using TSLabIndicators;

[HandlerCategory("KaufmanIndicators")]
[BlockDescription(nameof(TSMADOscillator))]
[BlockHelperDescription(nameof(TSMADOscillator), Constants.Ru)]
[BlockHelperDescription(nameof(TSMADOscillator), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(4)]
[Input(0, TemplateTypes.DOUBLE, false, "Open")]
[Input(1, TemplateTypes.DOUBLE, false, "High")]
[Input(2, TemplateTypes.DOUBLE, false, "Low")]
[Input(3, TemplateTypes.DOUBLE, false, "Close")]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class TSMADOscillator : IHandler, IStreamHandler
{
    [BlockDescription(nameof(TSMADOscillator) + "." + nameof(Combine))]
    [BlockHelperDescription(nameof(TSMADOscillator) + "." + nameof(Combine), Constants.Ru)]
    [BlockHelperDescription(nameof(TSMADOscillator) + "." + nameof(Combine), Constants.En)]
    [HandlerParameter(true, "1", Min = "0", Max = "1", Step = "1")]
    public int Combine { get; set; } = 1;

    public IList<double> Execute(IList<double> open, IList<double> high, IList<double> low, IList<double> close)
    {
        if (open == null || high == null || low == null || close == null)
            return Array.Empty<double>();

        var count = Math.Min(Math.Min(open.Count, high.Count), Math.Min(low.Count, close.Count));
        if (count <= 0)
            return Array.Empty<double>();

        var result = new double[count];
        var usePriorClose = Combine != 0;

        for (var i = 0; i < count; i++)
        {
            var effectiveHigh = high[i];
            var effectiveLow = low[i];

            // Interpret combine=1 as Kaufman's variant that extends the
            // current bar range by the previous close when gaps are present.
            if (usePriorClose && i > 0)
            {
                var previousClose = close[i - 1];
                if (previousClose > effectiveHigh)
                    effectiveHigh = previousClose;
                if (previousClose < effectiveLow)
                    effectiveLow = previousClose;
            }

            var range = effectiveHigh - effectiveLow;
            if (range <= 0d)
            {
                result[i] = 0.5d;
                continue;
            }

            var buyingPower = effectiveHigh - open[i];
            var sellingPower = close[i] - effectiveLow;
            result[i] = (buyingPower + sellingPower) / (2d * range);
        }

        return result;
    }
}
