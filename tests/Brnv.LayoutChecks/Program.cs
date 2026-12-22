using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Brnv.Core;
using Brnv.Desktop;
using Brnv.Storage;
using Localization = Brnv.Desktop.Localization;

// Isolated Windows layout smoke check. No real profile, hooks, tray, accounts or startup.
// Render DPI exercises rasterization, not actual WM_DPICHANGED/mixed-monitor behavior.
internal static class Program
{
    [STAThread] private static void Main(string[] args)
    {
        var output = Path.GetFullPath("artifacts/layout-checks"); Directory.CreateDirectory(output);
        var database = Path.Combine(output, $"synthetic-{Guid.NewGuid():N}.db");
        try
        {
            var app = new LayoutApp();
            app.Resources.MergedDictionaries.Add(new ResourceDictionary { Source = new Uri("/Brnv.Desktop;component/Theme.xaml", UriKind.Relative) });
            var clock=new LayoutClock();
            using var repository = new Repository(database, args.Contains("--sections") ? clock : TimeProvider.System);
            repository.Save(new Shortcut { Name = "Synthetic long shortcut name for layout checks", Trigger = ";layout", Text = "Synthetic multiline text\nUnicode: 🙂 Україна", Favorite = true });
            Localization.Current.SetLanguage("uk");
            var vm = new MainViewModel(repository, new Settings { CloseToTray = true }, ProductPlan.Pro);
            if (args.Contains("--sections"))
            {
                var window=new MainWindow(vm,repository,app);
                var l=Localization.Current;
                var browser=(FrameworkElement)window.FindName("FolderBrowser");
                var other=(FrameworkElement)window.FindName("Other");
                var host=(FrameworkElement)window.FindName("EditorHost");
                void Capture(string title)
                {
                    window.Dispatcher.Invoke(()=>{},DispatcherPriority.ApplicationIdle);
                    foreach(var target in new[]{browser,other,host})
                    {
                        target.BeginAnimation(UIElement.OpacityProperty,null);
                        target.RenderTransform=Transform.Identity;
                    }
                    window.UpdateLayout();
                    foreach(var bar in Descendants(other).OfType<Border>().Where(b=>b.HasAnimatedProperties))
                        bar.BeginAnimation(FrameworkElement.HeightProperty,null);
                    window.UpdateLayout();
                    var shot=new RenderTargetBitmap((int)window.ActualWidth,(int)window.ActualHeight,96,96,PixelFormats.Pbgra32);
                    shot.Render(window);
                    var png=new PngBitmapEncoder(); png.Frames.Add(BitmapFrame.Create(shot));
                    using var file=File.Create(Path.Combine(output,title+".png")); png.Save(file);
                }
                window.Show();
                app.ApplyPalette(true);
                window.ShowPage("Categories");
                Capture("folders-empty");
                window.ShowPage("Trash");
                Capture("trash-empty");
                var series=new[]{4,6,3,7,5,8,2};
                var snippets=new[]{"Вітання клієнта","Підпис підтримки","Реквізити оплати","Статус замовлення","Повернення коштів"}
                    .Select((name,i)=>new Shortcut { Name=name,Trigger=";"+new[]{"hi","sig","pay","status","refund"}[i],
                        Text="Дякуємо за звернення. Ваш запит отримано, відповідь надійде найближчим часом.",UsageCount=140-i*25 }).ToArray();
                foreach(var snippet in snippets) repository.Save(snippet);
                for(int d=0;d<7;d++) for(int n=0;n<series[d];n++)
                    repository.RecordUsage(snippets[d%5].Id,"layout",DateTimeOffset.Now.AddDays(d-6));
                foreach(var title in new[]{"Підтримка","Листування","Договори","Звіти","Повернення коштів","Робота","Службові відповіді","Архів","Навчання","Фінанси"})
                {
                    var group=repository.CreateFolder(title,title=="Підтримка" ? snippets.Select(s=>s.Id).ToArray() : []);
                    if(title=="Підтримка") repository.PinFolders([group.Id],true);
                }
                clock.Now=DateTimeOffset.UtcNow.AddDays(-29).AddHours(-3);
                foreach(var label in new[]{"Нагадування про зустріч","Робочий підпис","Вітання колеги","Підтвердження оплати для корпоративних клієнтів"})
                {
                    var deleted=new Shortcut { Name=label,Trigger=";"+label.Split(' ')[0],Text="Test" };
                    repository.Save(deleted); repository.Delete(deleted); clock.Now=clock.Now.AddDays(8);
                }
                clock.Now=DateTimeOffset.UtcNow;
                repository.DeleteFolder(repository.CreateFolder("Тимчасові нотатки",[]).Id);
                foreach(var dark in new[]{true,false})
                {
                    window.Width=dark ? 1200 : 900; window.Height=dark ? 820 : 600;
                    app.ApplyPalette(dark);
                    foreach(var page in new[]{"Statistics","Trash","Categories"})
                    {
                        window.ShowPage(page);
                        Capture(page+(dark ? "-dark":"-light"));
                        if(page=="Trash" && !Descendants(other).OfType<TextBlock>().Any(x=>x.Text==l["TrashSoon"]))
                            throw new InvalidOperationException("Missing expiry warning");
                        if(page!="Statistics") continue;
                        foreach(var expected in new[]{30,8,12,7})
                        {
                            var key=expected switch {30=>"PeriodMonth",8=>"PeriodWeeks",12=>"PeriodYear",_=>"PeriodWeek"};
                            Descendants(other).OfType<RadioButton>().Single(b=>Equals(b.Content,l[key])).IsChecked=true;
                            window.UpdateLayout();
                            if(Descendants(other).OfType<UsageChart>().Single().Children.OfType<UniformGrid>().Single().Columns!=expected)
                                throw new InvalidOperationException("Statistics period");
                        }
                    }
                }
                void ClickFolder(string key)
                {
                    Descendants(browser).OfType<Button>().Single(b=>Equals(b.Content,l[key])).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    window.UpdateLayout();
                }
                Descendants(browser).OfType<TextBox>().Single().Text="Догов";
                ClickFolder("SelectMode"); ClickFolder("SelectAll"); ClickFolder("PinFolders");
                if(repository.Categories().Count(c=>c.Pinned)!=2) throw new InvalidOperationException("Select only filtered folders");
                ClickFolder("NewCategory");
                foreach (var dark in new[]{true,false})
                {
                    app.ApplyPalette(dark);
                    Capture(dark ? "new-folder-dark" : "new-folder");
                    var choice=Descendants(host).OfType<CheckBox>().First();
                    var label=Descendants(choice).OfType<TextBlock>().Single(t=>
                        t.Text==System.Windows.Automation.AutomationProperties.GetName(choice));
                    if (label.Foreground!=window.FindResource("TextBrush"))
                        throw new InvalidOperationException("Folder assignment label must follow the theme");
                }
                Descendants(host).OfType<TextBox>().First().Text="Тести";
                Descendants(host).OfType<CheckBox>().First().IsChecked=true;
                Descendants(host).OfType<Button>().Single(b=>b.IsDefault).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                if(vm.Section!="Folder" || vm.Items.Count!=1) throw new InvalidOperationException("Folder assignment");
                window.ShowPage("Trash"); window.UpdateLayout();
                var before=repository.Trash().Count;
                Descendants(other).OfType<Button>().First().RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                if(repository.Trash().Count!=before-1) throw new InvalidOperationException("Trash restore");
                window.ShowPage("Statistics");
                window.UpdateLayout();
                var reset=Descendants(other).OfType<Button>().Single(b=>Equals(b.Content,l["ResetStats"]));
                reset.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                ((Button)window.FindName("CancelOperation")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                if(repository.Usage().Count==0) throw new InvalidOperationException("Reset on cancel");
                reset.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                var shortcutCount=repository.Shortcuts().Count;
                ((Button)window.FindName("AcceptOperation")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                if(repository.Usage().Count!=0 || repository.Shortcuts().Count!=shortcutCount)
                    throw new InvalidOperationException("Reset must preserve shortcuts");
                window.Hide();
                Console.WriteLine("PASS: charts, filtered selection, folder creation, expiry warning and restore");
                return;
            }
            if (args.Contains("--studio"))
            {
                var window=new MainWindow(vm,repository,app);
                var l=Localization.Current;
                var host=(FrameworkElement)window.FindName("EditorHost");
                var settings=(ScrollViewer)window.FindName("Other");
                void Capture(string title)
                {
                    window.Dispatcher.Invoke(()=>{},DispatcherPriority.ApplicationIdle);
                    foreach (var target in new FrameworkElement[]{host,settings})
                    {
                        target.BeginAnimation(UIElement.OpacityProperty,null);
                        target.RenderTransform=Transform.Identity;
                    }
                    window.UpdateLayout();
                    var shot=new RenderTargetBitmap((int)window.ActualWidth,(int)window.ActualHeight,96,96,PixelFormats.Pbgra32);
                    shot.Render(window);
                    var png=new PngBitmapEncoder();
                    png.Frames.Add(BitmapFrame.Create(shot));
                    using var file=File.Create(Path.Combine(output,title+".png"));
                    png.Save(file);
                }
                var sample=new Shortcut { Name="Запит деталей звернення", Trigger=";bug", Aliases=[";logs"],
                    Text="Вітаємо, ⟦name⟧!\n\nДякуємо за звернення до підтримки BRNV. Щоб ми могли відтворити помилку, надішліть, будь ласка, такі дані.\n\n• Версія Windows\n• Знімок екрана\n• Короткий опис дій перед збоєм\n\nЗ повагою,\nкоманда BRNV" };
                repository.Save(sample);
                window.Show();
                foreach (var dark in new[]{true,false})
                {
                    app.ApplyPalette(dark);
                    var theme=dark ? "dark" : "light";
                    window.Width=dark ? 1200 : 900;
                    window.Height=dark ? 820 : 600;
                    window.ShowPage("All");
                    window.UpdateLayout();
                    Descendants(window).OfType<Button>().Single(b=>b.Tag is Shortcut s && s.Id==sample.Id && Equals(b.ToolTip,l["Edit"]))
                        .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    Capture("editor-"+theme);
                    var help=Descendants(host).OfType<Button>().Single(b=>
                        System.Windows.Automation.AutomationProperties.GetName(b)==l["TriggerHelp"]);
                    help.Focus();
                    help.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    var ring=(Border)help.Template.FindName("Frame",help);
                    if (ring.BorderBrush==help.FindResource("AccentBrush") || help.FocusVisualStyle==null || help.ToolTip==null)
                        throw new InvalidOperationException("Trigger help focus");
                    var save=Descendants(host).OfType<Button>().Single(b=>b.IsDefault);
                    AssertInside(window,save);
                    var preview=Descendants(host).OfType<Button>().Single(b=>Equals(b.Content,l["ShowPreview"]));
                    preview.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    window.UpdateLayout();
                    var outputBox=Descendants(host).OfType<RichTextBox>().Single(b=>b.IsReadOnly);
                    var inputBox=Descendants(host).OfType<RichTextBox>().Single(b=>!b.IsReadOnly);
                    if (!outputBox.IsVisible || (outputBox.TranslatePoint(new Point(),window).X>inputBox.TranslatePoint(new Point(),window).X+200)!=dark)
                        throw new InvalidOperationException("Preview pane position");
                    var previewFrame=(Border)((FrameworkElement)outputBox.Parent).Parent;
                    previewFrame.BeginAnimation(UIElement.OpacityProperty,null);
                    previewFrame.RenderTransform=Transform.Identity;
                    Capture("preview-"+theme);
                    save.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    if(vm.Section!="All" || repository.Shortcuts().Single(s=>s.Id==sample.Id).Text!=sample.Text)
                        throw new InvalidOperationException("Editor save");
                    window.ShowPage("Settings");
                    Capture("settings-"+theme);
                    var themes=Descendants(settings).OfType<RadioButton>().ToArray();
                    if(themes.Length!=3) throw new InvalidOperationException("Theme control");
                    themes[1].IsChecked=true;
                    if(!themes[1].IsChecked.GetValueOrDefault() || themes.Count(t=>t.IsChecked==true)!=1)
                        throw new InvalidOperationException("Theme selection");
                    var addApp=Descendants(settings).OfType<Button>().Single(b=>Equals(b.Content,l["AddApplication"]));
                    addApp.BringIntoView();
                    Capture("exceptions-"+theme);
                    var excluded=Descendants(settings).OfType<TextBox>().Single(b=>System.Windows.Automation.AutomationProperties.GetName(b)==l["Exclusions"]);
                    var first=excluded.Text.Split(';').First();
                    var remove=Descendants(settings).OfType<Button>().Single(b=>Equals(b.ToolTip,l["Delete"]+" · "+first));
                    remove.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    var draft=(Settings)excluded.GetBindingExpression(TextBox.TextProperty)!.ResolvedSource;
                    if(draft.ExcludedApps.Split(';').Contains(first) || !vm.Preferences.ExcludedApps.Split(';').Contains(first))
                        throw new InvalidOperationException("Exclusion must only change draft before save");
                    settings.ScrollToEnd();
                    Capture("settings-data-"+theme);
                    AssertInside(window,(FrameworkElement)window.FindName("SaveSettingsHeader"));
                }
                window.Hide();
                Console.WriteLine("PASS: responsive editor, preview, save and settings");
                return;
            }
            if (args.Contains("--library"))
            {
                var mail=repository.CreateFolder("Листування",[]);
                var work=repository.CreateFolder("Робота",[]);
                var support=repository.CreateFolder("Підтримка",[]);
                var examples = new[] {
                    ("Підпис для листів","/sig","З повагою, Олександр Коваленко · BRNV",mail,248),
                    ("Запрошення на зустріч","/meet","Зустрінемося завтра о 10:00. До зустрічі!",work,164),
                    ("Деталі звернення",";bug","Надішліть версію програми та знімок екрана.",support,87),
                    ("Подяка",";ty","Дякую за допомогу! Гарного дня 🙂",mail,72),
                    ("Статус замовлення",";order","Ваше замовлення вже в дорозі.",support,65),
                    ("Щотижневий звіт",";report","Результати тижня\nПлани на наступний тиждень",work,53),
                    ("Відпустка",";away","Повернуся в понеділок.",mail,12)
                };
                foreach (var (name,trigger,text,group,uses) in examples)
                    repository.Save(new Shortcut { Name=name,Trigger=trigger,Text=text,CategoryId=group.Id,
                        UsageCount=uses,Enabled=uses!=12,Favorite=uses>100,Pinned=uses==248 });
                vm.Sort=1;
                var window=new MainWindow(vm,repository,app);
                var menu=(Button)window.FindName("FolderSelector");
                var query=(TextBox)window.FindName("FolderQuery");
                var results=(ListBox)window.FindName("FolderResults");
                void Pick(Button anchor, string search, Guid? id)
                {
                    anchor.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    window.Dispatcher.Invoke(()=>{},DispatcherPriority.ApplicationIdle);
                    query.Text=search;
                    if (results.SelectedItem is not MainViewModel.FolderChoice choice || choice.Id!=id)
                        throw new InvalidOperationException($"Folder search failed: items={results.Items.Count}, open={((Popup)window.FindName("FolderPopup")).IsOpen}, marked={vm.MarkedCount}, query matches={vm.Categories.Count(f=>f.Name.Contains(search,StringComparison.CurrentCultureIgnoreCase))}");
                    query.RaiseEvent(new System.Windows.Input.KeyEventArgs(System.Windows.Input.Keyboard.PrimaryDevice,
                        PresentationSource.FromVisual(query), 0, System.Windows.Input.Key.Enter)
                        { RoutedEvent=System.Windows.Input.Keyboard.PreviewKeyDownEvent });
                    window.UpdateLayout();
                }
                window.ShowPage("All");
                window.Show();
                foreach (var numbered in new[]{true,false})
                {
                    window.ShowPage("Settings");
                    window.UpdateLayout();
                    var toggle=Descendants(window).OfType<CheckBox>().Single(b=>
                        System.Windows.Automation.AutomationProperties.GetName(b)==Localization.Current["NumberShortcuts"]);
                    toggle.SetCurrentValue(CheckBox.IsCheckedProperty,numbered);
                    toggle.RaiseEvent(new RoutedEventArgs(CheckBox.ClickEvent));
                    if (repository.LoadSettings().NumberShortcuts!=numbered)
                        throw new InvalidOperationException("Numbering did not persist immediately");
                    foreach (var section in new[]{"Favorites","All"})
                    {
                        window.ShowPage(section);
                        window.UpdateLayout();
                        var first=vm.Items.First();
                        var title=(numbered ? "1. " : "")+first.Name;
                        if (!Descendants(window).OfType<TextBlock>().Any(t=>t.DataContext==first && t.Text==title))
                            throw new InvalidOperationException("Numbering in "+section);
                    }
                }
                foreach (var dark in new[]{true,false})
                {
                    app.ApplyPalette(dark);
                    window.Width=dark ? 1200 : 900;
                    window.Height=820;
                    window.Dispatcher.Invoke(()=>{},DispatcherPriority.ApplicationIdle);
                    var view=(FrameworkElement)window.FindName("Library");
                    view.BeginAnimation(UIElement.OpacityProperty,null);
                    view.RenderTransform=Transform.Identity;
                    window.UpdateLayout();
                    if(vm.TotalCount!=8 || vm.Items.Count(x=>x.Favorite)!=3 || vm.FolderCount!=3)
                        throw new InvalidOperationException("Library counts");
                    var shot=new RenderTargetBitmap((int)window.ActualWidth,(int)window.ActualHeight,96,96,PixelFormats.Pbgra32);
                    shot.Render(window);
                    var png=new PngBitmapEncoder();
                    png.Frames.Add(BitmapFrame.Create(shot));
                    using var file=File.Create(Path.Combine(output,dark ? "library-dark.png":"library-light.png"));
                    png.Save(file);
                    if (!dark)
                    {
                        if (!menu.IsVisible) throw new InvalidOperationException("Missing compact folder menu");
                        Pick(menu,"обот",work.Id);
                        window.UpdateLayout();
                        if (vm.Items.Count!=2 || vm.CategoryFilter!=work.Id) throw new InvalidOperationException("Compact folder filter");
                        Pick(menu,vm.L["All"],null);
                        window.UpdateLayout();
                        if (vm.Items.Count!=8) throw new InvalidOperationException("Clearing compact folder filter");
                    }
                }
                window.Width=1200;
                window.UpdateLayout();
                var chip=Descendants(window).OfType<Button>().Single(b=>b.DataContext is MainViewModel.FolderChoice choice && choice.Id==mail.Id);
                chip.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                if(vm.Items.Count!=3 || vm.Items.Any(i=>i.Model.CategoryId!=mail.Id)) throw new InvalidOperationException("Folder filter");
                window.ShowPage("Favorites");
                window.UpdateLayout();
                if(vm.Items.Count!=3 || vm.CategoryFilter!=null) throw new InvalidOperationException("Folder filter leaked");
                var enable=Descendants(window).OfType<CheckBox>().First(box=>box.Tag is Shortcut);
                var target=(Shortcut)enable.Tag;
                enable.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                if (repository.Shortcuts().Single(x=>x.Id==target.Id).Enabled || vm.HasMarked)
                    throw new InvalidOperationException("Activation switch should only disable the target shortcut");
                for (int n=4;n<=100;n++) repository.CreateFolder($"Проєкт {n:D3}",[]);
                window.ShowPage("All");
                window.Dispatcher.Invoke(()=>{},DispatcherPriority.ApplicationIdle);
                window.UpdateLayout();
                if (!menu.IsVisible || vm.FolderChips.Count!=0 || vm.FolderCount!=100)
                    throw new InvalidOperationException("Large folder list should use search");
                var last=vm.FolderChoices.Single(f=>f.Name=="Проєкт 100");
                vm.IsSelecting=true;
                vm.Items[0].Marked=vm.Items[1].Marked=true;
                window.UpdateLayout();
                var move=Descendants(window).OfType<Button>().Single(b=>Equals(b.Content,vm.L["MoveSelected"]));
                Pick(move,"ЄКТ 100",last.Id);
                vm.IsSelecting=false;
                Pick(menu,"100",last.Id);
                if (vm.Items.Count!=2 || vm.Items.Any(i=>i.Model.CategoryId!=last.Id))
                    throw new InvalidOperationException("Bulk move through folder search");
                var rowMove=Descendants(window).OfType<Button>().First(b=>b.Tag is Shortcut && Equals(b.ToolTip,last.Name));
                Pick(rowMove,"обот",work.Id);
                if (vm.Items.Count!=1 || repository.Shortcuts().Count(s=>s.CategoryId==last.Id)!=1)
                    throw new InvalidOperationException("Single move through folder search");
                window.Hide();
                Console.WriteLine("PASS: library themes, counts and folder filter");
                return;
            }
            if (args.Contains("--profile"))
            {
                var sourcePhoto=new PngBitmapEncoder();
                sourcePhoto.Frames.Add(BitmapFrame.Create(new WriteableBitmap(300,200,96,96,PixelFormats.Bgr32,null)));
                using var buffer=new MemoryStream();
                sourcePhoto.Save(buffer);
                var thumb=MainWindow.EncodePhoto(MainWindow.DecodePhoto(buffer.ToArray()));
                var bytes=Convert.FromBase64String(thumb);
                var decoded=MainWindow.DecodePhoto(bytes);
                if (decoded.PixelWidth!=160 || decoded.PixelHeight!=160) throw new InvalidDataException();
                var window = new MainWindow(vm, repository, app) { Width=980, Height=760 };
                window.ShowPage("Statistics");
                vm.Section="Account";
                window.SelectNavigation(vm.Section);
                window.UpdateLabels();
                var page=(StackPanel)window.FindName("Page");
                page.Children.Clear();
                var dashboard=new ProfileDashboard(Guid.NewGuid(),new("Free","free",null),
                    new(5,DateTimeOffset.UtcNow.AddDays(30),[]),
                    new(new(399,3499,14),new(5,30,5,[new(1,549,4999),new(20,499,4499)])),true,false,"owner@example.org");
                var actions=new List<ProfileChange>();
                var identity = new StackPanel();
                page.Children.Add(MainWindow.ProfileSurface(identity));
                string? editedName=null;
                window.BuildIdentity(identity,dashboard,()=>{},()=>{},()=>{},()=>{},value=>editedName=value,actions.Add);
                if (Descendants(identity).OfType<Button>().Any(b=>Equals(b.Content,Localization.Current["AdminPanel"])))
                    throw new InvalidOperationException("Admin button exposed");
                var devices=new StackPanel();
                var remote=Guid.NewGuid();
                string? target=null;
                window.BuildDevices(devices,dashboard with { Devices=[
                    new(Guid.NewGuid(),"windows",0,1000,true),new(remote,"chrome",0,2000,false)
                ]},value=>target=value);
                var deviceButtons=LogicalTreeHelper.GetChildren(devices).OfType<Border>().Single();
                var rows=(StackPanel)deviceButtons.Child;
                var buttons=rows.Children.OfType<DockPanel>().SelectMany(row=>row.Children.OfType<Button>()).ToArray();
                if (buttons.Length!=2) throw new InvalidOperationException("Device controls");
                buttons[1].RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                if (target!=remote.ToString()) throw new InvalidOperationException("Wrong session");
                buttons[0].RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                if (target!="all") throw new InvalidOperationException("Sign out everywhere");
                var adminCard=new StackPanel();
                window.BuildIdentity(adminCard,dashboard with {AdminRole="owner"},()=>{},()=>{},()=>{},()=>{});
                if (!Descendants(adminCard).OfType<Button>().Any(b=>Equals(b.Content,Localization.Current["AdminPanel"])))
                    throw new InvalidOperationException("Admin button missing");
                for(int i=0;i<40;i++)
                    repository.Save(new Shortcut { Name=$"Basic {i}", Trigger=$";s{i:00}", Text="Test" });
                for(int i=0;i<6;i++) repository.CreateFolder($"Folder {i}",[]);
                vm.SetPlan(ProductPlan.Free);
                window.BuildUsage(page);
                window.BuildRates(page,dashboard with { Team=new(0,null,[]) },actions.Add);
                window.Show();
                foreach (var dark in new[]{true,false})
                {
                    app.ApplyPalette(dark);
                    window.Width=dark ? 1200 : 900;
                    window.Height=860;
                    window.Dispatcher.Invoke(()=>{},DispatcherPriority.ApplicationIdle);
                    window.UpdateLayout();
                    var rateGrid=Descendants(page).OfType<UniformGrid>().Single(g=>g.Children.Count==3);
                    if (rateGrid.ActualWidth<=0 || rateGrid.Children.Cast<Button>().Any(b=>b.ActualWidth<180))
                        throw new InvalidOperationException("Plan cards too narrow");
                    var shot=new RenderTargetBitmap((int)window.ActualWidth,(int)window.ActualHeight,96,96,PixelFormats.Pbgra32);
                    shot.Render(window);
                    var png=new PngBitmapEncoder();
                    png.Frames.Add(BitmapFrame.Create(shot));
                    using var file=File.Create(Path.Combine(output,dark ? "profile-dark.png":"profile-light.png"));
                    png.Save(file);
                }
                window.BuildRoster(page,dashboard,actions.Add);
                void Click(string text)
                {
                    window.UpdateLayout();
                    var button=Descendants(page).OfType<Button>().Single(b=>b.IsVisible &&
                        Descendants(b).OfType<TextBlock>().Any(label=>label.Text==text));
                    button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                }
                var l=Localization.Current;
                var editName=Descendants(identity).OfType<Button>().Single(b=>Equals(b.ToolTip,l["DisplayName"]));
                editName.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                window.UpdateLayout();
                var inputName=Descendants(identity).OfType<TextBox>().Single();
                inputName.Text="  Max 🎧  ";
                var saveName=Descendants(identity).OfType<Button>().Single(b=>
                    Descendants(b).OfType<TextBlock>().Any(label=>label.Text==l["Save"]));
                saveName.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                if (editedName!="Max 🎧") throw new InvalidOperationException("Profile name");
                editName.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Click(l["SelectShortcuts"]);
                window.UpdateLayout();
                var options=Descendants(page).OfType<CheckBox>().Where(box=>box.Content is string title && title.Contains(";")).ToList();
                if (options.Count!=41 || options.Count(o=>o.IsChecked==true)!=40) throw new InvalidOperationException("Free selection");
                var swap=options.Single(o=>o.IsChecked==false);
                var remove=options.First(o=>o.IsChecked==true);
                remove.IsChecked=false;
                remove.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
                swap.IsChecked=true;
                swap.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
                Click(l["Save"]);
                if (repository.LoadSettings().FreeShortcuts.Length!=40 || vm.Access.Folders.Count!=5)
                    throw new InvalidOperationException("Free usage persistence");
                Click(l["PerYear"]);
                Click("Pro");
                Click(string.Format(l["TrialPro"],14));
                if(actions.Count!=0) throw new InvalidOperationException("Unconfirmed trial");
                Click(l["Confirm"]);
                Click(l["AssignSeat"]);
                Click(l["MySeat"]);
                // Simulate the refresh after confirmation by dismissing the trial panel.
                Click("Business");
                Click(l["Confirm"]);
                if (actions.Count!=2 || actions[0] is not ProfileChange.Trial {Business:false} ||
                    actions[1] is not ProfileChange.Seat { Slot:1 } seat || seat.MemberId!=dashboard.AccountId)
                    throw new InvalidOperationException("Profile controls");
                Click(l["AssignSeat"]);
                var email=Descendants(page).OfType<TextBox>().Single(b=>b.MaxLength==254);
                email.Text="employee@example.org";
                Click(l["InviteNow"]);
                var incoming=new TeamInvitation(Guid.NewGuid(),"owner@example.org",DateTimeOffset.UtcNow.AddDays(7).ToUnixTimeMilliseconds());
                window.BuildInbox(page,dashboard with { Invitations=new([], [incoming]) },actions.Add);
                Click(l["JoinTeam"]);
                if (actions.Count!=4 || actions[2] is not ProfileChange.Invite { Email:"employee@example.org" } ||
                    actions[3] is not ProfileChange.Reply {Action:"accept"} reply || reply.Id!=incoming.Id)
                    throw new InvalidOperationException("Invitation controls");
                page.Children.Clear();
                var pilot=dashboard with { Subscription=new("Pro","trial",DateTimeOffset.UtcNow.AddDays(3)),
                    Preview=new(1,"Pro","monthly",0,DateTimeOffset.UtcNow.AddDays(30)) };
                window.BuildRates(page,pilot,actions.Add);
                Click("Business");
                var quantity=Descendants(page).OfType<TextBox>().Single();
                quantity.Text="99";
                Click(string.Format(l["SwitchTo"],"Business"));
                Click(l["Cancel"]);
                if (actions.Count!=4) throw new InvalidOperationException("Canceled transition");
                Click(l["PerYear"]);
                Click(string.Format(l["SwitchTo"],"Business"));
                Click(l["Confirm"]);
                if (actions.Last() is not ProfileChange.Switch {Seats:99,Period:"yearly",Plan:"Business",Revision:1})
                    throw new InvalidOperationException("Business transition");
                page.Children.Clear();
                var member=Guid.NewGuid();
                var staffed=dashboard with { Team=new(5,null,[new(1,member,true,"staff@example.org","Олена 🐱"),
                    new(2,Guid.NewGuid(),true,"other@example.org")]) };
                window.BuildRoster(page,staffed,actions.Add);
                window.UpdateLayout();
                const string employee="Олена 🐱 · staff@example.org";
                if (!Descendants(page).OfType<TextBlock>().Any(x=>x.IsVisible && x.Text.Contains(employee)) ||
                    !Descendants(page).OfType<TextBlock>().Any(x=>x.IsVisible && x.Text.Contains("other@example.org")))
                    throw new InvalidOperationException("Roster name or email fallback missing");
                page.Children.Clear();
                window.BuildShared(page,staffed);
                window.Dispatcher.Invoke(()=>{},DispatcherPriority.ApplicationIdle);
                var teamFolder=new SharedFolder(Guid.NewGuid(),"Support",1,"owner",
                    [new(Guid.NewGuid(),"Welcome",";hi","Hello")], new() { [member]="use" });
                app.ApplyShared(new(dashboard.AccountId,[teamFolder]));
                Click("Support · 1");
                window.UpdateLayout();
                bool Shows(string label) => Descendants(page).OfType<TextBlock>().Any(x=>x.Text==label);
                if (!Shows(employee) || !Shows("other@example.org") || !Shows(l["Edit"])) throw new InvalidOperationException("Sharing owner");
                var formatted=teamFolder.Items[0] with {Version=2,Text="Hello ⟦?Status|!s|OK=Approved⟧",
                    Formatting=[new(0,5,Emphasis.Bold,Alignment.Left)]};
                app.ApplyShared(new(dashboard.AccountId,[teamFolder with {Role="edit",Revision=2,Items=[formatted]}]));
                Click(l["Edit"]);
                window.UpdateLayout();
                var teamEditor=Descendants(page).OfType<FormattedEditor>().Single();
                if (teamEditor.Text!="Hello ⟦?Status⟧" || !teamEditor.Capture().SequenceEqual(formatted.Formatting!))
                    throw new InvalidOperationException("Team editor lost formatting or field");
                Click(l["ShowPreview"]);
                window.UpdateLayout();
                var previewBox=Descendants(page).OfType<RichTextBox>().Single(x=>x.IsReadOnly);
                if (!new System.Windows.Documents.TextRange(previewBox.Document.ContentStart,previewBox.Document.ContentEnd).Text.Contains("Approved"))
                    throw new InvalidOperationException("Shared field preview");
                app.ApplyShared(new(dashboard.AccountId,[teamFolder with {Role="use",Revision=2}]));
                window.UpdateLayout();
                if (Shows(l["Edit"]) || !Shows("Hello")) throw new InvalidOperationException("Read only");
                app.ApplyShared(new(dashboard.AccountId,[]));
                if (Shows("Hello")) throw new InvalidOperationException("Revoked access");
                window.Hide();
                Console.WriteLine("PASS: profile, seat assignment and shared folder permissions");
                return;
            }
            if (args.Contains("--selection-regression"))
            {
                repository.Save(new Shortcut { Name = "Second synthetic", Trigger = ";second", Text = "Synthetic" });
                repository.Save(new Shortcut { Name = "Third synthetic", Trigger = ";third", Text = "Synthetic" });
                vm.Reload();
                var testWindow = new MainWindow(vm, repository, app); testWindow.Show(); testWindow.ShowPage("All"); vm.IsSelecting = true;
                testWindow.Dispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle); testWindow.UpdateLayout();
                var list = Descendants((DependencyObject)testWindow.FindName("Library")).OfType<ListBox>().Single();
                var rows = vm.Items.ToArray(); list.SelectedItem = rows[2];
                // A partially visible third card must not scroll the first card away
                // when the user clicks it in selection mode. Count-only checks miss this.
                list.ScrollIntoView(rows[0]); testWindow.UpdateLayout();
                var firstCard = (ListBoxItem)list.ItemContainerGenerator.ContainerFromItem(rows[0]);
                list.Height = firstCard.ActualHeight * 2.5; list.VerticalAlignment = VerticalAlignment.Top;
                testWindow.UpdateLayout();
                var scroller = Descendants(list).OfType<ScrollViewer>().First();
                scroller.ScrollToTop(); testWindow.UpdateLayout();
                var thirdCard = (ListBoxItem)list.ItemContainerGenerator.ContainerFromItem(rows[2]);
                list.RaiseEvent(new System.Windows.Input.MouseButtonEventArgs(System.Windows.Input.Mouse.PrimaryDevice, 0, System.Windows.Input.MouseButton.Left)
                    { RoutedEvent = UIElement.PreviewMouseDownEvent, Source = thirdCard });
                thirdCard.Focus(); thirdCard.BringIntoView();
                testWindow.Dispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle); testWindow.UpdateLayout();
                if (scroller.VerticalOffset > 0.1)
                    throw new InvalidOperationException($"Pointer selection scrolled the first card away: offset={scroller.VerticalOffset}.");
                thirdCard.RaiseEvent(new System.Windows.Input.KeyEventArgs(System.Windows.Input.Keyboard.PrimaryDevice,
                    PresentationSource.FromVisual(testWindow), 0, System.Windows.Input.Key.Down)
                    { RoutedEvent = System.Windows.Input.Keyboard.PreviewKeyDownEvent });
                thirdCard.BringIntoView();
                testWindow.Dispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle); testWindow.UpdateLayout();
                if (scroller.VerticalOffset <= 0.1) throw new InvalidOperationException("Keyboard navigation must still reveal the focused card.");
                for (var index = 0; index < 3; index++)
                {
                    list.ScrollIntoView(rows[index]); testWindow.UpdateLayout();
                    var item = (ListBoxItem)list.ItemContainerGenerator.ContainerFromItem(rows[index]);
                    if (index < 2) SelectionBox(item).IsChecked = true;
                    else list.RaiseEvent(new System.Windows.Input.MouseButtonEventArgs(System.Windows.Input.Mouse.PrimaryDevice, 0, System.Windows.Input.MouseButton.Left)
                        { RoutedEvent = UIElement.MouseLeftButtonUpEvent, Source = item });
                    if (vm.MarkedCount != index + 1 || vm.Items.Count != 3 || list.Items.Count != 3)
                        throw new InvalidOperationException($"Selection regression: step={index}, marked={vm.MarkedCount}, rows={vm.Items.Count}, containers={list.Items.Count}");
                }
                for (var pass = 0; pass < 3; pass++) foreach (var row in rows)
                {
                    list.SelectedItem = row; list.ScrollIntoView(row); testWindow.UpdateLayout();
                    var item = list.ItemContainerGenerator.ContainerFromItem(row) as ListBoxItem;
                    if (item == null || !ReferenceEquals(item.DataContext, row)) throw new InvalidOperationException("Row container lost its identity.");
                    var check = SelectionBox(item); check.IsChecked = false; check.IsChecked = true;
                    if (vm.MarkedCount != 3) throw new InvalidOperationException("Toggling one row changed another selection.");
                }
                if (repository.Shortcuts().Count != 3) throw new InvalidOperationException("Selection changed stored data.");
                testWindow.Hide(); Console.WriteLine("PASS: pointer selection preserves viewport; keyboard can scroll; three-row selection and stored data remain intact."); return;
            }
            // Exercise the real bubbling Escape handler from a focused editor field.
            var navigationWindow = new MainWindow(vm, repository, app); navigationWindow.Show();
            var folder = repository.CreateFolder("Synthetic navigation folder", []);
            navigationWindow.ShowPage("Folder", folder.Id); navigationWindow.CreateShortcut();
            navigationWindow.Dispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);
            var editor = (FrameworkElement)navigationWindow.FindName("EditorHost");
            var field = Descendants(editor).OfType<TextBox>().First();
            field.RaiseEvent(new System.Windows.Input.KeyEventArgs(System.Windows.Input.Keyboard.PrimaryDevice,
                PresentationSource.FromVisual(navigationWindow), 0, System.Windows.Input.Key.Escape)
                { RoutedEvent = System.Windows.Input.Keyboard.KeyDownEvent });
            if (vm.Section != "Folder" || vm.CategoryFilter != folder.Id)
                throw new InvalidOperationException("Escape must return a clean editor to its source folder.");
            navigationWindow.ShowPage("All"); navigationWindow.UpdateLayout();
            var library = (FrameworkElement)navigationWindow.FindName("Library");
            var modeButton = Descendants(library).OfType<Button>().Single(b => Equals(b.Content, Localization.Current["SelectMode"]));
            if (vm.IsSelecting) throw new InvalidOperationException("Selection mode must start off.");
            modeButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            navigationWindow.UpdateLayout();
            if (!vm.IsSelecting || Math.Abs(modeButton.ActualHeight - 44) > 1) throw new InvalidOperationException("Selection button mode/height failed.");
            foreach (var section in new[] { "All", "Favorites" })
            {
                navigationWindow.ShowPage(section); navigationWindow.UpdateLayout();
                var filter = Descendants(library).OfType<ComboBox>().First();
                if (Math.Abs(filter.ActualHeight - modeButton.ActualHeight) > 1 ||
                    Math.Abs(filter.TranslatePoint(new Point(), navigationWindow).Y - modeButton.TranslatePoint(new Point(), navigationWindow).Y) > 1)
                    throw new InvalidOperationException("Library filter and selection button must align.");
            }
            navigationWindow.ShowPage("All"); modeButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); navigationWindow.UpdateLayout();
            var selectAll = Descendants(library).OfType<Button>().Single(b => Equals(b.Content, Localization.Current["SelectAll"]));
            selectAll.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            if (vm.MarkedCount != 1) throw new InvalidOperationException("Select-all button failed.");
            navigationWindow.UpdateLayout();
            var checkbox = SelectionBox(library);
            if (checkbox.IsChecked != true) throw new InvalidOperationException("Selection checkbox did not reflect select-all.");
            checkbox.IsChecked = false;
            if (vm.HasMarked) throw new InvalidOperationException("Checkbox did not clear selection.");
            if (args.Contains("--selection-only"))
            {
                vm.MarkAll(true); navigationWindow.Width = 1200; navigationWindow.Height = 820;
                library.BeginAnimation(UIElement.OpacityProperty, null); library.RenderTransform = Transform.Identity;
                navigationWindow.Dispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle); navigationWindow.UpdateLayout();
                var bitmap = new RenderTargetBitmap(1200, 820, 96, 96, PixelFormats.Pbgra32); bitmap.Render(navigationWindow);
                var encoder = new PngBitmapEncoder(); encoder.Frames.Add(BitmapFrame.Create(bitmap));
                using (var stream = File.Create(Path.Combine(output, "selection-mode.png"))) encoder.Save(stream);
                modeButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); navigationWindow.UpdateLayout();
                if (vm.IsSelecting || vm.HasMarked || checkbox.IsVisible) throw new InvalidOperationException("Leaving selection mode must hide and clear checkboxes.");
                repository.CreateFolder("Another synthetic folder", []); navigationWindow.ShowPage("Categories"); navigationWindow.UpdateLayout();
                void FolderAction(string key)
                {
                    var page = (FrameworkElement)navigationWindow.FindName("FolderBrowser");
                    Descendants(page).OfType<Button>().Single(b => Equals(b.Content, Localization.Current[key])).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    navigationWindow.UpdateLayout();
                }
                FolderAction("SelectMode"); FolderAction("SelectAll"); FolderAction("PinFolders");
                if (repository.Categories().Any(c => !c.Pinned)) throw new InvalidOperationException("Folder bulk pin failed.");
                FolderAction("SelectAll");
                var other = (UIElement)navigationWindow.FindName("FolderBrowser"); other.BeginAnimation(UIElement.OpacityProperty, null); other.RenderTransform = Transform.Identity;
                bitmap = new RenderTargetBitmap(1200, 820, 96, 96, PixelFormats.Pbgra32); bitmap.Render(navigationWindow);
                encoder = new PngBitmapEncoder(); encoder.Frames.Add(BitmapFrame.Create(bitmap));
                using (var stream = File.Create(Path.Combine(output, "folder-selection.png"))) encoder.Save(stream);
                FolderAction("UnpinFolders"); if (repository.Categories().Any(c => c.Pinned)) throw new InvalidOperationException("Folder unpin failed.");
                navigationWindow.Hide(); Console.WriteLine("PASS: All/Favorites alignment, selection, editor Escape and folder bulk pin/unpin."); return;
            }
            navigationWindow.Hide();
            var cases = 0;
            foreach (var language in Localization.Languages.Keys)
            foreach (var size in new[] { (Width: 900, Height: 500), (Width: 1200, Height: 820) })
            foreach (var page in new[] { "All", "Statistics", "Settings", "Editor" })
            {
                Localization.Current.SetLanguage(language);
                var window = new MainWindow(vm, repository, app); window.Show();
                window.Width = size.Width; window.Height = size.Height;
                if (page == "Editor") window.CreateShortcut(); else window.ShowPage(page);
                window.Dispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);
                window.UpdateLayout();
                // Complete reveal animations without changing OS animation preferences.
                foreach (var name in new[] { "Library", "Other", "EditorHost" })
                {
                    var element = (UIElement)window.FindName(name);
                    element.BeginAnimation(UIElement.OpacityProperty, null);
                    element.RenderTransform = Transform.Identity;
                }
                window.UpdateLayout();
                AssertInside(window, (FrameworkElement)window.FindName("Heading"));
                if (page == "Settings") AssertInside(window, (FrameworkElement)window.FindName("SaveSettingsHeader"));
                if (page == "Editor")
                {
                    var host = (FrameworkElement)window.FindName("EditorHost");
                    var save = Descendants(host).OfType<Button>().Single(b => b.IsDefault);
                    AssertInside(window, save);
                    if (!Descendants(host).OfType<ScrollViewer>().Any(s => s.ScrollableHeight > 0) && size.Height == 500)
                        throw new InvalidOperationException("Short editor must expose scrolling.");
                }
                if (page == "Statistics")
                {
                    var metrics = Descendants((DependencyObject)window.FindName("Page")).OfType<UniformGrid>().First();
                    if (metrics.Columns != (size.Width == 900 ? 2 : 3)) throw new InvalidOperationException("Unexpected statistics columns.");
                }
                if (language == "uk")
                    foreach (var scale in new[] { 1.25, 1.5, 2.0 })
                    {
                        foreach (var visual in Descendants(window).OfType<UIElement>()) visual.InvalidateVisual();
                        window.Dispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);
                        var bitmap = new RenderTargetBitmap((int)(window.ActualWidth * scale), (int)(window.ActualHeight * scale), 96 * scale, 96 * scale, PixelFormats.Pbgra32);
                        bitmap.Render(window);
                        var encoder = new PngBitmapEncoder(); encoder.Frames.Add(BitmapFrame.Create(bitmap));
                        using var stream = File.Create(Path.Combine(output, $"{page}-{size.Width}x{size.Height}-{(int)(100 * scale)}.png")); encoder.Save(stream);
                    }
                window.Hide(); cases++;
            }
            Console.WriteLine($"PASS: {cases} layout cases; 24 renders at 125/150/200%. Physical DPI transitions remain manual checks.");
        }
        finally
        {
            // Exact synthetic paths only; never enumerate or delete user databases.
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            foreach (var suffix in new[] { "", "-wal", "-shm" }) File.Delete(database + suffix);
        }
    }
    private static void AssertInside(Window window, FrameworkElement element)
    {
        var bounds = element.TransformToAncestor(window).TransformBounds(new Rect(element.RenderSize));
        if (!element.IsVisible || bounds.Width < 1 || bounds.Height < 1 || bounds.Left < 0 || bounds.Top < 0 || bounds.Right > window.ActualWidth + 1 || bounds.Bottom > window.ActualHeight + 1)
            throw new InvalidOperationException($"Essential control outside window: {element.GetType().Name}");
    }
    private static IEnumerable<DependencyObject> Descendants(DependencyObject root)
    {
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
        {
            var child = VisualTreeHelper.GetChild(root, i); yield return child;
            foreach (var descendant in Descendants(child)) yield return descendant;
        }
    }
    private static CheckBox SelectionBox(DependencyObject root) => Descendants(root).OfType<CheckBox>()
        .Single(box=>box.GetBindingExpression(CheckBox.IsCheckedProperty)?.ParentBinding.Path.Path==nameof(MainViewModel.ShortcutRow.Marked));
    private sealed class LayoutClock : TimeProvider
    {
        public DateTimeOffset Now { get; set; }=DateTimeOffset.UtcNow;
        public override DateTimeOffset GetUtcNow()=>Now;
    }
    private sealed class LayoutApp : App { protected override void OnStartup(StartupEventArgs e) { } }
}
