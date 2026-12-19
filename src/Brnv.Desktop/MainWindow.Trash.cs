using System.Windows;
using System.Windows.Controls;
using Brnv.Core;
using Brnv.Storage;

namespace Brnv.Desktop;

public partial class MainWindow
{
    private void BuildTrash(string? notice=null)
    {
        var items=repository.Trash();
        Heading.Text=$"{L["Trash"]}  ·  {items.Count}";
        if (notice!=null)
        {
            var message=SettingsHint(Page,notice);
            message.SetResourceReference(TextBlock.ForegroundProperty,notice=="TrashExpired" ? "DeadlineBrush":"SuccessBrush");
        }
        if (items.Count==0)
        {
            var empty=new StackPanel { Margin=new Thickness(0,55,0,55) };
            var icon=Brnv.Desktop.Icon.Create("Delete",34);
            icon.SetResourceReference(Control.ForegroundProperty,"SecondaryBrush");
            empty.Children.Add(icon);
            empty.Children.Add(new TextBlock { Text=L["TrashEmpty"], FontSize=18, FontWeight=FontWeights.SemiBold,
                Margin=new Thickness(0,14,0,0), TextAlignment=TextAlignment.Center });
            Page.Children.Add(ProfileSurface(empty));
            return;
        }
        void Restore(TrashItem item)
        {
            string key;
            try { repository.RestoreItem(item); key="TrashRestored"; }
            catch (ValidationException ex) when (ex.Message=="TrashExpired") { key="TrashExpired"; }
            vm.Reload();
            Page.Children.Clear();
            BuildTrash(key);
            Other.ScrollToTop();
        }
        foreach(var item in items)
        {
            var row=new DockPanel();
            var card=ProfileSurface(row);
            card.Padding=new Thickness(14,11,14,11);
            card.CornerRadius=new CornerRadius(11);
            card.Margin=new Thickness(0,0,0,8);
            Page.Children.Add(card);
            var undo=Brnv.Desktop.Icon.Create("Restore",16);
            undo.Margin=new Thickness(0,0,7,0);
            var restore=new Button { Content=new StackPanel { Orientation=Orientation.Horizontal,
                Children={undo,new TextBlock { Text=L["TrashRestore"] }} }, Padding=new Thickness(11,6,11,6),
                BorderThickness=new Thickness(1),MinHeight=34,Margin=new Thickness(14,0,0,0),VerticalAlignment=VerticalAlignment.Center };
            System.Windows.Automation.AutomationProperties.SetName(restore,L["TrashRestore"]+" · "+item.Name);
            restore.Click+=(_,_)=>Run(()=>Restore(item));
            DockPanel.SetDock(restore,Dock.Right);
            row.Children.Add(restore);
            var icon=Brnv.Desktop.Icon.Create(item.IsFolder ? "Folder":"Text",19);
            icon.SetResourceReference(Control.ForegroundProperty,"SecondaryBrush");
            icon.Margin=new Thickness(0,0,12,0);
            row.Children.Add(icon);
            var details=new DockPanel();
            row.Children.Add(details);
            var deadline=new StackPanel { VerticalAlignment=VerticalAlignment.Center };
            bool urgent=item.Expires-DateTimeOffset.UtcNow<TimeSpan.FromDays(1);
            if (urgent)
            {
                var soon=new StackPanel { Orientation=Orientation.Horizontal };
                soon.SetResourceReference(TextBlock.ForegroundProperty,"DeadlineBrush");
                soon.Children.Add(Brnv.Desktop.Icon.Create("Clock",14));
                soon.Children.Add(new TextBlock { Text=L["TrashSoon"],Margin=new Thickness(6,0,0,2),FontSize=12,FontWeight=FontWeights.SemiBold });
                deadline.Children.Add(soon);
            }
            var expiry=SettingsHint(deadline,"TrashUntil");
            expiry.Text=string.Format(L["TrashUntil"],item.Expires.ToLocalTime().ToString("g"));
            expiry.Margin=new Thickness(0);
            if(urgent) expiry.SetResourceReference(TextBlock.ForegroundProperty,"DeadlineBrush");
            details.Children.Add(deadline);
            void Adapt(double width)
            {
                bool stacked=width<570;
                DockPanel.SetDock(deadline,stacked ? Dock.Bottom : Dock.Right);
                deadline.Margin=stacked ? new Thickness(0,5,0,0) : new Thickness(12,0,0,0);
            }
            Adapt(IsCompact ? 0 : 600);
            details.SizeChanged+=(_,e)=>{if(e.WidthChanged) Adapt(e.NewSize.Width);};
            var label=new DockPanel { VerticalAlignment=VerticalAlignment.Center };
            var badge=new Border { Padding=new Thickness(8,3,8,3), CornerRadius=new CornerRadius(6),
                Margin=new Thickness(10,0,0,0),VerticalAlignment=VerticalAlignment.Center };
            badge.SetResourceReference(Border.BackgroundProperty,"MutedBrush");
            badge.Child=new TextBlock { Text=item.Trigger??L["Category"],ToolTip=item.Trigger,MaxWidth=106,
                FontSize=12,TextTrimming=TextTrimming.CharacterEllipsis };
            DockPanel.SetDock(badge,Dock.Right);
            label.Children.Add(badge);
            label.Children.Add(new TextBlock { Text=item.Name, ToolTip=item.Name,FontWeight=FontWeights.SemiBold,TextTrimming=TextTrimming.CharacterEllipsis });
            details.Children.Add(label);
        }
    }
}
