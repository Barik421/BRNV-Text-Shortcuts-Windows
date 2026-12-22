using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows.Input;
using Brnv.Core;
using Brnv.Storage;

namespace Brnv.Desktop;

public sealed class RelayCommand(Action execute) : ICommand
{
    public event EventHandler? CanExecuteChanged { add { } remove { } }
    public bool CanExecute(object? parameter) => true;
    public void Execute(object? parameter) => execute();
}
public sealed class MainViewModel : INotifyPropertyChanged
{
    private readonly Repository repository;
    public Settings Preferences { get; }
    public Localization L => Localization.Current;
    // Mutable UI state must not participate in equality/hash codes used by WPF selectors.
    public sealed class ShortcutRow(Shortcut model, string category, int number = 0, string restriction = "") : INotifyPropertyChanged
    {
        public Shortcut Model { get; } = model;
        public string Category { get; } = category;
        public int Number { get; } = number;
        private bool marked;
        public bool Marked { get => marked; set { if (marked == value) return; marked = value; PropertyChanged?.Invoke(this, new(nameof(Marked))); } }
        public event PropertyChangedEventHandler? PropertyChanged;
        public string Name => Model.Name;
        public string DisplayName => (Number > 0 ? $"{Number}. " : "") + Name + restriction;
        public string Trigger => string.Join("  ·  ", Model.Triggers());
        public string Preview => Text.ReplaceLineEndings(" ");
        public string Text { get { var text = TemplateField.Display(Model.Text); return text.Length <= 240 ? text : text[..(char.IsHighSurrogate(text[239]) ? 239 : 240)] + "…"; } }
        public long UsageCount => Model.UsageCount;
        public bool Enabled => Model.Enabled && restriction.Length == 0;
        public bool Favorite => Model.Favorite;
    }
    public ObservableCollection<ShortcutRow> Items { get; private set; } = [];
    private List<Shortcut> cachedShortcuts = [];
    private Dictionary<Guid, string> folderNames = [];
    public int TotalCount => cachedShortcuts.Count;
    public int FolderCount => folderNames.Count;
    public string SearchKey => Preferences.SearchKey;
    public record FolderChoice(Guid? Id, string Name, bool Active);
    public IReadOnlyList<FolderChoice> FolderChoices { get; private set; } = [];
    public FolderChoice? ActiveFolder => FolderChoices.FirstOrDefault(x=>x.Active);
    public bool ManyFolders => FolderCount > 5;
    public IReadOnlyList<FolderChoice> FolderChips => ManyFolders ? [] : FolderChoices;
    public bool ExpansionActive => Preferences.Enabled;
    public ObservableCollection<Category> Categories { get; } = [];
    public ShortcutRow? SelectedRow { get; set; }
    public Shortcut? Selected => SelectedRow?.Model;
    public Guid[] MarkedIds => Items.Where(x => x.Marked).Select(x => x.Model.Id).ToArray();
    public int MarkedCount => Items.Count(x => x.Marked);
    public bool HasMarked => MarkedCount > 0;
    public string SelectionLabel => string.Format(L["SelectedCount"], MarkedCount);
    private bool isSelecting;
    public bool IsSelecting
    {
        get => isSelecting;
        set { if (isSelecting == value) return; isSelecting = value; if (!value) MarkAll(false); Notify(); Notify(nameof(SelectionActionLabel)); }
    }
    public string SelectionActionLabel => L[IsSelecting ? "Cancel" : "SelectMode"];
    private bool changingSelection;
    private void SelectionChanged() { if (changingSelection) return; Notify(nameof(MarkedCount)); Notify(nameof(HasMarked)); Notify(nameof(SelectionLabel)); }
    public void MarkAll(bool value) { changingSelection = true; try { foreach (var row in Items) row.Marked = value; } finally { changingSelection = false; SelectionChanged(); } }
    public void DeleteMarked() { repository.DeleteMany(MarkedIds); Reload(); }
    public void MoveMarked(Guid? folder) { Access.CheckFolder(folder); repository.MoveToFolder(MarkedIds, folder); MarkAll(false); Reload(); }
    public string Section { get; set; } = "All";
    private string search = "";
    public string Search { get => search; set { search = value; Refresh(false); } }
    private int sort;
    public int Sort { get => sort; set { sort = value; Refresh(false); } }
    private int filter;
    public int Filter { get => filter; set { filter = value; Refresh(false); } }
    private Guid? category;
    public Guid? CategoryFilter { get => category; set { category = value == Guid.Empty ? null : value; Refresh(false); } }
    public string Status => L[Preferences.Enabled ? "Active" : "Paused"];
    public event PropertyChangedEventHandler? PropertyChanged;
    public event Action? Changed;
    public LibraryAccess Access { get; private set; } = null!;
    public ProductPlan Plan { get; private set; }
    public void SetPlan(ProductPlan plan) { if (Plan != plan) { Plan = plan; Reload(); } }
    public MainViewModel(Repository repository, Settings settings, ProductPlan plan=ProductPlan.Free) { Plan=plan; this.repository = repository; Preferences = settings; Refresh(); }
    public void Notify([CallerMemberName] string? name = null)
    {
        PropertyChanged?.Invoke(this, new(name));
        if (name==nameof(Status)) PropertyChanged?.Invoke(this,new(nameof(ExpansionActive)));
    }
    public void Refresh(bool reload = true)
    {
        if (reload)
        {
            cachedShortcuts = repository.Shortcuts();
            var folders = repository.Categories();
            Access = new(Plan, Preferences, cachedShortcuts, folders);
            folderNames = folders.ToDictionary(x => x.Id, x => x.Name);
            Categories.Clear(); Categories.Add(new(Guid.Empty, L["None"]));
            foreach (var c in folders.OrderByDescending(x=>x.Pinned).ThenBy(x => x.Name)) Categories.Add(c);
            if (Section is "All" or "Favorites" && category is Guid id && !folderNames.ContainsKey(id)) category=null;
            Notify(nameof(TotalCount)); Notify(nameof(FolderCount)); Notify(nameof(SearchKey));
        }
        if (reload || FolderChoices.FirstOrDefault(x=>x.Active)?.Id != category)
        {
            FolderChoices = folderNames.Count == 0 ? [] :
                [new(null,L[Section=="Favorites" ? "Favorites":"All"],category==null), .. Categories.Skip(1).Select(c=>new FolderChoice(c.Id,c.Name,c.Id==category))];
            Notify(nameof(FolderChoices));
            Notify(nameof(ManyFolders));
            Notify(nameof(FolderChips));
            Notify(nameof(ActiveFolder));
        }
        var all = cachedShortcuts;
        IEnumerable<Shortcut> selected = all.Where(x => (x.Name.Contains(search, StringComparison.CurrentCultureIgnoreCase) || x.Triggers().Any(t => t.Contains(search, StringComparison.OrdinalIgnoreCase)) || x.Text.Contains(search, StringComparison.CurrentCultureIgnoreCase)) && (!category.HasValue || x.CategoryId == category) && (filter == 0 || Access.Active.Contains(x.Id) == (filter == 1)));
        if (Section == "Favorites") selected = selected.Where(x => x.Favorite);
        if (Section == "Recent") selected = selected.Where(x => x.LastUsed.HasValue).OrderByDescending(x => x.LastUsed);
        else selected = sort switch { 1 => selected.OrderByDescending(x => x.UsageCount), 2 => selected.OrderByDescending(x => x.Modified), _ => selected.OrderBy(x => x.Name) };
        selected = ShortcutSearch.PinsFirst(selected);
        var selectedId = Selected?.Id;
        var markedIds = MarkedIds.ToHashSet();
        Items = new(selected.Select((s, index) => new ShortcutRow(s, s.CategoryId is Guid id ? folderNames.GetValueOrDefault(id, L["None"]) : L["None"], Preferences.NumberShortcuts ? index + 1 : 0,
            Access.Advanced || Access.Active.Contains(s.Id) ? "" : LibraryAccess.NeedsPro(s) ? "  ·  Pro" : s.Enabled ? $"  ·  Free {LibraryAccess.ShortcutLimit}/{LibraryAccess.ShortcutLimit}" : "")));
        foreach (var row in Items) { row.Marked = markedIds.Contains(row.Model.Id); row.PropertyChanged += (_, _) => SelectionChanged(); }
        SelectedRow = Items.FirstOrDefault(x => x.Model.Id == selectedId);
        Notify(nameof(Items)); Notify(nameof(SelectedRow));
        Notify(nameof(Status));
        SelectionChanged();
    }
    public void Save(Shortcut shortcut)
    {
        var library = repository.Shortcuts();
        var previous = library.FirstOrDefault(x=>x.Id==shortcut.Id);
        var access = new LibraryAccess(Plan, Preferences, library, repository.Categories());
        access.CheckSave(shortcut,previous);
        var all = library.Where(x => x.Id != shortcut.Id).Append(shortcut).ToArray();
        Validation.Shortcut(shortcut, all);
        if (TriggerMatcher.Conflict(all, Preferences) is string conflict) throw new ValidationException(conflict);
        repository.Save(shortcut); Refresh(); Changed?.Invoke();
    }
    public void Delete() { if (Selected == null) return; repository.Delete(Selected); Refresh(); Changed?.Invoke(); }
    public void Reload() { Refresh(); Changed?.Invoke(); }
}
