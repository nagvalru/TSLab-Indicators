using System.Numerics;
using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Торговая математика · TT")]
[LocalizedHandlerName("Sum of Multiple Series", "Сумма нескольких рядов")]
[HelperName("Sum of Multiple Series", Language = Constants.En)]
[HelperName("Сумма нескольких рядов", Language = Constants.Ru)]
[BlockDescription(nameof(SuperSum))]
[BlockHelperDescription(nameof(SuperSum), Constants.Ru)]
[BlockHelperDescription(nameof(SuperSum), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(2, 100)]
[Input(0, TemplateTypes.DOUBLE, false, "Data")]
[Input(1, TemplateTypes.DOUBLE, false, "Data")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class SuperSum : ITwoSourcesHandler, IDoubleInputs, IDoubleReturns, IStreamHandler, IValuesHandlerWithNumber
{
    public IList<double> Execute(IList<double> first, params IList<double>[] others)
    {
        ArgumentNullException.ThrowIfNull(first);
        ArgumentNullException.ThrowIfNull(others);
        CheckCount(others.Length + 1);
        int n = first.Count;
        foreach (var column in others)
            if (column == null || column.Count != n)
                throw new ArgumentException("All input series must have the same number of bars.", nameof(others));

        var result = new double[n];
        Span<double> row = stackalloc double[others.Length + 1];
        for (int i = 0; i < n; ++i)
        {
            row[0] = first[i];
            for (int j = 0; j < others.Length; ++j)
                row[j + 1] = others[j][i];
            result[i] = Sum(row);
        }
        return result;
    }

    public double Execute(double first, params double[] rest)
    {
        ArgumentNullException.ThrowIfNull(rest);
        // IValuesHandlerWithNumber appends the bar index. Exclude it before
        // adding anything: adding then subtracting it can erase small values.
        CheckCount(rest.Length);
        Span<double> row = stackalloc double[rest.Length];
        row[0] = first;
        rest.AsSpan(0, rest.Length - 1).CopyTo(row[1..]);
        return Sum(row);
    }

    private static void CheckCount(int count)
    {
        if (count is < 2 or > 100)
            throw new ArgumentOutOfRangeException(nameof(count), "Connect between 2 and 100 series.");
    }

    // FastTwoSum: add the operand with larger magnitude first to recover
    // the exact rounding error of a finite addition.
    private static double Add(double a, double b, out double error)
    {
        if (Math.Abs(a) < Math.Abs(b)) (a, b) = (b, a);
        double total = a + b;
        error = b - (total - a);
        return total;
    }

    private static double Sum(ReadOnlySpan<double> row)
    {
        if (row.Length == 2) return row[0] + row[1];
        double sum = row[0], correction = 0;
        for (int j = 1; j < row.Length; ++j)
        {
            sum = Add(sum, row[j], out double error);
            if (error == 0) continue;
            correction = Add(correction, error, out double remainder);
            if (remainder != 0 || !double.IsFinite(sum) || !double.IsFinite(correction))
                return ExactSum(row);
        }
        return sum + correction;
    }

    // Rare path for intermediate overflow or when two doubles cannot store
    // the partial sum exactly. Accumulate in units of the smallest subnormal.
    private static double ExactSum(ReadOnlySpan<double> row)
    {
        BigInteger units = 0;
        double special = 0;
        foreach (double value in row)
        {
            if (!double.IsFinite(value))
            {
                special += value;
                continue;
            }
            ulong bits = BitConverter.DoubleToUInt64Bits(value);
            int exponent = (int)(bits >> 52) & 2047;
            ulong mantissa = bits & ((1UL << 52) - 1);
            if (exponent != 0) mantissa |= 1UL << 52;
            var term = new BigInteger(mantissa) << Math.Max(0, exponent - 1);
            units += value < 0 ? -term : term;
        }
        if (special != 0) return special;
        if (units.IsZero) return 0;

        // Round once to the nearest 53-bit significand, choosing even on ties.
        var magnitude = BigInteger.Abs(units);
        int shift = Math.Max(0, (int)magnitude.GetBitLength() - 53);
        var significand = magnitude >> shift;
        if (shift > 0)
        {
            var tail = magnitude - (significand << shift);
            var half = BigInteger.One << (shift - 1);
            if (tail > half || (tail == half && !significand.IsEven)) ++significand;
        }
        return Math.ScaleB(units.Sign * (double)significand, shift - 1074);
    }
}
