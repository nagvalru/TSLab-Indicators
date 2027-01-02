using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Индикаторы · TT")]
[LocalizedHandlerName("Ehlers Modified Optimum Elliptic Filter", "Модифицированный эллиптический фильтр Элерса")]
[HelperName("Ehlers Modified Optimum Elliptic Filter", Language = Constants.En)]
[HelperName("Модифицированный эллиптический фильтр Элерса", Language = Constants.Ru)]
[BlockDescription(nameof(EhlersModifiedOptimumEllipticFilter))]
[BlockHelperDescription(nameof(EhlersModifiedOptimumEllipticFilter), Constants.Ru)]
[BlockHelperDescription(nameof(EhlersModifiedOptimumEllipticFilter), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.DOUBLE, false, "Source")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class EhlersModifiedOptimumEllipticFilter : IStreamHandler
{
    public IList<double> Execute(IList<double> source)
    {
        ArgumentNullException.ThrowIfNull(source);
        var result = new double[source.Count];
        int start = 0;
        double p1 = 0, p2 = 0, p3 = 0, f1 = 0, f2 = 0;
        double scale = 1;
        for (int i = 0; i < result.Length; ++i)
        {
            double value = source[i];
            if (!double.IsFinite(value))
            {
                result[i] = double.NaN;
                start = i + 1;
                p1 = p2 = p3 = f1 = f2 = 0;
                scale = 1;
                continue;
            }

            // Scale prices and both feedback terms together before taking
            // differences. A power of two preserves all significand bits.
            if (Math.Abs(value) > 1e290 || scale != 1)
            {
                double history = Math.Max(Math.Max(Math.Abs(f1), Math.Abs(f2)),
                    Math.Max(Math.Abs(p1), Math.Max(Math.Abs(p2), Math.Abs(p3))));
                double next = Math.Abs(value) > 1e290 || history > 1e290 * scale ? 1.0 / 32 : 1;
                if (next != scale)
                {
                    double change = next / scale;
                    p1 *= change;
                    p2 *= change;
                    p3 *= change;
                    f1 *= change;
                    f2 *= change;
                    scale = next;
                }
            }

            double x = value * scale, filtered = x;
            // Keep the six initial observations of each continuous series.
            if (i - start >= 6)
            {
                // Ehlers, Optimal Detrending, July 2000, EasyLanguage formula.
                // X[t] = P[t] + (P[t] - P[t-1]). Center the recurrence at F[t-1]
                // so a constant series stays exactly constant, even at large prices.
                double d0 = (x - f1) + (x - p1);
                double d1 = (p1 - f1) + (p1 - p2);
                double d2 = (p2 - f1) + (p2 - p3);
                double delta = Math.FusedMultiplyAdd(0.13785, d0 + d2, 0.0007 * d1);
                filtered = f1 + Math.FusedMultiplyAdd(0.4867, f1 - f2, delta);
            }
            result[i] = i - start < 6 ? value : filtered / scale;
            f2 = f1;
            f1 = filtered;
            p3 = p2;
            p2 = p1;
            p1 = x;
        }
        return result;
    }
}
