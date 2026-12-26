using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Индикаторы · TT")]
[LocalizedHandlerName("Double Slope of Price Momentum", "Двойной наклон темпа изменения цены")]
[HelperName("Double Slope of Price Momentum", Language = Constants.En)]
[HelperName("Двойной наклон темпа изменения цены", Language = Constants.Ru)]
[BlockDescription(nameof(MomentumDoubleSlope))]
[BlockHelperDescription(nameof(MomentumDoubleSlope), Constants.Ru)]
[BlockHelperDescription(nameof(MomentumDoubleSlope), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.DOUBLE, false, "Source")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class MomentumDoubleSlope : IStreamHandler, IOneSourceHandler, IDoubleReturns
{
    [HelperName("Period", Constants.En)]
    [HelperName("Период", Constants.Ru)]
    [BlockDescription(nameof(MomentumDoubleSlope) + "." + nameof(Nio))]
    [BlockHelperDescription(nameof(MomentumDoubleSlope) + "." + nameof(Nio), Constants.Ru)]
    [BlockHelperDescription(nameof(MomentumDoubleSlope) + "." + nameof(Nio), Constants.En)]
    [HandlerParameter(true, "14", Min = "3", Max = "1000", Step = "1", EditorMin = "3", EditorMax = "1000", Name = "Nio", NotOptimized = false)]
    public int Nio { get; set; } = 14;

    [HelperName("Weight shift", Constants.En)]
    [HelperName("Смещение весов", Constants.Ru)]
    [BlockDescription(nameof(MomentumDoubleSlope) + "." + nameof(Xio))]
    [BlockHelperDescription(nameof(MomentumDoubleSlope) + "." + nameof(Xio), Constants.Ru)]
    [BlockHelperDescription(nameof(MomentumDoubleSlope) + "." + nameof(Xio), Constants.En)]
    [HandlerParameter(true, "0.5", Min = "0.01", Max = "1", Step = "0.01", EditorMin = "0.01", EditorMax = "1", Name = "Xio", NotOptimized = false)]
    public double Xio { get; set; } = 0.5;

    public IList<double> Execute(IList<double> source)
    {
        ArgumentNullException.ThrowIfNull(source);
        var result = new double[source.Count];
        int n = Math.Clamp(Nio, 3, 1000);
        if (result.Length <= n + 2) return result;
        double x = double.IsFinite(Xio) ? Math.Clamp(Xio, 0.01, 1) : 0.5;

        // Multiply the original reciprocal weights by 1-x. This preserves
        // their ratios and extends the formula to x=1 without division by zero.
        double a = (1 - x) / (1 + x);
        double b = (1 - x) / (x + 0.0001);
        double d = (1 - x) / (2 - x);
        double sum = a + b + 1 + d;
        for (int i = n + 2; i < result.Length; i++)
        {
            double current = source[i];
            double c = Rate(current, source[i - n - 1], n + 1);
            // At the endpoint only the n+1 price is used. Missing prices with
            // zero weight must not invalidate an otherwise finite reading.
            result[i] = x == 1 ? c :
                (a * Rate(current, source[i - n + 1], n - 1) +
                 b * Rate(current, source[i - n], n) + c +
                 d * Rate(current, source[i - n - 2], n + 2)) / sum;
        }

        // EMA with a period of one is the identity. Both regressions use
        // the initial zeros of the preceding stage, as in the original.
        Slope(result, n);
        Slope(result, n);
        return result;
    }

    private static double Rate(double price, double basis, int bars) =>
        basis == 0 || !double.IsFinite(basis) || !double.IsFinite(price)
            ? double.NaN : 100 * ((price - basis) / basis) / bars;

    private static void Slope(double[] series, int n)
    {
        // Work backwards: every window still contains the original inputs
        // for this pass. Pair observations with opposite regression weights.
        double scale = 6.0 / (n * (n * n - 1));
        for (int i = series.Length - 1; i >= n; i--)
        {
            int first = i - n + 1;
            double sum = 0;
            if ((n & 1) != 0 && !double.IsFinite(series[i - n / 2]))
                sum = double.NaN;
            for (int j = 0; j < n / 2; j++)
                sum += (n - 1 - 2 * j) * (series[i - j] - series[first + j]);
            series[i] = double.IsFinite(sum) ? sum * scale : double.NaN;
        }
    }
}
