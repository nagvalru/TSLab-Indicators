using System.Globalization;
using System.Numerics;
using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Индикаторы · TT")]
[LocalizedHandlerName("Laguerre RSI by stage pair", "RSI Лагерра по паре ступеней")]
[HelperName("Laguerre RSI by stage pair", Language = Constants.En)]
[HelperName("RSI Лагерра по паре ступеней", Language = Constants.Ru)]
[BlockDescription(nameof(LaguerreRSIvar))]
[BlockHelperDescription(nameof(LaguerreRSIvar), Constants.Ru)]
[BlockHelperDescription(nameof(LaguerreRSIvar), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.DOUBLE, false, "Source")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class LaguerreRSIvar : IStreamHandler
{
    [HelperName("Gamma", Constants.En)]
    [HelperName("Гамма", Constants.Ru)]
    [BlockDescription(nameof(LaguerreRSIvar) + "." + nameof(Gamma))]
    [BlockHelperDescription(nameof(LaguerreRSIvar) + "." + nameof(Gamma), Constants.Ru)]
    [BlockHelperDescription(nameof(LaguerreRSIvar) + "." + nameof(Gamma), Constants.En)]
    [HandlerParameter(true, "0.6", Min = "0", Max = "1", Step = "0.1", EditorMin = "0", EditorMax = "1", Name = "Gamma")]
    public double Gamma { get; set; } = 0.6;

    [HelperName("Stage pair", Constants.En)]
    [HelperName("Пара ступеней", Constants.Ru)]
    [BlockDescription(nameof(LaguerreRSIvar) + "." + nameof(RSIDataLevel))]
    [BlockHelperDescription(nameof(LaguerreRSIvar) + "." + nameof(RSIDataLevel), Constants.Ru)]
    [BlockHelperDescription(nameof(LaguerreRSIvar) + "." + nameof(RSIDataLevel), Constants.En)]
    [HandlerParameter(true, "0", Min = "0", Max = "2", Step = "1", EditorMin = "0", EditorMax = "2", Name = "RSIDataLevel")]
    public int RSIDataLevel { get; set; } = 0;

    [HelperName("RSI period", Constants.En)]
    [HelperName("Период RSI", Constants.Ru)]
    [BlockDescription(nameof(LaguerreRSIvar) + "." + nameof(RSIPeriod))]
    [BlockHelperDescription(nameof(LaguerreRSIvar) + "." + nameof(RSIPeriod), Constants.Ru)]
    [BlockHelperDescription(nameof(LaguerreRSIvar) + "." + nameof(RSIPeriod), Constants.En)]
    [HandlerParameter(true, "8", Min = "1", Max = "20", Step = "1", EditorMin = "1", EditorMax = "20", Name = "RSIPeriod")]
    public int RSIPeriod { get; set; } = 8;

    [HelperName("Smoothing", Constants.En)]
    [HelperName("Сглаживание", Constants.Ru)]
    [BlockDescription(nameof(LaguerreRSIvar) + "." + nameof(Smooth))]
    [BlockHelperDescription(nameof(LaguerreRSIvar) + "." + nameof(Smooth), Constants.Ru)]
    [BlockHelperDescription(nameof(LaguerreRSIvar) + "." + nameof(Smooth), Constants.En)]
    [HandlerParameter(true, "true", NotOptimized = true, Name = "Smooth")]
    public bool Smooth { get; set; } = true;

    public IList<double> Execute(IList<double> source)
    {
        ArgumentNullException.ThrowIfNull(source);
        int n = RSIPeriod, pair = RSIDataLevel;
        bool smooth = Smooth;
        double g = Gamma;
        // Repeated steps of 0.1 in the control pane may overshoot 1 by a few ulps.
        double tick = Math.Round(g, 1);
        if (Math.Abs(g - tick) <= 4 * (Math.BitIncrement(1d) - 1d)) g = tick;
        if (!double.IsFinite(g) || g < 0 || g > 1)
            throw new ArgumentOutOfRangeException(nameof(Gamma));
        if (n is < 1 or > 20) throw new ArgumentOutOfRangeException(nameof(RSIPeriod));
        if (pair is < 0 or > 2) throw new ArgumentOutOfRangeException(nameof(RSIDataLevel));

        var result = new double[source.Count];
        Span<double> window = stackalloc double[n];
        int used = 0, index = 0, power = 0, start = 0;
        double previous = double.NaN, lag = 0, a = 0, b = 0, c = 0;
        double raw1 = 0, raw2 = 0;
        for (int i = 0; i < result.Length; ++i)
        {
            double price = source[i];
            if (!double.IsFinite(price))
            {
                result[i] = previous = double.NaN;
                continue;
            }

            // Start every segment with L0 = L1 = L2 = L3 = first price.
            // Zero total difference gives zero, including the first bar.
            if (double.IsNaN(previous) || g == 1)
            {
                start = i;
                previous = price;
                used = index = power = 0;
                raw1 = raw2 = lag = a = b = c = 0;
                continue;
            }

            double step = price - previous;
            if (power != 0 || !double.IsFinite(step) || Math.Abs(step) > 1e150 ||
                (step != 0 && Math.Abs(step) < 1e-150) ||
                (step == 0 && Math.Abs(lag) < 1e-150))
                step = Align(price, previous, ref power, ref lag, ref a, ref b, ref c, window[..used]);
            previous = price;

            // Store x-L0 and the differences a=L0-L1, b=L1-L2, c=L2-L3.
            // A change v of a stage changes the next stage by
            // (1-g) * old difference - g * v. This avoids subtracting
            // large, nearly equal stage values after a price jump.
            double prior = pair == 0 ? a : pair == 1 ? b : c;
            double v0 = (1 - g) * (lag + step);
            lag = g * (lag + step);
            double v1 = (1 - g) * a - g * v0;
            double v2 = (1 - g) * b - g * v1;
            a = v0 + g * (a + v0);
            b = v1 + g * (b + v1);
            c = v2 + g * (c + v2);

            // One pair across n bars. Re-summing at most 20 terms removes
            // expired large terms without leaving a residual in a quiet window.
            double diff = pair == 0 ? a : pair == 1 ? b : c;
            // A tiny positive rounding residual is a full 100 at period 1.
            // Recheck cancellation, without rounding away genuine small moves.
            double scale = Math.Abs(prior) * g + Math.Abs(step) * (1 - g);
            if (g > 0 && Math.Abs(diff) < scale * 1e-11)
                diff = ResolveDifference(source, start, i, g, pair, power);
            window[index] = diff;
            if (++index == n) index = 0;
            if (used < n) ++used;
            double up = 0, down = 0;
            foreach (double value in window[..used])
            {
                if (value > 0) up += value;
                else down -= value;
            }
            double raw = up + down == 0 ? 0 : 100 * (up / (up + down));
            result[i] = smooth ? (raw + 2 * raw1 + raw2) / 4 : raw;
            raw2 = raw1;
            raw1 = raw;
        }
        return result;
    }

    // Rare cancellation path. Use the decimal Gamma as entered and the exact
    // binary inputs. At bar t each Lk is stored in units of 2^-1074 / q^(t+k).
    private static double ResolveDifference(IList<double> source, int first, int last,
        double gamma, int pair, int power)
    {
        static BigInteger Units(double x)
        {
            long bits = BitConverter.DoubleToInt64Bits(Math.Abs(x));
            int exponent = (int)(bits >> 52);
            long fraction = bits & ((1L << 52) - 1);
            BigInteger n = exponent == 0 ? fraction :
                new BigInteger(fraction + (1L << 52)) << (exponent - 1);
            return x < 0 ? -n : n;
        }

        string[] parts = gamma.ToString("R", CultureInfo.InvariantCulture).Split('E');
        string digits = parts[0].Replace(".", "");
        int places = digits.Length - 1 - (parts.Length == 1 ? 0 : int.Parse(parts[1], CultureInfo.InvariantCulture));
        BigInteger p = BigInteger.Parse(digits, CultureInfo.InvariantCulture);
        BigInteger q = BigInteger.Pow(10, places);
        BigInteger factor = BigInteger.GreatestCommonDivisor(p, q);
        p /= factor;
        q /= factor;

        BigInteger q2 = q * q, denominator = 1;
        BigInteger a = Units(source[first]), b = a * q, c = b * q, d = c * q;
        for (int i = first + 1; i <= last; ++i)
        {
            BigInteger nextA = (q - p) * Units(source[i]) * denominator + p * a;
            BigInteger nextB = a * q2 + p * (b - nextA);
            BigInteger nextC = b * q2 + p * (c - nextB);
            d = c * q2 + p * (d - nextC);
            (a, b, c) = (nextA, nextB, nextC);
            denominator *= q;
        }

        BigInteger delta = pair == 0 ? a * q - b : pair == 1 ? b * q - c : c * q - d;
        if (delta.IsZero) return 0;
        denominator *= BigInteger.Pow(q, pair + 1);
        BigInteger mag = BigInteger.Abs(delta);
        int m = Math.Max(0, (int)mag.GetBitLength() - 62);
        int n = Math.Max(0, (int)denominator.GetBitLength() - 62);
        return delta.Sign * Math.ScaleB((double)(mag >> m) / (double)(denominator >> n),
            m - n - 1074 - power);
    }

    // A common binary scale cancels in the ratio. If the scale changes,
    // convert the previous n differences along with the filter state.
    private static double Align(double price, double previous, ref int power,
        ref double lag, ref double a, ref double b, ref double c, Span<double> window)
    {
        double step = price - previous;
        int offset = 0;
        if (!double.IsFinite(step))
        {
            step = price * 0.5 - previous * 0.5;
            offset = 1;
        }
        double size = Math.Max(Math.Max(Math.Abs(a), Math.Abs(b)), Math.Max(Math.Abs(lag), Math.Abs(c)));
        foreach (double value in window) size = Math.Max(size, Math.Abs(value));
        if (step == 0 && size == 0) return 0;
        int target = Math.Max(step == 0 ? int.MinValue : Math.ILogB(Math.Abs(step)) + offset,
            size == 0 ? int.MinValue : Math.ILogB(size) + power);
        if (target is >= -400 and <= 400) target = 0;
        if (target != power)
        {
            lag = Math.ScaleB(lag, power - target);
            a = Math.ScaleB(a, power - target);
            b = Math.ScaleB(b, power - target);
            c = Math.ScaleB(c, power - target);
            for (int j = 0; j < window.Length; ++j)
                window[j] = Math.ScaleB(window[j], power - target);
            power = target;
        }
        return Math.ScaleB(step, offset - target);
    }
}
