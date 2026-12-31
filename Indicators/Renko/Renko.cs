using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Торговая математика · TT")]
[LocalizedHandlerName("Renko Brick Midpoint", "Середина блока Ренко")]
[HelperName("Renko Brick Midpoint", Language = Constants.En)]
[HelperName("Середина блока Ренко", Language = Constants.Ru)]
[BlockDescription(nameof(Renko))]
[BlockHelperDescription(nameof(Renko), Constants.Ru)]
[BlockHelperDescription(nameof(Renko), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.SECURITY, false, "Source")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class Renko : IBar2DoubleHandler
{
    [HelperName("Brick size", Constants.En)]
    [HelperName("Размер блока", Constants.Ru)]
    [BlockDescription(nameof(Renko) + "." + nameof(Range))]
    [BlockHelperDescription(nameof(Renko) + "." + nameof(Range), Constants.Ru)]
    [BlockHelperDescription(nameof(Renko) + "." + nameof(Range), Constants.En)]
    [HandlerParameter(true, "500", Min = "1", Max = "10000", Step = "500", EditorMin = "1", EditorMax = "10000")]
    public double Range { get; set; } = 500;

    public IList<double> Execute(ISecurity source)
    {
        var close = source.ClosePrices;
        int length = close.Count;
        if (length == 0) return Array.Empty<double>();
        double size = Range;
        if (!double.IsFinite(size) || size < 1 || size > 10000)
            throw new ArgumentOutOfRangeException(nameof(Range));

        // Use the decimal price grid to keep exact touches stable when an
        // offset crosses a power of two. Compare the close at full precision.
        var result = new double[length];
        decimal brick = GridValue(size);
        decimal threshold = 1.5m * brick;
        decimal center = 0;
        double level = double.NaN, upper = 0, lower = 0;
        for (int i = 0; i < length; i++)
        {
            double price = close[i];
            if (double.IsFinite(price))
            {
                if (double.IsNaN(level))
                    center = GridValue(price);
                else if (price >= upper || price <= lower)
                {
                    // Advance all crossed bricks at once. Correct a quotient
                    // rounded across an edge by checking the edge itself.
                    int side = price > level ? 1 : -1;
                    decimal step = side * brick;
                    decimal count = (decimal)Math.Floor((price - level) / (side * size) - 0.5);
                    decimal next = center + count * step;
                    if (side * (price - (double)(next + step / 2)) < 0)
                        next -= step;
                    else if (side * (price - (double)(next + side * threshold)) >= 0)
                        next += step;
                    center = next;
                }
                else
                {
                    result[i] = level;
                    continue;
                }

                level = (double)center;
                upper = (double)(center + threshold);
                lower = (double)(center - threshold);
            }
            result[i] = level;
        }
        return result;
    }

    private static decimal GridValue(double value) =>
        decimal.Parse(value.ToString("R", System.Globalization.CultureInfo.InvariantCulture),
            System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture);
}
