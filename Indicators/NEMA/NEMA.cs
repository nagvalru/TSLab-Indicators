using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Индикаторы · TT")]
[LocalizedHandlerName("N-Tuple Exponential Moving Average (NEMA)", "Многократная экспоненциальная средняя (NEMA)")]
[HelperName("N-Tuple Exponential Moving Average (NEMA)", Language = Constants.En)]
[HelperName("Многократная экспоненциальная средняя (NEMA)", Language = Constants.Ru)]
[BlockDescription(nameof(NEMA))]
[BlockHelperDescription(nameof(NEMA), Constants.Ru)]
[BlockHelperDescription(nameof(NEMA), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.DOUBLE, false, "Source")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class NEMA : IHandler, IStreamHandler
{
    [HelperName("Period", Constants.En)]
    [HelperName("Период", Constants.Ru)]
    [BlockDescription(nameof(NEMA) + "." + nameof(NemaPeriod))]
    [BlockHelperDescription(nameof(NEMA) + "." + nameof(NemaPeriod), Constants.Ru)]
    [BlockHelperDescription(nameof(NEMA) + "." + nameof(NemaPeriod), Constants.En)]
    [HandlerParameter(true, "10", Min = "1", Max = "50", Step = "1", EditorMin = "1", EditorMax = "50", Name = "NemaPeriod", NotOptimized = false)]
    public int NemaPeriod { get; set; } = 10;

    [HelperName("Depth", Constants.En)]
    [HelperName("Глубина", Constants.Ru)]
    [BlockDescription(nameof(NEMA) + "." + nameof(NemaDepth))]
    [BlockHelperDescription(nameof(NEMA) + "." + nameof(NemaDepth), Constants.Ru)]
    [BlockHelperDescription(nameof(NEMA) + "." + nameof(NemaDepth), Constants.En)]
    [HandlerParameter(true, "10", Min = "1", Max = "50", Step = "1", EditorMin = "1", EditorMax = "50", Name = "NemaDepth", NotOptimized = false)]
    public int NemaDepth { get; set; } = 10;

    public IList<double> Execute(IList<double> source)
    {
        ArgumentNullException.ThrowIfNull(source);
        if (source.Count == 0) return Array.Empty<double>();
        int depth = Math.Clamp(NemaDepth, 1, 50);
        int period = Math.Clamp(NemaPeriod, 1, 50);
        double alpha = 2.0 / (period + 1);
        Span<double> estimates = stackalloc double[depth];
        var output = new double[source.Count];
        bool started = false, scaled = false;
        for (int i = 0; i < output.Length; i++)
        {
            double price = source[i];
            if (!double.IsFinite(price))
            {
                started = false;
                output[i] = double.NaN;
                continue;
            }
            if (period == 1)
            {
                output[i] = price;
                continue;
            }

            // Start the EMA once, at the first sample of each valid segment.
            // At that point all residuals are zero.
            if (!started)
            {
                estimates.Clear();
                estimates[0] = output[i] = price;
                started = true;
                scaled = false;
                continue;
            }

            // A residual can be larger than either input, e.g. after a jump
            // between opposite extremes. Reserve one binary digit per stage.
            const double scale = 1.0 / (1L << 53);
            if (!scaled && (Math.Abs(price) > double.MaxValue * scale ||
                Math.Abs(estimates[0]) > double.MaxValue * scale))
            {
                for (int j = 0; j < depth; j++) estimates[j] *= scale;
                scaled = true;
            }

            // Let E denote EMA. The binomial sum is I - (I - E)^depth.
            // Smooth the successive residuals to avoid cancellation between
            // huge alternating terms when the depth approaches 50.
            double value = scaled ? price * scale : price;
            double residual = value;
            for (int j = 0; j < depth; j++)
            {
                estimates[j] += alpha * (residual - estimates[j]);
                residual -= estimates[j];
            }
            double result = depth == 1 ? estimates[0] : value - residual;
            output[i] = scaled ? result / scale : result;
        }
        return output;
    }
}
