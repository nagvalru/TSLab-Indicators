using System.Numerics;
using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Индикаторы · TT")]
[LocalizedHandlerName("Ehlers Center of Gravity Oscillator", "Осциллятор центра тяжести Элерса")]
[HelperName("Ehlers Center of Gravity Oscillator", Language = Constants.En)]
[HelperName("Осциллятор центра тяжести Элерса", Language = Constants.Ru)]
[BlockDescription(nameof(EhlersCG_Oscillator))]
[BlockHelperDescription(nameof(EhlersCG_Oscillator), Constants.Ru)]
[BlockHelperDescription(nameof(EhlersCG_Oscillator), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.DOUBLE, false, "Source")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class EhlersCG_Oscillator : IStreamHandler
{
    [HelperName("Window length", Constants.En)]
    [HelperName("Длина окна", Constants.Ru)]
    [BlockDescription(nameof(EhlersCG_Oscillator) + "." + nameof(Length))]
    [BlockHelperDescription(nameof(EhlersCG_Oscillator) + "." + nameof(Length), Constants.Ru)]
    [BlockHelperDescription(nameof(EhlersCG_Oscillator) + "." + nameof(Length), Constants.En)]
    [HandlerParameter(true, "10", Min = "2", Max = "100", Step = "1", EditorMin = "2")]
    public int Length { get; set; } = 10;

    public IList<double> Execute(IList<double> source)
    {
        ArgumentNullException.ThrowIfNull(source);
        int n = Length;
        if (n < 2)
            throw new ArgumentOutOfRangeException(nameof(Length));

        var result = new double[source.Count];
        Array.Fill(result, double.NaN, 0, Math.Min(n - 1, source.Count));
        for (int i = n - 1; i < result.Length; i++)
        {
            double total = 0, weighted = 0, magnitude = 0;
            for (int k = 0; k < n; k++)
            {
                double x = source[i - k];
                if (double.IsNaN(x))
                    continue;

                magnitude += Math.Abs(x);
                total += x;
                weighted = Math.FusedMultiplyAdd(k + 1, x, weighted);
            }

            // Only a zero sum is singular. Avoid an absolute cutoff on small inputs.
            if (magnitude == 0)
                result[i] = 0;
            else if (!double.IsFinite(weighted) || !double.IsFinite(magnitude) ||
                     Math.Abs(total) <= magnitude * 0.001 ||
                     Math.Abs(weighted) <= magnitude * (n * 0.001))
                result[i] = ExactWindow(source, i, n);
            else
                result[i] = -weighted / total;
        }
        return result;
    }

    // Recover both sums in units of 2^-1074 after overflow or near cancellation.
    private static double ExactWindow(IList<double> source, int i, int n)
    {
        BigInteger total = 0, weighted = 0;
        for (int k = 0; k < n; k++)
        {
            double x = source[i - k];
            if (double.IsNaN(x) || x == 0)
                continue;
            if (!double.IsFinite(x))
                return double.NaN;

            long bits = BitConverter.DoubleToInt64Bits(x);
            int exponent = (int)((bits >> 52) & 2047);
            long mantissa = bits & 0x000fffffffffffffL;
            if (exponent != 0)
                mantissa |= 1L << 52;
            BigInteger term = (BigInteger)(bits < 0 ? -mantissa : mantissa) << Math.Max(0, exponent - 1);
            total += term;
            weighted += term * (k + 1);
        }

        if (total.IsZero || weighted.IsZero)
            return 0;

        BigInteger top = BigInteger.Abs(weighted), bottom = BigInteger.Abs(total);
        int a = Math.Max(0, (int)top.GetBitLength() - 62);
        int b = Math.Max(0, (int)bottom.GetBitLength() - 62);
        double ratio = (double)(top >> a) / (double)(bottom >> b);
        return -weighted.Sign * total.Sign * Math.ScaleB(ratio, a - b);
    }
}
