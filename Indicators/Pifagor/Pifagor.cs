using System.Globalization;
using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Торговая математика · TT")]
[LocalizedHandlerName("Digital Root", "Цифровой корень")]
[HelperName("Digital Root", Language = Constants.En)]
[HelperName("Цифровой корень", Language = Constants.Ru)]
[BlockDescription(nameof(Pifagor))]
[BlockHelperDescription(nameof(Pifagor), Constants.Ru)]
[BlockHelperDescription(nameof(Pifagor), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.DOUBLE, false, "Source")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class Pifagor : IStreamHandler, IOneSourceHandler, IDoubleInputs, IDoubleReturns
{
    public IList<double> Execute(IList<double> source)
    {
        ArgumentNullException.ThrowIfNull(source);
        var output = new double[source.Count];
        // Reuse a buffer for the shortest round-trip representation of a double.
        Span<char> text = stackalloc char[32];
        for (int i = 0; i < output.Length; i++)
        {
            double value = source[i];
            if (!double.IsFinite(value))
            {
                output[i] = double.NaN;
                continue;
            }

            if (!value.TryFormat(text, out int length, "R", CultureInfo.InvariantCulture))
                throw new InvalidOperationException("Failed to format the input value.");

            // Moving the decimal point adds only zeros. Exponent digits are not price digits.
            int sum = 0;
            foreach (char c in text[..length])
            {
                if (c is 'E' or 'e')
                    break;
                if (c is >= '0' and <= '9')
                    sum += c - '0';
            }
            output[i] = sum == 0 ? 0 : 1 + (sum - 1) % 9;
        }
        return output;
    }
}
