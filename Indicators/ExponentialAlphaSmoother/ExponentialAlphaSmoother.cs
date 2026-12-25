using System;
using System.Collections.Generic;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;
using TSLabIndicators;

[HandlerCategory("KaufmanIndicators")]
[BlockDescription(nameof(ExponentialAlphaSmoother))]
[BlockHelperDescription(nameof(ExponentialAlphaSmoother), Constants.Ru)]
[BlockHelperDescription(nameof(ExponentialAlphaSmoother), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.DOUBLE, false, "Source")]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class ExponentialAlphaSmoother : IHandler, IStreamHandler
{
    [BlockDescription(nameof(ExponentialAlphaSmoother) + "." + nameof(Alpha))]
    [BlockHelperDescription(nameof(ExponentialAlphaSmoother) + "." + nameof(Alpha), Constants.Ru)]
    [BlockHelperDescription(nameof(ExponentialAlphaSmoother) + "." + nameof(Alpha), Constants.En)]
    [HandlerParameter(true, "0.30", Min = "0.01", Max = "1.0", Step = "0.01")]
    public double Alpha { get; set; } = 0.30d;

    public IList<double> Execute(IList<double> source)
    {
        if (source == null || source.Count == 0)
            return Array.Empty<double>();

        var count = source.Count;
        var result = new double[count];
        var alpha = ClampAlpha(Alpha);

        result[0] = source[0];
        for (var i = 1; i < count; i++)
            result[i] = result[i - 1] + alpha * (source[i] - result[i - 1]);

        return result;
    }

    private static double ClampAlpha(double value)
    {
        if (double.IsNaN(value) || double.IsInfinity(value))
            return 0.30d;

        if (value < 0d)
            return 0d;

        if (value > 1d)
            return 1d;

        return value;
    }
}
