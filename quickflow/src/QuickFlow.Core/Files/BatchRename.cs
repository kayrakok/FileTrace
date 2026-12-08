using System.Globalization;
using System.Text.RegularExpressions;
using QuickFlow.Core.Text;

namespace QuickFlow.Core.Files;

public enum RenameStatus { Ok, Unchanged, Conflict, Invalid, Missing }

public sealed record RenamePlanItem(string SourcePath, string NewName, RenameStatus Status, string? ErrorKey)
{
    public string Directory => Path.GetDirectoryName(SourcePath)!;
    public string OldName => Path.GetFileName(SourcePath);
    public string TargetPath => Path.Combine(Directory, NewName);
}

public sealed class RenameRules
{
    public string Find { get; set; } = "";
    public string Replace { get; set; } = "";
    public bool MatchCase { get; set; }
    public bool UseRegex { get; set; }
    public string Prefix { get; set; } = "";
    public string Suffix { get; set; } = "";
    /// <summary>When true the base name is replaced by <see cref="Template"/>; "{n}" = number, "{name}" = old name, "{ext}" = extension without dot, "{date}" = modified date.</summary>
    public bool UseTemplate { get; set; }
    public string Template { get; set; } = "{name}";
    public int NumberStart { get; set; } = 1;
    public int NumberPadding { get; set; } = 2;
    public CaseMode? Case { get; set; }
    /// <summary>New extension without dot. Null keeps the extension.</summary>
    public string? NewExtension { get; set; }
    public bool ApplyToExtension { get; set; }
}

public sealed record RenameOutcome(string SourcePath, string? TargetPath, bool Success, string? ErrorKey);

/// <summary>
/// Batch rename planner. Builds a preview first; applying it never overwrites an existing file and never
/// moves a file out of its folder. Swaps (a→b, b→a) are handled with temporary names.
/// </summary>
public static class BatchRename
{
    public static IReadOnlyList<RenamePlanItem> Plan(IReadOnlyList<string> paths, RenameRules rules, Func<string, DateTime>? modified = null)
    {
        modified ??= File.GetLastWriteTime;
        var items = new List<RenamePlanItem>();
        var cmp = StringComparer.OrdinalIgnoreCase; // Windows file names are case-insensitive
        Regex? rx = null;
        if (rules.UseRegex && rules.Find.Length > 0)
        {
            try { rx = new Regex(rules.Find, rules.MatchCase ? RegexOptions.None : RegexOptions.IgnoreCase, TimeSpan.FromMilliseconds(200)); }
            catch (ArgumentException)
            {
                return paths.Select(p => new RenamePlanItem(p, Path.GetFileName(p), RenameStatus.Invalid, "rename.error.regex")).ToList();
            }
        }

        for (var i = 0; i < paths.Count; i++)
        {
            var path = paths[i];
            var oldName = Path.GetFileName(path);
            var ext = Path.GetExtension(oldName);
            var stem = Path.GetFileNameWithoutExtension(oldName);
            var target = rules.ApplyToExtension ? oldName : stem;

            try
            {
                if (rules.UseTemplate)
                {
                    var n = (rules.NumberStart + i).ToString(CultureInfo.InvariantCulture).PadLeft(Math.Clamp(rules.NumberPadding, 1, 10), '0');
                    var date = rules.Template.Contains("{date}", StringComparison.Ordinal) ? modified(path).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) : "";
                    target = rules.Template.Replace("{n}", n).Replace("{name}", stem).Replace("{ext}", ext.TrimStart('.')).Replace("{date}", date);
                    if (rules.ApplyToExtension) target += ext;
                }
                if (rules.Find.Length > 0)
                {
                    target = rx is not null
                        ? rx.Replace(target, rules.Replace)
                        : target.Replace(rules.Find, rules.Replace, rules.MatchCase ? StringComparison.Ordinal : StringComparison.OrdinalIgnoreCase);
                }
                if (rules.Case is { } c) target = TextTools.ChangeCase(target, c, CultureInfo.CurrentCulture);
                target = rules.Prefix + target + rules.Suffix;
            }
            catch (RegexMatchTimeoutException)
            {
                items.Add(new RenamePlanItem(path, oldName, RenameStatus.Invalid, "rename.error.regex"));
                continue;
            }

            var newName = rules.ApplyToExtension ? target : target + ext;
            if (rules.NewExtension is { } ne)
            {
                var clean = ne.Trim().TrimStart('.');
                newName = Path.GetFileNameWithoutExtension(newName) + (clean.Length > 0 ? "." + clean : "");
            }
            items.Add(new RenamePlanItem(path, newName, RenameStatus.Ok, null));
        }

