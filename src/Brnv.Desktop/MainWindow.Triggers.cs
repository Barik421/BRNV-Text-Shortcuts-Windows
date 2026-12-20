using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using Brnv.Core;

namespace Brnv.Desktop;

public partial class MainWindow
{
    private static void CompactInput(TextBox box)
    {
        box.MinHeight = 34;
        box.Height = 34;
        box.Padding = new Thickness(10, 4, 10, 4);
        box.Margin = new Thickness(0);
    }

    private Button TemplateHelpButton(bool shared)
    {
        var help = HelpButton("TemplateHint");
        var panel = new StackPanel { MaxWidth = 340 };
        void Explain(string title, string description)
        {
            var line = new TextBlock { TextWrapping = TextWrapping.Wrap, FontSize = 13, Margin = new Thickness(0, 3, 0, 3) };
            line.SetResourceReference(TextBlock.ForegroundProperty, "SurfaceBrush");
            line.Inlines.Add(new System.Windows.Documents.Run(title) { FontWeight = FontWeights.Bold });
            line.Inlines.Add(" — " + L[description]);
            panel.Children.Add(line);
        }
        Explain(L["AddField"], "HelpCustom");
        Explain(L["Template_name"] + " / " + L["Template_amount"], "HelpAnswers");
        Explain(L["Template_date"] + " / " + L["Template_time"], "HelpNow");
        if (!shared) Explain(L["Template_clipboard"], "TemplateClipboardHint");
        Explain(L["Template_cursor"], "CursorHint");
        Explain(L["ShowPreview"], "HelpPreview");
        ((ToolTip)help.ToolTip).Content = panel;
        ToolTipService.SetShowDuration(help, 60000);
        return help;
    }

    private Button HelpButton(string key)
    {
        var help = new Button
        {
            Style = (Style)FindResource("HelpButton"), Content = Brnv.Desktop.Icon.Create("Question", 18),
            MinHeight = 22, Height = 22, Width = 22, Margin = new Thickness(6, 0, 0, 0),
            VerticalAlignment = VerticalAlignment.Center
        };
        AutomationProperties.SetName(help, L[key]);

        help.ToolTip = new ToolTip
        {
            Style = (Style)FindResource("TriggerTip"),
            Content = new TextBlock { Text = L[key], MaxWidth = 280, TextWrapping = TextWrapping.Wrap, FontSize = 13 },
            Placement = System.Windows.Controls.Primitives.PlacementMode.Top,
            VerticalOffset = -6
        };
        ToolTipService.SetInitialShowDelay(help, 180);
        ToolTipService.SetShowDuration(help, 15000);
        ToolTipService.SetShowsToolTipOnKeyboardFocus(help, true);
        return help;
    }

    private void AddTriggerEditor(Panel content, Shortcut draft)
    {
        var heading = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 4) };
        heading.Children.Add(new TextBlock { Text = L["Trigger"] });
        heading.Children.Add(HelpButton("TriggerHelp"));
        content.Children.Add(heading);
        var rows = new StackPanel();
        content.Children.Add(rows);
        var boxes = new List<TextBox>();
        void Update()
        {
            draft.Trigger = boxes[0].Text;
            draft.Aliases = boxes.Skip(1).Select(box => box.Text).Where(t => t.Length > 0).ToArray();
        }
        TextBox AddRow(string trigger)
        {
            var primary = boxes.Count == 0;
            var row = new DockPanel { Margin = new Thickness(0, 0, 0, 4) };
            var box = new TextBox { Text = trigger };
            CompactInput(box);
            AutomationProperties.SetName(box, L["Trigger"]);
            boxes.Add(box);
            box.TextChanged += (_, _) => Update();
            var action = new Button
            {
                Style = (Style)FindResource("IconButton"), Content = Brnv.Desktop.Icon.Create(primary ? "Plus" : "Close", 17),
                ToolTip = L[primary ? "AddTrigger" : "RemoveTrigger"], Width = 34, MinHeight = 34, Height = 34, Margin = new Thickness(8, 0, 0, 0)
            };
            AutomationProperties.SetName(action, (string)action.ToolTip);
            action.Click += (_, _) =>
            {
                if (primary)
                {
                    var next = boxes.Skip(1).FirstOrDefault(b => b.Text.Length == 0) ?? AddRow("");
                    next.Focus();
                    next.BringIntoView();
                }
                else
                {
                    boxes.Remove(box);
                    rows.Children.Remove(row);
                    Update();
                    boxes[^1].Focus();
                }
            };
            DockPanel.SetDock(action, Dock.Right);
            if (vm.Access.Advanced) row.Children.Add(action);
            row.Children.Add(box);
            rows.Children.Add(row);
            return box;
        }
        foreach (var trigger in draft.Triggers()) AddRow(trigger);
    }
}
