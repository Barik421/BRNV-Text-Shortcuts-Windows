using System.Windows;
using System.Windows.Controls;
using System.ComponentModel;
using Brnv.Core;

namespace Brnv.Desktop;

public partial class MainWindow
{
    private bool selectingFolders;
    private string folderSearch = "";
    private readonly HashSet<Guid> selectedFolders = [];
    private Action? updateFolderSelection;

    private sealed class FolderRow(Category folder,int count,MainWindow host) : INotifyPropertyChanged
    {
        public Category Folder => folder;
        public int Count => count;
        public bool Selecting { get; } = host.selectingFolders;
        public event PropertyChangedEventHandler? PropertyChanged;
        public bool Marked
        {
            get => host.selectedFolders.Contains(folder.Id);
            set
            {
                if (value==Marked) return;
                if (value) host.selectedFolders.Add(folder.Id);
                else host.selectedFolders.Remove(folder.Id);
                PropertyChanged?.Invoke(this,new(nameof(Marked)));
                host.updateFolderSelection?.Invoke();
            }
        }
    }

    private bool MatchesFolder(Category folder) => folder.Id!=Guid.Empty &&
        folder.Name.Contains(folderSearch.Trim(),StringComparison.CurrentCultureIgnoreCase);

    private void SelectVisibleFolders()
    {
        selectedFolders.UnionWith(vm.Categories.Where(MatchesFolder).Select(f=>f.Id));
        RefreshFolderSelectionPage();
    }

    private void RefreshFolderSelectionPage()
    {
        FolderToolbar.Children.Clear();
        BuildCategories();
    }

    private TextBox SearchField(Panel host,string key)
    {
        var box=new TextBox { Style=(Style)FindResource("SearchInput"), Background=System.Windows.Media.Brushes.Transparent,
            Padding=new Thickness(6,7,6,7), Margin=new Thickness(0), MinHeight=0 };
        System.Windows.Automation.AutomationProperties.SetName(box,L[key]);
        var line=new DockPanel();
        var icon=Brnv.Desktop.Icon.Create("Search",16);
        icon.Margin=new Thickness(12,0,4,0);
        icon.SetResourceReference(Control.ForegroundProperty,"SecondaryBrush");
        line.Children.Add(icon);
        line.Children.Add(OptionInput(box,key));
        host.Children.Add(new Border { Style=(Style)FindResource("SearchFrame"), BorderThickness=new Thickness(1),
            CornerRadius=new CornerRadius(10), Height=40, Child=line });
        return box;
    }

    private void BuildCategories()
    {
        var counts=repository.Shortcuts().Where(s=>s.CategoryId.HasValue)
            .GroupBy(s=>s.CategoryId!.Value).ToDictionary(g=>g.Key,g=>g.Count());
        var rows=vm.Categories.Skip(1).Select(c=>new FolderRow(c,counts.GetValueOrDefault(c.Id),this)).ToList();
        var header=new DockPanel();
        FolderToolbar.Children.Add(header);
        var actions=new StackPanel { Orientation=Orientation.Horizontal };
        DockPanel.SetDock(actions,Dock.Right);
        header.Children.Add(actions);
        void Add(Panel parent,string key,Action action,bool primary=false)
        {
            var button=new Button { Content=L[key], FontSize=13, MinHeight=36, Padding=new Thickness(11,6,11,6),
                BorderThickness=new Thickness(1), Margin=new Thickness(6,2,0,2) };
            if(primary) button.Style=(Style)FindResource("Primary");
            button.Click+=(_,_)=>Run(action);
            parent.Children.Add(button);
        }
        if(rows.Count>0)
            Add(actions,selectingFolders ? "Cancel":"SelectMode",()=>{
                selectingFolders=!selectingFolders; selectedFolders.Clear(); RefreshFolderSelectionPage();
            });
        Add(actions,"NewCategory",()=>FolderForm(null),true);
        var search=SearchField(header,"FindFolder");
        search.Text=folderSearch;
        void Filter()
        {
            var visible=rows.Where(r=>MatchesFolder(r.Folder)).ToList();
            selectedFolders.IntersectWith(visible.Select(r=>r.Folder.Id));
            FolderList.ItemsSource=visible;
            NoFolders.Visibility=visible.Count==0 ? Visibility.Visible : Visibility.Collapsed;
            NoFoldersText.Text=L[rows.Count==0 ? "FolderEmpty":"NotFound"];
            updateFolderSelection?.Invoke();
        }
        search.TextChanged+=(_,_)=> { folderSearch=search.Text; Filter(); };
        updateFolderSelection=null;
        Filter();
        if (!selectingFolders) return;
        var bar=new DockPanel { Margin=new Thickness(0,8,0,0) };
        FolderToolbar.Children.Add(bar);
        var count=new TextBlock { Margin=new Thickness(12,0,0,0), FontWeight=FontWeights.SemiBold };
        DockPanel.SetDock(count,Dock.Right);
        bar.Children.Add(count);
        var tools=new WrapPanel();
        bar.Children.Add(tools);
        Add(tools,"SelectAll",SelectVisibleFolders);
        Add(tools,"ClearSelection",()=>{ selectedFolders.Clear(); RefreshFolderSelectionPage(); });
        void Finish() { selectedFolders.Clear(); vm.Reload(); RefreshFolderSelectionPage(); }
        Add(tools, "PinFolders", () => { repository.PinFolders(selectedFolders, true); Finish(); });
        Add(tools, "UnpinFolders", () => { repository.PinFolders(selectedFolders, false); Finish(); });
        Add(tools, "DeleteSelected", () =>
        {
            var ids = selectedFolders.ToArray(); if (ids.Length == 0) return;
            AskOperation("DeleteSelected",string.Format(L["ConfirmDeleteFolders"],ids.Length),
                ()=>{ repository.DeleteFolders(ids); Finish(); });
        });
        updateFolderSelection = () =>
        {
            count.Text = string.Format(L["SelectedCount"], selectedFolders.Count);
            foreach (var button in tools.Children.OfType<Button>().Skip(1)) button.IsEnabled = selectedFolders.Count > 0;
        };
        updateFolderSelection();
    }
}
