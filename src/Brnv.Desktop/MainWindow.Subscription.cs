using Brnv.Core;
using System.Windows;
using System.Windows.Controls;

namespace Brnv.Desktop;

public partial class MainWindow
{
    private void BuildSwitch(StackPanel detail, ProfileDashboard data, string plan, bool yearly,
        int count, Action<int> remember, Action<ProfileChange> apply, Action cancel)
    {
        var preview=data.Preview!;
        var team=plan=="Business";
        var rates=data.Catalog;
        var panel=new StackPanel();
        var surface=ProfileSurface(panel);
        surface.Padding=new Thickness(16);
        detail.Children.Add(surface);
        var line=new WrapPanel();
        panel.Children.Add(line);
        var minimum=rates.Business.MinimumSeats;
        var seats=new TextBox { Width=88, Text=count.ToString(), MaxLength=10,
            VerticalContentAlignment=VerticalAlignment.Center, Padding=new Thickness(9,5,9,5),
            Margin=new Thickness(0,4,8,4) };
        if (team)
        {
            ProfileText(line,L["Seats"]+"   ",16).VerticalAlignment=VerticalAlignment.Center;
            void Step(int delta)
            {
                if (!int.TryParse(seats.Text,out var current)) current=count;
                seats.Text=Math.Clamp((long)current+delta,minimum,int.MaxValue).ToString();
            }
            ProfileButton(line,"−",()=>Step(-1));
            System.Windows.Automation.AutomationProperties.SetName(seats,L["Seats"]);
            line.Children.Add(seats);
            ProfileButton(line,"+",()=>Step(1));
        }
        var total=ProfileText(line,"",18);
        total.VerticalAlignment=VerticalAlignment.Center;
        var note=ProfileText(panel,string.Format(L["PreviewUntil"],preview.ExpiresAt.LocalDateTime),13);
        note.SetResourceReference(TextBlock.ForegroundProperty,"SecondaryBrush");
        var issue=ProfileText(panel,"");
        var actions=new WrapPanel();
        panel.Children.Add(actions);
        void Update()
        {
            actions.Children.Clear();
            total.Text="";
            issue.Visibility=Visibility.Visible;
            if (team && (!int.TryParse(seats.Text,out count) || count<minimum))
            {
                issue.Text=string.Format(L["MinSeats"],minimum);
                return;
            }
            if (team) remember(count);
            var price=team ? rates.Business.Total(count,yearly) :
                plan=="Pro" ? (yearly ? rates.Pro.Yearly : rates.Pro.Monthly)/100m : 0m;
            var summary=plan+"  ·  "+rates.Format(price)+(plan=="Free" ? "" : " / "+L[yearly?"PerYear":"PerMonth"]);
            total.Text=summary;
            if ((team ? count : 0)<data.LastReservedSeat)
            {
                issue.Text=string.Format(L["ReservedSeat"],data.LastReservedSeat);
                return;
            }
            var choice=data.PrepareSwitch(plan,count,yearly);
            if (choice==null) { issue.Text=L["CurrentPlan"]; return; }
            issue.Visibility=Visibility.Collapsed;
            var title=preview.Plan==plan ? L["ChangePlan"] : string.Format(L["SwitchTo"],plan);
            ProfileButton(actions,title,()=>{
                line.IsEnabled=false;
                actions.Children.Clear();
                issue.Text=(team ? L["Seats"]+" × "+choice.Seats+"  ·  " : "")+summary+"?";
                issue.Visibility=Visibility.Visible;
                ProfileButton(actions,L["Confirm"],()=>apply(choice),true);
                ProfileButton(actions,L["Cancel"],cancel);
            },true);
        }
        seats.TextChanged+=(_,_)=>Update();
        Update();
    }
}