using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Индикаторы · TT")]
[LocalizedHandlerName("Ehlers Autocorrelation Periodogram", "Автокорреляционная периодограмма Элерса")]
[HelperName("Ehlers Autocorrelation Periodogram", Language = Constants.En)]
[HelperName("Автокорреляционная периодограмма Элерса", Language = Constants.Ru)]
[BlockDescription(nameof(EhlersAutocorrelationPeriodogram))]
[BlockHelperDescription(nameof(EhlersAutocorrelationPeriodogram), Constants.Ru)]
[BlockHelperDescription(nameof(EhlersAutocorrelationPeriodogram), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.DOUBLE, false, "Source")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class EhlersAutocorrelationPeriodogram : IStreamHandler
{
    [HelperName("Minimum period", Constants.En)]
    [HelperName("Минимальный период", Constants.Ru)]
    [BlockDescription(nameof(EhlersAutocorrelationPeriodogram) + "." + nameof(MinPeriod))]
    [BlockHelperDescription(nameof(EhlersAutocorrelationPeriodogram) + "." + nameof(MinPeriod), Constants.Ru)]
    [BlockHelperDescription(nameof(EhlersAutocorrelationPeriodogram) + "." + nameof(MinPeriod), Constants.En)]
    [HandlerParameter(true, "10", Min = "2", Max = "20", Step = "1", EditorMin = "2")]
    public int MinPeriod { get; set; } = 10;

    [HelperName("Maximum period", Constants.En)]
    [HelperName("Максимальный период", Constants.Ru)]
    [BlockDescription(nameof(EhlersAutocorrelationPeriodogram) + "." + nameof(MaxPeriod))]
    [BlockHelperDescription(nameof(EhlersAutocorrelationPeriodogram) + "." + nameof(MaxPeriod), Constants.Ru)]
    [BlockHelperDescription(nameof(EhlersAutocorrelationPeriodogram) + "." + nameof(MaxPeriod), Constants.En)]
    [HandlerParameter(true, "48", Min = "21", Max = "64", Step = "1", EditorMin = "3")]
    public int MaxPeriod { get; set; } = 48;

    public IList<double> Execute(IList<double> source)
    {
        ArgumentNullException.ThrowIfNull(source);
        int min = MinPeriod, m = MaxPeriod;
        if (min < 2)
            throw new ArgumentOutOfRangeException(nameof(MinPeriod));
        if (m <= min)
            throw new ArgumentOutOfRangeException(nameof(MaxPeriod));

        // Keep the original warm-up of two complete maximum periods.
        var result = new double[source.Count];
        Array.Fill(result, double.NaN, 0, (int)Math.Min(result.Length, 2L * m));
        if (result.Length <= 2L * m)
            return result;

        // Compute each standardized window just once. Limit the workspace for
        // unusually large periods by switching to two reusable window buffers.
        bool cache = m <= 512;
        int width = m - min + 1;
        var rows = new double[cache ? (m + 1) * m : 2 * m];
        var correlations = new double[m];
        var cos = new double[cache ? width * m : 0];
        var sin = new double[cos.Length];
        if (cache)
        {
            for (int p = min; p <= m; p++)
                for (int k = 1; k <= m; k++)
                {
                    int offset = (p - min) * m + k - 1;
                    (sin[offset], cos[offset]) = Weights(k, p);
                }

            for (int end = m; end < 2 * m; end++)
                Normalize(source, end, rows.AsSpan(end % (m + 1) * m, m));
        }

        for (int end = 2 * m; end < result.Length; end++)
        {
            var current = rows.AsSpan(cache ? end % (m + 1) * m : 0, m);
            if (!Normalize(source, end, current))
            {
                result[end] = min;
                continue;
            }

            // The Pearson coefficients depend on the lag, not the trial period.
            for (int lag = 1; lag <= m; lag++)
            {
                var shifted = rows.AsSpan(cache ? (end - lag) % (m + 1) * m : m, m);
                if (!cache)
                    Normalize(source, end - lag, shifted);
                double correlation = 0;
                for (int j = 0; j < m; j++)
                    correlation += current[j] * shifted[j];
                correlations[lag - 1] = Math.Clamp(correlation, -1, 1);
            }

            int best = min;
            double bestPower = 0;
            for (int period = min; period <= m; period++)
            {
                double real = 0, imaginary = 0;
                int start = cache ? (period - min) * m : 0;
                for (int j = 0; j < m; j++)
                {
                    var (s, c) = cache ? (sin[start + j], cos[start + j]) : Weights(j + 1, period);
                    real += correlations[j] * c;
                    imaginary += correlations[j] * s;
                }

                double power = real * real + imaginary * imaginary;
                // Ascending scan keeps the shorter period for equal peaks.
                // Allow for rounding in the projections of a tied spectrum.
                if (power > bestPower && power - bestPower > 16 * 2.220446049250313e-16 * m * power)
                {
                    bestPower = power;
                    best = period;
                }
            }
            result[end] = best;
        }
        return result;
    }

    private static (double Sin, double Cos) Weights(int lag, int period) =>
        Math.SinCos(Math.Tau * (lag % period) / period);

    private static bool Normalize(IList<double> source, int end, Span<double> window)
    {
        // Subtract a local reference before centering. Computing variance as
        // E[x^2] - E[x]^2 loses the signal when prices have a large offset.
        double anchor = Read(source[end]);
        double scale = 0;
        for (int j = 0; j < window.Length; j++)
        {
            double diff = Read(source[end - j]) - anchor;
            window[j] = diff;
            scale = Math.Max(scale, Math.Abs(diff));
        }
        if (scale == 0)
            return false;
        if (double.IsInfinity(scale))
        {
            scale = 0;
            for (int j = 0; j < window.Length; j++)
            {
                window[j] = Read(source[end - j]) / 2 - anchor / 2;
                scale = Math.Max(scale, Math.Abs(window[j]));
            }
        }

        double sum = 0;
        for (int j = 0; j < window.Length; j++)
        {
            window[j] /= scale;
            sum += window[j];
        }
        double mean = sum / window.Length;
        double norm = 0;
        for (int j = 0; j < window.Length; j++)
        {
            window[j] -= mean;
            norm += window[j] * window[j];
        }
        double inverse = 1 / Math.Sqrt(norm);
        for (int j = 0; j < window.Length; j++)
            window[j] *= inverse;
        return true;
    }

    private static double Read(double value) => double.IsNaN(value) ? 0 : value;
}
