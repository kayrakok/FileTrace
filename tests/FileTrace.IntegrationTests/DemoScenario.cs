using FileTrace.Core.Model;
using FileTrace.Data;

namespace FileTrace.IntegrationTests;

/// <summary>
/// Produces a realistic data folder by running the real engine against a real NTFS virtual disk.
/// CI uses the result to render UI screenshots. Only runs when FILETRACE_DEMO_DATA names an output folder;
/// the virtual disk is left attached so the screenshots show a connected drive.
/// </summary>
public class DemoScenario
{
    [Fact]
    public void BuildDemoData()
    {
        Requires.RealDisks();
        var output = Environment.GetEnvironmentVariable("FILETRACE_DEMO_DATA");
        Assert.SkipWhen(string.IsNullOrEmpty(output), "FILETRACE_DEMO_DATA not set");

        var disk = VirtualDisk.Create("ntfs", "Veriler", 512); // intentionally not disposed
        using var host = new EngineHost("Veriler", dataFolder: output);
        host.Start();
        var r = disk.Root;
        void Step() => Thread.Sleep(1200);
        long Vol() => host.Volume("Veriler").Id;
        void Seen(string rel) => EngineHost.WaitFor(() => host.Q.FindByPath(Vol(), rel) is not null, what: rel);

        Directory.CreateDirectory(r + @"Belgeler\Projeler\2026");
        Directory.CreateDirectory(r + @"Belgeler\Raporlar");
        Directory.CreateDirectory(r + @"Belgeler\Arsiv");
        Directory.CreateDirectory(r + @"Fotograflar");
        File.WriteAllBytes(r + @"Belgeler\Projeler\2026\teklif_v1.docx", new byte[48_213]);
        File.WriteAllBytes(r + @"Belgeler\Raporlar\rapor_ocak.xlsx", new byte[120_400]);
        File.WriteAllBytes(r + @"Belgeler\Raporlar\rapor_subat.xlsx", new byte[131_072]);
        File.WriteAllBytes(r + @"Belgeler\butce_2026.xlsx", new byte[64_000]);
        File.WriteAllBytes(r + @"Belgeler\sunum.pptx", new byte[2_400_000]);
        File.WriteAllText(r + @"Belgeler\eski_notlar.txt", "notlar");
        File.WriteAllBytes(r + @"Fotograflar\tatil_001.jpg", new byte[3_100_000]);
        File.WriteAllBytes(r + @"Fotograflar\tatil_002.jpg", new byte[2_900_000]);
        Seen(@"Fotograflar\tatil_002.jpg");
        Step();

        File.Move(r + @"Belgeler\Projeler\2026\teklif_v1.docx", r + @"Belgeler\Projeler\2026\teklif_v2.docx"); Step();
        File.AppendAllText(r + @"Belgeler\sunum.pptx", "degisiklik"); Step();
        File.Move(r + @"Belgeler\Projeler\2026\teklif_v2.docx", r + @"Belgeler\Projeler\2026\Teklif - Son.docx"); Step();
        Directory.Move(r + @"Belgeler\Raporlar", r + @"Belgeler\Raporlar 2026"); Step();
        Directory.Move(r + @"Belgeler\Raporlar 2026", r + @"Belgeler\Arsiv\Raporlar 2026"); Step();
        File.Move(r + @"Belgeler\Projeler\2026\Teklif - Son.docx", r + @"Belgeler\Arsiv\Teklif - Son.docx"); Step();
        File.Copy(r + @"Belgeler\butce_2026.xlsx", r + @"Belgeler\Arsiv\butce_2026.xlsx"); Step();
        ShellOps.Recycle(r + @"Fotograflar\tatil_002.jpg"); Step();
        File.Delete(r + @"Belgeler\eski_notlar.txt"); Step();
        File.AppendAllText(r + @"Belgeler\sunum.pptx", "son hali");

        Seen(@"Belgeler\Arsiv\Teklif - Son.docx");
        Seen(@"Belgeler\Arsiv\Raporlar 2026\rapor_subat.xlsx");
        EngineHost.WaitFor(() => host.Q.Search(new SearchQuery { NameText = "tatil_002" }).Items.Any(f => f.State == FileState.InRecycleBin), what: "recycled photo");
        EngineHost.WaitFor(() => host.Q.Search(new SearchQuery { NameText = "eski_notlar" }).Items.Any(f => f.State == FileState.Deleted), what: "deleted notes");
        Thread.Sleep(1500);
        host.Stop();

        File.WriteAllText(Path.Combine(output!, "demo-root.txt"), disk.Root);
    }
}
