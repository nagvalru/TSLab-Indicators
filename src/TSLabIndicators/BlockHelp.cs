using System.ComponentModel;
using System.Globalization;
using System.Resources;
using TSLab.Script.Handlers.Options;
using TSLab.Utils;

namespace TSLabIndicators;

// Web API resources and desktop help share the same neutral manifest.
// No satellite assemblies are needed when the user installs just the DLL.
internal static class BlockHelp
{
    private static readonly ResourceManager Resources =
        new("TSLabIndicators.Properties.Resources", typeof(BlockHelp).Assembly);

    internal static string Read(string key, string language)
    {
        var suffix = language == Constants.Ru ? ".ru" : ".en";
        return Resources.GetString(key + suffix, CultureInfo.InvariantCulture)
            ?? Resources.GetString(key, CultureInfo.InvariantCulture)
            ?? string.Empty;
    }
}

// The desktop property grid reads DisplayName, independently of HelperName.
[AttributeUsage(AttributeTargets.Property)]
internal sealed class BlockParameterNameAttribute(string key) : DisplayNameAttribute
{
    public override string DisplayName => BlockHelp.Read(key + ".Name",
        RM.CurrentCulture.TwoLetterISOLanguageName == "ru" ? Constants.Ru : Constants.En);
}

// The Details tab asks for DescriptionAttribute on both classes and properties.
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Property)]
internal sealed class BlockDescriptionAttribute(string key) : DescriptionAttribute
{
    public override string Description => BlockHelp.Read(key + ".Description",
        RM.CurrentCulture.TwoLetterISOLanguageName == "ru" ? Constants.Ru : Constants.En);
}

// API requests can specify a language different from the desktop UI language.
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Property, AllowMultiple = true)]
internal sealed class BlockHelperDescriptionAttribute(string key, string language)
    : HelperDescriptionAttribute(BlockHelp.Read(key + ".Description", language), language)
{
}

[AttributeUsage(AttributeTargets.Class, AllowMultiple = true)]
internal sealed class TSVerseLinkAttribute(string language) : HelperLinkAttribute(
    language == Constants.Ru
        ? "https://www.tsverse.pro/ru/showcase/strategies/59/?ref=4ab9f2-a1974b"
        : "https://www.tsverse.pro/en/showcase/strategies/59/?ref=4ab9f2-a1974b",
    BlockHelp.Read("TSVerse.Name", language), language)
{
}
