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
            panel.Children.Add(new TextBlock { Text = value, FontSize = 28, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 8, 0, 0) });
            var card = new Border { Child = panel, Padding = new Thickness(18), Margin = new Thickness(0, 0, 12, 12), CornerRadius = new CornerRadius(16), BorderThickness = new Thickness(1) };
            card.SetResourceReference(Border.BackgroundProperty, "SurfaceBrush"); card.SetResourceReference(Border.BorderBrushProperty, "BorderBrush"); metrics.Children.Add(card);
        }
        Metric("Total", valid.Sum(x => x.Count).ToString("N0"));
        Metric("Today", valid.Where(x => x.Day == today).Sum(x => x.Count).ToString("N0"));
        Metric("Week", valid.Where(x => x.Day >= today.AddDays(-6)).Sum(x => x.Count).ToString("N0"));
        Metric("Month", valid.Where(x => x.Day >= today.AddDays(-29)).Sum(x => x.Count).ToString("N0"));
        Metric("Characters", valid.Sum(x => x.Characters).ToString("N0"));
        Metric("Minutes", Statistics.Minutes(valid.Sum(x => x.Characters), vm.Preferences.CharactersPerMinute).ToString("N1"));
        var activity = SettingsCard("Activity", "Chart");
        var periods = new WrapPanel(); activity.Children.Add(periods);
        var chartHost = new StackPanel();
        foreach (var (period, key) in new[] { (UsagePeriod.Week, "PeriodWeek"), (UsagePeriod.Month, "PeriodMonth"), (UsagePeriod.Weeks, "PeriodWeeks"), (UsagePeriod.Year, "PeriodYear") })
        {
            var choice = new RadioButton { Content = L[key], GroupName = "ChartPeriod", Style = (Style)FindResource("Navigation"), IsChecked = period == usagePeriod, Margin = new Thickness(0, 0, 8, 0) };
            choice.Checked += (_, _) => { usagePeriod = period; Draw(); }; periods.Children.Add(choice);
        }
        activity.Children.Add(chartHost);
        void Draw()
        {
            chartHost.Children.Clear();
            var buckets = UsageSeries.Build(days, today, usagePeriod);
            chartHost.Children.Add(new UsageChart(buckets, usagePeriod == UsagePeriod.Year));
            if (buckets.All(x => x.Count == 0)) Label(chartHost, "NoActivity");
        }
        Draw(); Label(activity, "StatsNote");
        var shortcuts = repository.Shortcuts();
        var top = SettingsCard("Top", "Star");
        var used = shortcuts.Where(x => x.UsageCount > 0).OrderByDescending(x => x.UsageCount).Take(5).ToArray();
        if (used.Length == 0) Label(top, "NoActivity");
        foreach (var shortcut in used)
        {
            var row = new DockPanel { Margin = new Thickness(0, 7, 0, 7) };
            var count = new TextBlock { Text = shortcut.UsageCount.ToString("N0"), FontWeight = FontWeights.SemiBold, Margin = new Thickness(16, 0, 0, 0) };
            DockPanel.SetDock(count, Dock.Right); row.Children.Add(count);
            row.Children.Add(new TextBlock { Text = shortcut.Name, TextTrimming = TextTrimming.CharacterEllipsis }); top.Children.Add(row);
        }
        top.Children.Add(new TextBlock { Text = L["TotalShortcuts"] + ": " + shortcuts.Count, Margin = new Thickness(0, 12, 0, 0) });
        Button(Page, "ResetStats", () => { if (Confirm("ConfirmReset")) Run(() => { repository.ResetStatistics(); vm.Refresh(); RefreshStatistics(); }); });
    }
}
