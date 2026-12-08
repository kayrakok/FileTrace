namespace QuickFlow.Core.Notes;

public sealed class Note
{
    public long Id { get; set; }
    public string Content { get; set; } = "";
    public string Category { get; set; } = "";
    public bool Pinned { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }

    /// <summary>First non-empty line, shortened.</summary>
    public string Title
    {
        get
        {
            var first = Content.Replace("\r", "").Split('\n').Select(l => l.Trim()).FirstOrDefault(l => l.Length > 0) ?? "";
            return first.Length > 80 ? first[..79] + "…" : first;
        }
    }

    public string Preview
    {
        get
        {
            var lines = Content.Replace("\r", "").Split('\n').Select(l => l.Trim()).Where(l => l.Length > 0).Skip(1);
            var p = string.Join(" ", lines);
            return p.Length > 140 ? p[..139] + "…" : p;
        }
    }
}

public interface INoteStore
{
    Note Create(string content, string category = "");
    void Update(Note note);
    void Delete(long id);
    Note? Get(long id);
    IReadOnlyList<Note> Search(string? text, string? category, int limit = 500);
    IReadOnlyList<string> Categories();
    void SetPinned(long id, bool pinned);
}

public interface IUsageStore : Commands.IUsageRanking
{
    void Record(string usageKey, string title, string? detail);
    IReadOnlyList<(string Key, string Title, string? Detail, DateTimeOffset LastUsed)> Recent(int count);
    void Clear();
}
