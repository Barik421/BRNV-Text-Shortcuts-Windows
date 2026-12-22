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
        var identity = ProfileSurface(body);
        identity.Visibility = Visibility.Collapsed;
        panel.Children.Add(identity);
        var status = SettingsHint(panel,"ProfileLoading");
        var details = new StackPanel();
        panel.Children.Add(details);
        var lifetime = new CancellationTokenSource();
        bool busy = false;
        var sessions = new StackPanel();
        AccountPlan? displayedPlan = null;
        Guid? displayedAccount = null;
        void ResumeProfile(object? sender, EventArgs e)
        {
            if (panel.IsVisible && vm.Section=="Account" && AccountSession.Connected)
                _ = Update(resuming:true);
        }
        Activated += ResumeProfile;
        panel.Unloaded += (_,_) => { Activated -= ResumeProfile; lifetime.Cancel(); lifetime.Dispose(); };
        void Logout() => _ = EndSession(null,"current");
        async Task EndSession(Guid? account,string target)
        {
            if (busy || lifetime.IsCancellationRequested) return;
            busy=true;
            if (target!="current" && !Confirm(target=="all"?"DevicesConfirmAll":"DevicesConfirm"))
            {
                busy=false;
                return;
            }
            panel.IsEnabled=false;
            using var timeout=CancellationTokenSource.CreateLinkedTokenSource(lifetime.Token);
            timeout.CancelAfter(TimeSpan.FromSeconds(30));
            try { await AccountSession.RevokeAsync(client!,account,target,timeout.Token); }
            catch (Exception ex) when (ex is not OutOfMemoryException)
            {
                if (lifetime.IsCancellationRequested) return;
                if (target=="current")
                {
                    try { AccountSession.Disconnect(); app.ForgetShared(); ShowPage("Account"); return; }
                    catch (Exception err) when (err is IOException or UnauthorizedAccessException) { }
                }
                status.Text=L["DeviceError"];
                status.Visibility=Visibility.Visible;
                return;
            }
            finally { panel.IsEnabled=true; busy=false; }
            if (!lifetime.IsCancellationRequested && AccountSession.Connected) await Update();
        }
        async Task Update(bool login = false, ProfileChange? change = null, bool resuming = false)
        {
            if (busy || lifetime.IsCancellationRequested) return;
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(lifetime.Token);
            timeout.CancelAfter(TimeSpan.FromMinutes(login ? 3 : 1));
            busy = true;
            panel.IsEnabled = false;
            if (!resuming)
            {
                status.Text = L["ProfileLoading"];
                status.Visibility = Visibility.Visible;
            }
            try
            {
                var data = await AccountSession.LoadAsync(client!, login, timeout.Token, change);
                if (lifetime.IsCancellationRequested) return;
                // Keep drafts, scroll position and seat selection when only sessions changed.
                sessions.Children.Clear();
                BuildDevices(sessions,data,target=>_ = EndSession(data.AccountId,target));
                if (resuming && displayedAccount==data.AccountId && displayedPlan==data.Subscription
                    && details.Children.Contains(sessions))
                    return;
                displayedAccount=data.AccountId;
                displayedPlan=data.Subscription;
                body.Children.Clear();
                details.Children.Clear();
                status.Visibility = Visibility.Collapsed;
                identity.Visibility = Visibility.Visible;
                BuildIdentity(body,data,()=> _ = Update(),Logout,()=> _ = Update(true),() =>
                {
                    status.Text=L["ClipboardUnavailable"];
                    status.Visibility=Visibility.Visible;
                },name=>Apply(new ProfileChange.Rename(data.AccountId,name)),Apply);
                void Apply(ProfileChange c) => _ = Update(change:c);
                details.Children.Add(sessions);
                BuildUsage(details);
                BuildInbox(details,data,Apply);
                BuildShared(details,data);
                _ = app.SyncShared();
                BuildRates(details,data,Apply);
                if (data.Team.Capacity>0 || data.Team.Members.Length>0) BuildRoster(details,data,Apply);
            }
            catch (Exception ex) when (ex is not OutOfMemoryException)
            {
                if (lifetime.IsCancellationRequested) return;
                if (resuming && AccountSession.Connected && details.Children.Contains(sessions)) return;
                if (ex is HttpRequestException { StatusCode: HttpStatusCode.TooManyRequests })
                {
                    status.Text=L["MailLimit"];
                    status.Visibility=Visibility.Visible;
                    return;
                }
                details.Children.Clear();
                body.Children.Clear();
                identity.Visibility = Visibility.Visible;
                status.Visibility = Visibility.Visible;
                status.Text = L[ex is HttpRequestException { StatusCode: HttpStatusCode.Conflict }
                    ? change is ProfileChange.Switch ? "PlanConflict" : change is ProfileChange.Trial ? "TrialUsed" : "SeatConflict" : "AccountOffline"];
                var row = new WrapPanel();
                body.Children.Add(row);
                ProfileButton(row,L["RefreshProfile"],()=>ShowPage("Account"));
                if (AccountSession.Connected) ProfileButton(row,L["AccountLogout"],Logout);
                BuildUsage(details);
            }
            finally { panel.IsEnabled=true; busy=false; }
        }
        if (AccountSession.Connected) _ = Update();
        else
        {
            status.Text=L[File.Exists(client) ? "FreeProfile" : "ProfileUnavailable"];
            if (File.Exists(client)) ProfileButton(details,L["AccountLogin"],()=> _ = Update(true),true);
            BuildUsage(details);
        }
    }

    internal void BuildDevices(StackPanel root, ProfileDashboard data, Action<string> revoke)
    {
        if (data.Devices is not {Length:>0} devices) return;
        var panel=new StackPanel();
        var surface=ProfileSurface(panel);
        surface.Margin=new Thickness(0,12,0,0);
        root.Children.Add(surface);
        var head=new DockPanel();
        panel.Children.Add(head);
        var all=ProfileButton(head,L["DevicesAll"],()=>revoke("all"));
        DockPanel.SetDock(all,Dock.Right);
        all.VerticalAlignment=VerticalAlignment.Center;
        ProfileText(head,L["Devices"],18).VerticalAlignment=VerticalAlignment.Center;
        SettingsHint(panel,"DevicesHint");
        foreach(var device in devices)
        {
            var row=new DockPanel { Margin=new Thickness(0,12,0,0) };
            panel.Children.Add(row);
            if(!device.Current)
            {
                var end=ProfileButton(row,L["AccountLogout"],()=>revoke(device.Id.ToString()));
                DockPanel.SetDock(end,Dock.Right);
                end.VerticalAlignment=VerticalAlignment.Center;
            }
            var detail=new StackPanel();
            row.Children.Add(detail);
            var platform=device.Platform switch {"windows"=>"Windows","macos"=>"macOS","chrome"=>"Chrome",_=>device.Platform};
            var code=device.Id.ToString("N")[..6].ToUpperInvariant();
            ProfileText(detail,platform+"  ·  "+code+(device.Current?"  ·  "+L["DeviceHere"]:""));
            static string Local(long ms)=>DateTimeOffset.FromUnixTimeMilliseconds(ms).ToLocalTime().ToString("g");
            var time=ProfileText(detail,L["DeviceSeen"]+"  "+Local(device.Seen)+"    ·    "+L["DeviceSince"]+"  "+Local(device.Started),13);
            time.FontWeight=FontWeights.Normal;
            time.SetResourceReference(TextBlock.ForegroundProperty,"SecondaryBrush");
        }
    }

    internal void BuildUsage(StackPanel root)
    {
        var access=vm.Access;
        var panel=new StackPanel();
        var frame=ProfileSurface(panel);
        frame.Margin=new Thickness(0,12,0,12);
        root.Children.Add(frame);
        var shortcuts=access.Advanced ? "∞" : LibraryAccess.ShortcutLimit.ToString();
        var folders=access.Advanced ? "∞" : LibraryAccess.FolderLimit.ToString();
        ProfileText(panel,$"{vm.Plan}   ·   {L["EnabledOnly"]}   {access.Active.Count}/{shortcuts}     ·     {L["Categories"]}   {access.Folders.Count}/{folders}",16);
        SettingsHint(panel,access.Advanced ? "PlanPro" : "PlanFree");
        if (access.Advanced) return;
        var eligible=repository.Shortcuts().Where(s=>s.Enabled && !LibraryAccess.NeedsPro(s)).OrderBy(s=>s.Name).ToList();
        var categories=repository.Categories().OrderBy(f=>f.Name).ToList();
        void Choose(string label, (Guid Id,string Title)[] rows, IReadOnlySet<Guid> selected, int limit, bool folder)
        {
            if (rows.Length<=limit) return;
            var section=new StackPanel { Visibility=Visibility.Collapsed };
            var open=ProfileButton(panel,label,()=>section.Visibility=section.IsVisible ? Visibility.Collapsed : Visibility.Visible);
            open.HorizontalAlignment=HorizontalAlignment.Left;
            panel.Children.Add(section);
            var choices=selected.ToHashSet();
            var list=new StackPanel();
            var counter=ProfileText(section,"");
            section.Children.Add(new ScrollViewer { Content=list, MaxHeight=240, VerticalScrollBarVisibility=ScrollBarVisibility.Auto });
            var save=ProfileButton(section,L["Save"],()=>Run(()=>
            {
                if (vm.Access.Advanced || choices.Count!=limit) return;
                var settings=repository.LoadSettings();
                if (folder) settings.FreeFolders=choices.ToArray();
                else settings.FreeShortcuts=choices.ToArray();
                repository.SaveSettings(settings);
                vm.Preferences.FreeFolders=settings.FreeFolders;
                vm.Preferences.FreeShortcuts=settings.FreeShortcuts;
                vm.Reload();
                section.Visibility=Visibility.Collapsed;
                open.Content=label+"  ✓";
            }),true);
            save.HorizontalAlignment=HorizontalAlignment.Left;
            void UpdateCount()
            {
                counter.Text=string.Format(L["SelectedCount"],choices.Count)+" / "+limit;
                save.IsEnabled=choices.Count==limit;
            }
            UpdateCount();
            section.IsVisibleChanged+=(_,_)=>{
                if (!section.IsVisible || list.Children.Count!=0) return;
                foreach (var item in rows)
                {
                    var toggle=new CheckBox { Content=item.Title, IsChecked=choices.Contains(item.Id), Margin=new Thickness(0,3,8,3) };
                    toggle.SetResourceReference(ForegroundProperty,"TextBrush");
                    toggle.Click+=(_,_)=>{
                        if (toggle.IsChecked==true) choices.Add(item.Id);
                        else choices.Remove(item.Id);
                        UpdateCount();
                    };
                    list.Children.Add(toggle);
                }
            };
        }
        Choose(L["SelectShortcuts"],eligible.Select(s=>(s.Id,s.Name+"  ·  "+s.Trigger)).ToArray(),access.Active,LibraryAccess.ShortcutLimit,false);
        Choose(L["Categories"],categories.Select(f=>(f.Id,f.Name)).ToArray(),access.Folders,LibraryAccess.FolderLimit,true);
    }

    internal static Border ProfileSurface(UIElement child)
    {
        var frame = new Border { Child=child, BorderThickness=new Thickness(1),
            CornerRadius=new CornerRadius(16), Padding=new Thickness(20) };
        frame.SetResourceReference(Border.BackgroundProperty,"SurfaceBrush");
        frame.SetResourceReference(Border.BorderBrushProperty,"BorderBrush");
        return frame;
    }

    private static Border StatusBadge(string text)
    {
        var label = new TextBlock { Text=text, FontSize=12, FontWeight=FontWeights.SemiBold, TextWrapping=TextWrapping.Wrap };
        label.SetResourceReference(TextBlock.ForegroundProperty,"SuccessBrush");
        var badge = new Border { Child=label, CornerRadius=new CornerRadius(12), Padding=new Thickness(10,4,10,4),
            VerticalAlignment=VerticalAlignment.Center, HorizontalAlignment=HorizontalAlignment.Left };
        badge.SetResourceReference(Border.BackgroundProperty,"SuccessSoftBrush");
        return badge;
    }

    internal void BuildIdentity(StackPanel body, ProfileDashboard data, Action refresh, Action logout, Action login, Action copyFailed, Action<string>? rename = null, Action<ProfileChange>? apply = null)
    {
        var header = new DockPanel();
        body.Children.Add(header);
        var person = Brnv.Desktop.Icon.Create("Profile",24);
        var avatar = new Border { Child=person, Width=46, Height=46,
            CornerRadius=new CornerRadius(15), Margin=new Thickness(0,0,14,0) };
        avatar.SetResourceReference(Border.BackgroundProperty,"AccentSoftBrush");
        person.SetResourceReference(Control.ForegroundProperty,"AccentBrush");
        _=DisplayPhoto(avatar,data);
        if (apply==null) header.Children.Add(avatar);
        else
        {
            var photos=new StackPanel { Visibility=Visibility.Collapsed };
            body.Children.Add(photos);
            PhotoControls(photos,data,apply,login);
            var camera=Brnv.Desktop.Icon.Create("Camera",13);
            camera.SetResourceReference(Control.ForegroundProperty,"TextBrush");
            var badge=new Border { Child=camera, Width=22, Height=22, CornerRadius=new CornerRadius(11),
                HorizontalAlignment=HorizontalAlignment.Right, VerticalAlignment=VerticalAlignment.Bottom,
                BorderThickness=new Thickness(1) };
            badge.SetResourceReference(Border.BackgroundProperty,"SurfaceBrush");
            badge.SetResourceReference(Border.BorderBrushProperty,"BorderBrush");
            avatar.Margin=new Thickness(0,0,5,5);
            var change=new Button { Content=new Grid { Children={avatar,badge} }, ToolTip=L["ChoosePhoto"],
                Padding=new Thickness(0), Margin=new Thickness(0,0,12,0), BorderThickness=new Thickness(0),
                Background=System.Windows.Media.Brushes.Transparent, MinWidth=0, MinHeight=0 };
            System.Windows.Automation.AutomationProperties.SetName(change,L["ChoosePhoto"]);
            change.Click+=(_,_)=>photos.Visibility=photos.IsVisible ? Visibility.Collapsed : Visibility.Visible;
            header.Children.Add(change);
        }
        var actions = new WrapPanel { VerticalAlignment=VerticalAlignment.Center };
        DockPanel.SetDock(actions,Dock.Right);
        header.Children.Add(actions);
        void ActionButton(string caption, string glyph, Action action)
        {
            var button = ProfileButton(actions,caption,action);
            button.BorderThickness=new Thickness(1);
            button.MinHeight=36;
            var icon=Brnv.Desktop.Icon.Create(glyph,16);
            icon.Margin=new Thickness(0,0,7,0);
            button.Content=new StackPanel { Orientation=Orientation.Horizontal, Children={icon,new TextBlock { Text=caption }} };
        }
        ActionButton(L["RefreshProfile"],"Refresh",refresh);
        ActionButton(L["AccountLogout"],"Logout",logout);
        var info = new StackPanel();
        header.Children.Add(info);
        var row = new WrapPanel();
        info.Children.Add(row);
        var caption=ProfileText(row,data.DisplayName ?? L["DisplayName"],20);
        caption.Margin=new Thickness(0,0,6,0);
        caption.MaxWidth=300;
        if (rename!=null)
        {
            var edit=new Button { Style=(Style)FindResource("IconButton"),
                Content=Brnv.Desktop.Icon.Create("Edit",16), ToolTip=L["DisplayName"],
                Width=32, Height=32, MinHeight=32, Padding=new Thickness(0), Margin=new Thickness(0,0,10,0) };
            System.Windows.Automation.AutomationProperties.SetName(edit,L["DisplayName"]);
            row.Children.Add(edit);
            var form=new StackPanel { Visibility=Visibility.Collapsed, Margin=new Thickness(0,10,0,0) };
            body.Children.Add(form);
            ProfileText(form,L["DisplayName"]);
            var input=new TextBox { MaxLength=40, MaxWidth=360, MinWidth=0, HorizontalAlignment=HorizontalAlignment.Stretch,
                Padding=new Thickness(10,6,10,6), Margin=new Thickness(0,0,0,6) };
            System.Windows.Automation.AutomationProperties.SetName(input,L["DisplayName"]);
            var box=new Grid { MaxWidth=360, HorizontalAlignment=HorizontalAlignment.Left, Width=300 };
            box.Children.Add(input);
            form.Children.Add(box);
            var controls=new WrapPanel();
            form.Children.Add(controls);
            void CloseName() { form.Visibility=Visibility.Collapsed; edit.Focus(); }
            void SaveName()
            {
                var value=input.Text.Trim();
                if (value==(data.DisplayName??"")) { CloseName(); return; }
                rename(value);
            }
            ProfileButton(controls,L["Save"],SaveName,true);
            ProfileButton(controls,L["Cancel"],CloseName);
            edit.Click+=(_,_)=>{
                if (form.IsVisible) { CloseName(); return; }
                input.Text=data.DisplayName??"";
                form.Visibility=Visibility.Visible;
                input.Focus();
                input.SelectAll();
            };
            input.PreviewKeyDown+=(_,e)=>{
                if (e.Key==System.Windows.Input.Key.Enter) { e.Handled=true; SaveName(); }
                if (e.Key==System.Windows.Input.Key.Escape) { e.Handled=true; CloseName(); }
            };
        }
        var plan=data.Desktop is { Status:"grace" } grace
            ? new AccountPlan(grace.Plan, grace.Status, grace.ValidUntil) : data.Subscription;
        row.Children.Add(StatusBadge(plan.Plan + (plan.Status == "trial" ? " · " + L["AccountTrial"] :
            plan.Status == "canceled" ? " · " + L["AccountCanceled"] : "")));
        if (data.Email is {} email) ProfileText(info,email).FontWeight=FontWeights.Normal;
        if (plan.ValidUntil is {} until) ProfileText(info,string.Format(L["AccountUntil"],until.LocalDateTime));
        header.SizeChanged += (_,e) =>
        {
            bool narrow=e.NewSize.Width < 600;
            DockPanel.SetDock(actions,narrow ? Dock.Bottom : Dock.Right);
            actions.Margin=narrow ? new Thickness(0,10,0,0) : new Thickness();
            avatar.VerticalAlignment=narrow ? VerticalAlignment.Top : VerticalAlignment.Center;
        };
        var symbol=Brnv.Desktop.Icon.Create("Copy",15);
        var copy=ProfileButton(body,L["CopyId"],async () =>
        {
            try { Clipboard.SetText(data.AccountId.ToString()); }
            catch (System.Runtime.InteropServices.COMException) { copyFailed(); return; }
            symbol.Kind="Check";
            await Task.Delay(1500);
            symbol.Kind="Copy";
        });
        copy.HorizontalAlignment=HorizontalAlignment.Left;
        copy.ToolTip=L["CopyId"];
        System.Windows.Automation.AutomationProperties.SetName(copy,L["CopyId"]);
        copy.Margin=new Thickness(0,12,0,0);
        copy.MinHeight=32;
        copy.BorderThickness=new Thickness(1);
        var id = new TextBlock { Text=L["ProfileId"]+"  ·  "+data.AccountId, FontSize=12, FontFamily=new System.Windows.Media.FontFamily("Consolas"),
            Margin=new Thickness(0,0,10,0), TextWrapping=TextWrapping.Wrap };
        id.SetResourceReference(TextBlock.ForegroundProperty,"SecondaryBrush");
        var content=new DockPanel();
        DockPanel.SetDock(symbol,Dock.Right);
        content.Children.Add(symbol);
        content.Children.Add(id);
        copy.Content=content;
        if (data.AdminRole is "owner" or "staff" or "moderator")
        {
            var launch=new WrapPanel();
            body.Children.Add(launch);
            var warning=ProfileText(body,L["AdminError"],13);
            warning.Visibility=Visibility.Collapsed;
            var open=new Button { Content=L["AdminPanel"],Padding=new Thickness(14,8,14,8),Margin=new Thickness(0,8,0,0) };
            launch.Children.Add(open);
            open.Click+=async (_,_)=>{
                open.IsEnabled=false;
                warning.Visibility=Visibility.Collapsed;
                using var stop=new CancellationTokenSource(TimeSpan.FromSeconds(30));
                RoutedEventHandler cancel=(_,_)=>stop.Cancel();
                open.Unloaded+=cancel;
                try { await AccountSession.OpenAdminAsync(DriveClient!,data.AccountId,stop.Token); }
                catch (Exception ex) when (ex is not OutOfMemoryException) { warning.Visibility=Visibility.Visible; }
                finally { open.Unloaded-=cancel; open.IsEnabled=true; }
            };
        }
        if (data.Email == null)
        {
            var verify=new StackPanel { Margin=new Thickness(0,14,0,0) };
            body.Children.Add(verify);
            SettingsHint(verify,"InviteLogin");
            ProfileButton(verify,L["AccountLogin"],login).HorizontalAlignment=HorizontalAlignment.Left;
        }
    }
    internal void BuildRates(StackPanel root, ProfileDashboard data, Action<ProfileChange> apply)
    {
        var rates = data.Catalog;
        var business = rates.Business;
        var selected = data.Subscription.Plan == "Business" || data.Team.Capacity>0 ? "Business" : "Pro";
        bool yearly = data.Preview?.Period=="yearly";
        var heading = new DockPanel { Margin = new Thickness(0,22,0,12) };
        root.Children.Add(heading);
        var periods = new WrapPanel();
        var switcher = ProfileSurface(periods);
        switcher.Padding=new Thickness(3);
        DockPanel.SetDock(switcher,Dock.Right);
        heading.Children.Add(switcher);
        ProfileText(heading,L["Subscription"],22);
        var choices = new UniformGrid { Rows=1, Columns=3, Margin=new Thickness(-5,0,-5,0) };
        choices.SizeChanged+=(_,e)=>
        {
            bool narrow=e.NewSize.Width<570;
            choices.Columns=narrow ? 1 : 3;
            choices.Rows=narrow ? 3 : 1;
        };
        root.Children.Add(choices);
        var detail = new StackPanel { Margin=new Thickness(0,10,0,0) };
        root.Children.Add(detail);
        int count = Math.Max(data.Team.Capacity,business.MinimumSeats);
        void Draw()
        {
            periods.Children.Clear();
            choices.Children.Clear();
            detail.Children.Clear();
            foreach (var annual in new[]{ false,true })
            {
                var period=ProfileButton(periods,L[annual ? "PerYear":"PerMonth"],()=>{yearly=annual;Draw();},annual==yearly);
                period.Margin=new Thickness(0);
                period.MinHeight=34;
                period.BorderThickness=new Thickness(1);
                if (annual!=yearly)
                {
                    period.SetResourceReference(BackgroundProperty,"SurfaceBrush");
                    period.SetResourceReference(BorderBrushProperty,"SurfaceBrush");
                }
            }
            foreach (var plan in new[]{"Free","Pro","Business"})
            {
                var price = plan switch { "Pro" => (yearly ? rates.Pro.Yearly : rates.Pro.Monthly)/100m,
                    "Business" => business.Total(business.MinimumSeats,yearly), _ => 0m };
                var button = ProfileButton(choices,plan,()=>{selected=plan;Draw();});
                var card = new StackPanel();
                card.SetResourceReference(TextBlock.ForegroundProperty,"TextBrush");
                var title=new DockPanel { MinHeight=32 };
                card.Children.Add(title);
                if(selected==plan)
                {
                    var check=Brnv.Desktop.Icon.Create("Check",18);
                    check.SetResourceReference(Control.ForegroundProperty,"AccentBrush");
                    DockPanel.SetDock(check,Dock.Right);
                    title.Children.Add(check);
                }
                ProfileText(title,plan,18);
                var amount=ProfileText(card,plan=="Business" ? string.Format(L["FromPrice"],rates.Format(price)) : rates.Format(price),24);
                amount.Margin=new Thickness(0,12,0,0);
                SettingsHint(card,yearly ? "PerYear":"PerMonth");
                var separator = new Border { Height=1, Margin=new Thickness(0,5,0,9) };
                separator.SetResourceReference(Border.BackgroundProperty,"BorderBrush");
                card.Children.Add(separator);
                SettingsHint(card,"Plan"+plan).FontWeight=FontWeights.Normal;
                if ((data.Desktop?.Plan ?? data.Subscription.Plan)==plan) card.Children.Add(StatusBadge(L["CurrentPlan"]));
                button.Content=card;
                button.Margin=new Thickness(5);
                button.Padding=new Thickness(16);
                button.BorderThickness=new Thickness(1);
                button.HorizontalContentAlignment=HorizontalAlignment.Stretch;
                button.VerticalContentAlignment=VerticalAlignment.Top;
                button.SetResourceReference(BackgroundProperty,"SurfaceBrush");
                if (selected==plan)
                {
                    button.SetResourceReference(BackgroundProperty,"AccentSoftBrush");
                    button.SetResourceReference(BorderBrushProperty,"AccentBrush");
                }
            }
            if (data.Preview is {} preview)
            {
                BuildSwitch(detail,data,selected,yearly,count,n=>count=n,apply,Draw);
                return;
            }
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
                        total.Text=$"{rates.Format(business.Total(n,yearly))} · {L[yearly ? "PerYear":"PerMonth"]}";
                    }
                    else total.Text=string.Format(L["MinSeats"],business.MinimumSeats);
                }
                input.TextChanged+=(_,_)=>Reprice();
                Reprice();
            }
            if (!(team ? data.CanTryBusiness : data.CanTryPro))
            {
                if (selected!=data.Subscription.Plan || team) SettingsHint(detail,"NoCheckout");
                return;
            }
            var lineText = string.Format(L[team ? "TrialTeam" : "TrialPro"],team ? business.TrialDays : rates.Pro.TrialDays,business.TrialSeats);
            var footer = new DockPanel { Margin=new Thickness(0,8,0,0) };
            detail.Children.Add(footer);
            var actions = new WrapPanel();
            DockPanel.SetDock(actions,Dock.Right);
            footer.Children.Add(actions);
            var shield=Brnv.Desktop.Icon.Create("Shield",19);
            shield.Margin=new Thickness(0,0,10,0);
            shield.SetResourceReference(Control.ForegroundProperty,"SuccessBrush");
            footer.Children.Add(shield);
            SettingsHint(footer,"TrialNote").Margin=new Thickness(0,0,16,0);
            footer.SizeChanged+=(_,e)=>DockPanel.SetDock(actions,e.NewSize.Width<710 ? Dock.Bottom : Dock.Right);
            ProfileButton(actions,lineText,() =>
            {
                actions.Children.Clear();
                ProfileText(actions,lineText+"?   ");
                ProfileButton(actions,L["Confirm"],()=>apply(new ProfileChange.Trial(team)),true);
                ProfileButton(actions,L["Cancel"],Draw);
            },true);
        }
        Draw();
    }
}
