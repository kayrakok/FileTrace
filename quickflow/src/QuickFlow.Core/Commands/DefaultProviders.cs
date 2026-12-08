using QuickFlow.Core.Calculation;
using QuickFlow.Core.Clipboard;
using QuickFlow.Core.Commands.Providers;
using QuickFlow.Core.Currency;
using QuickFlow.Core.Files;
using QuickFlow.Core.Notes;
using QuickFlow.Core.Settings;

namespace QuickFlow.Core.Commands;

public sealed record ProviderDependencies(
    Func<AppSettings> Settings,
    CurrencyService Currency,
    AppCatalog Apps,
    FileIndex Files,
    INoteStore? Notes,
    IClipboardStore? Clipboard);

/// <summary>
/// The launcher's providers in priority order. Adding a feature = adding an <see cref="ICommandProvider"/> here.
/// </summary>
public static class DefaultProviders
{
    public static IReadOnlyList<ICommandProvider> Create(ProviderDependencies d) =>
    [
        new CustomCommandProvider(d.Settings),
        new CalculatorProvider(() => new CalcOptions { AngleInDegrees = d.Settings().CalculatorAngleDegrees }),
        new DateProvider(),
        new FinanceProvider(),
        new UnitProvider(),
        new CurrencyProvider(d.Currency),
        new TextProvider(),
        new QrProvider(),
        new TimerProvider(),
        new NoteProvider(d.Notes),
        new ClipboardProvider(d.Clipboard, () => d.Settings().ClipboardHistoryEnabled),
        new AppProvider(d.Apps, d.Settings),
        new SystemCommandProvider(),
        new ToolsProvider(),
        new FileProvider(d.Files, d.Settings),
        new WebProvider(d.Settings),
    ];
}
