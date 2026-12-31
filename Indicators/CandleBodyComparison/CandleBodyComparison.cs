using System.Globalization;
using System.Numerics;
using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Торговая математика · TT")]
[LocalizedHandlerName("Candle Body Comparison", "Сравнение тел свечей")]
[HelperName("Candle Body Comparison", Language = Constants.En)]
[HelperName("Сравнение тел свечей", Language = Constants.Ru)]
[BlockDescription(nameof(CandleBodyComparison))]
[BlockHelperDescription(nameof(CandleBodyComparison), Constants.Ru)]
[BlockHelperDescription(nameof(CandleBodyComparison), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.SECURITY, false, "Source")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class CandleBodyComparison : IBar2DoubleHandler
{
    [HelperName("Multiplier", Constants.En)]
    [HelperName("Коэффициент", Constants.Ru)]
    [BlockDescription(nameof(CandleBodyComparison) + "." + nameof(Coef))]
    [BlockHelperDescription(nameof(CandleBodyComparison) + "." + nameof(Coef), Constants.Ru)]
    [BlockHelperDescription(nameof(CandleBodyComparison) + "." + nameof(Coef), Constants.En)]
    [HandlerParameter(true, "2", Min = "1.5", Max = "3", Step = "0.1", EditorMin = "1.5", EditorMax = "3")]
    public double Coef { get; set; } = 2;

    public IList<double> Execute(ISecurity source)
    {
        ArgumentNullException.ThrowIfNull(source);
        // The panel can accumulate up to 6 * 2^-52 of error over 15 steps.
        double nearest = Math.Round(Coef, 1);
        double value = Math.Abs(Coef - nearest) <= 1.4e-15 ? nearest : Coef;
        if (!double.IsFinite(value) || value is < 1.5 or > 3)
            throw new ArgumentOutOfRangeException(nameof(Coef));

        var factor = Amount.From(value);
        var bars = source.Bars;
        var result = new double[bars.Count];
        Amount previous = default;
        bool havePrevious = false;
        for (int i = 0; i < result.Length; ++i)
        {
            var bar = bars[i];
            if (!double.IsFinite(bar.Open) || !double.IsFinite(bar.Close))
            {
                havePrevious = false;
                continue;
            }

            var body = Amount.Difference(Amount.From(bar.Open), Amount.From(bar.Close));
            if (havePrevious && body.Exceeds(previous, factor))
                result[i] = 1;
            previous = body;
            havePrevious = true;
        }
        return result;
    }

    // Use the shortest decimal that round-trips to the quote. Subtracting
    // doubles first would turn 100.2 - 100 > 2 * (100.1 - 100) into true.
    // Integer significands keep strict comparisons exact even for a one-ulp move.
    private readonly record struct Amount(BigInteger Units, int Exponent)
    {
        public static Amount From(double value)
        {
            Span<char> buffer = stackalloc char[32];
            if (!value.TryFormat(buffer, out int length, "R", CultureInfo.InvariantCulture))
                throw new InvalidOperationException();
            var text = buffer[..length];
            int exponent = 0;
            int separator = text.IndexOf('E');
            if (separator >= 0)
            {
                exponent = int.Parse(text[(separator + 1)..], CultureInfo.InvariantCulture);
                text = text[..separator];
            }

            long digits = 0;
            for (int i = text[0] == '-' ? 1 : 0; i < text.Length; ++i)
            {
                if (text[i] == '.') exponent -= text.Length - i - 1;
                else digits = digits * 10 + (text[i] - '0');
            }
            return new Amount(value < 0 ? -digits : digits, exponent);
        }

        private BigInteger InUnitsOf(int exponent) =>
            Exponent == exponent ? Units : Units * BigInteger.Pow(10, Exponent - exponent);

        public static Amount Difference(Amount a, Amount b)
        {
            int exponent = Math.Min(a.Exponent, b.Exponent);
            return new Amount(BigInteger.Abs(a.InUnitsOf(exponent) - b.InUnitsOf(exponent)), exponent);
        }

        public bool Exceeds(Amount previous, Amount factor)
        {
            var threshold = new Amount(previous.Units * factor.Units, previous.Exponent + factor.Exponent);
            int common = Math.Min(Exponent, threshold.Exponent);
            return InUnitsOf(common) > threshold.InUnitsOf(common);
        }
    }
}
