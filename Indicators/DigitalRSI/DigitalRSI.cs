using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Индикаторы · TT")]
[LocalizedHandlerName("Digitally Filtered RSI", "RSI с цифровым фильтром")]
[HelperName("Digitally Filtered RSI", Language = Constants.En)]
[HelperName("RSI с цифровым фильтром", Language = Constants.Ru)]
[BlockDescription(nameof(DigitalRSI))]
[BlockHelperDescription(nameof(DigitalRSI), Constants.Ru)]
[BlockHelperDescription(nameof(DigitalRSI), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.DOUBLE, false, "Source")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class DigitalRSI : IStreamHandler
{
    [HelperName("RSI period", Constants.En)]
    [HelperName("Период RSI", Constants.Ru)]
    [BlockDescription(nameof(DigitalRSI) + "." + nameof(RSIperiod))]
    [BlockHelperDescription(nameof(DigitalRSI) + "." + nameof(RSIperiod), Constants.Ru)]
    [BlockHelperDescription(nameof(DigitalRSI) + "." + nameof(RSIperiod), Constants.En)]
    [HandlerParameter(true, "14", Min = "2", Max = "30", Step = "1", EditorMin = "2", EditorMax = "30", Name = "RSIperiod")]
    public int RSIperiod { get; set; } = 14;

    // The second pass reads the current output of the first pass, but both
    // passes read the same final values at earlier bars. For lag k > 0 the
    // combined coefficient is b[k] + b[0] * a[k], with a[k] = 0 for k >= 30.
    private static ReadOnlySpan<double> Feedback =>
    [
        0.5494707604508202, 0.35839743818572645, 0.1466328307776653, -0.027469067383988015,
        -0.12475891410288331, -0.13681795845259406, -0.08493182918952716, -0.008231115794433119,
        0.05406190871928792, 0.07773096858211181, 0.06015343656625081, 0.017604341735426264,
        -0.025387151803779526, -0.04862455413130404, -0.0443641660412737, -0.019358682689606423,
        0.01123395965000013, 0.03160541014885024, 0.033492247417507864, 0.01855477925927309,
        -0.0035693217490347694, -0.021306200456809914, -0.026771112550628733, -0.018464326871284627,
        -0.000532648432696722, 0.01964265568464097, 0.029928075077362025, -0.0019162517376709767,
        0.0031882123435878745, -0.00982781479638, -0.01370579701559, -0.01021209353832,
        -0.001840552264328, 0.00662015497002, 0.01084278724001, 0.00907911490258,
        0.002807403486449, -0.00430091936446, -0.00853651829218, -0.00797780175591,
        -0.00331517566666, 0.002697670688571, 0.00685111113574, 0.00709078390938,
        0.00353516270592, -0.001722941012513, -0.00584447134884, -0.00662609869769,
        -0.00365461380634, 0.001483708889269, 0.00592939018204, 0.00693617932732,
        0.00340198228418, -0.003034976534982, -0.00826283181286, -0.0076635448456,
        0.000368305995778, 0.01089806279931, 0.01226998232534, -0.00558538690631,
        -0.02808106424832, 0.02711041260296, -0.00718757578535
    ];

    public IList<double> Execute(IList<double> source)
    {
        ArgumentNullException.ThrowIfNull(source);
        int period = RSIperiod;
        if (period is < 2 or > 30) throw new ArgumentOutOfRangeException(nameof(RSIperiod));

        var result = new double[source.Count];
        ReadOnlySpan<double> feedback = Feedback;
        double previous = 0, net = 0, total = 0, rsi = 50;
        int age = 0, power = 0;
        for (int i = 0; i < result.Length; i++)
        {
            double price = source[i];
            if (!double.IsFinite(price))
            {
                result[i] = double.NaN;
                age = power = 0;
                net = total = 0;
                rsi = 50;
                continue;
            }

            // Net and total are the difference and sum of smoothed gains and
            // losses. Include a zero change for the first bar of each segment.
            if (age != 0)
            {
                double delta = price - previous;
                if (power != 0 || !double.IsFinite(delta) ||
                    Math.Abs(delta) > 1e150 || (delta != 0 && Math.Abs(delta) < 1e-150) ||
                    total is > 0 and < 1e-150)
                    delta = Align(price, previous, ref net, ref total, ref power);
                if (age < period)
                {
                    // The common divisor cancels in RSI. Defer division to
                    // preserve exact balance, for example on 10, 12, 10.
                    net += delta;
                    total += Math.Abs(delta);
                    if (age == period - 1)
                    {
                        net /= period;
                        total /= period;
                    }
                }
                else
                {
                    net = ((period - 1) * net + 2 * delta) / (period + 1);
                    total = ((period - 1) * total + 2 * Math.Abs(delta)) / (period + 1);
                }
                // With no change both means decay equally. Keep their ratio.
                if (delta != 0) rsi = 50 + 50 * Math.Clamp(net / total, -1, 1);
            }
            previous = price;

            // Work relative to the current RSI so rounded coefficients cannot
            // move a constant signal. Negative weights can cause overshoot.
            double value = rsi;
            if (age >= 64)
                for (int k = 0; k < feedback.Length; k++)
                    value += feedback[k] * (result[i - k - 1] - rsi);
            result[i] = value;
            age++;
        }
        return result;
    }



    // One binary scale keeps both sums finite for extreme moves and prevents
    // underflow from freezing their decay on long runs of equal values.
    private static double Align(double current, double previous, ref double net, ref double total, ref int power)
    {
        double delta = current - previous;
        int offset = 0;
        if (!double.IsFinite(delta))
        {
            delta = current * 0.5 - previous * 0.5;
            offset = 1;
        }
        if (delta == 0 && total == 0) return 0;
        int next = Math.Max(total == 0 ? int.MinValue : Math.ILogB(total) + power,
                            delta == 0 ? int.MinValue : Math.ILogB(Math.Abs(delta)) + offset);
        if (next is >= -400 and <= 400) next = 0;
        // Beyond this point a new nonzero double dominates either sum.
        next = Math.Max(next, -2400);
        total = Math.ScaleB(total, power - next);
        net = Math.ScaleB(net, power - next);
        power = next;
        return Math.ScaleB(delta, offset - next);
    }
}
