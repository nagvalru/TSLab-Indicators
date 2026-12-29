using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Индикаторы · TT")]
[LocalizedHandlerName("Laguerre Filter (LaguerreFilter)", "Фильтр Лагерра (LaguerreFilter)")]
[HelperName("Laguerre Filter (LaguerreFilter)", Language = Constants.En)]
[HelperName("Фильтр Лагерра (LaguerreFilter)", Language = Constants.Ru)]
[BlockDescription(nameof(LaguerreFilter))]
[BlockHelperDescription(nameof(LaguerreFilter), Constants.Ru)]
[BlockHelperDescription(nameof(LaguerreFilter), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.DOUBLE, false, "Source")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class LaguerreFilter : IStreamHandler, IOneSourceHandler, IDoubleReturns
{
    [HelperName("Gamma", Constants.En)]
    [HelperName("Гамма", Constants.Ru)]
    [BlockDescription(nameof(LaguerreFilter) + "." + nameof(Gamma))]
    [BlockHelperDescription(nameof(LaguerreFilter) + "." + nameof(Gamma), Constants.Ru)]
    [BlockHelperDescription(nameof(LaguerreFilter) + "." + nameof(Gamma), Constants.En)]
    [HandlerParameter(true, "0.7", Min = "0", Max = "1", Step = "0.1", EditorMin = "0", EditorMax = "1")]
    public double Gamma { get; set; } = 0.7;

    public IList<double> Execute(IList<double> source)
    {
        ArgumentNullException.ThrowIfNull(source);
        double gamma = Gamma;
        // The control panel accumulates roundoff when stepping by 0.1 or 0.05.
        // Restore only nearby grid points before checking the endpoints.
        double tick = Math.Round(gamma * 20) / 20;
        if (Math.Abs(gamma - tick) <= 4 * (Math.BitIncrement(1d) - 1d)) gamma = tick;
        if (!double.IsFinite(gamma) || gamma is < 0 or > 1)
            throw new ArgumentOutOfRangeException(nameof(Gamma));

        var result = new double[source.Count];
        double previous = double.NaN, d0 = 0, d1 = 0, d2 = 0, d3 = 0;
        for (int i = 0; i < result.Length; ++i)
        {
            double x = source[i];
            if (!double.IsFinite(x))
            {
                result[i] = previous = double.NaN;
                continue;
            }
            if (double.IsNaN(previous))
            {
                // All four stages start at the first price of the segment.
                result[i] = previous = x;
                d0 = d1 = d2 = d3 = 0;
                continue;
            }
            if (gamma == 1)
            {
                result[i] = previous;
                continue;
            }

            // As in LaguerreCCI, store x - Lk so a flat input stays exact.
            double step = x - previous;
            previous = x;
            double a = d0 + step, b = d1 + step, c = d2 + step;
            d0 = gamma * a;
            d1 = a + gamma * (b - d0);
            d2 = b + gamma * (c - d1);
            d3 = c + gamma * (d3 + step - d2);
            result[i] = x - ((d0 + d3) + 2 * (d1 + d2)) / 6;
        }
        return result;
    }
}
