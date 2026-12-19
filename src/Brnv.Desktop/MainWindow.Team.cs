using Brnv.Core;
using System.Windows;
using System.Windows.Controls;
using System.Net.Mail;

namespace Brnv.Desktop;

public partial class MainWindow
{
    internal void BuildInbox(StackPanel root, ProfileDashboard data, Action<ProfileChange> apply)
    {
        foreach (var invitation in data.Invitations?.Inbox ?? [])
        {
            var box=new StackPanel { Margin=new Thickness(0,12,0,8) };
            root.Children.Add(box);
            ProfileText(box,L["Invitation"]+" · "+invitation.Email,16);
            ProfileText(box,string.Format(L["AccountUntil"],DateTimeOffset.FromUnixTimeMilliseconds(invitation.Expires).LocalDateTime));
            var actions=new WrapPanel();
            box.Children.Add(actions);
            ProfileButton(actions,L["JoinTeam"],()=>apply(new ProfileChange.Reply(invitation.Id,"accept")),true);
            ProfileButton(actions,L["DeclineInvite"],()=>apply(new ProfileChange.Reply(invitation.Id,"decline")));
        }
    }

    internal void BuildRoster(StackPanel root, ProfileDashboard data, Action<ProfileChange> apply)
    {
        var roster=data.Team;
        var pending=data.Invitations?.Sent ?? [];
        var panel=new StackPanel();
        var box=ProfileSurface(panel);
        box.Margin=new Thickness(0,14,0,0);
        root.Children.Add(box);
        ProfileText(panel,$"{L["TeamTitle"]}  ·  {roster.Members.Count(x=>x.Active)} / {roster.Capacity}",18);
        if (roster.ValidUntil is {} until)
            ProfileText(panel,string.Format(L["AccountUntil"],until.LocalDateTime));
        SettingsHint(panel,"TeamGuide");
        if (!data.MailReady) SettingsHint(panel,"MailOffline");
        var editor = new StackPanel();
        void Edit(int slot, Guid? previous, bool remove)
        {
            editor.Children.Clear();
            ProfileText(editor,$"#{slot}   ·   "+(remove ? L["ReleaseSeat"] : "Email"));
            var id = new TextBox { Padding=new Thickness(10,6,10,6), MaxLength=254 };
            System.Windows.Automation.AutomationProperties.SetName(id,"Email");
            if (remove) ProfileText(editor,roster.Members.First(m=>m.Slot==slot).Email ?? previous.ToString()!);
            else { editor.Children.Add(id); id.Focus(); }
            var row=new WrapPanel();
            editor.Children.Add(row);
            var error=SettingsHint(editor,"SeatConflict");
            error.Visibility=Visibility.Collapsed;
            var confirm=ProfileButton(row,L[remove ? "Confirm" : "InviteNow"],()=>
            {
                Guid? next=null;
                if (!remove)
                {
                    var value=id.Text.Trim();
                    if (MailAddress.TryCreate(value,out var address) && address.Address==value &&
                        !value.Equals(data.Email,StringComparison.OrdinalIgnoreCase) && data.Email!=null)
                    {
                        apply(new ProfileChange.Invite(slot,previous,value));
                        return;
                    }
                    if (!Guid.TryParseExact(value,"D",out var member) || member!=data.AccountId ||
                        roster.Members.Any(x=>x.MemberId==member))
                    {
                        error.Visibility=Visibility.Visible;
                        return;
                    }
                    next=member;
                }
                apply(new ProfileChange.Seat(slot,previous,next));
            },true);
            id.TextChanged+=(_,_)=>confirm.Content=L[id.Text==data.AccountId.ToString() ? "Confirm" : "InviteNow"];
            ProfileButton(row,L["Cancel"],()=>editor.Children.Clear());
            if (!remove && roster.Members.All(m=>m.MemberId!=data.AccountId))
                ProfileButton(row,L["MySeat"],()=>id.Text=data.AccountId.ToString());
            editor.BringIntoView();
        }
        foreach(var m in roster.Members)
        {
            var row=new WrapPanel();
            panel.Children.Add(row);
            ProfileText(row,$"#{m.Slot}   ·   {m.Email ?? (m.MemberId==data.AccountId ? data.Email : null) ?? m.MemberId.ToString()}   "+(m.Active ? "" : "○"),12);
            if (pending.Any(i=>i.Slot==m.Slot)) continue;
            if(m.Active) ProfileButton(row,L["TransferSeat"],()=>Edit(m.Slot,m.MemberId,false));
            ProfileButton(row,L["ReleaseSeat"],()=>Edit(m.Slot,m.MemberId,true));
        }
        foreach (var invite in pending)
        {
            ProfileText(panel,$"#{invite.Slot}   ·   {invite.Email}   ·   "+L["PendingInvite"]);
            var expiry=DateTimeOffset.FromUnixTimeMilliseconds(invite.Expires);
            ProfileText(panel,string.Format(L["AccountUntil"],expiry.LocalDateTime),12);
            var actions=new WrapPanel();
            panel.Children.Add(actions);
            if (invite.MailStatus=="accepted") SettingsHint(panel,"MailAccepted");
            else if (data.MailReady)
            {
                SettingsHint(panel,invite.MailStatus=="failed" ? "MailFailed" : "MailUnknown");
                ProfileButton(actions,L["RetryMail"],()=>apply(new ProfileChange.RetryMail(invite.Id)));
            }
            ProfileButton(actions,L["Cancel"],()=>apply(new ProfileChange.Reply(invite.Id,"cancel")));
        }
        int slot=roster.FirstVacancy(pending);
        if(slot>0)
        {
            var actions=new WrapPanel();
            panel.Children.Add(actions);
            ProfileButton(actions,L["AssignSeat"],()=>Edit(slot,null,false),true);
        }
        panel.Children.Add(editor);
    }
}
