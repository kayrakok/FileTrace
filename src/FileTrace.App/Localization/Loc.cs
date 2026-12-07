using System.ComponentModel;
using System.Globalization;
using System.Windows.Data;
using System.Windows.Markup;

namespace FileTrace.App.Localization;

/// <summary>Runtime-switchable localisation (see <see cref="Strings.Languages"/>). Bound from XAML via {l:T Key}.</summary>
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
        if (!Strings.IsSupported(language)) language = "tr";
        Language = language;
        Culture = CultureInfo.GetCultureInfo(CultureName(language));
        CultureInfo.DefaultThreadCurrentCulture = Culture;
        CultureInfo.DefaultThreadCurrentUICulture = Culture;
        Thread.CurrentThread.CurrentCulture = Culture;
        Thread.CurrentThread.CurrentUICulture = Culture;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs("Item[]"));
        LanguageChanged?.Invoke();
    }

    /// <summary>The culture used for dates and numbers in each interface language.</summary>
    public static string CultureName(string language) => language switch
    {
        "en" => "en-US",
        "de" => "de-DE",
        "fr" => "fr-FR",
        "es" => "es-ES",
        "pt" => "pt-BR",
        "ru" => "ru-RU",
        "zh" => "zh-CN",
        _ => "tr-TR",
    };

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
