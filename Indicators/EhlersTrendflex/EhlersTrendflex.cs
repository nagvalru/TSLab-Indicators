using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Индикаторы · TT")]
[LocalizedHandlerName("Ehlers Trendflex", "Индикатор Trendflex Элерса")]
[HelperName("Ehlers Trendflex", Language = Constants.En)]
[HelperName("Индикатор Trendflex Элерса", Language = Constants.Ru)]
[BlockDescription(nameof(EhlersTrendflex))]
[BlockHelperDescription(nameof(EhlersTrendflex), Constants.Ru)]
[BlockHelperDescription(nameof(EhlersTrendflex), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.DOUBLE, false, "Source")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class EhlersTrendflex : IStreamHandler
{
    [HelperName("Period", Constants.En)]
    [HelperName("Период", Constants.Ru)]
    [BlockDescription(nameof(EhlersTrendflex) + "." + nameof(Period))]
    [BlockHelperDescription(nameof(EhlersTrendflex) + "." + nameof(Period), Constants.Ru)]
    [BlockHelperDescription(nameof(EhlersTrendflex) + "." + nameof(Period), Constants.En)]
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

        // Ehlers, Trendflex (February 2020). The SuperSmoother period is n/2,
        // including the fractional half bar when n is odd.
        double angle = 2 * Math.Sqrt(2) * Math.PI / n;
        double a = Math.Exp(-angle);
        double b = 2 * a * Math.Cos(angle), c = -a * a;
        double gain = (1 - a) * (1 - a) + 4 * a * Math.Pow(Math.Sin(angle / 2), 2);
        double decay = Math.Sqrt(.96);
        var window = new GapWindow(n);
        int start = 0, exponent = 0;
        double previous = 0, d1 = 0, y1 = 0, y2 = 0, norm = 0;
        for (int i = 0; i < output.Length; ++i)
        {
            double value = source[i];
            if (!double.IsFinite(value))
            {
                start = i + 1;
                d1 = y1 = y2 = norm = 0;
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

            // Trendflex is invariant to translation and a positive scale factor.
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
            double size = Math.Max(Math.Abs(d1),
                Math.Max(norm, Math.Max(Math.Abs(y1), Math.Abs(y2))));
            int power = diff == 0 ? int.MinValue : Math.ILogB(diff) + offset - exponent;
            if (size > 0) power = Math.Max(power, Math.ILogB(size));
            if (power != int.MinValue && (power > 350 || power < -350))
            {
                d1 = Math.ScaleB(d1, -power);
                y1 = Math.ScaleB(y1, -power);
                y2 = Math.ScaleB(y2, -power);
                norm = Math.ScaleB(norm, -power);
                window.Rescale(-power);
                exponent += power;
            }
            double d = diff == 0 || exponent == offset ? diff : Math.ScaleB(diff, offset - exponent);

            // y = F[i] - F[i-1]. The first two smoothed values are
            // the raw inputs. Starting with the fourth bar, apply the
            // filter to first differences to avoid cancellation at high prices.
            double y = age switch
            {
                1 => d,
                2 => gain * (.5 * d) - c * d1,
                _ => gain * (.5 * (d + d1)) + b * y1 + c * y2
            };
            d1 = d;
            y2 = y1;
            y1 = y;
            double gap = window.Push(y);
            if (age >= n)
            {
                // norm = 5 * RMS. Hypot avoids overflow and underflow
                // without imposing an absolute cutoff on small signals.
                norm = double.Hypot(gap, decay * norm);
                output[i] = norm == 0 ? 0 : 5 * (gap / norm);
            }
        }
        return output;
    }

    // F[i] minus the mean of F[i-1] ... F[i-n] is a weighted sum
    // of the last n changes with weights n/n, (n-1)/n, ..., 1/n.
    // Keep a growing prefix and the weighted suffix of the previous
    // n changes. Rebuilding at each boundary limits rounding drift.
    private sealed class GapWindow(int period)
    {
        private readonly double[] buffer = new double[period];
        private int count;
        private double sum, weighted;

        public void Reset() => (count, sum, weighted) = (0, 0, 0);

        public double Push(double value)
        {
            if (count == period)
            {
                double total = 0, suffix = 0;
                for (int j = period - 1; j > 0; --j)
                {
                    total += buffer[j];
                    suffix += total;
                    buffer[j] = suffix;
                }
                Reset();
            }
            weighted += period * value - sum;
            sum += value;
            buffer[count++] = value;
            double tail = count < period ? buffer[count] : 0;
            return (weighted + tail) / period;
        }

        public void Rescale(int power)
        {
            sum = Math.ScaleB(sum, power);
            weighted = Math.ScaleB(weighted, power);
            for (int i = 0; i < buffer.Length; i++)
                buffer[i] = Math.ScaleB(buffer[i], power);
        }
    }
}
