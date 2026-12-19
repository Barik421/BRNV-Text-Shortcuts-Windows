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
            using var repository = new Repository(database);
            repository.Save(new Shortcut { Name = "Synthetic long shortcut name for layout checks", Trigger = ";layout", Text = "Synthetic multiline text\nUnicode: 🙂 Україна", Favorite = true });
            Localization.Current.SetLanguage("uk");
            var vm = new MainViewModel(repository, new Settings { CloseToTray = true });
            if (args.Contains("--profile"))
            {
                var window = new MainWindow(vm, repository, app) { Width=980, Height=760 };
                window.ShowPage("Statistics");
                var page=(StackPanel)window.FindName("Page");
                page.Children.Clear();
                var dashboard=new ProfileDashboard(Guid.NewGuid(),new("Free","free",null),
                    new(5,DateTimeOffset.UtcNow.AddDays(30),[]),
                    new(new(399,3499,14),new(5,30,5,[new(1,549,4999),new(20,499,4499)])),true,false);
                var actions=new List<ProfileChange>();
                window.BuildRoster(page,dashboard,actions.Add);
                window.BuildRates(page,dashboard,actions.Add);
                window.Show();
                void Click(string text)
                {
                    window.UpdateLayout();
                    var button=Descendants(page).OfType<Button>().Single(b=>
                        Descendants(b).OfType<TextBlock>().Any(label=>label.Text==text));
                    button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                }
                var l=Localization.Current;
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
                window.Hide();
                Console.WriteLine("PASS: profile confirmation, pricing selection and seat assignment");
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
                    if (index < 2) Descendants(item).OfType<CheckBox>().Single().IsChecked = true;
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
                    var check = Descendants(item).OfType<CheckBox>().Single(); check.IsChecked = false; check.IsChecked = true;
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
            var checkbox = Descendants(library).OfType<CheckBox>().First();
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
                    var page = (FrameworkElement)navigationWindow.FindName("Page");
                    Descendants(page).OfType<Button>().Single(b => Equals(b.Content, Localization.Current[key])).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    navigationWindow.UpdateLayout();
                }
                FolderAction("SelectMode"); FolderAction("SelectAll"); FolderAction("PinFolders");
                if (repository.Categories().Any(c => !c.Pinned)) throw new InvalidOperationException("Folder bulk pin failed.");
                FolderAction("SelectAll");
                var other = (UIElement)navigationWindow.FindName("Other"); other.BeginAnimation(UIElement.OpacityProperty, null); other.RenderTransform = Transform.Identity;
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
    private sealed class LayoutApp : App { protected override void OnStartup(StartupEventArgs e) { } }
}
