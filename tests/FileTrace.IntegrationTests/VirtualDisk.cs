using System.Diagnostics;
using System.Text;

namespace FileTrace.IntegrationTests;

/// <summary>A real VHDX created, formatted and mounted with diskpart. Requires administrator rights.</summary>
public sealed class VirtualDisk : IDisposable
{
    public string File { get; }
    public string FileSystem { get; }
    public string Label { get; }
    public char Letter { get; private set; }
    public string Root => $"{Letter}:\\";
    public bool Attached { get; private set; }

    private VirtualDisk(string file, string fs, string label)
    {
        File = file;
        FileSystem = fs;
        Label = label;
    }

    public static VirtualDisk Create(string fileSystem, string label, int sizeMb = 256)
    {
        var file = Path.Combine(Path.GetTempPath(), $"ft-it-{label}-{Guid.NewGuid():N}.vhdx");
        var d = new VirtualDisk(file, fileSystem, label);
        DiskPart($"""
            create vdisk file="{file}" maximum={sizeMb} type=expandable
            select vdisk file="{file}"
            attach vdisk
            convert mbr
            create partition primary
            format fs={fileSystem} label="{label}" quick
            assign
            """);
        // Let Windows pick the letter: a letter that looks free may still be reserved by the mount manager.
        WaitUntil(() => d.FindVolumeLetter() is not null, 20_000, $"volume {label} did not get a letter");
        d.Letter = d.FindVolumeLetter()!.Value;
        d.Attached = true;
        WaitUntil(() => Directory.Exists(d.Root), 20_000, $"{d.Root} did not appear");
        return d;
    }

    public void Detach()
    {
        DiskPart($"""
            select vdisk file="{File}"
            detach vdisk
            """);
        Attached = false;
        WaitUntil(() => !Directory.Exists(Root), 20_000, $"{Root} did not disappear");
    }

    /// <summary>Re-attaches the disk, optionally under a different drive letter.</summary>
    public void Attach(char? newLetter = null)
    {
        var wanted = newLetter ?? Letter;
        DiskPart($"""
            select vdisk file="{File}"
            attach vdisk
            """);
        // Windows may auto-assign the old letter; move it to the requested one.
        WaitUntil(() => FindVolumeLetter() is not null, 20_000, "volume did not come back");
        var current = FindVolumeLetter()!.Value;
        if (current != wanted)
        {
            DiskPart($"""
                select volume {current}
                assign letter={wanted}
                """);
        }
        Letter = wanted;
        Attached = true;
        WaitUntil(() => Directory.Exists(Root), 20_000, $"{Root} did not appear");
    }

    private char? FindVolumeLetter()
    {
        foreach (var d in DriveInfo.GetDrives())
        {
            try { if (d.IsReady && d.VolumeLabel == Label) return d.Name[0]; } catch { }
        }
        return null;
    }

    public static char FreeLetter(params char[] avoid)
    {
        var used = DriveInfo.GetDrives().Select(d => char.ToUpperInvariant(d.Name[0])).ToHashSet();
        for (var c = 'T'; c <= 'Z'; c++)
            if (!used.Contains(c) && !avoid.Contains(c)) return c;
        throw new InvalidOperationException("No free drive letter.");
    }

    /// <summary>The oldest USN still in the drive's change journal, as fsutil reports it.</summary>
    public static long FirstUsn(char letter)
    {
        var output = VirtualDisk.Run("fsutil.exe", $"usn queryjournal {letter}:");
        var m = System.Text.RegularExpressions.Regex.Match(output, @"First Usn\s*:\s*0x([0-9a-fA-F]+)");
        if (!m.Success) throw new InvalidOperationException("Could not read First Usn from fsutil:\n" + output);
        return Convert.ToInt64(m.Groups[1].Value, 16);
    }

    public static string Run(string exe, string args, int timeoutMs = 120_000)
    {
        var psi = new ProcessStartInfo(exe, args) { RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false, CreateNoWindow = true };
        using var p = Process.Start(psi)!;
        var stdout = p.StandardOutput.ReadToEndAsync();
        var stderr = p.StandardError.ReadToEndAsync();
        if (!p.WaitForExit(timeoutMs)) { p.Kill(); throw new TimeoutException($"{exe} {args} timed out"); }
        var output = stdout.Result + stderr.Result;
        if (p.ExitCode != 0) throw new InvalidOperationException($"{exe} {args} failed ({p.ExitCode}):\n{output}");
        return output;
    }

    private static void DiskPart(string script)
    {
        var f = Path.GetTempFileName();
        System.IO.File.WriteAllText(f, script, Encoding.ASCII);
        try { Run("diskpart.exe", $"/s \"{f}\""); }
        finally { System.IO.File.Delete(f); }
    }

    public static void WaitUntil(Func<bool> condition, int timeoutMs, string message)
    {
        var sw = Stopwatch.StartNew();
        while (!condition())
        {
            if (sw.ElapsedMilliseconds > timeoutMs) throw new TimeoutException(message);
            Thread.Sleep(100);
        }
    }

    public void Dispose()
    {
        try { if (Attached) Detach(); } catch { }
        try { System.IO.File.Delete(File); } catch { }
    }
}
