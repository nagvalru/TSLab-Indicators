using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Индикаторы · TT")]
[LocalizedHandlerName("EMA of Absolute Changes", "EMA абсолютного изменения")]
[HelperName("EMA of Absolute Changes", Language = Constants.En)]
[HelperName("EMA абсолютного изменения", Language = Constants.Ru)]
[BlockDescription(nameof(AbsoluteChangeEMA))]
[BlockHelperDescription(nameof(AbsoluteChangeEMA), Constants.Ru)]
[BlockHelperDescription(nameof(AbsoluteChangeEMA), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.DOUBLE, false, "Source")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class AbsoluteChangeEMA : IDouble2DoubleHandler, IStreamHandler
{
    [HelperName("Period", Constants.En)]
    [HelperName("Период", Constants.Ru)]
    [BlockDescription(nameof(AbsoluteChangeEMA) + "." + nameof(Period))]
    [BlockHelperDescription(nameof(AbsoluteChangeEMA) + "." + nameof(Period), Constants.Ru)]
    [BlockHelperDescription(nameof(AbsoluteChangeEMA) + "." + nameof(Period), Constants.En)]
    [HandlerParameter(true, "14", Min = "5", Max = "100", Step = "5", EditorMin = "5", EditorMax = "100", Name = "Period", NotOptimized = false)]
    public int Period { get; set; } = 14;

    public IList<double> Execute(IList<double> source)
    {
        ArgumentNullException.ThrowIfNull(source);
        int period = Period;
        if (period is < 5 or > 100)
            throw new ArgumentOutOfRangeException(nameof(Period));

        var result = new double[source.Count];
        double weight = 2.0 / (period + 1);
        double previous = double.NaN, mean = 0;
        bool scaled = false;
        for (int i = 0; i < result.Length; i++)
        {
            double current = source[i];
            if (!double.IsFinite(current))
            {
                result[i] = double.NaN;
                previous = double.NaN;
                continue;
            }

            // A new segment has no preceding sample. Never measure a move across a gap.
            if (!double.IsFinite(previous))
            {
                mean = 0;
                scaled = false;
            }
            else
            {
                double change = Math.Abs(current - previous);
                if (scaled || double.IsInfinity(change))
                {
                    // Opposite signs can overflow the difference even with finite inputs.
                    // Keep the average at half scale until its full value fits again.
                    if (!scaled) mean *= 0.5;
                    double half = Math.Abs(current * 0.5 - previous * 0.5);
                    mean += weight * (half - mean);
                    scaled = mean > double.MaxValue * 0.5;
                    if (!scaled) mean *= 2;
                }
                else
                {
                    mean += weight * (change - mean);
                }
            }

            result[i] = scaled ? double.PositiveInfinity : mean;
            previous = current;
        }
        return result;
    }
}