        // Validate names and conflicts.
        var finalNames = new Dictionary<string, int>(cmp);
        foreach (var it in items.Where(x => x.Status == RenameStatus.Ok))
        {
            var key = Path.Combine(it.Directory, it.NewName);
            finalNames[key] = finalNames.GetValueOrDefault(key) + 1;
        }
        var sources = new HashSet<string>(paths.Select(Path.GetFullPath), cmp);

        for (var i = 0; i < items.Count; i++)
        {
            var it = items[i];
            if (it.Status != RenameStatus.Ok) continue;
            if (!File.Exists(it.SourcePath) && !System.IO.Directory.Exists(it.SourcePath))
            {
                items[i] = it with { Status = RenameStatus.Missing, ErrorKey = "rename.error.missing" };
                continue;
            }
            var err = PathSafety.ValidateFileName(it.NewName);
            if (err is not null)
            {
                items[i] = it with { Status = RenameStatus.Invalid, ErrorKey = err };
                continue;
            }
            if (string.Equals(it.NewName, it.OldName, StringComparison.Ordinal))
            {
                items[i] = it with { Status = RenameStatus.Unchanged };
                continue;
            }
            var targetPath = Path.GetFullPath(it.TargetPath);
            if (finalNames[it.TargetPath] > 1)
            {
                items[i] = it with { Status = RenameStatus.Conflict, ErrorKey = "rename.error.duplicate" };
                continue;
            }
            // An existing file that is not itself being renamed (and not a case-only rename of this file).
            var caseOnly = string.Equals(targetPath, Path.GetFullPath(it.SourcePath), StringComparison.OrdinalIgnoreCase);
            if (!caseOnly && (File.Exists(targetPath) || System.IO.Directory.Exists(targetPath)) && !sources.Contains(targetPath))
            {
                items[i] = it with { Status = RenameStatus.Conflict, ErrorKey = "rename.error.exists" };
            }
        }
        // A target that equals another item's source only works if that item really moves away.
        var stuck = new HashSet<string>(items.Where(x => x.Status != RenameStatus.Ok).Select(x => Path.GetFullPath(x.SourcePath)), cmp);
        for (var i = 0; i < items.Count; i++)
        {
            var it = items[i];
            if (it.Status != RenameStatus.Ok) continue;
            var t = Path.GetFullPath(it.TargetPath);
            if (stuck.Contains(t) && !string.Equals(t, Path.GetFullPath(it.SourcePath), StringComparison.OrdinalIgnoreCase))
                items[i] = it with { Status = RenameStatus.Conflict, ErrorKey = "rename.error.exists" };
        }
        return items;
    }

    /// <summary>Applies the Ok items of a plan. Uses temporary names so swaps and case-only renames work. Never overwrites.</summary>
    public static IReadOnlyList<RenameOutcome> Apply(IReadOnlyList<RenamePlanItem> plan)
    {
        var results = new List<RenameOutcome>();
        var staged = new List<(RenamePlanItem Item, string Temp)>();
        foreach (var it in plan.Where(p => p.Status == RenameStatus.Ok))
        {
            var temp = Path.Combine(it.Directory, ".qf-rename-" + Guid.NewGuid().ToString("N")[..12] + ".tmp");
            try
            {
                MoveNoOverwrite(it.SourcePath, temp);
                staged.Add((it, temp));
            }
            catch (Exception ex)
            {
                results.Add(new RenameOutcome(it.SourcePath, null, false, ErrorKeyFor(ex)));
            }
        }
        foreach (var (it, temp) in staged)
        {
            try
            {
                var target = PathSafety.CombineSafe(it.Directory, it.NewName);
                MoveNoOverwrite(temp, target);
                results.Add(new RenameOutcome(it.SourcePath, target, true, null));
            }
            catch (Exception ex)
            {
                // Put the file back under its old name.
                try { MoveNoOverwrite(temp, it.SourcePath); } catch { /* leave temp; reported below */ }
                results.Add(new RenameOutcome(it.SourcePath, null, false, ErrorKeyFor(ex)));
            }
        }
        return results;
    }

    /// <summary>Reverses successful outcomes (used by "Undo").</summary>
    public static IReadOnlyList<RenameOutcome> Undo(IReadOnlyList<RenameOutcome> outcomes)
    {
        var plan = outcomes.Where(o => o.Success && o.TargetPath is not null)
            .Select(o => new RenamePlanItem(o.TargetPath!, Path.GetFileName(o.SourcePath), RenameStatus.Ok, null))
            .ToList();
        return Apply(plan);
    }

    private static void MoveNoOverwrite(string from, string to)
    {
        if (System.IO.Directory.Exists(from)) System.IO.Directory.Move(from, to);
        else File.Move(from, to, overwrite: false);
    }

    private static string ErrorKeyFor(Exception ex) => ex switch
    {
        UnauthorizedAccessException => "file.error.access",
        FileNotFoundException or DirectoryNotFoundException => "rename.error.missing",
        IOException => "rename.error.io",
        _ => "rename.error.io",
    };
}
