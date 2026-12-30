using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Индикаторы · TT")]
[LocalizedHandlerName("T3 RSI", "RSI со сглаживанием T3")]
[HelperName("T3 RSI", Language = Constants.En)]
[HelperName("RSI со сглаживанием T3", Language = Constants.Ru)]
[BlockDescription(nameof(T3RSI))]
[BlockHelperDescription(nameof(T3RSI), Constants.Ru)]
[BlockHelperDescription(nameof(T3RSI), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.DOUBLE, false, "Source")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class T3RSI : IStreamHandler, IOneSourceHandler, IDoubleReturns
{
    [HelperName("RSI period", Constants.En)]
    [HelperName("Период RSI", Constants.Ru)]
    [BlockDescription(nameof(T3RSI) + "." + nameof(RSI_Period))]
    [BlockHelperDescription(nameof(T3RSI) + "." + nameof(RSI_Period), Constants.Ru)]
    [BlockHelperDescription(nameof(T3RSI) + "." + nameof(RSI_Period), Constants.En)]
    [HandlerParameter(true, "8", Min = "2", Max = "30", Step = "1", EditorMin = "2", EditorMax = "30", Name = "RSI_Period")]
    public int RSI_Period { get; set; } = 8;

    [HelperName("T3 period", Constants.En)]
    [HelperName("Период T3", Constants.Ru)]
    [BlockDescription(nameof(T3RSI) + "." + nameof(T3_Period))]
    [BlockHelperDescription(nameof(T3RSI) + "." + nameof(T3_Period), Constants.Ru)]
    [BlockHelperDescription(nameof(T3RSI) + "." + nameof(T3_Period), Constants.En)]
    [HandlerParameter(true, "3", Min = "0", Max = "20", Step = "1", EditorMin = "0", EditorMax = "20", Name = "T3_Period")]
    public int T3_Period { get; set; } = 3;

    [HelperName("T3 factor", Constants.En)]
    [HelperName("Коэффициент T3", Constants.Ru)]
    [BlockDescription(nameof(T3RSI) + "." + nameof(T3_Hot))]
    [BlockHelperDescription(nameof(T3RSI) + "." + nameof(T3_Hot), Constants.Ru)]
    [BlockHelperDescription(nameof(T3RSI) + "." + nameof(T3_Hot), Constants.En)]
    [HandlerParameter(true, "0.618", Min = "0", Max = "1", Step = "0.1", EditorMin = "0", EditorMax = "1", NumberDecimalDigits = 3, Name = "T3_Hot")]
    public double T3_Hot { get; set; } = 0.618;

    [HelperName("Cutler’s RSI", Constants.En)]
    [HelperName("RSI Каттлера", Constants.Ru)]
    [BlockDescription(nameof(T3RSI) + "." + nameof(CutlersRSI))]
    [BlockHelperDescription(nameof(T3RSI) + "." + nameof(CutlersRSI), Constants.Ru)]
    [BlockHelperDescription(nameof(T3RSI) + "." + nameof(CutlersRSI), Constants.En)]
    [HandlerParameter(true, "false", NotOptimized = true, Name = "CutlersRSI")]
    public bool CutlersRSI { get; set; } = false;

    public IList<double> Execute(IList<double> source)
    {
        ArgumentNullException.ThrowIfNull(source);
        if (RSI_Period is < 2 or > 30) throw new ArgumentOutOfRangeException(nameof(RSI_Period));
        if (T3_Period is < 0 or > 20) throw new ArgumentOutOfRangeException(nameof(T3_Period));
        // Repeated tenths on the control pane can miss an exact decimal
        // by a few machine steps. Keep deliberately finer settings intact.
        double factor = T3_Hot;
        double display = Math.Round(factor, 3);
        if (Math.Abs(factor - display) < 2e-15) factor = display;
        if (!double.IsFinite(factor) || factor is < 0 or > 1)
            throw new ArgumentOutOfRangeException(nameof(T3_Hot));

        if (source.Count == 0) return Array.Empty<double>();
        var values = new double[source.Count];
        if (CutlersRSI) Cutler(source, values, RSI_Period);
        else DynamicZoneRSI.CalculateRsi(source, values, RSI_Period);

        // Both 0 and 1 bypass the faster T3 in the original definition.
        // For even periods the effective length includes half a bar.
        return T3_Period <= 1 ? values :
            TillsonT3.Calculate(values, (T3_Period + 1) / 2.0, factor);
    }

    private static void Cutler(IList<double> source, double[] result, int period)
    {
        int start = 0;
        for (int i = 0; i < result.Length; ++i)
        {
            double price = source[i];
            if (!double.IsFinite(price))
            {
                result[i] = double.NaN;
                start = i + 1;
                continue;
            }

            // The signed changes telescope to the difference of the two
            // endpoints. Recompute the short path so expired moves cannot
            // leave a residue. Scale only when double arithmetic needs it.
            int first = Math.Max(start, i - period);
            double distance = 0;
            for (int j = first; j < i; ++j)
                distance += Math.Abs(source[j + 1] - source[j]);
            if (distance == 0)
            {
                result[i] = 50;
                continue;
            }

            double net = price - source[first];
            if (!double.IsFinite(distance))
            {
                distance = 0;
                for (int j = first; j < i; ++j)
                    distance += Math.Abs(source[j + 1] / 128 - source[j] / 128);
                net = price / 128 - source[first] / 128;
            }
            result[i] = 50 + 50 * Math.Clamp(net / distance, -1, 1);
        }
    }
}
