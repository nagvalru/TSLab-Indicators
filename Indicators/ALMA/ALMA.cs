using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Индикаторы · TT")]
[LocalizedHandlerName("ALMA (vvTSLtools)", "ALMA (vvTSLtools)")]
[HelperName("ALMA (vvTSLtools)", Language = Constants.En)]
[HelperName("ALMA (vvTSLtools)", Language = Constants.Ru)]
[BlockDescription(nameof(ALMA))]
[BlockHelperDescription(nameof(ALMA), Constants.Ru)]
[BlockHelperDescription(nameof(ALMA), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.DOUBLE, false, "Source")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class ALMA : IStreamHandler
{
    [HelperName("Period", Constants.En)]
    [HelperName("Период", Constants.Ru)]
    [BlockDescription(nameof(ALMA) + "." + nameof(ALMAperiod))]
    [BlockHelperDescription(nameof(ALMA) + "." + nameof(ALMAperiod), Constants.Ru)]
    [BlockHelperDescription(nameof(ALMA) + "." + nameof(ALMAperiod), Constants.En)]
    [HandlerParameter(true, "9", Min = "3", Max = "50", Step = "1")]
    public int ALMAperiod { get; set; } = 9;

    [HelperName("Offset", Constants.En)]
    [HelperName("Смещение", Constants.Ru)]
    [BlockDescription(nameof(ALMA) + "." + nameof(Offset))]
    [BlockHelperDescription(nameof(ALMA) + "." + nameof(Offset), Constants.Ru)]
    [BlockHelperDescription(nameof(ALMA) + "." + nameof(Offset), Constants.En)]
    [HandlerParameter(true, "1", Min = "0", Max = "1", Step = "0.05")]
    public double Offset { get; set; } = 1;

    [HelperName("Sigma", Constants.En)]
    [HelperName("Сигма", Constants.Ru)]
    [BlockDescription(nameof(ALMA) + "." + nameof(Sigma))]
    [BlockHelperDescription(nameof(ALMA) + "." + nameof(Sigma), Constants.Ru)]
    [BlockHelperDescription(nameof(ALMA) + "." + nameof(Sigma), Constants.En)]
    [HandlerParameter(true, "6.0", Min = "1", Max = "10", Step = "1")]
    public double Sigma { get; set; } = 6;

    public IList<double> Execute(IList<double> source)
    {
        if (source is null || source.Count == 0) return Array.Empty<double>();
        int period = ALMAperiod;
        var result = new double[source.Count];
        if (period <= 0 || period >= result.Length) return result;

        // vvTSLtools indexes weights from the oldest sample and floors the center.
        double center = Math.Floor(Offset * (period - 1));
        double width = period / Sigma;
        double denominator = 2.0 * width * width;
        var weights = new double[period];
        double sum = 0;
        for (int j = 0; j < period; j++)
        {
            double distance = j - center;
            weights[j] = Math.Exp(-(distance * distance) / denominator);
            sum += weights[j];
        }
        for (int j = 0; j < period; j++) weights[j] /= sum;

        // Keep the original extra leading zero. The first window spans indices 1..period.
        for (int i = period; i < result.Length; i++)
        {
            double value = 0;
            int first = i - period + 1;
            for (int j = 0; j < period; j++)
                value += weights[j] * source[first + j];
            result[i] = double.IsFinite(value) ? value : double.NaN;
        }
        return result;
    }
}
