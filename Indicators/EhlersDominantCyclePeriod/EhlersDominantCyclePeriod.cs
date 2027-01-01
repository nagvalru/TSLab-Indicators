using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Индикаторы · TT")]
[LocalizedHandlerName("Ehlers Dominant Cycle Period", "Период преобладающего цикла Элерса")]
[HelperName("Ehlers Dominant Cycle Period", Language = Constants.En)]
[HelperName("Период преобладающего цикла Элерса", Language = Constants.Ru)]
[BlockDescription(nameof(EhlersDominantCyclePeriod))]
[BlockHelperDescription(nameof(EhlersDominantCyclePeriod), Constants.Ru)]
[BlockHelperDescription(nameof(EhlersDominantCyclePeriod), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.DOUBLE, false, "Source")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class EhlersDominantCyclePeriod : IStreamHandler
{
    public IList<double> Execute(IList<double> source)
    {
        ArgumentNullException.ThrowIfNull(source);
        var periods = new double[source.Count];
        if (periods.Length == 0)
            return periods;

        Span<double> prices = stackalloc double[10];
        var detrended = new HilbertFilter();
        var inPhase = new HilbertFilter();
        var quadrature = new HilbertFilter();
        double period = 10, re = 0, im = 0, previousI = 0, previousQ = 0;
        int exponent = 0;
        bool scaled = false;

        for (int i = 0; i < periods.Length; i++)
        {
            double price = source[i];
            if (double.IsNaN(price))
                price = 0;

            // Normalize before products are formed. Only data up to this bar may set the scale.
            if (price != 0 && double.IsFinite(price))
            {
                int next = Math.ILogB(price);
                if (!scaled || next > exponent + 128)
                {
                    if (scaled)
                    {
                        int shift = exponent - next;
                        for (int j = 0; j < prices.Length; j++)
                            prices[j] = Math.ScaleB(prices[j], shift);
                        detrended.Rescale(shift);
                        inPhase.Rescale(shift);
                        quadrature.Rescale(shift);
                        previousI = Math.ScaleB(previousI, shift);
                        previousQ = Math.ScaleB(previousQ, shift);
                        re = Math.ScaleB(re, 2 * shift);
                        im = Math.ScaleB(im, 2 * shift);
                    }
                    exponent = next;
                    scaled = true;
                }
            }

            double x = Math.ScaleB(price, -exponent);
            if (i == 0)
                prices.Fill(x);
            else
                prices[..9].CopyTo(prices[1..]);
            prices[0] = x;

            // Difference the prices before smoothing. Extending the first price backwards
            // prevents the initial level of a constant series from creating a phantom cycle.
            double gain = 0.075 * period + 0.54;
            double d = (0.0962 * Difference(prices, 0, 6)
                      + 0.5769 * Difference(prices, 2, 4)) * gain;
            double i1 = detrended.ThreeBarsAgo;
            double q1 = detrended.Push(d, gain);
            double jI = inPhase.Push(i1, gain);
            double jQ = quadrature.Push(q1, gain);
            double currentI = 0.2 * (i1 - jQ) + 0.8 * previousI;
            double currentQ = 0.2 * (q1 + jI) + 0.8 * previousQ;

            // Homodyne discriminator: smooth the product with the conjugate of the prior sample.
            re = 0.2 * (currentI * previousI + currentQ * previousQ) + 0.8 * re;
            im = 0.2 * (currentI * previousQ - currentQ * previousI) + 0.8 * im;
            previousI = currentI;
            previousQ = currentQ;

            // Relative guard: changing price units must not turn a valid phase into zero.
            double magnitude = Math.Max(Math.Abs(re), Math.Abs(im));
            if (Math.Min(Math.Abs(re), Math.Abs(im)) > 1e-12 * magnitude)
            {
                double estimate = 2 * Math.PI / Math.Atan2(im, re);
                estimate = Math.Clamp(estimate, 0.67 * period, 1.5 * period);
                period = 0.2 * Math.Clamp(estimate, 6, 50) + 0.8 * period;
            }
            periods[i] = period;
        }
        return periods;
    }

    private static double Difference(ReadOnlySpan<double> p, int a, int b) =>
        (4 * (p[a] - p[b]) + 3 * (p[a + 1] - p[b + 1])
         + 2 * (p[a + 2] - p[b + 2]) + (p[a + 3] - p[b + 3])) / 10;

    private struct HilbertFilter
    {
        private double _lag1, _lag2, _lag3, _lag4, _lag5, _lag6;
        public readonly double ThreeBarsAgo => _lag3;

        public double Push(double value, double gain)
        {
            double result = (0.0962 * (value - _lag6) + 0.5769 * (_lag2 - _lag4)) * gain;
            (_lag6, _lag5, _lag4, _lag3, _lag2, _lag1) = (_lag5, _lag4, _lag3, _lag2, _lag1, value);
            return result;
        }

        public void Rescale(int shift)
        {
            _lag1 = Math.ScaleB(_lag1, shift);
            _lag2 = Math.ScaleB(_lag2, shift);
            _lag3 = Math.ScaleB(_lag3, shift);
            _lag4 = Math.ScaleB(_lag4, shift);
            _lag5 = Math.ScaleB(_lag5, shift);
            _lag6 = Math.ScaleB(_lag6, shift);
        }
    }
}
