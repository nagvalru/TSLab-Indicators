using System.Numerics;
using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Индикаторы · TT")]
[LocalizedHandlerName("Williams AO and AC Zones", "Зоны Вильямса по AO и AC")]
[HelperName("Williams AO and AC Zones", Language = Constants.En)]
[HelperName("Зоны Вильямса по AO и AC", Language = Constants.Ru)]
[BlockDescription(nameof(WilliamsZoneTrade))]
[BlockHelperDescription(nameof(WilliamsZoneTrade), Constants.Ru)]
[BlockHelperDescription(nameof(WilliamsZoneTrade), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.SECURITY, false, "Source")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class WilliamsZoneTrade : IStreamHandler, IContextUses
{
    [HelperName("First period", Constants.En)]
    [HelperName("Первый период", Constants.Ru)]
    [BlockDescription(nameof(WilliamsZoneTrade) + "." + nameof(Period1))]
    [BlockHelperDescription(nameof(WilliamsZoneTrade) + "." + nameof(Period1), Constants.Ru)]
    [BlockHelperDescription(nameof(WilliamsZoneTrade) + "." + nameof(Period1), Constants.En)]
    [HandlerParameter(true, "5", Min = "5", Max = "100", Step = "1", EditorMin = "5", EditorMax = "100", Name = "Period1")]
    public int Period1 { get; set; } = 5;

    [HelperName("Second period", Constants.En)]
    [HelperName("Второй период", Constants.Ru)]
    [BlockDescription(nameof(WilliamsZoneTrade) + "." + nameof(Period2))]
    [BlockHelperDescription(nameof(WilliamsZoneTrade) + "." + nameof(Period2), Constants.Ru)]
    [BlockHelperDescription(nameof(WilliamsZoneTrade) + "." + nameof(Period2), Constants.En)]
    [HandlerParameter(true, "34", Min = "5", Max = "100", Step = "1", EditorMin = "5", EditorMax = "100", Name = "Period2")]
    public int Period2 { get; set; } = 34;

    [HelperName("Show zones", Constants.En)]
    [HelperName("Показывать зоны", Constants.Ru)]
    [BlockDescription(nameof(WilliamsZoneTrade) + "." + nameof(Chart))]
    [BlockHelperDescription(nameof(WilliamsZoneTrade) + "." + nameof(Chart), Constants.Ru)]
    [BlockHelperDescription(nameof(WilliamsZoneTrade) + "." + nameof(Chart), Constants.En)]
    [HandlerParameter(true, "1", NotOptimized = true, EditorMin = "0", EditorMax = "1", Name = "Chart")]
    public int Chart { get; set; } = 1;

    public IContext Context { private get; set; } = null!;

    public IList<double> Execute(ISecurity source)
    {
        ArgumentNullException.ThrowIfNull(source);
        int first = Period1, second = Period2;
        if (first is < 5 or > 100) throw new ArgumentOutOfRangeException(nameof(Period1));
        if (second is < 5 or > 100) throw new ArgumentOutOfRangeException(nameof(Period2));

        var high = source.HighPrices;
        var low = source.LowPrices;
        if (high.Count != low.Count) throw new ArgumentException("Inconsistent price series.", nameof(source));
        if (high.Count == 0) return Array.Empty<double>();
        var result = new double[high.Count];

        // Find a common binary unit. The choice of representation cannot change
        // a comparison, even if a later candle requires a much wider integer.
        int min = int.MaxValue, max = int.MinValue;
        for (int i = 0; i < result.Length; i++)
        {
            Include(high[i], ref min, ref max);
            Include(low[i], ref min, ref max);
        }
        if (min == int.MaxValue) min = max = 0;
        // At most 73 bits per price, 89 per AO numerator. Two denominators
        // (<= 10000 each) and coefficients 4, -5, 1 still fit in 127 bits.
        if (max - min <= 20)
            Calculate<Int128>(high, low, result, first, second, min);
        else
            Calculate<BigInteger>(high, low, result, first, second, min);

        if (Chart == 1 && Context is { IsOptimization: false, IsPortfolioTesting: false })
        {
            var pane = Context.CreateGraphPane("ZoneTrade", "ZoneTrade");
            var candles = pane.AddList(source.Symbol, source, CandleStyles.BAR_CANDLE, 0x8B8B8B, PaneSides.RIGHT);
            for (int i = 0; i < result.Length; i++)
                candles.SetColor(i, result[i] > 0 ? 0x018717 : result[i] < 0 ? 0xFF1818 : 0x8B8B8B);
        }
        return result;
    }

    private static void Include(double x, ref int min, ref int max)
    {
        if (x == 0 || !double.IsFinite(x)) return;
        int e = Math.Max(Math.ILogB(x), -1022);
        min = Math.Min(min, e);
        max = Math.Max(max, e);
    }

    private static T Units<T>(double value, int min) where T : IBinaryInteger<T>
    {
        if (value == 0) return T.Zero;
        int e = Math.Max(Math.ILogB(value), -1022);
        long mantissa = (long)Math.ScaleB(value, 52 - e);
        return T.CreateChecked(mantissa) << (e - min);
    }

    private static void Calculate<T>(IList<double> high, IList<double> low, double[] result,
        int first, int second, int min) where T : IBinaryInteger<T>
    {
        int length = Math.Max(first, second);
        var prices = new T[length];
        var recent = new (T Numerator, int Denominator)[5];
        int count = 0, aoDirection = 0, acDirection = 0;
        T fast = T.Zero, slow = T.Zero;
        for (int i = 0; i < result.Length; i++)
        {
            double h = high[i], l = low[i];
            if (!double.IsFinite(h) || !double.IsFinite(l) || h < l)
            {
                result[i] = double.NaN;
                fast = slow = T.Zero;
                count = aoDirection = acDirection = 0;
                continue;
            }

            // The common factor of 1/2 in all midpoints cancels in both signs.
            T price = Units<T>(h, min) + Units<T>(l, min);
            if (count >= first) fast -= prices[(count - first) % length];
            if (count >= second) slow -= prices[(count - second) % length];
            prices[count % length] = price;
            fast += price;
            slow += price;
            int f = Math.Min(first, count + 1), s = Math.Min(second, count + 1);
            T ao = fast * T.CreateChecked(s) - slow * T.CreateChecked(f);
            int denominator = f * s;

            // Both periods are at least five, so the first five AO and AC
            // values are zero. Thereafter 5 * delta AC = 5 * delta AO
            // - (AO[i] - AO[i-5]). Compare the fractions before rounding.
            if (count >= 5)
            {
                var prev = recent[(count - 1) % 5];
                var lag = recent[count % 5];
                T delta, span;
                if (prev.Denominator == denominator && lag.Denominator == denominator)
                {
                    delta = ao - prev.Numerator;
                    span = ao - lag.Numerator;
                }
                else
                {
                    T d = T.CreateChecked(denominator);
                    T p = T.CreateChecked(prev.Denominator);
                    T q = T.CreateChecked(lag.Denominator);
                    delta = (ao * p - prev.Numerator * d) * q;
                    span = (ao * q - lag.Numerator * d) * p;
                }
                T change = T.CreateChecked(5) * delta - span;
                if (delta != T.Zero) aoDirection = T.Sign(delta);
                if (change != T.Zero) acDirection = T.Sign(change);
            }
            recent[count % 5] = (ao, denominator);
            result[i] = aoDirection == acDirection ? aoDirection : 0;
            count++;
        }
    }
}
