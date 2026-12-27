using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Индикаторы · TT")]
[LocalizedHandlerName("Standard Error Bands", "Полосы стандартной ошибки")]
[HelperName("Standard Error Bands", Language = Constants.En)]
[HelperName("Полосы стандартной ошибки", Language = Constants.Ru)]
[BlockDescription(nameof(StandardErrorBands))]
[BlockHelperDescription(nameof(StandardErrorBands), Constants.Ru)]
[BlockHelperDescription(nameof(StandardErrorBands), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.DOUBLE, false, "Price")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class StandardErrorBands : IStreamHandler
{
    [HelperName("Period", Constants.En)]
    [HelperName("Период", Constants.Ru)]
    [BlockDescription(nameof(StandardErrorBands) + "." + nameof(Length))]
    [BlockHelperDescription(nameof(StandardErrorBands) + "." + nameof(Length), Constants.Ru)]
    [BlockHelperDescription(nameof(StandardErrorBands) + "." + nameof(Length), Constants.En)]
    [HandlerParameter(true, "21", Min = "10", Max = "30", Step = "1")]
    public int Length { get; set; } = 21;

    [HelperName("Multiplier", Constants.En)]
    [HelperName("Множитель", Constants.Ru)]
    [BlockDescription(nameof(StandardErrorBands) + "." + nameof(BandsMultiplier))]
    [BlockHelperDescription(nameof(StandardErrorBands) + "." + nameof(BandsMultiplier), Constants.Ru)]
    [BlockHelperDescription(nameof(StandardErrorBands) + "." + nameof(BandsMultiplier), Constants.En)]
    [HandlerParameter(true, "2", Min = "0.5", Max = "3", Step = "0.5")]
    public double BandsMultiplier { get; set; } = 2;

    [HelperName("Line", Constants.En)]
    [HelperName("Линия", Constants.Ru)]
    [BlockDescription(nameof(StandardErrorBands) + "." + nameof(BandMode))]
    [BlockHelperDescription(nameof(StandardErrorBands) + "." + nameof(BandMode), Constants.Ru)]
    [BlockHelperDescription(nameof(StandardErrorBands) + "." + nameof(BandMode), Constants.En)]
    [HandlerParameter(true, "1", Min = "0", Max = "2", Step = "1", NotOptimized = true)]
    public int BandMode { get; set; } = 1;

    public IList<double> Execute(IList<double> source)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentOutOfRangeException.ThrowIfLessThan(Length, 3);
        if (BandMode is < 0 or > 2)
            throw new ArgumentOutOfRangeException(nameof(BandMode));
        if (!double.IsFinite(BandsMultiplier) || BandsMultiplier <= 0)
            throw new ArgumentOutOfRangeException(nameof(BandsMultiplier));

        var result = new double[source.Count];
        int valid = 0;
        double previous = double.NaN, older = double.NaN;
        for (int i = 0; i < result.Length; ++i)
        {
            valid = double.IsFinite(source[i]) ? valid + 1 : 0;
            if (valid < Length)
            {
                result[i] = double.NaN;
                previous = older = double.NaN;
                continue;
            }

            // Only the center is smoothed. Each endpoint comes from its own full window.
            var (endpoint, error) = RegressionWindow.Fit(source, i, Length);
            double center = previous + ((older - previous) + (endpoint - previous)) / 3;
            result[i] = BandMode switch
            {
                1 => center + BandsMultiplier * error,
                2 => center - BandsMultiplier * error,
                _ => center
            };
            older = previous;
            previous = endpoint;
        }
        return result;
    }
}
