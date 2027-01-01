using System.Globalization;
using System.Numerics;
using TSLab.DataSource;
using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Торговая математика · TT")]
[LocalizedHandlerName("Ask Minus Bid Volume in the Order Book", "Разность объёмов заявок на продажу и покупку")]
[HelperName("Ask Minus Bid Volume in the Order Book", Language = Constants.En)]
[HelperName("Разность объёмов заявок на продажу и покупку", Language = Constants.Ru)]
[BlockDescription(nameof(QDelta))]
[BlockHelperDescription(nameof(QDelta), Constants.Ru)]
[BlockHelperDescription(nameof(QDelta), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.SECURITY, false, "Source")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class QDelta : IBar2DoubleHandler
{
    public IList<double> Execute(ISecurity source)
    {
        ArgumentNullException.ThrowIfNull(source);
        int count = source.Bars.Count;
        if (count == 0) return Array.Empty<double>();

        // The entire line represents the latest available snapshot.
        int last = count - 1;
        var bids = source.GetBuyQueue(last);
        var asks = source.GetSellQueue(last);
        double value = Difference(bids, asks);
        var result = new double[count];
        Array.Fill(result, value);
        return result;
    }

    internal static double Difference(IEnumerable<IQueueData>? bids, IEnumerable<IQueueData>? asks)
    {
        BigInteger balance = 0;
        int exponent = 0;
        AddSide(bids, -1, ref balance, ref exponent);
        AddSide(asks, 1, ref balance, ref exponent);
        return  balance.IsZero ? 0 : double.Parse(
            FormattableString.Invariant($"{balance}E{exponent}"), CultureInfo.InvariantCulture);
    }

    private static void AddSide(IEnumerable<IQueueData>? levels, int sign,
        ref BigInteger balance, ref int exponent)
    {
        if (levels is null) return;
        // Sum the shortest round-trip decimal quantities in common units. This keeps
        // 0.1 + 0.2 equal to 0.3 without treating adjacent doubles as equal.
        Span<char> buffer = stackalloc char[32];
        foreach (var level in levels)
        {
            double size = level.Quantity;
            if (!(size > 0) || !double.IsFinite(size)) continue;
            size.TryFormat(buffer, out int length, "R", CultureInfo.InvariantCulture);
            var digits = buffer[..length];
            int e = digits.IndexOf('E');
            int power = 0;
            if (e >= 0)
            {
                power = int.Parse(digits[(e + 1)..], CultureInfo.InvariantCulture);
                digits = digits[..e];
            }
            long units = 0;
            for (int i = 0; i < digits.Length; i++)
            {
                if (digits[i] == '.') power -= digits.Length - i - 1;
                else units = units * 10 + (digits[i] - '0');
            }
            if (power < exponent)
            {
                balance *= BigInteger.Pow(10, exponent - power);
                exponent = power;
            }
            balance += sign * units * BigInteger.Pow(10, power - exponent);
        }
    }
}
