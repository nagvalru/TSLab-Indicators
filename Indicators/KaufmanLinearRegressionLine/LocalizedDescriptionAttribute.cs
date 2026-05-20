using System.ComponentModel;
using System.Globalization;
using System.Reflection;
using System.Resources;

namespace TSLabIndicators.KaufmanLinearRegressionLine;

[AttributeUsage(AttributeTargets.Class | AttributeTargets.Property)]
public sealed class LocalizedDescriptionAttribute : DescriptionAttribute
{
    private static readonly ResourceManager ResourceManager =
        new("TSLabIndicators.KaufmanLinearRegressionLine.Properties.Resources", Assembly.GetExecutingAssembly());

    private readonly string _resourceKey;

    public LocalizedDescriptionAttribute(string resourceKey)
    {
        _resourceKey = resourceKey;
    }

    public override string Description
    {
        get
        {
            var text = ResourceManager.GetString(_resourceKey, CultureInfo.CurrentUICulture);
            return string.IsNullOrWhiteSpace(text) ? _resourceKey : text;
        }
    }
}
