using System.Diagnostics;
using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Threading;
using QuickFlow.App.Infrastructure;
using QuickFlow.App.Views;
using QuickFlow.Core.Clipboard;
using QuickFlow.Core.Commands;
using QuickFlow.Core.Localization;
using QuickFlow.Core.Settings;
using QuickFlow.Data;

namespace QuickFlow.App;

/// <summary>
/// End-to-end check of the real application on Windows: <c>QuickFlow.exe --smoke-test &lt;dir&gt;</c>.
/// Uses an isolated data folder under &lt;dir&gt;, drives the real windows and services, writes
/// smoke-result.json and exits with 0 (all passed) or 1. Used by CI on a Windows runner.
/// </summary>
public static class SmokeTest
{
    public sealed record Step(string Name, bool Passed, double Milliseconds, string? Detail);

    public static async Task RunAsync(AppServices services, LauncherWindow launcher, Action<ToolId, string?> showStudio, Func<MainWindow?> studio, string dir)
    {
        var steps = new List<Step>();
        var total = Stopwatch.StartNew();
        var startupMs = (DateTime.Now - Process.GetCurrentProcess().StartTime).TotalMilliseconds;

        async Task Run(string name, Func<Task<string?>> body)
        {
            var sw = Stopwatch.StartNew();
            try
            {
                var detail = await body();
                steps.Add(new Step(name, true, sw.Elapsed.TotalMilliseconds, detail));
            }
            catch (Exception ex)
            {
                steps.Add(new Step(name, false, sw.Elapsed.TotalMilliseconds, ex.GetType().Name + ": " + ex.Message + " @ " + FirstFrames(ex)));
            }
        }
        static void Check(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException(message);
        }
        static Task Wait(int ms) => Task.Delay(ms);
        async Task<bool> Until(Func<bool> condition, int timeoutMs = 5000)
        {
            var sw = Stopwatch.StartNew();
            while (sw.ElapsedMilliseconds < timeoutMs)
            {
                if (condition()) return true;
                await Task.Delay(50);
            }
            return condition();
        }

        await Run("startup", () => Task.FromResult<string?>($"{startupMs:F0} ms to first UI work"));

        await Run("hotkey", () =>
        {
            Check(services.HotkeyStatus is HotkeyRegistration.Ok or HotkeyRegistration.InUse, "status " + services.HotkeyStatus);
            var alternatives = services.Hotkey!.AvailableAlternatives();
            return Task.FromResult<string?>($"{services.Settings.Hotkey}: {services.HotkeyStatus}; {alternatives.Count} alternatives free");
        });

        await Run("hotkey-reregister", () =>
        {
            Check(services.ApplyHotkey() is HotkeyRegistration.Ok or HotkeyRegistration.InUse, "re-register failed");
            return Task.FromResult<string?>(null);
        });

        // Brief examples through the real engine (with the real Windows app/file sources).
        var expectations = new (string Query, ResultCategory? Category, string? Contains)[]
        {
            ("250 / 5", ResultCategory.Calculation, "50"),
            ("10 km mile", ResultCategory.Conversion, "6,21"),
            ("uuid", ResultCategory.Text, null),
            ("hash hello", ResultCategory.Text, null),
            ("json {\"a\":1}", ResultCategory.Text, null),
            ("qr https://example.com", ResultCategory.Qr, null),
            ("timer 15m", ResultCategory.Timer, null),
            ("not yeni fikir", ResultCategory.Note, null),
            ("100 usd try", ResultCategory.Currency, null),
            ("app notepad", null, null),
            ("file rapor.pdf", null, null),
        };
        foreach (var (q, cat, contains) in expectations)
        {
            await Run("query: " + q, async () =>
            {
                var results = await Task.Run(() => services.Engine.Search(new QueryContext(q, L.Current, DateTimeOffset.Now), 10));
                var top = results.FirstOrDefault();
                if (cat is not null)
                {
                    Check(top is not null, "no result");
                    Check(top!.Category == cat, $"top is {top.Category}: {top.Title}");
                    if (contains is not null) Check(top.Title.Contains(contains, StringComparison.Ordinal), "title " + top.Title);
                    if (cat == ResultCategory.Qr) Check(top.PreviewPng is { Length: > 100 }, "no QR preview");
                }
                return top is null ? "no results" : $"{top.Category}: {top.Title}";
            });
        }

        await Run("launcher show/search/hide", async () =>
        {
            launcher.ShowLauncher();
            Check(await Until(() => launcher.IsVisible), "launcher not visible");
            launcher.ViewModel.Query = "250 / 5";
            Check(await Until(() => launcher.ViewModel.Results.Count > 0), "no results in launcher");
            var title = launcher.ViewModel.Results[0].Result.Title;
            launcher.HideLauncher();
            Check(await Until(() => !launcher.IsVisible), "launcher did not hide");
            return title;
        });

        await Run("launcher latency", async () =>
        {
            var times = new List<double>();
            for (var i = 0; i < 5; i++)
            {
                var sw = Stopwatch.StartNew();
                launcher.ShowLauncher();
                await Dispatcher.Yield(DispatcherPriority.ContextIdle);
                times.Add(sw.Elapsed.TotalMilliseconds);
                launcher.HideLauncher();
                await Wait(100);
            }
            return $"show-to-idle median {times.Order().ElementAt(2):F0} ms";
        });

        foreach (var tool in Enum.GetValues<ToolId>())
        {
            await Run("studio page: " + tool, async () =>
            {
                showStudio(tool, null);
                await Dispatcher.Yield(DispatcherPriority.ContextIdle);
                var w = studio();
                Check(w is not null && w.IsVisible, "studio not visible");
                Check(w!.CurrentTool == tool && w.CurrentPage is not null, "page not shown");
                return null;
            });
        }

        await Run("theme + language switch", async () =>
        {
            var original = services.Settings.Clone();
            foreach (var (theme, lang) in new[] { (ThemeMode.Light, "en"), (ThemeMode.Dark, "tr"), (ThemeMode.System, "en") })
            {
                var s = services.Settings.Clone();
                s.Theme = theme;
                s.Language = lang;
                services.SaveSettings(s);
                await Dispatcher.Yield(DispatcherPriority.ContextIdle);
            }
            services.SaveSettings(original);
            await Dispatcher.Yield(DispatcherPriority.ContextIdle);
            Check(L.Current == original.LanguageEnum, "language not restored");
            return null;
        });

        await Run("clipboard capture", async () =>
        {
            var marker = "QuickFlow smoke " + Guid.NewGuid().ToString("N")[..8];
            Clipboard.SetDataObject(marker, true);
            Check(await Until(() => services.Clipboard.Query(marker, null, false, 5).Count > 0, 4000), "text not captured");
            return marker;
        });

        await Run("clipboard skips sensitive", async () =>
        {
            const string card = "4111 1111 1111 1111";
            Clipboard.SetDataObject(card, true);
            await Wait(800);
            Check(services.Clipboard.Query("4111", null, false, 5).Count == 0, "card number was stored");
            return services.ClipboardMonitor?.LastDecision?.ToString();
        });

        await Run("clipboard respects private format", async () =>
        {
            var marker = "QuickFlow private " + Guid.NewGuid().ToString("N")[..8];
            var data = new DataObject();
            data.SetText(marker);
            data.SetData("ExcludeClipboardContentFromMonitorProcessing", new MemoryStream([1, 0, 0, 0]));
            Clipboard.SetDataObject(data, true);
            await Wait(800);
            Check(services.Clipboard.Query(marker, null, false, 5).Count == 0, "private content was stored");
            Check(services.ClipboardMonitor?.LastDecision == ClipDecision.MarkedPrivateBySource, "private format not recognized");
            return services.ClipboardMonitor?.LastDecision?.ToString();
        });

        await Run("note create", () =>
        {
            var r = services.Executor.Execute(new CreateNoteAction("smoke note " + Guid.NewGuid().ToString("N")[..6]));
            Check(r != ExecutionResult.Failed, "executor failed");
            Check(services.Notes.Search("smoke note", null).Count > 0, "note not saved");
            return Task.FromResult<string?>(null);
        });

        await Run("timer finishes", async () =>
        {
            var t = services.Timers.Start(TimeSpan.FromSeconds(1), "smoke");
            Check(await Until(() => services.Timers.Timers.Any(x => x.Id == t.Id && x.State == Core.Timers.TimerState.Finished), 4000), "timer did not finish");
            services.Timers.Remove(t.Id);
            return null;
        });

        await Run("backup create + validate", () =>
        {
            var zip = Path.Combine(dir, "smoke.qfbackup");
            BackupService.Create(services.Database, services.Paths.SettingsPath, zip, AppServices.Version);
            var (staging, manifest) = BackupService.Validate(zip);
            Directory.Delete(staging, true);
            return Task.FromResult<string?>($"{new FileInfo(zip).Length} bytes, v{manifest.Version}");
        });

        await Run("settings round trip", () =>
        {
            var loaded = services.SettingsStore.Load();
            Check(loaded.Hotkey == services.Settings.Hotkey, "hotkey differs after reload");
            return Task.FromResult<string?>(null);
        });

        await Run("memory", () =>
        {
            GC.Collect();
            var ws = Process.GetCurrentProcess().WorkingSet64 / (1024 * 1024);
            return Task.FromResult<string?>($"working set {ws} MB, managed {GC.GetTotalMemory(false) / (1024 * 1024)} MB");
        });

        var passed = steps.All(s => s.Passed);
        var report = new
        {
            app = "QuickFlow",
            version = AppServices.Version,
            os = Environment.OSVersion.VersionString,
            passed,
            totalMs = total.Elapsed.TotalMilliseconds,
            steps,
        };
        try
        {
            Directory.CreateDirectory(dir);
            File.WriteAllText(Path.Combine(dir, "smoke-result.json"), JsonSerializer.Serialize(report, new JsonSerializerOptions { WriteIndented = true }));
        }
        catch (Exception ex)
        {
            Log.Error("Smoke report", ex);
        }
        foreach (var s in steps) Log.Info($"SMOKE {(s.Passed ? "PASS" : "FAIL")} {s.Name} ({s.Milliseconds:F0} ms) {s.Detail}");
        ((App)Application.Current).Quit(passed ? 0 : 1);
    }

    /// <summary>The innermost exception's top QuickFlow stack frames, so a CI failure points at the source line.</summary>
    private static string FirstFrames(Exception ex)
    {
        while (ex.InnerException is not null) ex = ex.InnerException;
        var lines = (ex.StackTrace ?? "").Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
        return string.Join(" | ", lines.Where(l => l.Contains("QuickFlow", StringComparison.Ordinal)).Take(3));
    }
}
