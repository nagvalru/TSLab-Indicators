using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Индикаторы · TT")]
[LocalizedHandlerName("Inverse Fisher Transform of Wilder's RSI", "Обратное преобразование Фишера для RSI Уайлдера")]
[HelperName("Inverse Fisher Transform of Wilder's RSI", Language = Constants.En)]
[HelperName("Обратное преобразование Фишера для RSI Уайлдера", Language = Constants.Ru)]
[BlockDescription(nameof(EhlersInverseFisherRSI))]
[BlockHelperDescription(nameof(EhlersInverseFisherRSI), Constants.Ru)]
[BlockHelperDescription(nameof(EhlersInverseFisherRSI), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.DOUBLE, false, "Source")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class EhlersInverseFisherRSI : IStreamHandler
{
    [HelperName("RSI period", Constants.En)]
    [HelperName("Период RSI", Constants.Ru)]
    [BlockDescription(nameof(EhlersInverseFisherRSI) + "." + nameof(RsiPeriod))]
    [BlockHelperDescription(nameof(EhlersInverseFisherRSI) + "." + nameof(RsiPeriod), Constants.Ru)]
    [BlockHelperDescription(nameof(EhlersInverseFisherRSI) + "." + nameof(RsiPeriod), Constants.En)]
    [HandlerParameter(true, "5", Min = "2", Max = "200", Step = "1", EditorMin = "2", Name = "RsiPeriod")]
    public int RsiPeriod { get; set; } = 5;

    [HelperName("WMA period", Constants.En)]
    [HelperName("Период WMA", Constants.Ru)]
    [BlockDescription(nameof(EhlersInverseFisherRSI) + "." + nameof(WmaPeriod))]
    [BlockHelperDescription(nameof(EhlersInverseFisherRSI) + "." + nameof(WmaPeriod), Constants.Ru)]
    [BlockHelperDescription(nameof(EhlersInverseFisherRSI) + "." + nameof(WmaPeriod), Constants.En)]
    [HandlerParameter(true, "9", Min = "1", Max = "200", Step = "1", EditorMin = "1", Name = "WmaPeriod")]
    public int WmaPeriod { get; set; } = 9;

    public IList<double> Execute(IList<double> source)
    {
        ArgumentNullException.ThrowIfNull(source);
        int period = RsiPeriod, width = WmaPeriod;
        if (period < 2) throw new ArgumentOutOfRangeException(nameof(RsiPeriod));
        if (width < 1) throw new ArgumentOutOfRangeException(nameof(WmaPeriod));

        var result = new double[source.Count];
        Array.Fill(result, double.NaN, 0, Math.Min(period, result.Length));
        if (result.Length <= period) return result;

        int size = Math.Min(width, result.Length - period);
        Span<double> window = size <= 256 ? stackalloc double[size] : new double[size];
        int position = 0, count = 0, exponent = 0;
        double up = 0, down = 0, centered = 0, sum = 0, weighted = 0;
        double previous = double.IsNaN(source[0]) ? 0 : source[0];
        double decay = (period - 1.0) / period;
        for (int i = 1; i < result.Length; ++i)
        {
            double price = source[i];
            if (double.IsNaN(price)) price = 0;
            double change = price - previous;
            int shift = 0;
            if (double.IsInfinity(change))
            {
                change = price * 0.5 - previous * 0.5;
                shift = 1;
            }
            previous = price;

            // Store period times Wilder's averages. The common factor cancels in RSI.
            // Start with the sums of exactly 'period' changes.
            if (i > period)
            {
                up *= decay;
                down *= decay;
                double peak = Math.Max(up, down);
                if (peak > 0 && peak < 1e-150)
                {
                    up = Math.ScaleB(up, 500);
                    down = Math.ScaleB(down, 500);
                    exponent = Math.Max(-4000, exponent - 500);
                }
            }

            // Scale both sums together for subnormal changes and extreme prices.
            // On a flat stretch their ratio is unchanged, even after thousands of bars.
            if (change != 0)
            {
                if (exponent != 0 || Math.Abs(change) > 1e150 || Math.Abs(change) < 1e-150)
                {
                    int power = Math.ILogB(Math.Abs(change)) + shift;
                    if (power - exponent > 500 || (up == 0 && down == 0))
                    {
                        up = Math.ScaleB(up, exponent - power);
                        down = Math.ScaleB(down, exponent - power);
                        exponent = power;
                    }
                    change = Math.ScaleB(change, shift - exponent);
                }
                if (change > 0) up += change;
                else down -= change;
                // 0.1 * (RSI - 50). Before the first move use neutral RSI = 50.
                centered = 5 * ((up - down) / (up + down));
            }
            if (i < period) continue;

            // The newest value always has weight 'width', even in a partial window.
            // Older weights decrease by one. Rebuild once per full window to limit drift.
            weighted += width * centered - sum;
            if (count == width) sum -= window[position];
            else ++count;
            sum += centered;
            window[position++] = centered;
            if (position == width)
            {
                position = 0;
                sum = weighted = 0;
                for (int j = 0; j < width; ++j)
                {
                    sum += window[j];
                    weighted += (j + 1.0) * window[j];
                }
            }
            double divisor = count * (2.0 * width - count + 1) / 2;
            result[i] = Math.Tanh(weighted / divisor);
        }
        return result;
    }
}
