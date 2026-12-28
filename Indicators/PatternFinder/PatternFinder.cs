using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Индикаторы · TT")]
[LocalizedHandlerName("Candlestick Patterns", "Свечные модели")]
[HelperName("Candlestick Patterns", Language = Constants.En)]
[HelperName("Свечные модели", Language = Constants.Ru)]
[BlockDescription(nameof(PatternFinder))]
[BlockHelperDescription(nameof(PatternFinder), Constants.Ru)]
[BlockHelperDescription(nameof(PatternFinder), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.SECURITY, false, "Source")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class PatternFinder : IBar2DoubleHandler, IStreamHandler
{
    [HelperName("Pattern number", Constants.En)]
    [HelperName("Номер модели", Constants.Ru)]
    [BlockDescription(nameof(PatternFinder) + "." + nameof(PatternNo))]
    [BlockHelperDescription(nameof(PatternFinder) + "." + nameof(PatternNo), Constants.Ru)]
    [BlockHelperDescription(nameof(PatternFinder) + "." + nameof(PatternNo), Constants.En)]
    [HandlerParameter(true, "0", Min = "0", Max = "15", Step = "1", EditorMin = "0", EditorMax = "15", Name = "PatternNo", NotOptimized = false)]
    public int PatternNo { get; set; }

    public IList<double> Execute(ISecurity source)
    {
        ArgumentNullException.ThrowIfNull(source);
        int mode = PatternNo;
        if ((uint)mode > 15) throw new ArgumentOutOfRangeException(nameof(PatternNo));

        var open = source.OpenPrices;
        if (open.Count < 2) return new double[open.Count];
        var high = source.HighPrices;
        var low = source.LowPrices;
        var close = source.ClosePrices;
        var result = new double[open.Count];
        // Report only on the last bar of a complete pattern. A missing bar
        // invalidates just the two- or three-bar windows containing it.
        Candle a = default, b = default;
        int valid = 0;
        int length = mode is 0 or 1 or 4 or 5 or 10 or 11 ? 2 : 3;
        for (int i = 0; i < result.Length; ++i)
        {
            var c = new Candle(open[i], high[i], low[i], close[i]);
            valid = c.Valid ? valid + 1 : 0;
            if (valid >= length && Matches(mode, a, b, c)) result[i] = 1;
            a = b;
            b = c;
        }
        return result;
    }

    private readonly record struct Candle(double O, double H, double L, double C)
    {
        public double Top => Math.Max(O, C);
        public double Bottom => Math.Min(O, C);
        public bool Valid => double.IsFinite(L) && double.IsFinite(H) && L <= Bottom && Top <= H;
        public bool Up => C > O;
        public bool Down => C < O;
        public bool LongBody => Compare(Top, Bottom, 5, H, L, 3) > 0;
        public bool SmallBody => O != C && Compare(Top, Bottom, 3, H, L, 1) < 0;
        public bool StrongUp => Up && Compare(C, O, 100, O, 0, 1) > 0 && Compare(H, C, 5, H, L, 1) < 0;
        public bool StrongDown => Down && Compare(O, C, 100, C, 0, 1) > 0 && Compare(C, L, 5, H, L, 1) < 0;

        // One edge may coincide. Equal bodies are neither engulfing nor harami.
        public bool Covers(Candle other) => Top >= other.Top && Bottom <= other.Bottom
            && (Top > other.Top || Bottom < other.Bottom);
        public bool Inside(double price) => Bottom < price && price < Top;
        public int Half(double price) => Compare(price, Bottom, 1, Top, price, 1);
    }

    private static bool Matches(int mode, Candle a, Candle b, Candle c) => mode switch
    {
        0 => b.Up && c.Down && c.Covers(b),
        1 => b.Down && c.Up && c.Covers(b),
        2 => a.Up && b.Down && b.Covers(a) && c.Down && c.C < b.C,
        3 => a.Down && b.Up && b.Covers(a) && c.Up && c.C > b.C,
        4 => b.Up && c.Down && c.O > b.C && c.C > b.O && b.Half(c.C) < 0 && c.LongBody,
        5 => b.Down && c.Up && c.O < b.C && c.C < b.O && b.Half(c.C) > 0 && c.LongBody,
        // A doji has equal open and close. A regular star has a small,
        // nonzero body of either color. Both gaps refer to bodies, not wicks.
        6 or 8 => a.Up && c.Down && b.Bottom > a.C && c.O < b.Bottom
            && (mode == 6 ? b.O == b.C : b.SmallBody) && a.LongBody && a.Half(c.C) < 0,
        7 or 9 => a.Down && c.Up && b.Top < a.C && c.O > b.Top
            && (mode == 7 ? b.O == b.C : b.SmallBody) && a.LongBody && a.Half(c.C) > 0,
        10 => b.Down && c.Up && b.Covers(c),
        11 => b.Up && c.Down && b.Covers(c),
        // The original 1% test compares the body with the lower body edge.
        12 => a.Inside(b.O) && b.Inside(c.O) && c.C < b.C && b.C < a.C
            && a.StrongDown && b.StrongDown && c.StrongDown,
        13 => a.Inside(b.O) && b.Inside(c.O) && c.C > b.C && b.C > a.C
            && a.StrongUp && b.StrongUp && c.StrongUp,
        14 => a.Up && b.Down && a.Covers(b) && c.Down && c.C < b.C && c.O < b.O,
        15 => a.Down && b.Up && a.Covers(b) && c.Up && c.C > b.C && c.O > b.O,
        _ => false
    };

    // Compare scaled lengths without dividing by the range or adding a
    // price-dependent epsilon. Recheck near ties in decimal: subtracting
    // two quoted prices in double can move an exact threshold by a few ulps.
    private static int Compare(double x, double y, int m, double u, double v, int n)
    {
        double left = (x - y) * m, right = (u - v) * n;
        double scale = Math.Max(Math.Max(Math.Abs(x), Math.Abs(y)), Math.Max(Math.Abs(u), Math.Abs(v)));
        if (Math.Abs(left - right) > scale * (m + n) * 2e-15)
            return left.CompareTo(right);
        if (scale is >= 1e-12 and <= 1e25)
            return (((decimal)x - (decimal)y) * m).CompareTo(((decimal)u - (decimal)v) * n);
        return left.CompareTo(right);
    }
}
