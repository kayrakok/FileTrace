using System.ComponentModel;
using System.Windows.Data;
using System.Windows.Markup;
using QuickFlow.Core.Localization;

namespace QuickFlow.App.Infrastructure;

/// <summary>Binding source for localized strings; raises a change for every key when the language changes.</summary>
public sealed class LocSource : INotifyPropertyChanged
{
    public static LocSource Instance { get; } = new();

    private LocSource() => L.LanguageChanged += (_, _) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(Binding.IndexerName));

    public string this[string key] => L.T(key);

    public event PropertyChangedEventHandler? PropertyChanged;
}

/// <summary>XAML: Text="{loc:L tool.Settings}" — updates live when the language changes.</summary>
[MarkupExtensionReturnType(typeof(object))]
public sealed class LExtension : MarkupExtension
{
    public LExtension() { }
    public LExtension(string key) => Key = key;

    [ConstructorArgument("key")]
    public string Key { get; set; } = "";

    public override object ProvideValue(IServiceProvider serviceProvider)
    {
        var b = new Binding($"[{Key}]") { Source = LocSource.Instance, Mode = BindingMode.OneWay };
        return b.ProvideValue(serviceProvider);
    }
}
