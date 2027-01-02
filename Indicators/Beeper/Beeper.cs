using System.Runtime.InteropServices;
using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Служебные элементы · TT")]
[LocalizedHandlerName("Last Closed Bar Sound Alert", "Звуковой сигнал на последнем закрытом баре")]
[HelperName("Last Closed Bar Sound Alert", Language = Constants.En)]
[HelperName("Звуковой сигнал на последнем закрытом баре", Language = Constants.Ru)]
[BlockDescription(nameof(Beeper))]
[BlockHelperDescription(nameof(Beeper), Constants.Ru)]
[BlockHelperDescription(nameof(Beeper), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.BOOL, false, "Signal")]
[OutputsCount(1)]
[OutputType(TemplateTypes.BOOL)]
public sealed class Beeper : IOneSourceHandler, IBooleanInputs, IValuesHandlerWithNumber,
    IBooleanReturns, IContextUses
{
    public IContext Context { private get; set; } = null!;

    private readonly Func<uint, bool> _play;
    private string _soundName = "beep";
    private uint _type; // MB_OK is zero, the default system sound.

    public Beeper() : this(Play) { }

    internal Beeper(Func<uint, bool> play) => _play = play;

    [BlockParameterName("Beeper.SoundName")]
    [HelperName("Sound name", Constants.En)]
    [HelperName("Имя звука", Constants.Ru)]
    [BlockDescription("Beeper.SoundName")]
    [BlockHelperDescription("Beeper.SoundName", Constants.Ru)]
    [BlockHelperDescription("Beeper.SoundName", Constants.En)]
    [HandlerParameter(true, "beep", Name = nameof(SoundName), NotOptimized = true)]
    public string SoundName
    {
        get => _soundName;
        set
        {
            ArgumentNullException.ThrowIfNull(value);
            string key = value.ToLowerInvariant();
            // The same MessageBeep codes used by System.Media.SystemSounds.
            _type = key switch
            {
                "beep" => 0x00,
                "hand" => 0x10,
                "question" => 0x20,
                "exclamation" => 0x30,
                "asterisk" => 0x40,
                _ => throw new ArgumentException("Expected beep, asterisk, exclamation, hand or question.", nameof(SoundName))
            };
            _soundName = key;
        }
    }

    public bool Execute(bool signal, int barNum)
    {
        // Each calculation checks only the most recent closed bar. Earlier
        // signals still pass through to downstream blocks.
        if (signal && barNum >= 0)
        {
            int lastClosed = Context.BarsCount - (Context.IsLastBarClosed ? 1 : 2);
            if (barNum == lastClosed)
                _play(_type);
        }
        return signal;
    }

    private static bool Play(uint type) => OperatingSystem.IsWindows() && MessageBeep(type);

    [DllImport("user32.dll", ExactSpelling = true)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool MessageBeep(uint type);
}
