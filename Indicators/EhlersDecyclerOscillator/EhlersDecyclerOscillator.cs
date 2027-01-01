using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Индикаторы · TT")]
[LocalizedHandlerName("Decycler Spread (%)", "Разность линий Decycler (%)")]
[HelperName("Decycler Spread (%)", Language = Constants.En)]
[HelperName("Разность линий Decycler (%)", Language = Constants.Ru)]
[BlockDescription(nameof(EhlersDecyclerOscillator))]
[BlockHelperDescription(nameof(EhlersDecyclerOscillator), Constants.Ru)]
[BlockHelperDescription(nameof(EhlersDecyclerOscillator), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.DOUBLE, false, "Source")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class EhlersDecyclerOscillator : IStreamHandler
{
    [HelperName("Fast period", Constants.En)]
    [HelperName("Быстрый период", Constants.Ru)]
    [BlockDescription(nameof(EhlersDecyclerOscillator) + "." + nameof(FastPeriod))]
    [BlockHelperDescription(nameof(EhlersDecyclerOscillator) + "." + nameof(FastPeriod), Constants.Ru)]
    [BlockHelperDescription(nameof(EhlersDecyclerOscillator) + "." + nameof(FastPeriod), Constants.En)]
    [HandlerParameter(true, "30", Min = "2", Max = "200", Step = "1", EditorMin = "2")]
    public int FastPeriod { get; set; } = 30;

    [HelperName("Slow period", Constants.En)]
    [HelperName("Медленный период", Constants.Ru)]
    [BlockDescription(nameof(EhlersDecyclerOscillator) + "." + nameof(SlowPeriod))]
    [BlockHelperDescription(nameof(EhlersDecyclerOscillator) + "." + nameof(SlowPeriod), Constants.Ru)]
    [BlockHelperDescription(nameof(EhlersDecyclerOscillator) + "." + nameof(SlowPeriod), Constants.En)]
    [HandlerParameter(true, "60", Min = "3", Max = "201", Step = "1", EditorMin = "3")]
    public int SlowPeriod { get; set; } = 60;

    public IList<double> Execute(IList<double> source)
    {
        ArgumentNullException.ThrowIfNull(source);
        if (FastPeriod < 2)
            throw new ArgumentOutOfRangeException(nameof(FastPeriod));
        if (SlowPeriod <= FastPeriod)
            throw new ArgumentOutOfRangeException(nameof(SlowPeriod));

        var fast = new HighPass(FastPeriod);
        var slow = new HighPass(SlowPeriod);
        var result = new double[source.Count];
        double p1 = 0, p2 = 0, scale = 1;
        for (int i = 0; i < result.Length; i++)
        {
            double price = source[i];
            if (double.IsNaN(price))
                price = 0;
            // Keep the entire state in the same units when a large input first appears.
            if (scale == 1 && Math.Abs(price) > 1e290)
            {
                scale = Math.ScaleB(1, -64);
                p1 *= scale;
                p2 *= scale;
                fast.Rescale(scale);
                slow.Rescale(scale);
            }
            double x = price * scale;
            // The first two Decycler values equal the input for both periods.
            if (i >= 2)
            {
                double d = (x - p1) - (p1 - p2);
                // (x - HPfast) - (x - HPslow) = HPslow - HPfast.
                // Advance both filters even when the denominator is zero.
                double spread = slow.Next(d) - fast.Next(d);
                if (Math.Abs(price) > 1e-12)
                    result[i] = spread / x * 100;
            }
            p2 = p1;
            p1 = x;
        }
        return result;
    }

    private struct HighPass
    {
        private readonly double _b, _gain;
        private double _residual, _hp;

        public HighPass(int period)
        {
            var (sin, cos) = Math.SinCos(0.707 * 2 * Math.PI / period);
            _b = cos / (1 + sin);
            double k = (1 + _b) / 2;
            _gain = k * k;
        }

        public void Rescale(double scale)
        {
            _residual *= scale;
            _hp *= scale;
        }

        public double Next(double secondDifference)
        {
            // Same repeated pole and initialization as EhlersDecycler.
            _residual = Math.FusedMultiplyAdd(_b, _residual, _gain * secondDifference);
            _hp = Math.FusedMultiplyAdd(_b, _hp, _residual);
            return _hp;
        }
    }
}
