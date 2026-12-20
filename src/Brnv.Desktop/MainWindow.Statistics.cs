using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using Brnv.Core;

namespace Brnv.Desktop;

public partial class MainWindow
{
    private UsagePeriod usagePeriod = UsagePeriod.Week;
    public void RefreshStatistics() { if (vm.Section == "Statistics") { Page.Children.Clear(); BuildStatistics(); } }
    private void BuildStatistics()
    {
        var days = repository.Usage();
        var today = DateOnly.FromDateTime(DateTime.Today);
        var valid = days.Where(x => x.Day <= today).ToArray();
        var metrics = new UniformGrid { Columns = 3, Margin = new Thickness(0, 0, -12, 12) };
        metrics.SizeChanged += (_, _) => metrics.Columns = metrics.ActualWidth < 420 ? 1 : metrics.ActualWidth < 700 ? 2 : 3;
        Page.Children.Add(metrics);
        void Metric(string key, string value)
        {
            var panel = new StackPanel();
            var label = new TextBlock { Text = L[key], TextWrapping = TextWrapping.Wrap, FontSize = 12 };
            label.SetResourceReference(TextBlock.ForegroundProperty, "SecondaryBrush"); panel.Children.Add(label);
            var number = new TextBlock { Text = value, FontSize = 24, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0,4,0,0) };
            if(key=="Minutes") number.SetResourceReference(TextBlock.ForegroundProperty,"AccentBrush");
            panel.Children.Add(new Viewbox { Child=number, StretchDirection=StretchDirection.DownOnly, HorizontalAlignment=HorizontalAlignment.Left });
            var card = new Border { Child = panel, Padding = new Thickness(14,10,14,10), Margin = new Thickness(0, 0, 12, 10), CornerRadius = new CornerRadius(12), BorderThickness = new Thickness(1) };
            card.SetResourceReference(Border.BackgroundProperty, "SurfaceBrush"); card.SetResourceReference(Border.BorderBrushProperty, "BorderBrush"); metrics.Children.Add(card);
        }
        Metric("Total", valid.Sum(x => x.Count).ToString("N0"));
        Metric("Today", valid.Where(x => x.Day == today).Sum(x => x.Count).ToString("N0"));
        Metric("Week", valid.Where(x => x.Day >= today.AddDays(-6)).Sum(x => x.Count).ToString("N0"));
        Metric("Month", valid.Where(x => x.Day >= today.AddDays(-29)).Sum(x => x.Count).ToString("N0"));
        Metric("Characters", valid.Sum(x => x.Characters).ToString("N0"));
        Metric("Minutes", Statistics.Minutes(valid.Sum(x => x.Characters), vm.Preferences.CharactersPerMinute).ToString("N1"));
        StackPanel Section(string key,FrameworkElement control)
        {
            var body=new StackPanel();
            var frame=ProfileSurface(body);
            frame.Padding=new Thickness(16,12,16,12);
            frame.Margin=new Thickness(0,0,0,14);
            Page.Children.Add(frame);
            var line=new DockPanel();
            DockPanel.SetDock(control,Dock.Right);
            line.Children.Add(control);
            line.Children.Add(new TextBlock { Text=L[key], FontSize=16,FontWeight=FontWeights.SemiBold, TextWrapping=TextWrapping.Wrap });
            body.Children.Add(line);
            return body;
        }
        if (!vm.Access.Advanced)
        {
            ProfileButton(Page,"Pro · " + L["Activity"],()=>ShowPage("Account"));
            Button(Page,"ResetStats",()=>AskOperation("ResetStats",L["ConfirmReset"],
                ()=>{ repository.ResetStatistics(); vm.Refresh(); RefreshStatistics(); }));
            return;
        }
        var periods = new WrapPanel();
        var activity=Section("Activity",periods);
        var chartHost = new StackPanel();
        foreach (var (period, key) in new[] { (UsagePeriod.Week, "PeriodWeek"), (UsagePeriod.Month, "PeriodMonth"), (UsagePeriod.Weeks, "PeriodWeeks"), (UsagePeriod.Year, "PeriodYear") })
        {
            var choice = new RadioButton { Content = L[key], GroupName = "ChartPeriod", Style = (Style)FindResource("ThemeOption"), IsChecked = period == usagePeriod };
            choice.Checked += (_, _) => { usagePeriod = period; Draw(); }; periods.Children.Add(choice);
        }
        activity.Children.Add(chartHost);
        void Draw()
        {
            chartHost.Children.Clear();
            var buckets = UsageSeries.Build(days, today, usagePeriod);
            if (buckets.All(x => x.Count == 0)) SettingsHint(chartHost, "NoActivity").Margin=new Thickness(0,30,0,30);
            else chartHost.Children.Add(new UsageChart(buckets, usagePeriod == UsagePeriod.Year));
        }
        Draw(); SettingsHint(activity, "StatsNote").Margin=new Thickness(0,5,0,0);
        var shortcuts = repository.Shortcuts();
        var total=new TextBlock { Text=L["TotalShortcuts"]+" · "+shortcuts.Count, FontSize=12 };
        total.SetResourceReference(TextBlock.ForegroundProperty,"SecondaryBrush");
        var top = Section("Top",total);
        var used = shortcuts.Where(x => x.UsageCount > 0).OrderByDescending(x => x.UsageCount).Take(5).ToArray();
        if (used.Length == 0) Label(top, "NoActivity");
        int rank=0;
        foreach (var shortcut in used)
        {
            var row = new DockPanel { Margin = new Thickness(0, 10, 0, 2) };
            var count = new TextBlock { Text = shortcut.UsageCount.ToString("N0"), FontWeight = FontWeights.SemiBold, MinWidth=58, TextAlignment=TextAlignment.Right, Margin = new Thickness(8, 0, 0, 0) };
            DockPanel.SetDock(count, Dock.Right); row.Children.Add(count);
            row.Children.Add(new TextBlock { Text=(++rank)+".", Width=26 });
            var grid=new Grid();
            foreach(var width in new[]{3,2,3}) grid.ColumnDefinitions.Add(new ColumnDefinition { Width=new GridLength(width,GridUnitType.Star) });
            grid.Children.Add(new TextBlock { Text=shortcut.Name,ToolTip=shortcut.Name,TextTrimming=TextTrimming.CharacterEllipsis,Margin=new Thickness(0,0,8,0) });
            var tag=new TextBlock { Text=shortcut.Trigger, FontFamily=new FontFamily("Consolas"),FontSize=13,TextTrimming=TextTrimming.CharacterEllipsis,Margin=new Thickness(0,0,12,0) };
            tag.SetResourceReference(TextBlock.ForegroundProperty,"SecondaryBrush");
            Grid.SetColumn(tag,1); grid.Children.Add(tag);
            var fill=new Border { CornerRadius=new CornerRadius(3), HorizontalAlignment=HorizontalAlignment.Left };
            fill.SetResourceReference(Border.BackgroundProperty,"AccentBrush");
            var track=new Border { Height=6,CornerRadius=new CornerRadius(3),Child=fill,VerticalAlignment=VerticalAlignment.Center };
            track.SetResourceReference(Border.BackgroundProperty,"BorderBrush");
            track.SizeChanged+=(_,e)=>fill.Width=Math.Max(1,e.NewSize.Width*shortcut.UsageCount/used[0].UsageCount);
            Grid.SetColumn(track,2); grid.Children.Add(track);
            row.Children.Add(grid); top.Children.Add(row);
        }
        Button(Page,"ResetStats",()=>AskOperation("ResetStats",L["ConfirmReset"],
            ()=>{ repository.ResetStatistics(); vm.Refresh(); RefreshStatistics(); }));
    }
}
