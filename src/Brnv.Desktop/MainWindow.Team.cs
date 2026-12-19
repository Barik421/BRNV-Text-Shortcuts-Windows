using Brnv.Core;
using System.Windows;
using System.Windows.Controls;

namespace Brnv.Desktop;

public partial class MainWindow
{
    internal void BuildRoster(StackPanel root, ProfileDashboard data, Action<ProfileChange> apply)
    {
        var roster=data.Team;
        var panel=new StackPanel();
        var box=new Border { Child=panel, Padding=new Thickness(16), CornerRadius=new CornerRadius(14),
            Margin=new Thickness(0,14,0,0) };
        box.SetResourceReference(Border.BackgroundProperty,"BackgroundBrush");
        root.Children.Add(box);
        ProfileText(panel,$"{L["TeamTitle"]}  ·  {roster.Members.Count(x=>x.Active)} / {roster.Capacity}",18);
        if (roster.ValidUntil is {} until)
            ProfileText(panel,string.Format(L["AccountUntil"],until.LocalDateTime));
        SettingsHint(panel,"TeamGuide");
        var editor = new StackPanel();
        void Edit(int slot, Guid? previous, bool remove)
        {
            editor.Children.Clear();
            ProfileText(editor,$"#{slot}   ·   "+(remove ? L["ReleaseSeat"] : "BRNV ID"));
            var id = new TextBox { Padding=new Thickness(10,6,10,6), MaxLength=40 };
            System.Windows.Automation.AutomationProperties.SetName(id,"BRNV ID");
            if (remove) ProfileText(editor,previous.ToString()!);
            else { editor.Children.Add(id); id.Focus(); }
            var row=new WrapPanel();
            editor.Children.Add(row);
            var error=SettingsHint(editor,"SeatConflict");
            error.Visibility=Visibility.Collapsed;
            ProfileButton(row,L["Confirm"],()=>
            {
                Guid? next=null;
                if (!remove)
                {
                    if (!Guid.TryParseExact(id.Text.Trim(),"D",out var member) || member==Guid.Empty ||
                        roster.Members.Any(x=>x.MemberId==member))
                    {
                        error.Visibility=Visibility.Visible;
                        return;
                    }
                    next=member;
                }
                apply(new ProfileChange.Seat(slot,previous,next));
            },true);
            ProfileButton(row,L["Cancel"],()=>editor.Children.Clear());
            if (!remove && roster.Members.All(m=>m.MemberId!=data.AccountId))
                ProfileButton(row,L["MySeat"],()=>id.Text=data.AccountId.ToString());
            editor.BringIntoView();
        }
        foreach(var m in roster.Members)
        {
            var row=new WrapPanel();
            panel.Children.Add(row);
            ProfileText(row,$"#{m.Slot}   ·   {m.MemberId}   "+(m.Active ? "" : "○"),12);
            if(m.Active) ProfileButton(row,L["TransferSeat"],()=>Edit(m.Slot,m.MemberId,false));
            ProfileButton(row,L["ReleaseSeat"],()=>Edit(m.Slot,m.MemberId,true));
        }
        int slot=roster.FirstVacancy();
        if(slot>0)
        {
            var actions=new WrapPanel();
            panel.Children.Add(actions);
            ProfileButton(actions,L["AssignSeat"],()=>Edit(slot,null,false),true);
        }
        panel.Children.Add(editor);
    }
}
