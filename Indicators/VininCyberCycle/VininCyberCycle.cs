using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Индикаторы · TT")]
[LocalizedHandlerName("Inverse Fisher Cyber Cycle", "Киберцикл с обратным преобразованием Фишера")]
[HelperName("Inverse Fisher Cyber Cycle", Language = Constants.En)]
[HelperName("Киберцикл с обратным преобразованием Фишера", Language = Constants.Ru)]
[BlockDescription(nameof(VininCyberCycle))]
[BlockHelperDescription(nameof(VininCyberCycle), Constants.Ru)]
[BlockHelperDescription(nameof(VininCyberCycle), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.DOUBLE, false, "Source")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class VininCyberCycle : IStreamHandler
{
    [HelperName("Filter coefficient", Constants.En)]
    [HelperName("Коэффициент фильтра", Constants.Ru)]
    [BlockDescription(nameof(VininCyberCycle) + "." + nameof(Alpha))]
    [BlockHelperDescription(nameof(VininCyberCycle) + "." + nameof(Alpha), Constants.Ru)]
    [BlockHelperDescription(nameof(VininCyberCycle) + "." + nameof(Alpha), Constants.En)]
    [HandlerParameter(true, "0.01", Min = "0.01", Max = "0.10", Step = "0.01", EditorMin = "0.01", EditorMax = "0.10", Name = "Alpha", NotOptimized = false)]
    public double Alpha { get; set; } = 0.01;

    [HelperName("Cycle scale", Constants.En)]
    [HelperName("Масштаб колебаний", Constants.Ru)]
    [BlockDescription(nameof(VininCyberCycle) + "." + nameof(Betta))]
    [BlockHelperDescription(nameof(VininCyberCycle) + "." + nameof(Betta), Constants.Ru)]
    [BlockHelperDescription(nameof(VininCyberCycle) + "." + nameof(Betta), Constants.En)]
    [HandlerParameter(true, "0.01", Min = "0.01", Max = "0.10", Step = "0.01", EditorMin = "0.01", EditorMax = "0.10", Name = "Betta", NotOptimized = false)]
    public double Betta { get; set; } = 0.01;

    public IList<double> Execute(IList<double> source)
    {
        if (source.Count == 0) return Array.Empty<double>();
        var output = new double[source.Count];
        double alpha = Coefficient(Alpha), betta = Coefficient(Betta);
        double r = 1 - alpha, gain = (1 - alpha / 2) * (1 - alpha / 2);

        // A power of two leaves headroom for opposite finite extremes
        // and the repeated pole (the smallest alpha is 0.01).
        const double scale = 4096;
        double p1 = 0, p2 = 0, p3 = 0, p4 = 0, p5 = 0;
        double cycle = 0, residual = 0;
        int valid = 0;
        for (int i = 0; i < output.Length; ++i)
        {
            double price = source[i];
            if (!double.IsFinite(price))
            {
                valid = 0;
                cycle = residual = 0;
                output[i] = double.NaN;
                continue;
            }

            double p = price / scale;
            ++valid;
            if (valid < 3)
                output[i] = double.NaN;
            else
            {
                if (valid < 7)
                {
                    // Seed from curvature on bars 3..6, never from a jump
                    // between a fictitious zero and the first price.
                    double seed = ((p - p1) - (p1 - p2)) / 4;
                    residual = seed - r * cycle;
                    cycle = seed;
                }
                else
                {
                    // Second difference of the 1-2-2-1 weighted mean.
                    // Updating C[i] - r*C[i-1] first factors the recurrence
                    // C[i] = gain*d + 2*r*C[i-1] - r*r*C[i-2].
                    double d = ((p - p2) - (p3 - p5)) / 6;
                    residual = gain * d + r * residual;
                    cycle = residual + r * cycle;
                }

                // Betta is a constant gain, so apply it after the linear
                // filter. Tanh stays finite even for very large arguments.
                output[i] = 100 * Math.Tanh(cycle * (betta * scale));
            }
            p5 = p4;
            p4 = p3;
            p3 = p2;
            p2 = p1;
            p1 = p;
        }
        return output;
    }

    private static double Coefficient(double value) =>
        double.IsFinite(value) ? Math.Clamp(value, 0.01, 0.10) : 0.01;
}
