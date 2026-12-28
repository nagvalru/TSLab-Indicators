using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Индикаторы · TT")]
[LocalizedHandlerName("Regularized Momentum", "Регуляризованный моментум")]
[HelperName("Regularized Momentum", Language = Constants.En)]
[HelperName("Регуляризованный моментум", Language = Constants.Ru)]
[BlockDescription(nameof(MomentumReg))]
[BlockHelperDescription(nameof(MomentumReg), Constants.Ru)]
[BlockHelperDescription(nameof(MomentumReg), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.DOUBLE, false, "Source")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class MomentumReg : IStreamHandler, IOneSourceHandler, IDoubleReturns
{
    [HelperName("Regularization factor", Constants.En)]
    [HelperName("Коэффициент регуляризации", Constants.Ru)]
    [BlockDescription(nameof(MomentumReg) + "." + nameof(Lambda))]
    [BlockHelperDescription(nameof(MomentumReg) + "." + nameof(Lambda), Constants.Ru)]
    [BlockHelperDescription(nameof(MomentumReg) + "." + nameof(Lambda), Constants.En)]
    [HandlerParameter(true, "5", Min = "0", Max = "20", Step = "1", EditorMin = "0", EditorMax = "20", Name = "Lambda", NotOptimized = false)]
    public int Lambda { get; set; } = 5;

    [HelperName("Smoothing period", Constants.En)]
    [HelperName("Период сглаживания", Constants.Ru)]
    [BlockDescription(nameof(MomentumReg) + "." + nameof(MomPeriod))]
    [BlockHelperDescription(nameof(MomentumReg) + "." + nameof(MomPeriod), Constants.Ru)]
    [BlockHelperDescription(nameof(MomentumReg) + "." + nameof(MomPeriod), Constants.En)]
    [HandlerParameter(true, "10", Min = "2", Max = "20", Step = "1", EditorMin = "2", EditorMax = "20", Name = "MomPeriod", NotOptimized = false)]
    public int MomPeriod { get; set; } = 10;

    public IList<double> Execute(IList<double> source)
    {
        ArgumentNullException.ThrowIfNull(source);
        if (source.Count == 0) return Array.Empty<double>();

        var result = new double[source.Count];
        double alpha = 2.0 / (Math.Clamp(MomPeriod, 2, 20) + 1);
        double lambda = Math.Clamp(Lambda, 0, 20);
        double previous = 0, lastChange = 0;
        int valid = 0;
        for (int i = 0; i < result.Length; ++i)
        {
            double price = source[i];
            if (!double.IsFinite(price))
            {
                valid = 0;
                result[i] = double.NaN;
                continue;
            }

            // Seed with three prices. The difference form preserves a constant series exactly.
            double current = valid < 3
                ? price
                : previous + (alpha * (price - previous) + lambda * lastChange) / (1 + lambda);
            if (!double.IsFinite(current))
            {
                valid = 0;
                result[i] = double.NaN;
                continue;
            }

            lastChange = valid == 0 ? 0 : current - previous;
            previous = current;
            ++valid;

            // Satchwell's denominator is the current average. Report the ratio as a percentage.
            double momentum = current == 0 ? double.NaN : 100 * (lastChange / current);
            result[i] = double.IsFinite(momentum) ? momentum : double.NaN;
        }
        return result;
    }
}
