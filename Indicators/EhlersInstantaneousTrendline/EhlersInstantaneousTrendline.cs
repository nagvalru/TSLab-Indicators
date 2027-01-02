using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Индикаторы · TT")]
[LocalizedHandlerName("Ehlers Instantaneous Trendline", "Мгновенная линия тренда Элерса")]
[HelperName("Ehlers Instantaneous Trendline", Language = Constants.En)]
[HelperName("Мгновенная линия тренда Элерса", Language = Constants.Ru)]
[BlockDescription(nameof(EhlersInstantaneousTrendline))]
[BlockHelperDescription(nameof(EhlersInstantaneousTrendline), Constants.Ru)]
[BlockHelperDescription(nameof(EhlersInstantaneousTrendline), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.DOUBLE, false, "Source")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class EhlersInstantaneousTrendline : IStreamHandler
{
    [HelperName("Filter coefficient", Constants.En)]
    [HelperName("Коэффициент фильтра", Constants.Ru)]
    [BlockDescription(nameof(EhlersInstantaneousTrendline) + "." + nameof(Alpha))]
    [BlockHelperDescription(nameof(EhlersInstantaneousTrendline) + "." + nameof(Alpha), Constants.Ru)]
    [BlockHelperDescription(nameof(EhlersInstantaneousTrendline) + "." + nameof(Alpha), Constants.En)]
    [HandlerParameter(true, "0.07", Min = "0.01", Max = "1", Step = "0.01", EditorMin = "0", EditorMax = "1", Name = "Alpha")]
    public double Alpha { get; set; } = 0.07;

    [HelperName("Signal line", Constants.En)]
    [HelperName("Сигнальная линия", Constants.Ru)]
    [BlockDescription(nameof(EhlersInstantaneousTrendline) + "." + nameof(Trigger))]
    [BlockHelperDescription(nameof(EhlersInstantaneousTrendline) + "." + nameof(Trigger), Constants.Ru)]
    [BlockHelperDescription(nameof(EhlersInstantaneousTrendline) + "." + nameof(Trigger), Constants.En)]
    [HandlerParameter(true, "false", NotOptimized = true, Name = "Trigger")]
    public bool Trigger { get; set; }

    public IList<double> Execute(IList<double> source)
    {
        ArgumentNullException.ThrowIfNull(source);
        double a = Alpha;
        // Correct accumulated error from hundredth steps on the control pane.
        double tick = Math.Round(a * 100) / 100;
        if (tick > 0 && Math.Abs(a - tick) <= 2e-15)
            a = tick;
        if (!double.IsFinite(a) || a <= 0 || a > 1)
            throw new ArgumentOutOfRangeException(nameof(Alpha));

        double b = 1 - a;
        double quarter = 0.25 * a * a;
        double weight = a - 3 * quarter;
        bool signal = Trigger;
        double scale = 1, p1 = 0, p2 = 0, y1 = 0, y2 = 0, state = 0;
        var values = new double[source.Count];
        for (int i = 0; i < values.Length; ++i)
        {
            double price = source[i];
            if (double.IsNaN(price))
                price = 0;
            if (scale == 1 && Math.Abs(price) > 1e290)
            {
                scale = Math.ScaleB(1, -64);
                p1 *= scale;
                p2 *= scale;
                y1 *= scale;
                y2 *= scale;
                state *= scale;
            }
            double x = price * scale;
            double y = x;
            // CurrentBar 1 is the first bar with both previous prices.
            if (i >= 2 && i < 8)
            {
                y = 0.5 * (0.5 * (x + p2) + p1);
                if (i == 7)
                    state = Math.FusedMultiplyAdd(-a, x - y1, y - y1);
            }
            else if (i >= 8)
            {
                // Factor the repeated pole. State is y[t] - b*y[t-1] - a*x[t].
                double update = Math.FusedMultiplyAdd(weight, p1 - p2, -quarter * (x - p1));
                state = Math.FusedMultiplyAdd(b, state, update);
                y = y1 + Math.FusedMultiplyAdd(a, x - y1, state);
            }
            double lag = i < 2 ? y1 : y2;
            values[i] = (signal && i > 0 ? y + (y - lag) : y) / scale;
            y2 = y1;
            y1 = y;
            p2 = p1;
            p1 = x;
        }
        return values;
    }
}
