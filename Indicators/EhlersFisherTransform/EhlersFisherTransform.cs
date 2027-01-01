using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Индикаторы · TT")]
[LocalizedHandlerName("Ehlers Fisher Transform", "Преобразование Фишера Элерса")]
[HelperName("Ehlers Fisher Transform", Language = Constants.En)]
[HelperName("Преобразование Фишера Элерса", Language = Constants.Ru)]
[BlockDescription(nameof(EhlersFisherTransform))]
[BlockHelperDescription(nameof(EhlersFisherTransform), Constants.Ru)]
[BlockHelperDescription(nameof(EhlersFisherTransform), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.DOUBLE, false, "Source")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class EhlersFisherTransform : IStreamHandler
{
    [HelperName("Period", Constants.En)]
    [HelperName("Период", Constants.Ru)]
    [BlockDescription(nameof(EhlersFisherTransform) + "." + nameof(Period))]
    [BlockHelperDescription(nameof(EhlersFisherTransform) + "." + nameof(Period), Constants.Ru)]
    [BlockHelperDescription(nameof(EhlersFisherTransform) + "." + nameof(Period), Constants.En)]
    [HandlerParameter(true, "10", Min = "2", Max = "200", Step = "1", EditorMin = "2", Name = "Period")]
    public int Period { get; set; } = 10;

    [HelperName("Alternate coefficients", Constants.En)]
    [HelperName("Другие коэффициенты", Constants.Ru)]
    [BlockDescription(nameof(EhlersFisherTransform) + "." + nameof(Alternate))]
    [BlockHelperDescription(nameof(EhlersFisherTransform) + "." + nameof(Alternate), Constants.Ru)]
    [BlockHelperDescription(nameof(EhlersFisherTransform) + "." + nameof(Alternate), Constants.En)]
    [HandlerParameter(true, "false", NotOptimized = true, Name = "Alternate")]
    public bool Alternate { get; set; }

    [HelperName("Signal line", Constants.En)]
    [HelperName("Сигнальная линия", Constants.Ru)]
    [BlockDescription(nameof(EhlersFisherTransform) + "." + nameof(TriggerLine))]
    [BlockHelperDescription(nameof(EhlersFisherTransform) + "." + nameof(TriggerLine), Constants.Ru)]
    [BlockHelperDescription(nameof(EhlersFisherTransform) + "." + nameof(TriggerLine), Constants.En)]
    [HandlerParameter(true, "false", NotOptimized = true, Name = "TriggerLine")]
    public bool TriggerLine { get; set; }

    public IList<double> Execute(IList<double> source)
    {
        ArgumentNullException.ThrowIfNull(source);
        int n = Period;
        if (n < 2) throw new ArgumentOutOfRangeException(nameof(Period));
        bool alternate = Alternate, signal = TriggerLine;
        var output = new double[source.Count];

        // The second set of coefficients starts one bar later, after n zeroes.
        // The standard line starts on the first complete window, with a missing prefix.
        int start = alternate ? n : n - 1;
        if (!alternate)
            Array.Fill(output, double.NaN, 0, Math.Min(output.Length, start));
        if (start >= output.Length) return output;

        // Monotone queues remove old extrema and keep the latest occurrence of a tie.
        Span<int> highs = n <= 256 ? stackalloc int[n] : new int[n];
        Span<int> lows = n <= 256 ? stackalloc int[n] : new int[n];
        int h0 = 0, h1 = 0, l0 = 0, l1 = 0;
        double position = 0, fisher = 0;
        for (int i = 0; i < output.Length; i++)
        {
            double value = Price(i);
            if (h0 < h1 && highs[h0 % n] <= i - n) ++h0;
            if (l0 < l1 && lows[l0 % n] <= i - n) ++l0;
            while (h0 < h1 && Price(highs[(h1 - 1) % n]) <= value) --h1;
            while (l0 < l1 && Price(lows[(l1 - 1) % n]) >= value) --l1;
            highs[h1++ % n] = lows[l1++ % n] = i;
            if (i < start) continue;

            double high = Price(highs[h0 % n]), low = Price(lows[l0 % n]);
            // A flat window contributes zero. Preserve both filters' existing state.
            double z = 0;
            if (high > low)
            {
                // Halving all operands keeps a range spanning both double limits finite.
                double scale = double.IsFinite(high - low) ? 1 : 0.5;
                z = 2 * ((value * scale - low * scale) / (high * scale - low * scale)) - 1;
            }

            position = Math.Clamp(alternate ? 0.5 * (z + position) : 0.33 * z + 0.67 * position, -0.999, 0.999);
            double previous = fisher;
            double transformed = Math.Atanh(position);
            fisher = (alternate ? 0.5 * transformed : transformed) + 0.5 * previous;
            // Shift the actual output, including the missing value before the first estimate.
            output[i] = signal ? (!alternate && i == start ? double.NaN : previous) : fisher;
        }
        return output;

        double Price(int index)
        {
            double value = source[index];
            return double.IsNaN(value) ? 0 : value;
        }
    }
}
