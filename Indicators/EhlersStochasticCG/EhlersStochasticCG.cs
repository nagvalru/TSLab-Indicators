using System.Numerics;
using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Индикаторы · TT")]
[LocalizedHandlerName("Ehlers Stochastic CG", "Стохастик центра тяжести Элерса")]
[HelperName("Ehlers Stochastic CG", Language = Constants.En)]
[HelperName("Стохастик центра тяжести Элерса", Language = Constants.Ru)]
[BlockDescription(nameof(EhlersStochasticCG))]
[BlockHelperDescription(nameof(EhlersStochasticCG), Constants.Ru)]
[BlockHelperDescription(nameof(EhlersStochasticCG), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.DOUBLE, false, "Source")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class EhlersStochasticCG : IStreamHandler
{
    [HelperName("CG period", Constants.En)]
    [HelperName("Период центра тяжести", Constants.Ru)]
    [BlockDescription(nameof(EhlersStochasticCG) + "." + nameof(CGLength))]
    [BlockHelperDescription(nameof(EhlersStochasticCG) + "." + nameof(CGLength), Constants.Ru)]
    [BlockHelperDescription(nameof(EhlersStochasticCG) + "." + nameof(CGLength), Constants.En)]
    [HandlerParameter(true, "10", Min = "2", Max = "200", Step = "1", EditorMin = "2")]
    public int CGLength { get; set; } = 10;

    [HelperName("Stochastic period", Constants.En)]
    [HelperName("Период стохастика", Constants.Ru)]
    [BlockDescription(nameof(EhlersStochasticCG) + "." + nameof(StochLength))]
    [BlockHelperDescription(nameof(EhlersStochasticCG) + "." + nameof(StochLength), Constants.Ru)]
    [BlockHelperDescription(nameof(EhlersStochasticCG) + "." + nameof(StochLength), Constants.En)]
    [HandlerParameter(true, "8", Min = "2", Max = "200", Step = "1", EditorMin = "2")]
    public int StochLength { get; set; } = 8;

    public IList<double> Execute(IList<double> source)
    {
        ArgumentNullException.ThrowIfNull(source);
        int n = CGLength, m = StochLength;
        if (n < 2) throw new ArgumentOutOfRangeException(nameof(CGLength));
        if (m < 2) throw new ArgumentOutOfRangeException(nameof(StochLength));

        var result = new double[source.Count];
        long warmup = (long)n + m - 2;
        Array.Fill(result, double.NaN, 0, (int)Math.Min(result.Length, warmup));
        if (warmup >= result.Length) return result;

        // Only choose storage width and a common binary unit here. Both integer
        // paths preserve every input bit, even if a later price changes the unit.
        int low = int.MaxValue, high = int.MinValue;
        for (int i = 0; i < source.Count; i++)
        {
            double price = source[i];
            if (price == 0 || !double.IsFinite(price)) continue;
            long significand = Decode(price, out int exp);
            low = Math.Min(low, exp + BitOperations.TrailingZeroCount((ulong)significand));
            high = Math.Max(high, Math.ILogB(price));
        }
        if (low == int.MaxValue) low = high = 0;

        // For |price| < 2^b the cross difference of two ratios is less than
        // 2^(2b+1) * n^3. Keep a signed 128-bit fast path for typical quotes.
        int bits = high - low + 1;
        if (2 * bits + 3 * (BitOperations.Log2((uint)(n - 1)) + 1) <= 126)
            Calculate<Int128>(source, n, m, low, result);
        else
            Calculate<BigInteger>(source, n, m, low, result);
        return result;
    }

    private static long Decode(double x, out int exponent)
    {
        long raw = BitConverter.DoubleToInt64Bits(x);
        int biased = (int)(raw >> 52) & 2047;
        long mantissa = raw & ((1L << 52) - 1);
        if (biased != 0) mantissa |= 1L << 52;
        exponent = Math.Max(1, biased) - 1075;
        return raw < 0 ? -mantissa : mantissa;
    }

    private static T Units<T>(double value, int unit) where T : IBinaryInteger<T>
    {
        if (value == 0 || !double.IsFinite(value)) return T.Zero;
        long mantissa = Decode(value, out int exponent);
        int shift = exponent - unit;
        return shift < 0 ? T.CreateChecked(mantissa >> -shift) : T.CreateChecked(mantissa) << shift;
    }

    // Keep CG as a ratio with a positive denominator until after subtracting
    // the two readings. Adjacent prices can produce identical rounded CGs.
    private readonly record struct Ratio<T>(int Bar, T Num, T Den) where T : IBinaryInteger<T>
    {
        public T Difference(Ratio<T> other) => Num * other.Den - other.Num * Den;
    }

    private sealed class Extremes<T>(int window, bool minimum) where T : IBinaryInteger<T>
    {
        private readonly Ratio<T>[] queue = new Ratio<T>[window];
        private int head, count;

        public Ratio<T> Push(Ratio<T> value)
        {
            if (count > 0 && queue[head].Bar <= value.Bar - window)
            {
                head = (head + 1) % window;
                count--;
            }
            while (count > 0)
            {
                T diff = value.Difference(queue[(head + count - 1) % window]);
                if (minimum ? diff > T.Zero : diff < T.Zero) break;
                count--;
            }
            queue[(head + count) % window] = value;
            count++;
            return queue[head];
        }
    }

    private static double Significant<T>(T positive, out int exponent) where T : IBinaryInteger<T>
    {
        exponent = Math.Max(0, positive.GetShortestBitLength() - 53);
        return ulong.CreateChecked(positive >> exponent);
    }

    private static double Position<T>(Ratio<T> value, Ratio<T> low, Ratio<T> high)
        where T : IBinaryInteger<T>
    {
        T span = high.Difference(low);
        if (span == T.Zero) return 50;
        T delta = value.Difference(low);
        if (delta == T.Zero) return 0;
        if (value.Difference(high) == T.Zero) return 100;

        // (v - lo) / (hi - lo) cancels lo.Den. Split the four positive
        // integer factors before converting so even very wide ratios fit.
        double a = Significant(delta, out int ea);
        double b = Significant(high.Den, out int eb);
        double c = Significant(span, out int ec);
        double d = Significant(value.Den, out int ed);
        return Math.Min(100, Math.ScaleB(100 * a * b / (c * d), ea + eb - ec - ed));
    }

    private static void Calculate<T>(IList<double> x, int n, int m, int unit, double[] result)
        where T : IBinaryInteger<T>
    {
        var lows = new Extremes<T>(m, true);
        var highs = new Extremes<T>(m, false);
        T sum = T.Zero, weighted = T.Zero;
        T expiredWeight = T.CreateChecked(n + 1);
        int warmup = n - 1 + (m - 1);
        int lastInfinity = -1;
        for (int i = 0; i < x.Count; i++)
        {
            // Each retained price gains one unit of weight on every new bar.
            if (double.IsInfinity(x[i])) lastInfinity = i;
            T add = Units<T>(x[i], unit);
            T remove = i < n ? T.Zero : Units<T>(x[i - n], unit);
            weighted += sum + add - expiredWeight * remove;
            sum += add - remove;
            if (i < n - 1) continue;
            var cg = sum == T.Zero ? new Ratio<T>(i, T.Zero, T.One)
                : sum > T.Zero ? new Ratio<T>(i, -weighted, sum) : new Ratio<T>(i, weighted, -sum);
            var low = lows.Push(cg);
            var high = highs.Push(cg);
            if (i >= warmup)
                result[i] = lastInfinity >= i - warmup ? double.NaN : Position(cg, low, high);
        }
    }
}
