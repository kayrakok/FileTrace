using System.Collections.ObjectModel;
using System.Windows.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using QuickFlow.Core.Localization;
using QuickFlow.Core.Notes;

namespace QuickFlow.App.ViewModels;

public sealed partial class NoteRow : ObservableObject
{
    public NoteRow(Note note) => Note = note;
    public Note Note { get; private set; }
    public long Id => Note.Id;
    public string Title => Note.Title.Length == 0 ? L.T("notesPage.untitled") : Note.Title;
    public string Preview => Note.Preview;
    public string Meta => (Note.Category.Length > 0 ? Note.Category + " · " : "") + Note.UpdatedAt.ToLocalTime().ToString("g", L.CultureFor(L.Current));
    public bool Pinned => Note.Pinned;

    public void Refresh(Note n)
    {
        Note = n;
        OnPropertyChanged(string.Empty);
    }
}

/// <summary>Notes list + editor. Edits are saved automatically shortly after typing stops.</summary>
public sealed partial class NotesViewModel : ObservableObject
{
    public const string AllCategories = "\u0001all";
    private readonly AppServices _services;
    private readonly DispatcherTimer _saveTimer;
    private bool _loading;
    private int _version;

    public NotesViewModel(AppServices services)
    {
        _services = services;
        _saveTimer = new DispatcherTimer(TimeSpan.FromMilliseconds(600), DispatcherPriority.Background, (_, _) => SaveNow(), Dispatcher.CurrentDispatcher);
        _saveTimer.Stop();
        Refresh();
    }

    public ObservableCollection<NoteRow> Notes { get; } = [];
    public ObservableCollection<CategoryOption> Categories { get; } = [];

    public sealed record CategoryOption(string Value, string Label);

    [ObservableProperty] private string _search = "";
    [ObservableProperty] private string _categoryFilter = AllCategories;
    [ObservableProperty] private NoteRow? _selected;
    [ObservableProperty] private string _editorText = "";
    [ObservableProperty] private string _editorCategory = "";
    [ObservableProperty] private string _saveState = "";

    public bool HasSelection => Selected is not null;

    partial void OnSearchChanged(string value) => Refresh();
    partial void OnCategoryFilterChanged(string value) => Refresh();

    partial void OnSelectedChanging(NoteRow? value) => SaveNow();

    partial void OnSelectedChanged(NoteRow? value)
    {
        _loading = true;
        EditorText = value?.Note.Content ?? "";
        EditorCategory = value?.Note.Category ?? "";
        SaveState = "";
        _loading = false;
        OnPropertyChanged(nameof(HasSelection));
    }

    partial void OnEditorTextChanged(string value) => ScheduleSave();
    partial void OnEditorCategoryChanged(string value) => ScheduleSave();

    private void ScheduleSave()
    {
        if (_loading || Selected is null) return;
        SaveState = L.T("notesPage.editing");
        _saveTimer.Stop();
        _saveTimer.Start();
    }

    /// <summary>Writes pending edits. Called by the debounce timer, on selection change and when the page closes.</summary>
    public void SaveNow()
    {
        _saveTimer.Stop();
        if (Selected is not { } row) return;
        var n = row.Note;
        var category = EditorCategory.Trim();
        if (n.Content == EditorText && n.Category == category) return;
        try
        {
            n.Content = EditorText;
            n.Category = category;
            _services.Notes.Update(n);
            var fresh = _services.Notes.Get(n.Id) ?? n;
            row.Refresh(fresh);
            SaveState = L.T("notesPage.saved");
            LoadCategories();
        }
        catch (Exception ex)
        {
            Infrastructure.Log.Error("Note save", ex);
            SaveState = L.T("notesPage.saveFailed");
        }
    }

    public void Refresh(long? select = null)
    {
        SaveNow();
        var version = ++_version;
        var cat = CategoryFilter == AllCategories ? null : CategoryFilter;
        var list = _services.Notes.Search(Search, cat);
        if (version != _version) return;
        var keep = select ?? Selected?.Id;
        _loading = true;
        Notes.Clear();
        foreach (var n in list) Notes.Add(new NoteRow(n));
        _loading = false;
        var target = Notes.FirstOrDefault(r => r.Id == keep) ?? Notes.FirstOrDefault();
        if (!ReferenceEquals(target, Selected)) Selected = target;
        else OnSelectedChanged(Selected);
        LoadCategories();
    }

    private void LoadCategories()
    {
        var current = CategoryFilter;
        var cats = _services.Notes.Categories();
        var wanted = new List<CategoryOption> { new(AllCategories, L.T("notesPage.allCategories")) };
        wanted.AddRange(cats.Select(c => new CategoryOption(c, c.Length == 0 ? L.T("notes.uncategorized") : c)));
        if (wanted.Select(w => w.Value).SequenceEqual(Categories.Select(c => c.Value))) return;
        Categories.Clear();
        foreach (var c in wanted) Categories.Add(c);
        if (Categories.All(c => c.Value != current)) CategoryFilter = AllCategories;
        else OnPropertyChanged(nameof(CategoryFilter));
    }

    public void New(string content = "")
    {
        SaveNow();
        var category = CategoryFilter == AllCategories ? "" : CategoryFilter;
        var n = _services.Notes.Create(content, category);
        Search = "";
        Refresh(n.Id);
        _services.RaiseDataChanged();
    }

    public void TogglePin()
    {
        if (Selected is not { } row) return;
        SaveNow();
        _services.Notes.SetPinned(row.Id, !row.Pinned);
        Refresh(row.Id);
    }

    public void Delete()
    {
        if (Selected is not { } row) return;
        _saveTimer.Stop();
        _services.Notes.Delete(row.Id);
        var idx = Notes.IndexOf(row);
        _loading = true;
        Notes.Remove(row);
        _loading = false;
        Selected = Notes.Count == 0 ? null : Notes[Math.Min(idx, Notes.Count - 1)];
        LoadCategories();
    }

    public void Select(long id)
    {
        var row = Notes.FirstOrDefault(r => r.Id == id);
        if (row is null)
        {
            Search = "";
            CategoryFilter = AllCategories;
            Refresh(id);
        }
        else Selected = row;
    }
}
