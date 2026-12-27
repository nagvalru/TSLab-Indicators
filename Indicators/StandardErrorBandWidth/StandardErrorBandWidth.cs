using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Индикаторы · TT")]
[LocalizedHandlerName("Standard Error Band Width", "Ширина полос стандартной ошибки")]
[HelperName("Standard Error Band Width", Language = Constants.En)]
[HelperName("Ширина полос стандартной ошибки", Language = Constants.Ru)]
[BlockDescription(nameof(StandardErrorBandWidth))]
[BlockHelperDescription(nameof(StandardErrorBandWidth), Constants.Ru)]
[BlockHelperDescription(nameof(StandardErrorBandWidth), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[HandlerDecimals(2)]
[InputsCount(1)]
[Input(0, TemplateTypes.DOUBLE, false, "Price")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class StandardErrorBandWidth : IStreamHandler
{
    [HelperName("Band period", Constants.En)]
    [HelperName("Период полос", Constants.Ru)]
    [BlockDescription(nameof(StandardErrorBandWidth) + "." + nameof(BandsPeriod))]
    [BlockHelperDescription(nameof(StandardErrorBandWidth) + "." + nameof(BandsPeriod), Constants.Ru)]
    [BlockHelperDescription(nameof(StandardErrorBandWidth) + "." + nameof(BandsPeriod), Constants.En)]
    [HandlerParameter(true, "20", Min = "10", Max = "40", Step = "1")]
    public int BandsPeriod { get; set; } = 20;

    [HelperName("Multiplier", Constants.En)]
    [HelperName("Множитель", Constants.Ru)]
    [BlockDescription(nameof(StandardErrorBandWidth) + "." + nameof(BandsMultiplier))]
    [BlockHelperDescription(nameof(StandardErrorBandWidth) + "." + nameof(BandsMultiplier), Constants.Ru)]
    [BlockHelperDescription(nameof(StandardErrorBandWidth) + "." + nameof(BandsMultiplier), Constants.En)]
    [HandlerParameter(true, "1", Min = "0.5", Max = "3", Step = "0.5")]
    public double BandsMultiplier { get; set; } = 1;

    [HelperName("Normalization period", Constants.En)]
    [HelperName("Период нормирования", Constants.Ru)]
    [BlockDescription(nameof(StandardErrorBandWidth) + "." + nameof(NormPeriod))]
    [BlockHelperDescription(nameof(StandardErrorBandWidth) + "." + nameof(NormPeriod), Constants.Ru)]
    [BlockHelperDescription(nameof(StandardErrorBandWidth) + "." + nameof(NormPeriod), Constants.En)]
    [HandlerParameter(true, "0", Min = "50", Max = "100", Step = "10", EditorMin = "0", EditorMax = "100")]
    public int NormPeriod { get; set; } = 0;

    [HelperName("Smoothing period", Constants.En)]
    [HelperName("Период сглаживания", Constants.Ru)]
    [BlockDescription(nameof(StandardErrorBandWidth) + "." + nameof(Smooth))]
    [BlockHelperDescription(nameof(StandardErrorBandWidth) + "." + nameof(Smooth), Constants.Ru)]
    [BlockHelperDescription(nameof(StandardErrorBandWidth) + "." + nameof(Smooth), Constants.En)]
    [HandlerParameter(true, "0", Min = "0", Max = "30", Step = "1")]
    public int Smooth { get; set; } = 0;

    [HelperName("Smoothing phase", Constants.En)]
    [HelperName("Фаза сглаживания", Constants.Ru)]
    [BlockDescription(nameof(StandardErrorBandWidth) + "." + nameof(SmoothPhase))]
    [BlockHelperDescription(nameof(StandardErrorBandWidth) + "." + nameof(SmoothPhase), Constants.Ru)]
    [BlockHelperDescription(nameof(StandardErrorBandWidth) + "." + nameof(SmoothPhase), Constants.En)]
    [HandlerParameter(true, "0", Min = "-100", Max = "100", Step = "25")]
    public int SmoothPhase { get; set; } = 0;

    public IList<double> Execute(IList<double> source)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentOutOfRangeException.ThrowIfLessThan(BandsPeriod, 3);
        ArgumentOutOfRangeException.ThrowIfNegative(NormPeriod);
        ArgumentOutOfRangeException.ThrowIfNegative(Smooth);
        if (!double.IsFinite(BandsMultiplier) || BandsMultiplier <= 0)
            throw new ArgumentOutOfRangeException(nameof(BandsMultiplier));

        var result = new double[source.Count];
        var recent = new double[Math.Min(NormPeriod, result.Length)];
        int valid = 0, used = 0, next = 0;
        for (int i = 0; i < result.Length; ++i)
        {
            valid = double.IsFinite(source[i]) ? valid + 1 : 0;
            double relative = valid < BandsPeriod ? double.NaN : RelativeError(source, i, BandsPeriod);
            if (!double.IsFinite(relative))
            {
                result[i] = double.NaN;
                used = next = 0;
                continue;
            }

            if (NormPeriod == 0)
            {
                // Both bands have the same center, so the distance is 2*k*error.
                double width = 200 * (BandsMultiplier * relative);
                result[i] = double.IsFinite(width) ? width : double.NaN;
                continue;
            }

            // The common positive factor 200*k cancels in min-max normalization.
            recent[next] = relative;
            if (++next == recent.Length) next = 0;
            if (used < recent.Length) ++used;
            double low = relative, high = relative;
            for (int j = 0; j < used; ++j)
            {
                low = Math.Min(low, recent[j]);
                high = Math.Max(high, recent[j]);
            }
            result[i] = high == low ? 50 : 100 * ((relative - low) / (high - low));
        }

        return Smooth == 0 ? result : new JMA { Length = Smooth, Phase = SmoothPhase }.Execute(result);
    }

    private static double RelativeError(IList<double> source, int last, int n)
    {
        // Fit deviations from the last observation to preserve small differences
        // at high price levels. The abscissas are centered on the window midpoint.
        int first = last - n + 1;
        double origin = source[last], mid = (n - 1) * 0.5;
        double sum = 0, cross = 0;
        for (int j = 0; j < n; ++j)
        {
            double delta = source[first + j] - origin;
            sum += delta;
            cross += (j - mid) * delta;
        }
        double mean = sum / n;
        double slope = cross / (n * ((double)n * n - 1) / 12);
        // Divide by the unsmoothed endpoint, as in StdErrBandsWidth.
        // Combine mean + slope*mid before division. Rounding them separately
        // can turn an exactly zero endpoint into a tiny nonzero denominator.
        double endpoint = origin + ((n + 1.0) * sum + 6 * cross) / (n * (n + 1.0));
        if (endpoint == 0 || !double.IsFinite(endpoint)) return double.NaN;

        // Compute residuals explicitly. Subtracting explained variance from
        // total variance loses precision when prices follow a nearly straight line.
        double squares = 0;
        for (int j = 0; j < n; ++j)
        {
            double residual = (source[first + j] - origin - mean) - slope * (j - mid);
            squares += residual * residual;
        }
        // Estimating the intercept and slope consumes two degrees of freedom.
        return Math.Sqrt(squares / (n - 2)) / endpoint;
    }
}
