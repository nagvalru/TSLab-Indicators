using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Индикаторы · TT")]
[LocalizedHandlerName("Linear regression channel with estimated volume profile", "Канал линейной регрессии с оценкой распределения объёма")]
[HelperName("Linear regression channel with estimated volume profile", Constants.En)]
[HelperName("Канал линейной регрессии с оценкой распределения объёма", Constants.Ru)]
[BlockDescription(nameof(LinearRegressionProfile))]
[BlockHelperDescription(nameof(LinearRegressionProfile), Constants.Ru)]
[BlockHelperDescription(nameof(LinearRegressionProfile), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.SECURITY, false, "Security")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class LinearRegressionProfile : IStreamHandler
{
    [HelperName("Window length", Constants.En)]
    [HelperName("Длина окна", Constants.Ru)]
    [BlockDescription(nameof(LinearRegressionProfile) + "." + nameof(Length))]
    [BlockHelperDescription(nameof(LinearRegressionProfile) + "." + nameof(Length), Constants.Ru)]
    [BlockHelperDescription(nameof(LinearRegressionProfile) + "." + nameof(Length), Constants.En)]
    [HandlerParameter(true, "100", Min = "10", Max = "500", EditorMin = "10", EditorMax = "500", Step = "1", Name = nameof(Length))]
    public int Length { get; set; } = 100;

    [HelperName("Deviation multiplier", Constants.En)]
    [HelperName("Множитель отклонения", Constants.Ru)]
    [BlockDescription(nameof(LinearRegressionProfile) + "." + nameof(Deviation))]
    [BlockHelperDescription(nameof(LinearRegressionProfile) + "." + nameof(Deviation), Constants.Ru)]
    [BlockHelperDescription(nameof(LinearRegressionProfile) + "." + nameof(Deviation), Constants.En)]
    [HandlerParameter(true, "2.0", Min = "0.1", Max = "10", EditorMin = "0.1", EditorMax = "10", Step = "0.1", Name = nameof(Deviation))]
    public double Deviation { get; set; } = 2.0;

    [HelperName("Rows", Constants.En)]
    [HelperName("Число полос", Constants.Ru)]
    [BlockDescription(nameof(LinearRegressionProfile) + "." + nameof(Rows))]
    [BlockHelperDescription(nameof(LinearRegressionProfile) + "." + nameof(Rows), Constants.Ru)]
    [BlockHelperDescription(nameof(LinearRegressionProfile) + "." + nameof(Rows), Constants.En)]
    [HandlerParameter(true, "20", Min = "2", Max = "100", EditorMin = "2", EditorMax = "100", Step = "1", Name = nameof(Rows))]
    public int Rows { get; set; } = 20;

    [HelperName("Price", Constants.En)]
    [HelperName("Цена", Constants.Ru)]
    [BlockDescription(nameof(LinearRegressionProfile) + "." + nameof(Source))]
    [BlockHelperDescription(nameof(LinearRegressionProfile) + "." + nameof(Source), Constants.Ru)]
    [BlockHelperDescription(nameof(LinearRegressionProfile) + "." + nameof(Source), Constants.En)]
    [HandlerParameter(true, "Close", NotOptimized = true, Name = nameof(Source))]
    public string Source { get; set; } = "Close";

    [HelperName("Line", Constants.En)]
    [HelperName("Линия", Constants.Ru)]
    [BlockDescription(nameof(LinearRegressionProfile) + "." + nameof(OutputMode))]
    [BlockHelperDescription(nameof(LinearRegressionProfile) + "." + nameof(OutputMode), Constants.Ru)]
    [BlockHelperDescription(nameof(LinearRegressionProfile) + "." + nameof(OutputMode), Constants.En)]
    [HandlerParameter(true, "POC", NotOptimized = true, Name = nameof(OutputMode))]
    public string OutputMode { get; set; } = "POC";

    [HelperName("Row index", Constants.En)]
    [HelperName("Номер строки", Constants.Ru)]
    [BlockDescription(nameof(LinearRegressionProfile) + "." + nameof(RowIndex))]
    [BlockHelperDescription(nameof(LinearRegressionProfile) + "." + nameof(RowIndex), Constants.Ru)]
    [BlockHelperDescription(nameof(LinearRegressionProfile) + "." + nameof(RowIndex), Constants.En)]
    [HandlerParameter(true, "0", Min = "0", Max = "19", EditorMin = "0", EditorMax = "19", Step = "1", Name = nameof(RowIndex))]
    public int RowIndex { get; set; } = 0;

    // This is a snapshot. All points belong to the same fit, known only
    // on the last bar. A new bar shifts the window and replaces that fit.
    public IList<double> Execute(ISecurity source)
    {
        ArgumentNullException.ThrowIfNull(source);
        var close = source.ClosePrices;
        int count = close.Count;
        if (count == 0) return Array.Empty<double>();
        var output = new double[count];
        Array.Fill(output, double.NaN); // A zero outside the drawing would distort the price scale.
        if (count < 2 || !double.IsFinite(Deviation)) return output;

        int n = Math.Min(Math.Clamp(Length, 10, 500), count);
        int start = count - n;
        int rows = Math.Clamp(Rows, 2, 100);
        string mode = (OutputMode ?? "").Trim().ToUpperInvariant();
        string price = (Source ?? "").Trim().ToUpperInvariant();
        var high = source.HighPrices;
        var low = source.LowPrices;
        var open = source.OpenPrices;
        Span<double> window = stackalloc double[n];

        // Centre prices on the first observation before summing. The
        // regression and residuals only require the last n observations.
        double origin = 0, sum = 0;
        for (int t = 0; t < n; t++)
        {
            int i = start + t;
            double x = price switch
            {
                "OPEN" => open[i],
                "HIGH" => high[i],
                "LOW" => low[i],
                "HL2" => (high[i] + low[i]) / 2,
                "HLC3" => (high[i] + low[i] + close[i]) / 3,
                "OHLC4" => (open[i] + high[i] + low[i] + close[i]) / 4,
                _ => close[i]
            };
            if (!double.IsFinite(x)) return output;
            if (t == 0) origin = x;
            sum += window[t] = x - origin;
        }

        double mid = (n - 1) / 2.0, mean = sum / n, cross = 0;
        for (int t = 0; t < n; t++) cross += (t - mid) * (window[t] - mean);
        // Sum of squared distances from the centre of 0, ..., n-1.
        double slope = cross / (n * (n * n - 1) / 12.0);
        double intercept = origin + (mean - slope * mid);
        if (!double.IsFinite(intercept) || !double.IsFinite(slope)) return output;
        if (mode == "MIDDLECHANNEL")
        {
            for (int t = 0; t < n; t++) output[start + t] = intercept + slope * t;
            return output;
        }

        // RMS residual with divisor n. Direct residuals avoid cancellation
        // when a trend explains almost all price variance.
        double squares = 0;
        for (int t = 0; t < n; t++)
        {
            double residual = (window[t] - mean) - slope * (t - mid);
            squares += residual * residual;
        }
        double half = Math.Sqrt(squares / n) * Math.Clamp(Deviation, 0.1, 10);
        if (!double.IsFinite(half)) return output;
        if (half == 0) half = 1e-9; // Preserve the original flat-window convention.
        double step = 2 * half / rows;
        int last = n - 1;
        double offset;
        if (mode == "UPPERCHANNEL" || mode == "LOWERCHANNEL")
        {
            offset = mode == "UPPERCHANNEL" ? 2 * half : 0;
        }
        else
        {
            var volume = source.Volumes;
            Span<double> totals = stackalloc double[rows];
            totals.Clear();
            for (int t = 0; t < n; t++)
            {
                int i = start + t;
                double hi = high[i], lo = low[i], v = volume[i];
                if (!double.IsFinite(v) || !double.IsFinite(hi) || !double.IsFinite(lo) || v < 0 || hi < lo)
                    return output;
                if (v == 0) continue;
                double bottom = intercept + slope * t - half;
                // Find the first lower boundary strictly above the low.
                // Each fully crossed band receives the entire volume, in bar order.
                int left = 0, right = rows;
                while (left < right)
                {
                    int r = (left + right) / 2;
                    if (bottom + r * step <= lo) left = r + 1;
                    else right = r;
                }
                for (int r = left; r < rows && bottom + (r + 1) * step < hi; r++)
                    totals[r] += v;
            }

            // The first (lowest) band wins ties. No positive volume means
            // there is no evidence for a POC or any profile edge.
            int peak = 0;
            for (int r = 1; r < rows; r++)
                if (totals[r] > totals[peak]) peak = r;
            if (totals[peak] <= 0 || !double.IsFinite(totals[peak])) return output;

            if (mode == "PROFILELOWER" || mode == "PROFILEUPPER")
            {
                // Keep the 20 display slots of the source indicator. The
                // edge extends from position 0 to last, both inclusive.
                int row = (int)Math.Round(Math.Clamp(RowIndex, 0, 19) * (rows - 1) / 19.0,
                    MidpointRounding.AwayFromZero);
                last = (int)Math.Round(n * 0.25 * (totals[row] / totals[peak]), MidpointRounding.AwayFromZero);
                offset = (row + (mode == "PROFILEUPPER" ? 1 : 0)) * step;
            }
            else offset = (peak + 0.5) * step; // POC, also the fallback for unknown names.
        }
        for (int t = 0; t <= last; t++) output[start + t] = intercept + slope * t - half + offset;
        return output;
    }
}
