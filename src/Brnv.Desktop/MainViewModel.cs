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
    public sealed record ShortcutRow(Shortcut Model, string Category, int Number = 0)
    {
        public string Name => Model.Name;
        public string DisplayName => Number > 0 ? $"{Number}. {Name}" : Name;
        public string Trigger => Model.Trigger;
        public string Text => Model.Text.Length <= 240 ? Model.Text : Model.Text[..(char.IsHighSurrogate(Model.Text[239]) ? 239 : 240)] + "…";
        public long UsageCount => Model.UsageCount;
        public bool Enabled => Model.Enabled;
        public bool Favorite => Model.Favorite;
    }
    public ObservableCollection<ShortcutRow> Items { get; private set; } = [];
    private List<Shortcut> cachedShortcuts = [];
    private Dictionary<Guid, string> folderNames = [];
    public ObservableCollection<Category> Categories { get; } = [];
    public ShortcutRow? SelectedRow { get; set; }
    public Shortcut? Selected => SelectedRow?.Model;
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
    public MainViewModel(Repository repository, Settings settings) { this.repository = repository; Preferences = settings; Refresh(); }
    public void Notify([CallerMemberName] string? name = null) => PropertyChanged?.Invoke(this, new(name));
    public void Refresh(bool reload = true)
    {
        if (reload)
        {
            cachedShortcuts = repository.Shortcuts();
            var folders = repository.Categories();
            folderNames = folders.ToDictionary(x => x.Id, x => x.Name);
            Categories.Clear(); Categories.Add(new(Guid.Empty, L["None"]));
            foreach (var c in folders.OrderBy(x => x.Name)) Categories.Add(c);
        }
        var all = cachedShortcuts;
        IEnumerable<Shortcut> selected = all.Where(x => (x.Name.Contains(search, StringComparison.CurrentCultureIgnoreCase) || x.Trigger.Contains(search, StringComparison.OrdinalIgnoreCase) || x.Text.Contains(search, StringComparison.CurrentCultureIgnoreCase)) && (!category.HasValue || x.CategoryId == category) && (filter == 0 || x.Enabled == (filter == 1)));
        if (Section == "Favorites") selected = selected.Where(x => x.Favorite);
        if (Section == "Recent") selected = selected.Where(x => x.LastUsed.HasValue).OrderByDescending(x => x.LastUsed);
        else selected = sort switch { 1 => selected.OrderByDescending(x => x.UsageCount), 2 => selected.OrderByDescending(x => x.Modified), _ => selected.OrderBy(x => x.Name) };
        var selectedId = Selected?.Id;
        Items = new(selected.Select((s, index) => new ShortcutRow(s, s.CategoryId is Guid id ? folderNames.GetValueOrDefault(id, L["None"]) : L["None"], Preferences.NumberShortcuts ? index + 1 : 0)));
        SelectedRow = Items.FirstOrDefault(x => x.Model.Id == selectedId);
        Notify(nameof(Items)); Notify(nameof(SelectedRow));
        Notify(nameof(Status));
    }
    public void Save(Shortcut shortcut)
    {
        var all = repository.Shortcuts().Where(x => x.Id != shortcut.Id).Append(shortcut).ToArray();
        Validation.Shortcut(shortcut, all);
        if (!Preferences.DelimiterMode && TriggerMatcher.HasOverlap(all)) throw new ValidationException("Overlap");
        repository.Save(shortcut); Refresh(); Changed?.Invoke();
    }
    public void Delete() { if (Selected == null) return; repository.Delete(Selected); Refresh(); Changed?.Invoke(); }
    public void Reload() { Refresh(); Changed?.Invoke(); }
}
