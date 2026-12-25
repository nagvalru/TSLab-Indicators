using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Индикаторы · TT")]
[LocalizedHandlerName("Geometric Mean", "Геометрическое среднее")]
[HelperName("Geometric Mean", Language = Constants.En)]
[HelperName("Геометрическое среднее", Language = Constants.Ru)]
[BlockDescription(nameof(GeometricMean))]
[BlockHelperDescription(nameof(GeometricMean), Constants.Ru)]
[BlockHelperDescription(nameof(GeometricMean), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.DOUBLE, false, "Source")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class GeometricMean : IStreamHandler
{
    [HelperName("Period", Constants.En)]
    [HelperName("Период", Constants.Ru)]
    [BlockDescription(nameof(GeometricMean) + "." + nameof(Period))]
    [BlockHelperDescription(nameof(GeometricMean) + "." + nameof(Period), Constants.Ru)]
    [BlockHelperDescription(nameof(GeometricMean) + "." + nameof(Period), Constants.En)]
    [HandlerParameter(true, "15", Min = "7", Max = "30", Step = "1")]
    public int Period { get; set; } = 15;

    public IList<double> Execute(IList<double> source)
    {
        if (source is null || source.Count == 0) return Array.Empty<double>();
        int n = Period;
        var result = new double[source.Count];
        if (n <= 0)
        {
            Array.Fill(result, double.NaN);
            return result;
        }

        // The original returns the first n inputs unchanged. Its first window
        // covers bars 2..n+1. A window of one always returns the input itself.
        int warmup = n == 1 ? result.Length : Math.Min(n, result.Length);
        for (int i = 0; i < warmup; i++) result[i] = source[i];
        if (warmup == result.Length) return result;

        // exp(mean(log(x))) avoids overflowing a product of large prices.
        // Count special inputs separately so their effect ends with the window.
        int invalid = 0, zeros = 0, infinite = 0;
        double sum = 0, correction = 0;
        void Include(double x, int sign)
        {
            // Math.Pow(+/-infinity, 1.0 / n) is positive infinity for n > 1.
            if (double.IsInfinity(x)) infinite += sign;
            else if (x < 0 || double.IsNaN(x)) invalid += sign;
            else if (x == 0) zeros += sign;
            else
            {
                double term = sign * Math.Log(x);
                double next = sum + term;
                correction += Math.Abs(sum) >= Math.Abs(term)
                    ? (sum - next) + term : (term - next) + sum;
                sum = next;
            }
        }

        for (int i = 1; i < result.Length; i++)
        {
            if (i > n) Include(source[i - n], -1);
            Include(source[i], 1);
            if (i < n) continue;
            if (invalid > 0 || (zeros > 0 && infinite > 0)) result[i] = double.NaN;
            else if (zeros > 0) result[i] = 0;
            else if (infinite > 0) result[i] = double.PositiveInfinity;
            else
            {
                // Rounding the mean log at the largest finite double can put
                // the exponential just beyond the representable range.
                double mean = (sum + correction) / n;
                // Some runtimes flush exp(log(double.Epsilon)) to zero. Split
                // the exponential so the final multiplication rounds once.
                if (mean < -700)
                {
                    double root = Math.Exp(mean * 0.5);
                    result[i] = root * root;
                }
                else result[i] = Math.Min(double.MaxValue, Math.Exp(mean));
            }
        }
        return result;
    }
}
