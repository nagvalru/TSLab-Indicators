using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Индикаторы · TT")]
[LocalizedHandlerName("Open Relative to LWMA", "Цена открытия относительно LWMA")]
[HelperName("Open Relative to LWMA", Language = Constants.En)]
[HelperName("Цена открытия относительно LWMA", Language = Constants.Ru)]
[BlockDescription(nameof(OpenToLwma))]
[BlockHelperDescription(nameof(OpenToLwma), Constants.Ru)]
[BlockHelperDescription(nameof(OpenToLwma), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.SECURITY, false, "Source")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class OpenToLwma : IBar2DoubleHandler, IStreamHandler
{
    [HelperName("LWMA period", Constants.En)]
    [HelperName("Период LWMA", Constants.Ru)]
    [BlockDescription(nameof(OpenToLwma) + "." + nameof(LWMAperiod))]
    [BlockHelperDescription(nameof(OpenToLwma) + "." + nameof(LWMAperiod), Constants.Ru)]
    [BlockHelperDescription(nameof(OpenToLwma) + "." + nameof(LWMAperiod), Constants.En)]
    [HandlerParameter(true, "15", Min = "1", Max = "25", Step = "1", EditorMin = "1", EditorMax = "25", Name = "LWMAperiod", NotOptimized = false)]
    public int LWMAperiod { get; set; } = 15;

    public IList<double> Execute(ISecurity source)
    {
        ArgumentNullException.ThrowIfNull(source);
        var bars = source.Bars;
        int n = Math.Clamp(LWMAperiod, 1, 25);
        var output = new double[bars.Count];
        Array.Fill(output, double.NaN, 0, Math.Min(n - 1, output.Length));

        // At most 25 midpoints. Recompute the short weighted sum to avoid
        // accumulating rounding errors and to recover as soon as a gap leaves.
        Span<double> window = stackalloc double[25];
        int next = 0;
        int weights = n * (n + 1) / 2;
        for (int i = 0; i < output.Length; i++)
        {
            var bar = bars[i];
            double high = bar.High, low = bar.Low;
            double sum = high + low;
            window[next] = double.IsFinite(sum) ? sum * 0.5 : high * 0.5 + low * 0.5;
            if (++next == n) next = 0;
            if (i < n - 1) continue;

            // The first complete window ends at index n - 1. Its oldest
            // midpoint has weight 1 and the current midpoint has weight n.
            double weighted = 0, largest = 0;
            bool constant = true;
            int k = next;
            for (int j = 1; j <= n; j++)
            {
                double midpoint = window[k];
                constant &= midpoint == window[next];
                largest = Math.Max(largest, Math.Abs(midpoint));
                weighted += j * midpoint;
                if (++k == n) k = 0;
            }

            // Rescale only extreme inputs. A missing midpoint invalidates
            // this window, whereas a missing open affects only its own bar.
            double open = bar.Open;
            if (!double.IsFinite(largest) || largest == 0 || !double.IsFinite(open))
            {
                output[i] = double.NaN;
                continue;
            }
            // A flat decimal price must not drift just across the reference level.
            if (constant && open == window[next])
            {
                output[i] = 1;
                continue;
            }
            if (!double.IsFinite(weighted) || largest < 1e-280)
            {
                weighted = 0;
                k = next;
                for (int j = 1; j <= n; j++)
                {
                    weighted += j * (window[k] / largest);
                    if (++k == n) k = 0;
                }
                open /= largest;
            }

            // Divide first. Separate fifth powers can overflow or underflow
            // even when open and the average are equal.
            double average = weighted / weights;
            double ratio = average == 0 ? double.NaN : open / average;
            double square = ratio * ratio;
            double value = square * square * ratio;
            output[i] = double.IsFinite(value) ? value : double.NaN;
        }
        return output;
    }
}
