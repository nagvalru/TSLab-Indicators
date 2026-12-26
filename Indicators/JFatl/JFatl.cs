using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Индикаторы · TT")]
[LocalizedHandlerName("Smoothed Fast Trend Line (JFatl)", "Сглаженная быстрая линия тренда (JFatl)")]
[HelperName("Smoothed Fast Trend Line (JFatl)", Language = Constants.En)]
[HelperName("Сглаженная быстрая линия тренда (JFatl)", Language = Constants.Ru)]
[BlockDescription(nameof(JFatl))]
[BlockHelperDescription(nameof(JFatl), Constants.Ru)]
[BlockHelperDescription(nameof(JFatl), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.DOUBLE, false, "Source")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class JFatl : IStreamHandler, IOneSourceHandler, IDoubleReturns
{
    [HelperName("Period", Constants.En)]
    [HelperName("Период", Constants.Ru)]
    [BlockDescription(nameof(JFatl) + "." + nameof(Length))]
    [BlockHelperDescription(nameof(JFatl) + "." + nameof(Length), Constants.Ru)]
    [BlockHelperDescription(nameof(JFatl) + "." + nameof(Length), Constants.En)]
    [HandlerParameter(true, "5", Min = "1", Max = "50", Step = "1", EditorMin = "1", EditorMax = "50", Name = "Length", NotOptimized = false)]
    public int Length { get; set; } = 5;

    [HelperName("Phase", Constants.En)]
    [HelperName("Фаза", Constants.Ru)]
    [BlockDescription(nameof(JFatl) + "." + nameof(Phase))]
    [BlockHelperDescription(nameof(JFatl) + "." + nameof(Phase), Constants.Ru)]
    [BlockHelperDescription(nameof(JFatl) + "." + nameof(Phase), Constants.En)]
    [HandlerParameter(true, "100", Min = "-100", Max = "100", Step = "10", EditorMin = "-100", EditorMax = "100", Name = "Phase", NotOptimized = false)]
    public int Phase { get; set; } = 100;

    // The legacy implementation seeds the smoother with 39 copies of bar 39.
    // Keep that private seed once it is known. Never write it into past bars.
    public IList<double> Execute(IList<double> source)
    {
        ArgumentNullException.ThrowIfNull(source);
        int period = Math.Clamp(Length, 1, 50);
        int phase = Math.Clamp(Phase, -100, 100);
        var values = new double[source.Count];
        ReadOnlySpan<double> weights = FastAdaptiveTrendLine.Weights;
        int first = 0;
        for (int end = 0; end <= values.Length; end++)
        {
            if (end < values.Length)
            {
                double input = source[end];
                if (double.IsFinite(input))
                {
                    values[end] = input;
                    continue;
                }
                values[end] = double.NaN;
            }
            var segment = values.AsSpan(first, end - first);
            // Work backwards: each weighted sum still sees only unfiltered inputs.
            for (int i = segment.Length - 1; i >= weights.Length; i--)
            {
                double sum = 0;
                for (int k = 0; k < weights.Length; k++)
                    sum += weights[k] * segment[i - k];
                segment[i] = sum;
            }
            if (segment.Length > period + 60)
                PhaseSmoother.Apply(segment, period, phase, weights.Length);
            first = end + 1;
        }
        return values;
    }
}

// Adaptive smoothing of a contiguous finite series. The optional constant
// seed is internal to the FATL calculation and never backfills its output.
internal static class PhaseSmoother
{
    internal static void Apply(Span<double> data, int length, int phase, int seedBars)
    {
        double half = Math.Max(1e-10, (length - 1) / 2.0);
        double ceiling = Math.Max(0, Math.Log(Math.Sqrt(half)) / Math.Log(2) + 2);
        double power = Math.Max(0.5, ceiling - 2);
        double lag = Math.Sqrt(half) * ceiling;
        double decay = lag / (lag + 1);
        double beta = 0.9 * half / (0.9 * half + 2);
        double gain = 1.5 + phase / 100.0;
        double high = 0, low = 0, filtered = 0, residual = 0, speed = 0, line = 0;
        Span<double> window = stackalloc double[10];
        Span<double> past = stackalloc double[127];
        Span<double> ordered = stackalloc double[127];
        window.Clear();
        ordered.Clear();
        double total = 0, middle = 0;
        // First 30 samples after Length are passed through. Another 30
        // samples train the envelope and supply the initial velocity.
        for (int i = length + 30; i < data.Length; ++i)
        {
            int age = i - length - 30;
            double value = data[Math.Max(i, seedBars - 1)];
            double up = value - high, down = value - low;
            double gap = Math.Max(Math.Abs(up), Math.Abs(down));
            int slot = age % 10;
            double amplitude = gap + 1e-10;
            total = total + amplitude - window[slot];
            window[slot] = amplitude;
            double mean = total / Math.Min(10, age + 1);
            int k = age % 127;
            int remove = age < 127 ? age : Rank(ordered, past[k], false);
            past[k] = mean;
            int insert = Rank(ordered, mean, true);
            if (insert > remove) insert--;
            // Keep the historical rank convention, including the zero-filled
            // warm-up buffer. The central 65 ranks include 32 through 96.
            if (age >= 127)
            {
                if (insert >= 31 && insert <= 95) middle += mean;
                else if (insert < 31 && remove >= 31) middle += ordered[30];
                else if (insert > 95 && remove <= 95) middle += ordered[96];

                if (remove >= 31 && remove <= 95) middle -= ordered[remove];
                else if (remove < 31 && insert >= 31) middle -= ordered[31];
                else if (remove > 95 && insert <= 95) middle -= ordered[95];
            }
            if (remove < insert)
                ordered.Slice(remove + 1, insert - remove).CopyTo(ordered[remove..]);
            else if (insert < remove)
                ordered.Slice(insert, remove - insert).CopyTo(ordered[(insert + 1)..]);
            ordered[insert] = mean;
            if (age < 127)
            {
                middle = 0;
                for (int j = 31; j <= Math.Min(95, age); j++) middle += ordered[j];
            }

            double exponent = 1;
            double factor = decay;
            if (age >= 30)
            {
                double normal = middle / Math.Max(1, Math.Min(65, age - 30));
                double ratio = normal > 0 ? Math.Pow(gap / normal, power) : ceiling;
                exponent = Math.Max(1, Math.Min(ceiling, ratio));
                factor = Math.Pow(decay, Math.Sqrt(exponent));
            }
            high = up > 0 ? value : value - up * factor;
            low = down < 0 ? value : value - down * factor;
            if (age < 30)
            {
                if (age == 29)
                {
                    filtered = line = value;
                    int a = Math.Max(1, (int)Math.Floor(lag));
                    int b = Math.Max(1, (int)Math.Ceiling(lag));
                    double mix = a == b ? 1 : lag - a;
                    double near = data[Math.Max(seedBars - 1, i - Math.Min(a, 29))];
                    double far = data[Math.Max(seedBars - 1, i - Math.Min(b, 29))];
                    speed = (value - near) * (1 - mix) / a + (value - far) * mix / b;
                }
                continue;
            }

            double alpha = Math.Pow(beta, exponent);
            filtered = (1 - alpha) * value + alpha * filtered;
            residual = (value - filtered) * (1 - beta) + beta * residual;
            double target = filtered + gain * residual;
            double square = alpha * alpha;
            speed = (target - line) * (1 - 2 * alpha + square) + square * speed;
            line += speed;
            data[i] = line;
        }
    }

    // Binary rank search in the 127-slot window. Equal values are
    // interchangeable. On insertion the upper end may be one past the array.
    private static int Rank(ReadOnlySpan<double> values, double key, bool inserting)
    {
        int position = 63;
        for (int step = 32; step != 0; step >>= 1)
        {
            if (values[position] < key) position += step;
            else if (inserting ? values[position - 1] > key : values[position] > key)
                position -= step;
            else break;
        }
        return inserting && position == 126 && values[position] < key ? 127 : position;
    }
}
