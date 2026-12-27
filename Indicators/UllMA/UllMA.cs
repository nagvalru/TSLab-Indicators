using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Индикаторы · TT")]
[LocalizedHandlerName("Ultra Low Lag Moving Average (ULLMA)", "Скользящая средняя с малым запаздыванием (ULLMA)")]
[HelperName("Ultra Low Lag Moving Average (ULLMA)", Language = Constants.En)]
[HelperName("Скользящая средняя с малым запаздыванием (ULLMA)", Language = Constants.Ru)]
[BlockDescription(nameof(UllMA))]
[BlockHelperDescription(nameof(UllMA), Constants.Ru)]
[BlockHelperDescription(nameof(UllMA), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.DOUBLE, false, "Source")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class UllMA : IStreamHandler, IOneSourceHandler, IDoubleReturns
{
    private const int Length = 39;
    private static readonly double[][] Kernels =
        [Weights(1.25), Weights(2.5), Weights(3.75), Weights(6.25)];

    [HelperName("Filter type", Constants.En)]
    [HelperName("Тип фильтра", Constants.Ru)]
    [BlockDescription(nameof(UllMA) + "." + nameof(Type))]
    [BlockHelperDescription(nameof(UllMA) + "." + nameof(Type), Constants.Ru)]
    [BlockHelperDescription(nameof(UllMA) + "." + nameof(Type), Constants.En)]
    [HandlerParameter(true, "1", Min = "0", Max = "3", Step = "1", EditorMin = "0", EditorMax = "3", Name = "Type", NotOptimized = false)]
    public int Type { get; set; } = 1;

    private static double[] Weights(double cycles)
    {
        var weights = new double[Length];
        double sum = weights[0] = 1;
        // ULLMA feeds pi * cycles * lag / 39 into the normalized sinc,
        // which itself multiplies the argument by pi.
        for (int lag = 1; lag < Length; lag++)
        {
            double phase = Math.PI * Math.PI * cycles * lag / Length;
            weights[lag] = Math.Sin(phase) / phase;
            sum += weights[lag];
        }
        for (int lag = 0; lag < Length; lag++)
            weights[lag] /= sum;
        return weights;
    }

    public IList<double> Execute(IList<double> source)
    {
        ArgumentNullException.ThrowIfNull(source);
        if (source.Count == 0) return Array.Empty<double>();
        var output = new double[source.Count];
        var weights = Kernels[Math.Clamp(Type, 0, 3)];
        for (int i = 0; i < output.Length; i++)
        {
            double value = source[i];
            output[i] = double.IsFinite(value) ? value : double.NaN;
        }

        // Work backwards on a private copy. The first complete window ends
        // on bar 39. Centering the sum keeps a constant input exact.
        for (int i = output.Length - 1; i >= Length - 1; i--)
        {
            double current = output[i], delta = 0;
            for (int lag = 1; lag < Length; lag++)
                delta += weights[lag] * (output[i - lag] - current);
            double value = current + delta;
            if (!double.IsFinite(delta) && double.IsFinite(current))
            {
                double scaled = 0;
                for (int lag = 0; lag < Length; lag++)
                    scaled += weights[lag] * (output[i - lag] * 0.25);
                value = scaled * 4;
            }
            output[i] = value;
        }
        return output;
    }
}
