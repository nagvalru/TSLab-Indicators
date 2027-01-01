using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Индикаторы · TT")]
[LocalizedHandlerName("Ehlers Adaptive Cyber Cycle", "Адаптивный киберцикл Элерса")]
[HelperName("Ehlers Adaptive Cyber Cycle", Language = Constants.En)]
[HelperName("Адаптивный киберцикл Элерса", Language = Constants.Ru)]
[BlockDescription(nameof(EhlersAdaptiveCyberCycle))]
[BlockHelperDescription(nameof(EhlersAdaptiveCyberCycle), Constants.Ru)]
[BlockHelperDescription(nameof(EhlersAdaptiveCyberCycle), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.DOUBLE, false, "Source")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class EhlersAdaptiveCyberCycle : IStreamHandler
{
    public IList<double> Execute(IList<double> source)
    {
        ArgumentNullException.ThrowIfNull(source);
        var cycle = new double[source.Count];
        if (cycle.Length == 0)
            return cycle;

        var smoothFilter = new HilbertFilter();
        var detrenderFilter = new HilbertFilter();
        var inPhaseFilter = new HilbertFilter();
        var quadratureFilter = new HilbertFilter();
        double period = 10, re = 0, im = 0, previousI = 0, previousQ = 0;
        double p1 = Price(0), p2 = p1, p3 = p1, p4 = p1, p5 = p1;

        for (int i = 0; i < cycle.Length; i++)
        {
            double p = Price(i);
            double adjustment = 0.075 * period + 0.54;
            double weighted = (4 * p + 3 * p1 + 2 * p2 + p3) / 10;
            double detrender = smoothFilter.Push(weighted, adjustment);
            double inPhase = detrenderFilter.ThreeBarsAgo;
            double quadrature = detrenderFilter.Push(detrender, adjustment);
            double jI = inPhaseFilter.Push(inPhase, adjustment);
            double jQ = quadratureFilter.Push(quadrature, adjustment);
            double rawI = inPhase - jQ, rawQ = quadrature + jI;
            double currentI = i == 0 ? rawI : 0.2 * rawI + 0.8 * previousI;
            double currentQ = i == 0 ? rawQ : 0.2 * rawQ + 0.8 * previousQ;

            // Multiply by the conjugate of the adjacent sample to measure the phase change.
            re = 0.2 * (currentI * previousI + currentQ * previousQ) + 0.8 * re;
            // Before lag 2 enters the Hilbert filter the first two phasors are
            // collinear. Their cross product is exactly zero regardless of scale.
            if (i >= 2)
                im = 0.2 * (currentI * previousQ - currentQ * previousI) + 0.8 * im;
            previousI = currentI;
            previousQ = currentQ;

            double estimate = Math.Abs(im) > 1e-12 && Math.Abs(re) > 1e-12
                ? 2 * Math.PI / Math.Atan2(im, re) : period;
            estimate = Math.Clamp(estimate, 0.67 * period, 1.5 * period);
            period = 0.2 * Math.Clamp(estimate, 6, 50) + 0.8 * period;

            if (i < 7)
            {
                cycle[i] = ((p - p1) - (p1 - p2)) / 4;
            }
            else
            {
                double alpha = Math.Clamp(2 / (period + 1), 0.05, 0.5);
                double gain = 1 - alpha / 2, decay = 1 - alpha;
                // The second difference of the [1,2,2,1]/6 smoother factors as
                // (1 - lag^2)(1 - lag^3)/6. Subtract prices before averaging.
                double change = ((p - p2) - (p3 - p5)) / 6;
                cycle[i] = gain * gain * change + 2 * decay * cycle[i - 1]
                         - decay * decay * cycle[i - 2];
            }

            p5 = p4;
            p4 = p3;
            p3 = p2;
            p2 = p1;
            p1 = p;
        }

        return cycle;

        double Price(int index)
        {
            double value = source[index];
            return double.IsNaN(value) ? 0 : value;
        }
    }

    private struct HilbertFilter
    {
        private double _lag1, _lag2, _lag3, _lag4, _lag5, _lag6;
        public readonly double ThreeBarsAgo => _lag3;

        public double Push(double value, double adjustment)
        {
            double result = (0.0962 * value + 0.5769 * _lag2 - 0.5769 * _lag4 - 0.0962 * _lag6) * adjustment;
            _lag6 = _lag5;
            _lag5 = _lag4;
            _lag4 = _lag3;
            _lag3 = _lag2;
            _lag2 = _lag1;
            _lag1 = value;
            return result;
        }
    }
}
