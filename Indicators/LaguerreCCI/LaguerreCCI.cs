using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Индикаторы · TT")]
[LocalizedHandlerName("Laguerre CCI (LaguerreCCI)", "CCI с фильтром Лагерра (LaguerreCCI)")]
[HelperName("Laguerre CCI (LaguerreCCI)", Language = Constants.En)]
[HelperName("CCI с фильтром Лагерра (LaguerreCCI)", Language = Constants.Ru)]
[BlockDescription(nameof(LaguerreCCI))]
[BlockHelperDescription(nameof(LaguerreCCI), Constants.Ru)]
[BlockHelperDescription(nameof(LaguerreCCI), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.DOUBLE, false, "Source")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class LaguerreCCI : IStreamHandler, IOneSourceHandler, IDoubleReturns
{
    [HelperName("CCI period", Constants.En)]
    [HelperName("Период CCI", Constants.Ru)]
    [BlockDescription(nameof(LaguerreCCI) + "." + nameof(CCIperiod))]
    [BlockHelperDescription(nameof(LaguerreCCI) + "." + nameof(CCIperiod), Constants.Ru)]
    [BlockHelperDescription(nameof(LaguerreCCI) + "." + nameof(CCIperiod), Constants.En)]
    [HandlerParameter(true, "14", Min = "4", Max = "50", Step = "1", EditorMin = "4", EditorMax = "50")]
    public int CCIperiod { get; set; } = 14;

    [HelperName("Gamma", Constants.En)]
    [HelperName("Гамма", Constants.Ru)]
    [BlockDescription(nameof(LaguerreCCI) + "." + nameof(Gamma))]
    [BlockHelperDescription(nameof(LaguerreCCI) + "." + nameof(Gamma), Constants.Ru)]
    [BlockHelperDescription(nameof(LaguerreCCI) + "." + nameof(Gamma), Constants.En)]
    [HandlerParameter(true, "0.5", Min = "0", Max = "1", Step = "0.1", EditorMin = "0", EditorMax = "1")]
    public double Gamma { get; set; } = 0.5;

    [HelperName("Normalization period", Constants.En)]
    [HelperName("Период нормировки", Constants.Ru)]
    [BlockDescription(nameof(LaguerreCCI) + "." + nameof(NormaPeriod))]
    [BlockHelperDescription(nameof(LaguerreCCI) + "." + nameof(NormaPeriod), Constants.Ru)]
    [BlockHelperDescription(nameof(LaguerreCCI) + "." + nameof(NormaPeriod), Constants.En)]
    [HandlerParameter(true, "0", Min = "4", Max = "60", Step = "1", EditorMin = "0", EditorMax = "60")]
    public int NormaPeriod { get; set; } = 0;

    public IList<double> Execute(IList<double> source)
    {
        ArgumentNullException.ThrowIfNull(source);
        int period = CCIperiod, norm = NormaPeriod;
        double gamma = Gamma;
        if (period is < 4 or > 50) throw new ArgumentOutOfRangeException(nameof(CCIperiod));
        if (!double.IsFinite(gamma) || gamma is < 0 or > 1) throw new ArgumentOutOfRangeException(nameof(Gamma));
        if (norm is < 0 or > 60) throw new ArgumentOutOfRangeException(nameof(NormaPeriod));

        var result = new double[source.Count];
        if (result.Length == 0) return result;
        Span<double> window = stackalloc double[period];
        int start = 0;
        double first = 0, previous = 0, d0 = 0, d1 = 0, d2 = 0, d3 = 0;
        for (int i = 0; i < result.Length; ++i)
        {
            double x = source[i];
            if (!double.IsFinite(x))
            {
                result[i] = double.NaN;
                start = i + 1;
                continue;
            }

            window[i % period] = x;
            if (i == start)
            {
                // All four stages start at the first valid price.
                first = previous = x;
                d0 = d1 = d2 = d3 = 0;
                continue;
            }

            // Store x - Lk instead of Lk to retain small movements at large price levels.
            double delta;
            if (gamma == 1)
            {
                delta = x - first;
            }
            else
            {
                double step = x - previous;
                previous = x;
                double a = d0 + step, b = d1 + step, c = d2 + step;
                d0 = gamma * a;
                d1 = a + gamma * (b - d0);
                d2 = b + gamma * (c - d1);
                d3 = c + gamma * (d3 + step - d2);
                delta = ((d0 + d3) + 2 * (d1 + d2)) / 6;
            }

            // When the filter has converged to a flat price, do not amplify
            // an unrepresentable price difference by dividing it by itself.
            if (x - delta == x) continue;

            int n = Math.Min(period, i - start + 1);
            double sum = 0;
            for (int j = i - n + 1; j <= i; ++j)
                sum += Math.Abs((window[j % period] - x) + delta);
            result[i] = sum == 0 ? 0 : (delta / sum) * (n / 0.015);
        }

        // Traverse backwards so the entire trailing window still contains raw CCI.
        if (norm > 0)
        {
            for (int i = result.Length - 1; i >= 0; --i)
            {
                double value = result[i];
                if (value == 0 || !double.IsFinite(value)) continue;
                double extreme = Math.Abs(value);
                int from = Math.Max(0, i - norm + 1);
                for (int j = i - 1; j >= from && double.IsFinite(result[j]); --j)
                    extreme = Math.Max(extreme, value > 0 ? result[j] : -result[j]);
                result[i] = 100 * (value / extreme);
            }
        }
        return result;
    }
}
