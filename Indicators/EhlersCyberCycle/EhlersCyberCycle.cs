using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Индикаторы · TT")]
[LocalizedHandlerName("Ehlers Cyber Cycle", "Киберцикл Элерса")]
[HelperName("Ehlers Cyber Cycle", Language = Constants.En)]
[HelperName("Киберцикл Элерса", Language = Constants.Ru)]
[BlockDescription(nameof(EhlersCyberCycle))]
[BlockHelperDescription(nameof(EhlersCyberCycle), Constants.Ru)]
[BlockHelperDescription(nameof(EhlersCyberCycle), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.DOUBLE, false, "Source")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class EhlersCyberCycle : IStreamHandler
{
    [HelperName("Filter coefficient", Constants.En)]
    [HelperName("Коэффициент фильтра", Constants.Ru)]
    [BlockDescription(nameof(EhlersCyberCycle) + "." + nameof(Alpha))]
    [BlockHelperDescription(nameof(EhlersCyberCycle) + "." + nameof(Alpha), Constants.Ru)]
    [BlockHelperDescription(nameof(EhlersCyberCycle) + "." + nameof(Alpha), Constants.En)]
    [HandlerParameter(true, "0.07", Min = "0.01", Max = "1", Step = "0.01", EditorMin = "0", EditorMax = "1", Name = "Alpha")]
    public double Alpha { get; set; } = 0.07;

    [HelperName("Signal line", Constants.En)]
    [HelperName("Сигнальная линия", Constants.Ru)]
    [BlockDescription(nameof(EhlersCyberCycle) + "." + nameof(Trigger))]
    [BlockHelperDescription(nameof(EhlersCyberCycle) + "." + nameof(Trigger), Constants.Ru)]
    [BlockHelperDescription(nameof(EhlersCyberCycle) + "." + nameof(Trigger), Constants.En)]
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

        double b = 1 - a, gain = (1 - 0.5 * a) * (1 - 0.5 * a);
        var values = new double[source.Count];
        double p1 = 0, p2 = 0, p3 = 0, p4 = 0, p5 = 0;
        double previous = 0, residual = 0;
        bool signal = Trigger;
        for (int i = 0; i < values.Length; i++)
        {
            double x = source[i];
            if (double.IsNaN(x))
                x = 0;

            // The first complete four-price window is CurrentBar 1.
            double cycle = 0;
            if (i >= 9)
            {
                // Factor the second difference of the 1-2-2-1 smoother.
                // Taking differences first avoids cancellation at large price offsets.
                double change = ((x - p2) - (p3 - p5)) / 6;
                if (!double.IsFinite(change))
                    change = (x / 6 - p2 / 6) - (p3 / 6 - p5 / 6);

                // residual[t] = cycle[t] - b * cycle[t-1].
                residual = Math.FusedMultiplyAdd(b, residual, gain * change);
                cycle = Math.FusedMultiplyAdd(b, previous, residual);
            }
            else if (i >= 3)
            {
                cycle = ((x - p1) - (p1 - p2)) * 0.25;
                if (!double.IsFinite(cycle))
                    cycle = (x * 0.25 - p1 * 0.25) - (p1 * 0.25 - p2 * 0.25);
                residual = Math.FusedMultiplyAdd(-b, previous, cycle);
            }

            values[i] = signal ? previous : cycle;
            previous = cycle;
            p5 = p4;
            p4 = p3;
            p3 = p2;
            p2 = p1;
            p1 = x;
        }
        return values;
    }
}
