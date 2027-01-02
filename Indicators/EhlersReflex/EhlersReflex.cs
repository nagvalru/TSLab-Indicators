using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Индикаторы · TT")]
[LocalizedHandlerName("Ehlers Reflex", "Индикатор Reflex Элерса")]
[HelperName("Ehlers Reflex", Language = Constants.En)]
[HelperName("Индикатор Reflex Элерса", Language = Constants.Ru)]
[BlockDescription(nameof(EhlersReflex))]
[BlockHelperDescription(nameof(EhlersReflex), Constants.Ru)]
[BlockHelperDescription(nameof(EhlersReflex), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.DOUBLE, false, "Source")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class EhlersReflex : IStreamHandler
{
    [HelperName("Period", Constants.En)]
    [HelperName("Период", Constants.Ru)]
    [BlockDescription(nameof(EhlersReflex) + "." + nameof(Period))]
    [BlockHelperDescription(nameof(EhlersReflex) + "." + nameof(Period), Constants.Ru)]
    [BlockHelperDescription(nameof(EhlersReflex) + "." + nameof(Period), Constants.En)]
    [HandlerParameter(true, "20", Min = "2", Max = "200", Step = "1", EditorMin = "2")]
    public int Period { get; set; } = 20;

    public IList<double> Execute(IList<double> source)
    {
        ArgumentNullException.ThrowIfNull(source);
        int n = Period;
        if (n < 2) throw new ArgumentOutOfRangeException(nameof(Period));
        var output = new double[source.Count];
        Array.Fill(output, double.NaN);
        if (n >= output.Length) return output;

        // Ehlers, Reflex (February 2020). The SuperSmoother period is n/2,
        // including the fractional half bar when n is odd.
        double angle = 2 * Math.Sqrt(2) * Math.PI / n;
        double a = Math.Exp(-angle);
        double b = 2 * a * Math.Cos(angle), c = -a * a;
        double gain = (1 - a) * (1 - a) + 4 * a * Math.Pow(Math.Sin(angle / 2), 2);
        double decay = Math.Sqrt(.96);
        var window = new GapWindow(n);
        int start = 0, exponent = 0;
        double previous = 0, d1 = 0, d2 = 0, y1 = 0, y2 = 0, norm = 0;
        for (int i = 0; i < output.Length; ++i)
        {
            double value = source[i];
            if (!double.IsFinite(value))
            {
                start = i + 1;
                d1 = d2 = y1 = y2 = norm = 0;
                exponent = 0;
                window.Reset();
                continue;
            }

            int age = i - start;
            if (age == 0)
            {
                previous = value;
                continue;
            }

            // Reflex is invariant to translation and a positive scale factor.
            // Keep the entire state in common units, including the RMS. Change
            // units only for extreme differences or after prolonged decay.
            double diff = value - previous;
            int offset = 0;
            if (!double.IsFinite(diff))
            {
                diff = .5 * value - .5 * previous;
                offset = 1;
            }
            previous = value;
            double size = Math.Max(Math.Max(Math.Abs(d1), Math.Abs(d2)),
                Math.Max(norm, Math.Max(Math.Abs(y1), Math.Abs(y2))));
            int power = diff == 0 ? int.MinValue : Math.ILogB(diff) + offset - exponent;
            if (size > 0) power = Math.Max(power, Math.ILogB(size));
            if (power != int.MinValue && (power > 350 || power < -350))
            {
                d1 = Math.ScaleB(d1, -power);
                d2 = Math.ScaleB(d2, -power);
                y1 = Math.ScaleB(y1, -power);
                y2 = Math.ScaleB(y2, -power);
                norm = Math.ScaleB(norm, -power);
                window.Rescale(-power);
                exponent += power;
            }
            double d = diff == 0 || exponent == offset ? diff : Math.ScaleB(diff, offset - exponent);

            if (age >= 2)
            {
                // y = second difference of the smoothed series. The first
                // two smoothed prices equal the inputs. Differencing before
                // filtering avoids subtracting nearly equal price levels.
                double y = age switch
                {
                    2 => gain * (.5 * d) - (1 + c) * d1,
                    3 => gain * (.5 * (d + d1) - d2) + (b - 1) * y1,
                    _ => gain * (.5 * (d - d2)) + b * y1 + c * y2
                };
                y2 = y1;
                y1 = y;
                double gap = window.Push(y);
                if (age >= n)
                {
                    // norm is five times the running RMS. Hypot keeps small
                    // genuine deviations without a price-dependent cutoff.
                    norm = double.Hypot(gap, decay * norm);
                    output[i] = norm == 0 ? 0 : 5 * (gap / norm);
                }
            }
            d2 = d1;
            d1 = d;
        }
        return output;
    }

    // The mean (chord minus smoothed price) is the sum of the last n-1
    // second differences, with symmetric weights j*(n-j)/(2*n), 1 <= j < n.
    // Split the window into two pieces, each counted from its outside end.
    // Each item is visited twice, without a drifting rolling subtraction.
    private sealed class GapWindow(int period)
    {
        private readonly double[] buffer = new double[period - 1];
        private int count;
        private double sum, first, weighted;

        public void Reset() => (count, sum, first, weighted) = (0, 0, 0, 0);

        private double Add(double value)
        {
            weighted += (period - 1) * (sum + value) - 2 * first;
            sum += value;
            first += sum;
            return weighted;
        }

        public double Push(double value)
        {
            if (count == buffer.Length)
            {
                Reset();
                for (int i = buffer.Length - 1; i > 0; --i)
                    buffer[i] = Add(buffer[i]);
                Reset();
            }
            buffer[count++] = value;
            double tail = count < buffer.Length ? buffer[count] : 0;
            return (Add(value) + tail) / (2.0 * period);
        }

        public void Rescale(int power)
        {
            sum = Math.ScaleB(sum, power);
            first = Math.ScaleB(first, power);
            weighted = Math.ScaleB(weighted, power);
            for (int i = 0; i < buffer.Length; i++)
                buffer[i] = Math.ScaleB(buffer[i], power);
        }
    }
}
