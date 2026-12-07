using FileTrace.App.Localization;
using FileTrace.Core;
using FileTrace.Core.Model;

namespace FileTrace.App.Services;

/// <summary>Turns model values into localised, display-ready text, icon glyphs and tones.</summary>
public static class Format
{
    public static string Date(DateTime? utc) =>
        utc is null || utc == DateTime.MinValue ? "—" : utc.Value.ToLocalTime().ToString("g", Loc.Instance.Culture);

    public static string DateLong(DateTime? utc) =>
        utc is null || utc == DateTime.MinValue ? "—" : utc.Value.ToLocalTime().ToString("dd MMMM yyyy HH:mm:ss", Loc.Instance.Culture);

    public static string Size(long? bytes) => PathUtil.FormatSize(bytes);

    public static string Number(long n) => n.ToString("N0", Loc.Instance.Culture);

    public static string Relative(DateTime? utc)
    {
        if (utc is null) return "—";
        var d = DateTime.UtcNow - utc.Value;
        if (d.TotalSeconds < 60) return Loc.T("Time.JustNow");
        if (d.TotalMinutes < 60) return Loc.F("Time.MinutesAgo", (int)d.TotalMinutes);
        if (d.TotalHours < 24) return Loc.F("Time.HoursAgo", (int)d.TotalHours);
        if (d.TotalDays < 30) return Loc.F("Time.DaysAgo", (int)d.TotalDays);
        return Date(utc);
    }

    public static string EventKind(FileEventKind k) => Loc.T("Event." + k);

    public static string Glyph(FileEventKind k) => k switch
    {
        FileEventKind.Created => "",
        FileEventKind.Deleted => "",
        FileEventKind.Renamed => "",
        FileEventKind.Moved or FileEventKind.RenamedAndMoved or FileEventKind.ParentMoved => "",
        FileEventKind.Modified => "",
        FileEventKind.Recycled => "",
        FileEventKind.Restored => "",
        FileEventKind.MovedToOtherVolume => "",
        FileEventKind.PossibleCopy => "",
        FileEventKind.VolumeConnected => "",
        FileEventKind.VolumeDisconnected => "",
        FileEventKind.TrackingGap => "",
        FileEventKind.TrackingStarted => "",
        _ => "",
    };

    public static string Tone(FileEventKind k) => k switch
    {
        FileEventKind.Created or FileEventKind.Restored or FileEventKind.VolumeConnected or FileEventKind.TrackingStarted => "success",
        FileEventKind.Deleted => "danger",
        FileEventKind.Recycled or FileEventKind.TrackingGap or FileEventKind.VolumeDisconnected => "warning",
        FileEventKind.Renamed or FileEventKind.Moved or FileEventKind.RenamedAndMoved or FileEventKind.MovedToOtherVolume or FileEventKind.ParentMoved => "accent",
        _ => "muted",
    };

    public static string State(FileState s) => Loc.T("State." + s);

    public static string StateTone(FileState s) => s switch
    {
        FileState.Exists => "success",
        FileState.InRecycleBin => "warning",
        FileState.Deleted => "danger",
        FileState.MovedToOtherVolume => "accent",
        _ => "muted",
    };

    public static string Confidence(Confidence c) => Loc.T("Confidence." + c);
    public static string ConfidenceTone(Confidence c) => c switch { Core.Model.Confidence.High => "success", Core.Model.Confidence.Medium => "warning", _ => "danger" };

    public static string Source(EventSource s) => Loc.T("Source." + s);

    public static string GapReason(string reason) => Loc.Instance[$"Gap.{reason}"] is var t && !t.StartsWith("Gap.", StringComparison.Ordinal) ? t : reason;

    public static string VolumeStatus(VolumeStatus s) => Loc.T("VolumeStatus." + s);

    public static string VolumeTone(VolumeRecord v) => v.Status switch
    {
        Core.Model.VolumeStatus.Tracking => "success",
        Core.Model.VolumeStatus.Limited => "warning",
        Core.Model.VolumeStatus.Starting => "accent",
        Core.Model.VolumeStatus.Error => "danger",
        _ => "muted",
    };

    public static string Mode(TrackingMode m) => Loc.T("Mode." + m);

    public static string StatusDetail(string? detail) =>
        string.IsNullOrEmpty(detail) ? "" : Loc.Instance["Detail." + detail] is var t && !t.StartsWith("Detail.", StringComparison.Ordinal) ? t : detail;

    public static string FileGlyph(bool isDir, string ext) => isDir ? "" : ext switch
    {
        "jpg" or "jpeg" or "png" or "gif" or "bmp" or "heic" or "webp" or "tif" or "tiff" or "raw" => "",
        "mp4" or "mov" or "avi" or "mkv" or "wmv" => "",
        "mp3" or "wav" or "flac" or "m4a" or "ogg" => "",
        "zip" or "rar" or "7z" or "tar" or "gz" => "",
        "pdf" => "",
        _ => "",
    };

    /// <summary>One-line human description of an event.</summary>
    public static string Describe(FileEventRecord e)
    {
        string N(string? p) => PathUtil.GetName(p ?? "");
        return e.Kind switch
        {
            FileEventKind.Renamed => Loc.F("Describe.Renamed", N(e.OldPath), N(e.NewPath)),
            FileEventKind.Moved => Loc.F("Describe.Moved", N(e.NewPath)),
            FileEventKind.RenamedAndMoved => Loc.F("Describe.RenamedAndMoved", N(e.OldPath), N(e.NewPath)),
            FileEventKind.ParentMoved => Loc.F("Describe.ParentMoved", N(e.NewPath)),
            FileEventKind.Created => Loc.F("Describe.Created", N(e.NewPath)),
            FileEventKind.Deleted => e.Detail == "recyclebin-emptied" ? Loc.F("Describe.Emptied", N(e.OldPath)) : Loc.F("Describe.Deleted", N(e.OldPath)),
            FileEventKind.Modified => Loc.F("Describe.Modified", N(e.NewPath)),
            FileEventKind.Recycled => Loc.F("Describe.Recycled", N(e.OldPath)),
            FileEventKind.Restored => Loc.F("Describe.Restored", N(e.NewPath)),
            FileEventKind.MovedToOtherVolume => Loc.F("Describe.MovedToOtherVolume", N(e.OldPath)),
            FileEventKind.PossibleCopy => Loc.F("Describe.PossibleCopy", N(e.NewPath)),
            FileEventKind.VolumeConnected => Loc.T("Describe.VolumeConnected"),
            FileEventKind.VolumeDisconnected => Loc.T("Describe.VolumeDisconnected"),
            FileEventKind.TrackingStarted => Loc.T("Describe.TrackingStarted"),
            FileEventKind.TrackingGap => Loc.F("Describe.Gap", GapReason(e.Detail ?? "")),
            _ => e.Kind.ToString(),
        };
    }
}
