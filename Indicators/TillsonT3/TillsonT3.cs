using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Индикаторы · TT")]
[LocalizedHandlerName("Tillson T3", "T3 Тиллсона")]
[HelperName("Tillson T3", Language = Constants.En)]
[HelperName("T3 Тиллсона", Language = Constants.Ru)]
[BlockDescription(nameof(TillsonT3))]
[BlockHelperDescription(nameof(TillsonT3), Constants.Ru)]
[BlockHelperDescription(nameof(TillsonT3), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.DOUBLE, false, "Source")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class TillsonT3 : IStreamHandler, IOneSourceHandler, IDoubleReturns
{
    [HelperName("Period", Constants.En)]
    [HelperName("Период", Constants.Ru)]
    [BlockDescription(nameof(TillsonT3) + "." + nameof(T3Period))]
    [BlockHelperDescription(nameof(TillsonT3) + "." + nameof(T3Period), Constants.Ru)]
    [BlockHelperDescription(nameof(TillsonT3) + "." + nameof(T3Period), Constants.En)]
    [HandlerParameter(true, "14", Min = "5", Max = "80", Step = "1", Name = "T3Period", NotOptimized = false)]
    public int T3Period { get; set; } = 14;

    [HelperName("Factor", Constants.En)]
    [HelperName("Коэффициент", Constants.Ru)]
    [BlockDescription(nameof(TillsonT3) + "." + nameof(T3Hot))]
    [BlockHelperDescription(nameof(TillsonT3) + "." + nameof(T3Hot), Constants.Ru)]
    [BlockHelperDescription(nameof(TillsonT3) + "." + nameof(T3Hot), Constants.En)]
    [HandlerParameter(true, "0.7", Min = "0", Max = "1", Step = "0.05", Name = "T3Hot", NotOptimized = false)]
    public double T3Hot { get; set; } = 0.7;

    [HelperName("Original period", Constants.En)]
    [HelperName("Исходный период", Constants.Ru)]
    [BlockDescription(nameof(TillsonT3) + "." + nameof(T3Original))]
    [BlockHelperDescription(nameof(TillsonT3) + "." + nameof(T3Original), Constants.Ru)]
    [BlockHelperDescription(nameof(TillsonT3) + "." + nameof(T3Original), Constants.En)]
    [HandlerParameter(true, "true", Name = "T3Original", NotOptimized = true)]
    public bool T3Original { get; set; } = true;

    public IList<double> Execute(IList<double> source)
    {
        ArgumentNullException.ThrowIfNull(source);
        double n = Math.Max(1, T3Period);
        // Keep the half bar for even periods. For example, 14 becomes 7.5.
        return Calculate(source, T3Original ? n : (n + 1) / 2, T3Hot);
    }

    // Method 20 of AllAverages shares the original version of this cascade.
    // Each stage applies GD(x) = EMA(x) + v * (EMA(x) - EMA(EMA(x))).
    internal static double[] Calculate(IList<double> source, double period, double v)
    {
        if (source.Count == 0) return Array.Empty<double>();
        var output = new double[source.Count];
        double k = 2 / (period + 1);
        Span<double> levels = stackalloc double[6];
        bool seed = true;
        for (int i = 0; i < output.Length; i++)
        {
            double x = source[i];
            if (!double.IsFinite(x))
            {
                output[i] = double.NaN;
                seed = true;
                continue;
            }
            // Seed all six EMAs once per run so the second bar already
            // reflects the first. A gap must not contaminate later bars.
            if (seed || k == 1)
            {
                levels.Fill(x);
                output[i] = x;
                seed = false;
                continue;
            }
            foreach (ref double ema in levels)
                x = ema = Smooth(ema, x, k);

            // Expand GD three times over the six plain EMAs. Differences
            // keep a constant series exact even with a fractional factor.
            double a = levels[2], b = levels[3], c = levels[4], d = levels[5];
            double max = Math.Max(Math.Max(Math.Abs(a), Math.Abs(b)), Math.Max(Math.Abs(c), Math.Abs(d)));
            if (max > double.MaxValue / 16384)
                output[i] = Combine(a / 16384, b / 16384, c / 16384, d / 16384, v) * 16384;
            else
                output[i] = Combine(a, b, c, d, v);
        }
        return output;
    }

    private static double Combine(double a, double b, double c, double d, double v)
    {
        double p = a + v * (a - b), q = b + v * (b - c), r = c + v * (c - d);
        double s = p + v * (p - q), t = q + v * (q - r);
        return s + v * (s - t);
    }

    private static double Smooth(double previous, double x, double k)
    {
        double delta = x - previous;
        return double.IsFinite(delta) ? previous + k * delta : (1 - k) * previous + k * x;
    }
}
