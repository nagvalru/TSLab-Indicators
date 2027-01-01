using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Индикаторы · TT")]
[LocalizedHandlerName("Ehlers Bandpass Filter", "Полосовой фильтр Элерса")]
[HelperName("Ehlers Bandpass Filter", Language = Constants.En)]
[HelperName("Полосовой фильтр Элерса", Language = Constants.Ru)]
[BlockDescription(nameof(EhlersBandpass))]
[BlockHelperDescription(nameof(EhlersBandpass), Constants.Ru)]
[BlockHelperDescription(nameof(EhlersBandpass), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.DOUBLE, false, "Source")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class EhlersBandpass : IStreamHandler
{
    [HelperName("Period", Constants.En)]
    [HelperName("Период", Constants.Ru)]
    [BlockDescription(nameof(EhlersBandpass) + "." + nameof(Period))]
    [BlockHelperDescription(nameof(EhlersBandpass) + "." + nameof(Period), Constants.Ru)]
    [BlockHelperDescription(nameof(EhlersBandpass) + "." + nameof(Period), Constants.En)]
    [HandlerParameter(true, "20", Min = "10", Max = "50", Step = "1", EditorMin = "3")]
    public int Period { get; set; } = 20;

    [HelperName("Bandwidth", Constants.En)]
    [HelperName("Ширина полосы", Constants.Ru)]
    [BlockDescription(nameof(EhlersBandpass) + "." + nameof(Delta))]
    [BlockHelperDescription(nameof(EhlersBandpass) + "." + nameof(Delta), Constants.Ru)]
    [BlockHelperDescription(nameof(EhlersBandpass) + "." + nameof(Delta), Constants.En)]
    [HandlerParameter(true, "0.5", Min = "0.1", Max = "1", Step = "0.1", EditorMin = "0")]
    public double Delta { get; set; } = 0.5;

    public IList<double> Execute(IList<double> source)
    {
        ArgumentNullException.ThrowIfNull(source);
        int period = Period;
        if (period < 3)
            throw new ArgumentOutOfRangeException(nameof(Period));
        double delta = Delta;
        if (!(delta > 0 && delta <= period / 8.0))
            throw new ArgumentOutOfRangeException(nameof(Delta));

        // Undo only the roundoff of repeated 0.1 steps on the example control pane.
        double tick = Math.Round(10 * delta) / 10;
        if (tick >= 0.1 && tick <= 1 && Math.Abs(delta - tick) <= 8 * 2.220446049250313e-16 * tick)
            delta = tick;

        var output = new double[source.Count];
        if (output.Length < 3)
            return output;

        // For theta = 4*pi*Delta/Period, alpha = sec(theta) - tan(theta).
        // The half-angle form stays finite at pi/2. Above pi/2 the original
        // root can have magnitude greater than one and the filter can diverge.
        double q = delta == period / 8.0 ? 1 : Math.Tan(Math.Tau * delta / period);
        double gain = q / (1 + q);
        double alpha = (1 - q) / (1 + q);

        // Update the first difference to avoid subtracting nearly equal
        // feedback terms for long cycles. 1 - cos(2*pi/P) = 2*sin(pi/P)^2.
        double sine = Math.Sin(Math.PI / period);
        double feedback = 2 * sine * sine * (1 + alpha);
        double value = 0, velocity = 0;
        double older = Read(source[0]), previous = Read(source[1]);
        for (int i = 2; i < output.Length; i++)
        {
            double current = Read(source[i]);
            double change = current - older;
            double drive = double.IsInfinity(change)
                ? gain * current - gain * older
                : gain * change;
            velocity = drive + alpha * velocity - feedback * value;
            value += velocity;
            output[i] = value;
            older = previous;
            previous = current;
        }
        return output;
    }

    private static double Read(double value) => double.IsNaN(value) ? 0 : value;
}
