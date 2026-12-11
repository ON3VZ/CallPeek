using System.Windows.Markup;
using CallPeek.Core.Localization;

namespace CallPeek.Infrastructure;

/// <summary>XAML: Text="{l:Loc Distance}". Language is fixed at startup (restart to switch).</summary>
[MarkupExtensionReturnType(typeof(string))]
public sealed class LocExtension : MarkupExtension
{
    public LocExtension() { }
    public LocExtension(string key) => Key = key;

    [ConstructorArgument("key")]
    public string Key { get; set; } = "";

    public override object ProvideValue(IServiceProvider serviceProvider) => Loc.Get(Key);
}
