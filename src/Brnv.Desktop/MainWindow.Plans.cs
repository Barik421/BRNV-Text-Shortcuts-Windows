using Brnv.Core;
using System.Net;
using System.Net.Http;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;

[assembly: System.Runtime.CompilerServices.InternalsVisibleTo("Brnv.LayoutChecks")]

namespace Brnv.Desktop;

public partial class MainWindow
{
    private static Button ProfileButton(Panel panel, string text, Action run, bool primary = false)
    {
        var b = new Button { Content = new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap },
            Margin = new Thickness(0,4,8,4), Padding = new Thickness(13,7,13,7) };
        if (primary) b.SetResourceReference(StyleProperty,"Primary");
        b.Click += (_,_) => run();
        panel.Children.Add(b);
        return b;
    }

    private static TextBlock ProfileText(Panel panel, string text, int size = 14)
    {
        var label = new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap, FontSize = size,
            FontWeight = FontWeights.SemiBold, Margin = new Thickness(0,4,0,6) };
        panel.Children.Add(label);
        return label;
    }

    private void BuildDashboard(StackPanel panel)
    {
        var client = DriveClient;
        var body = new StackPanel();
        panel.Children.Add(body);
        var status = SettingsHint(panel,"ProfileLoading");
        var details = new StackPanel();
        panel.Children.Add(details);
        var lifetime = new CancellationTokenSource();
        panel.Unloaded += (_,_) => { lifetime.Cancel(); lifetime.Dispose(); };
        bool busy = false;
        void Logout()
        {
            try { AccountSession.Disconnect(); ShowPage("Account"); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { status.Text = L["Error"]; }
        }
        async Task Update(bool login = false, ProfileChange? change = null)
        {
            if (busy || lifetime.IsCancellationRequested) return;
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(lifetime.Token);
            timeout.CancelAfter(TimeSpan.FromMinutes(login ? 3 : 1));
            busy = true;
            panel.IsEnabled = false;
            status.Text = L["ProfileLoading"];
            status.Visibility = Visibility.Visible;
            try
            {
                var data = await AccountSession.LoadAsync(client!, login, timeout.Token, change);
                if (lifetime.IsCancellationRequested) return;
                body.Children.Clear();
                details.Children.Clear();
                status.Visibility = Visibility.Collapsed;
                var actions = new WrapPanel { HorizontalAlignment = HorizontalAlignment.Right };
                var top = new DockPanel();
                DockPanel.SetDock(actions, Dock.Right);
                top.Children.Add(actions);
                body.Children.Add(top);
                ProfileButton(actions,L["RefreshProfile"],()=> _ = Update());
                ProfileButton(actions,L["AccountLogout"],Logout);
                var plan = data.Subscription;
                var name = plan.Plan + (plan.Status == "trial" ? " · " + L["AccountTrial"] :
                    plan.Status == "canceled" ? " · " + L["AccountCanceled"] : "");
                ProfileText(top,name,22).SetResourceReference(TextBlock.ForegroundProperty,"SuccessBrush");
                if (plan.ValidUntil is {} until) ProfileText(body,string.Format(L["AccountUntil"],until.LocalDateTime));
                var idRow = new WrapPanel();
                body.Children.Add(idRow);
                var copy = ProfileButton(idRow,"BRNV ID   ·   "+data.AccountId,() =>
                {
                    try { Clipboard.SetText(data.AccountId.ToString()); }
                    catch (System.Runtime.InteropServices.COMException) { status.Text=L["ClipboardUnavailable"]; status.Visibility=Visibility.Visible; }
                });
                copy.ToolTip=L["CopyId"];
                copy.Content = new StackPanel { Orientation=Orientation.Horizontal, Children={
                    new TextBlock { Text="BRNV ID   ·   "+data.AccountId, FontSize=12 },
                    Brnv.Desktop.Icon.Create("Copy",15) } };
                void Apply(ProfileChange c) => _ = Update(change:c);
                if (data.Team.Capacity>0 || data.Team.Members.Length>0) BuildRoster(details,data,Apply);
                BuildRates(details,data,Apply);
            }
            catch (Exception ex) when (ex is not OutOfMemoryException)
            {
                if (lifetime.IsCancellationRequested) return;
                details.Children.Clear();
                body.Children.Clear();
                status.Text = L[ex is HttpRequestException { StatusCode: HttpStatusCode.Conflict }
                    ? change is ProfileChange.Seat ? "SeatConflict" : "TrialUsed" : "AccountOffline"];
                var row = new WrapPanel();
                body.Children.Add(row);
                ProfileButton(row,L["RefreshProfile"],()=>ShowPage("Account"));
                if (AccountSession.Connected) ProfileButton(row,L["AccountLogout"],Logout);
            }
            finally { panel.IsEnabled=true; busy=false; }
        }
        if (AccountSession.Connected) _ = Update();
        else
        {
            status.Text=L[File.Exists(client) ? "FreeProfile" : "ProfileUnavailable"];
            if (File.Exists(client)) ProfileButton(details,L["AccountLogin"],()=> _ = Update(true),true);
        }
    }

    internal void BuildRates(StackPanel root, ProfileDashboard data, Action<ProfileChange> apply)
    {
        var rates = data.Catalog;
        var business = rates.Business;
        var selected = data.Subscription.Plan == "Business" || data.Team.Capacity>0 ? "Business" : "Pro";
        bool yearly = false;
        var periods = new WrapPanel { Margin = new Thickness(0,16,0,6) };
        root.Children.Add(periods);
        var choices = new UniformGrid { Rows=1, Columns=3 };
        root.Children.Add(choices);
        var detail = new StackPanel { Margin=new Thickness(0,10,0,0) };
        root.Children.Add(detail);
        int count = Math.Max(data.Team.Capacity,business.MinimumSeats);
        void Draw()
        {
            periods.Children.Clear();
            choices.Children.Clear();
            detail.Children.Clear();
            ProfileButton(periods,L["PerMonth"],()=>{yearly=false;Draw();},!yearly);
            ProfileButton(periods,L["PerYear"],()=>{yearly=true;Draw();},yearly);
            foreach (var plan in new[]{"Free","Pro","Business"})
            {
                var price = plan switch { "Pro" => (yearly ? rates.Pro.Yearly : rates.Pro.Monthly)/100m,
                    "Business" => business.Total(business.MinimumSeats,yearly), _ => 0m };
                var button = ProfileButton(choices,plan,()=>{selected=plan;Draw();});
                var card = new StackPanel();
                ProfileText(card,plan,16);
                ProfileText(card,plan=="Business" ? string.Format(L["FromPrice"],price) : $"$ {price:N2}",17);
                button.Content=card;
                button.HorizontalContentAlignment=HorizontalAlignment.Left;
                if (selected==plan)
                {
                    button.SetResourceReference(BackgroundProperty,"AccentSoftBrush");
                    button.SetResourceReference(BorderBrushProperty,"AccentBrush");
                }
            }
            SettingsHint(detail,"Plan"+selected);
            if (selected=="Free") return;
            bool team = selected=="Business";
            if (team)
            {
                var line = new WrapPanel();
                detail.Children.Add(line);
                ProfileText(line,L["Seats"]+"   ");
                var input = new TextBox { Width=98, Text=count.ToString(), Padding=new Thickness(9,5,9,5), Margin=new Thickness(0,0,14,5) };
                System.Windows.Automation.AutomationProperties.SetName(input,L["Seats"]);
                line.Children.Add(input);
                var total = ProfileText(line,"",16);
                void Reprice()
                {
                    if (int.TryParse(input.Text,out var n) && n>=business.MinimumSeats)
                    {
                        count=n;
                        total.Text=$"$ {business.Total(n,yearly):N2} · {L[yearly ? "PerYear":"PerMonth"]}";
                    }
                    else total.Text=string.Format(L["MinSeats"],business.MinimumSeats);
                }
                input.TextChanged+=(_,_)=>Reprice();
                Reprice();
            }
            if (!(team ? data.CanTryBusiness : data.CanTryPro))
            {
                if (selected!=data.Subscription.Plan && !(team && data.Team.Capacity>0)) SettingsHint(detail,"TrialUsed");
                return;
            }
            var lineText = string.Format(L[team ? "TrialTeam" : "TrialPro"],team ? business.TrialDays : rates.Pro.TrialDays,business.TrialSeats);
            var actions = new WrapPanel();
            detail.Children.Add(actions);
            ProfileButton(actions,lineText,() =>
            {
                actions.Children.Clear();
                ProfileText(actions,lineText+"?   ");
                ProfileButton(actions,L["Confirm"],()=>apply(new ProfileChange.Trial(team)),true);
                ProfileButton(actions,L["Cancel"],Draw);
            },true);
            SettingsHint(detail,"TrialNote");
        }
        Draw();
    }
}
