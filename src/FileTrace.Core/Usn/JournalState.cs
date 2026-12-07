namespace FileTrace.Core.Usn;

public enum JournalContinuity
{
    /// <summary>No cursor stored yet: first time this volume is tracked.</summary>
    FirstRun,
    /// <summary>The stored cursor is still valid; continue reading.</summary>
    Continue,
    /// <summary>The journal was deleted/recreated (journal id changed).</summary>
    JournalReset,
    /// <summary>Records after the cursor were purged (wraparound / size limit).</summary>
    Wrapped,
    /// <summary>The cursor is ahead of the journal: inconsistent, treat as reset.</summary>
    CursorInvalid,
}

public static class JournalStateEvaluator
{
    public static JournalContinuity Evaluate(ulong? storedJournalId, long? storedNextUsn, UsnJournalData current)
    {
        if (storedJournalId is null || storedNextUsn is null) return JournalContinuity.FirstRun;
        if (storedJournalId.Value != current.JournalId) return JournalContinuity.JournalReset;
        if (storedNextUsn.Value > current.NextUsn) return JournalContinuity.CursorInvalid;
        var lowest = Math.Max(current.FirstUsn, current.LowestValidUsn);
        if (storedNextUsn.Value < lowest) return JournalContinuity.Wrapped;
        return JournalContinuity.Continue;
    }
}
