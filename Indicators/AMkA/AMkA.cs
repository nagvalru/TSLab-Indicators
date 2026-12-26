using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Индикаторы · TT")]
[LocalizedHandlerName("Adaptive Average with Smoothing Exponent", "Адаптивная средняя со степенью сглаживания")]
[HelperName("Adaptive Average with Smoothing Exponent", Language = Constants.En)]
[HelperName("Адаптивная средняя со степенью сглаживания", Language = Constants.Ru)]
[BlockDescription(nameof(AMkA))]
[BlockHelperDescription(nameof(AMkA), Constants.Ru)]
[BlockHelperDescription(nameof(AMkA), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.DOUBLE, false, "Source")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class AMkA : IStreamHandler
{
    [HelperName("Efficiency period", Constants.En)]
    [HelperName("Период эффективности", Constants.Ru)]
    [BlockDescription(nameof(AMkA) + "." + nameof(PeriodAMA))]
    [BlockHelperDescription(nameof(AMkA) + "." + nameof(PeriodAMA), Constants.Ru)]
    [BlockHelperDescription(nameof(AMkA) + "." + nameof(PeriodAMA), Constants.En)]
    [HandlerParameter(true, "9", Min = "2", Max = "20", Step = "1", EditorMin = "2", EditorMax = "20")]
    public int PeriodAMA { get; set; } = 9;

    [HelperName("Fast period", Constants.En)]
    [HelperName("Быстрый период", Constants.Ru)]
    [BlockDescription(nameof(AMkA) + "." + nameof(NFast))]
    [BlockHelperDescription(nameof(AMkA) + "." + nameof(NFast), Constants.Ru)]
    [BlockHelperDescription(nameof(AMkA) + "." + nameof(NFast), Constants.En)]
    [HandlerParameter(true, "2", Min = "2", Max = "20", Step = "1", EditorMin = "2", EditorMax = "20", NumberDecimalDigits = 1)]
    public double NFast { get; set; } = 2;

    [HelperName("Slow period", Constants.En)]
    [HelperName("Медленный период", Constants.Ru)]
    [BlockDescription(nameof(AMkA) + "." + nameof(NSlow))]
    [BlockHelperDescription(nameof(AMkA) + "." + nameof(NSlow), Constants.Ru)]
    [BlockHelperDescription(nameof(AMkA) + "." + nameof(NSlow), Constants.En)]
    [HandlerParameter(true, "30", Min = "5", Max = "50", Step = "5", EditorMin = "5", EditorMax = "50", NumberDecimalDigits = 1)]
    public double NSlow { get; set; } = 30;

    [HelperName("Smoothing exponent", Constants.En)]
    [HelperName("Степень сглаживания", Constants.Ru)]
    [BlockDescription(nameof(AMkA) + "." + nameof(Pow))]
    [BlockHelperDescription(nameof(AMkA) + "." + nameof(Pow), Constants.Ru)]
    [BlockHelperDescription(nameof(AMkA) + "." + nameof(Pow), Constants.En)]
    [HandlerParameter(true, "2", Min = "1", Max = "5", Step = "0.5", EditorMin = "1", EditorMax = "5", NumberDecimalDigits = 1)]
    public double Pow { get; set; } = 2;

    public IList<double> Execute(IList<double> source)
    {
        ArgumentNullException.ThrowIfNull(source);
        int period = PeriodAMA;
        if (period is < 2 or > 20)
            throw new ArgumentOutOfRangeException(nameof(PeriodAMA));
        double fast = NFast, slow = NSlow, exponent = Pow;
        if (!(fast >= 2 && fast <= 20))
            throw new ArgumentOutOfRangeException(nameof(NFast));
        if (!(slow >= 5 && slow <= 50))
            throw new ArgumentOutOfRangeException(nameof(NSlow));
        if (!(exponent >= 1 && exponent <= 5))
            throw new ArgumentOutOfRangeException(nameof(Pow));

        int count = source.Count;
        var result = new double[count];
        int start = Math.Min(period + 2, count);
        for (int i = 0; i < start; i++)
            result[i] = source[i];

        double slowFactor = 2.0 / (slow + 1);
        double span = 2.0 / (fast + 1) - slowFactor;
        for (int i = start; i < count; i++)
        {
            // Preserve the original summation order and epsilon, including
            // on near-flat series. A window has at most 20 differences.
            double path = 1e-9;
            double current = source[i], right = current;
            for (int j = i - 1; j >= i - period; j--)
            {
                double left = source[j];
                path += Math.Abs(right - left);
                right = left;
            }
            double efficiency = Math.Abs(current - right) / path;
            double weight = Math.Pow(slowFactor + efficiency * span, exponent);
            double previous = result[i - 1];
            result[i] = previous + weight * (current - previous);
        }
        return result;
    }
}
