using TSLab.Script.Handlers;
using TSLab.Utils;

namespace TSLabIndicators;

// TSLab 3.0 uses the first HandlerName for the diagram even when HelperName
// is localized. Pick the caption once using the active TSLab UI language.
// This keeps both languages in the same DLL and leaves the saved type intact.
#pragma warning disable CS0612 // HandlerName is the editor's single-DLL fallback.
[AttributeUsage(AttributeTargets.Class)]
internal sealed class LocalizedHandlerNameAttribute : HandlerName
#pragma warning restore CS0612
{
    public LocalizedHandlerNameAttribute(string english, string russian)
        : base(RM.CurrentCulture.TwoLetterISOLanguageName == "ru" ? russian : english)
    {
    }
}
