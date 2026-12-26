using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Индикаторы · TT")]
[LocalizedHandlerName("Holt-Winters MA with Acceleration", "Средняя Хольта и Уинтерса с ускорением")]
[HelperName("Holt-Winters MA with Acceleration", Language = Constants.En)]
[HelperName("Средняя Хольта и Уинтерса с ускорением", Language = Constants.Ru)]
[BlockDescription(nameof(HoltWintersMA))]
[BlockHelperDescription(nameof(HoltWintersMA), Constants.Ru)]
[BlockHelperDescription(nameof(HoltWintersMA), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.DOUBLE, false, "Source")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class HoltWintersMA : IStreamHandler, IOneSourceHandler, IDoubleReturns
{
    [HelperName("Level", Constants.En)]
    [HelperName("Уровень", Constants.Ru)]
    [BlockDescription(nameof(HoltWintersMA) + "." + nameof(a))]
    [BlockHelperDescription(nameof(HoltWintersMA) + "." + nameof(a), Constants.Ru)]
    [BlockHelperDescription(nameof(HoltWintersMA) + "." + nameof(a), Constants.En)]
    [HandlerParameter(true, "0.2", Min = "0.1", Max = "0.3", Step = "0.1", Name = "a", NotOptimized = false)]
    public double a { get; set; } = 0.2;

    [HelperName("Velocity", Constants.En)]
    [HelperName("Скорость", Constants.Ru)]
    [BlockDescription(nameof(HoltWintersMA) + "." + nameof(b))]
    [BlockHelperDescription(nameof(HoltWintersMA) + "." + nameof(b), Constants.Ru)]
    [BlockHelperDescription(nameof(HoltWintersMA) + "." + nameof(b), Constants.En)]
    [HandlerParameter(true, "0.1", Min = "0.1", Max = "0.3", Step = "0.1", Name = "b", NotOptimized = false)]
    public double b { get; set; } = 0.1;

    [HelperName("Acceleration", Constants.En)]
    [HelperName("Ускорение", Constants.Ru)]
    [BlockDescription(nameof(HoltWintersMA) + "." + nameof(c))]
    [BlockHelperDescription(nameof(HoltWintersMA) + "." + nameof(c), Constants.Ru)]
    [BlockHelperDescription(nameof(HoltWintersMA) + "." + nameof(c), Constants.En)]
    [HandlerParameter(true, "0.1", Min = "0.1", Max = "0.3", Step = "0.1", Name = "c", NotOptimized = false)]
    public double c { get; set; } = 0.1;

    // The state is local to this run. The line extrapolates the level by
    // one step using the estimated velocity and half the acceleration.
    public IList<double> Execute(IList<double> source)
    {
        ArgumentNullException.ThrowIfNull(source);
        double alpha = a, beta = b, gamma = c;
        var result = new double[source.Count];

        // Check before reading prices, so even the beginning of an invalid
        // series cannot look like a valid signal. Never retune a coefficient.
        if (!IsStable(alpha, beta, gamma))
        {
            Array.Fill(result, double.NaN);
            return result;
        }

        // Preserve the original two pass-through samples. Neither seeds
        // the recurrence. The third bar uses zero level, speed and acceleration.
        double level = 0, speed = 0, acceleration = 0;
        for (int i = 0; i < result.Length; ++i)
        {
            double sample = source[i];
            if (!double.IsFinite(sample))
            {
                result[i] = double.NaN;
                continue;
            }
            if (i < 2)
            {
                result[i] = sample;
                continue;
            }

            double projection = level + speed + 0.5 * acceleration;
            double nextLevel = (1 - alpha) * projection + alpha * sample;
            double nextSpeed = (1 - beta) * (speed + acceleration)
                             + beta * (nextLevel - level);
            double nextAcceleration = (1 - gamma) * acceleration
                                    + gamma * (nextSpeed - speed);
            double forecast = nextLevel + nextSpeed + 0.5 * nextAcceleration;
            // Do not poison subsequent bars on overflow or a missing sample.
            if (!double.IsFinite(forecast))
            {
                result[i] = double.NaN;
                continue;
            }
            level = nextLevel;
            speed = nextSpeed;
            acceleration = nextAcceleration;
            result[i] = forecast;
        }
        return result;
    }

    private static bool IsStable(double alpha, double beta, double gamma)
    {
        if (!(alpha > 0 && alpha <= 1 && beta > 0 && beta <= 1
              && gamma > 0 && gamma <= 1))
            return false;

        // For the 3-state update, the last nontrivial Jury condition on
        // z^3 - T*z^2 + B*z - D is 1 - D^2 - B + D*T > 0.
        // T = 3-a-ab-(1+a)bc/2, B = 3-2a-ab-(1-a)bc, D = (1-a)(1-bc/2).
        // Divide by positive a*b. Eight of the 27 original optimization
        // points fail this inequality even when the input is constant.
        return alpha > (1 - alpha) * gamma * (1 - 0.5 * beta * (1 + gamma));
    }
}
