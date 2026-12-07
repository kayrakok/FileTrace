using System.ComponentModel;
using System.Globalization;
using System.Windows.Data;
using System.Windows.Markup;

namespace FileTrace.App.Localization;

/// <summary>Runtime-switchable localisation (Turkish default, English). Bound from XAML via {l:T Key}.</summary>
public sealed class Loc : INotifyPropertyChanged
{
    public static Loc Instance { get; } = new();
    public event PropertyChangedEventHandler? PropertyChanged;
    public event Action? LanguageChanged;

    public string Language { get; private set; } = "tr";
    public CultureInfo Culture { get; private set; } = CultureInfo.GetCultureInfo("tr-TR");

    public string this[string key] => Strings.Get(Language, key);

    public void SetLanguage(string language)
    {
        language = language == "en" ? "en" : "tr";
        Language = language;
        Culture = CultureInfo.GetCultureInfo(language == "en" ? "en-US" : "tr-TR");
        CultureInfo.DefaultThreadCurrentCulture = Culture;
        CultureInfo.DefaultThreadCurrentUICulture = Culture;
        Thread.CurrentThread.CurrentCulture = Culture;
        Thread.CurrentThread.CurrentUICulture = Culture;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs("Item[]"));
        LanguageChanged?.Invoke();
    }

    public static string T(string key) => Instance[key];
    public static string F(string key, params object?[] args) => string.Format(Instance.Culture, T(key), args);
}

[MarkupExtensionReturnType(typeof(object))]
public sealed class TExtension : MarkupExtension
{
    public TExtension() { }
    public TExtension(string key) => Key = key;

    [ConstructorArgument("key")]
    public string Key { get; set; } = "";

    public override object ProvideValue(IServiceProvider serviceProvider) =>
        new Binding($"[{Key}]") { Source = Loc.Instance, Mode = BindingMode.OneWay }.ProvideValue(serviceProvider);
}
