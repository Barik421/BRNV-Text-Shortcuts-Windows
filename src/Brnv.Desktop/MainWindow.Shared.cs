using System.Net;
using System.Net.Http;
using System.Windows;
using System.Windows.Controls;
using Brnv.Core;

namespace Brnv.Desktop;

public partial class MainWindow
{
    internal void BuildShared(StackPanel host, ProfileDashboard profile)
    {
        var panel=new StackPanel();
        var card=ProfileSurface(panel);
        card.Margin=new Thickness(0,14,0,0);
        host.Children.Add(card);
        var accountId=profile.AccountId;
        Guid? selected=null;
        bool editing=false, saving=false;
        var error=new TextBlock { TextWrapping=TextWrapping.Wrap };
        error.SetResourceReference(TextBlock.ForegroundProperty,"AccentBrush");
        var content=new StackPanel();
        ProfileText(panel,L["SharedTitle"],18);
        SettingsHint(panel,"SharedHint");
        panel.Children.Add(error);
        panel.Children.Add(content);
        SharedLibrary? Current() => app.Library?.AccountId==accountId ? app.Library : null;

        async Task Write(object command)
        {
            if (saving || !card.IsLoaded) return;
            saving=true;
            content.IsEnabled=false;
            error.Text="";
            try
            {
                await app.SyncShared(command);
                editing=false;
            }
            catch (Exception ex) when (ex is not OutOfMemoryException)
            {
                error.Text=L[ex is HttpRequestException { StatusCode:HttpStatusCode.Conflict } ? "SharedStale" :
                    ex is HttpRequestException { StatusCode:HttpStatusCode.BadRequest } ? "SharedInvalid" : "AccountOffline"];
                await app.SyncShared();
            }
            finally
            {
                saving=false;
                content.IsEnabled=true;
                Render();
            }
        }

        WrapPanel Row()
        {
            var row=new WrapPanel { Margin=new Thickness(0,6,0,0) };
            content.Children.Add(row);
            return row;
        }

        TextBox Field(string key,string value,int max)
        {
            ProfileText(content,L[key]);
            var box=new TextBox { Text=value, MaxLength=max, Padding=new Thickness(10,6,10,6) };
            System.Windows.Automation.AutomationProperties.SetName(box,L[key]);
            content.Children.Add(box);
            return box;
        }

        void Edit(SharedFolder? folder, SharedItem? item=null)
        {
            editing=true;
            error.Text="";
            content.Children.Clear();
            if (folder!=null) ProfileText(content,folder.Name,16);
            var name=Field(folder==null ? "FolderName" : "Name",item?.Name ?? "",100);
            TextBox? trigger=null;
            FormattedEditor? text=null;
            Border? fieldForm=null;
            var custom=new Dictionary<string,TemplateField>();
            if (folder!=null)
            {
                trigger=Field("Trigger",item?.Trigger ?? "",64);
                var draft=item?.ToShortcut() ?? new Shortcut();
                draft.Text=TemplateField.Unpack(draft.Text,custom);
                (text,fieldForm)=BuildTemplateEditor(content,draft,custom);
            }
            var row=Row();
            ProfileButton(row,L["Save"],()=>
            {
                if (folder==null) _=Write(new {accountId,action="create",name=name.Text});
                else
                {
                    if (fieldForm!.IsVisible) { fieldForm.BringIntoView(); return; }
                    try
                    {
                        var packed=TemplateField.Pack(text!.Text,custom);
                        var formatting=text.Capture();
                        var candidate=new SharedItem(item?.Id??Guid.NewGuid(),name.Text,trigger!.Text,packed,formatting,2);
                        if (candidate.ToShortcut()==null) throw new ValidationException("SharedInvalid");
                        _=Write(new {accountId,action="save",folder=folder.Id,folder.Revision,id=item?.Id,
                            name=name.Text,trigger=trigger.Text,text=packed,formatting});
                    }
                    catch (ValidationException ex) { error.Text=L[ex.Message]; error.BringIntoView(); }
                }
            },true);
            ProfileButton(row,L["Cancel"],()=> { editing=false; error.Text=""; Render(); });
            name.Focus();
        }

        void Render()
        {
            if (saving) return;
            var library=Current();
            card.Visibility=profile.Team.Capacity>0 || library?.Folders.Length>0 ? Visibility.Visible : Visibility.Collapsed;
            if (!editing && library!=null && !library.Folders.Any(f=>f.Id==selected))
                selected=library.Folders.FirstOrDefault()?.Id;
            var folder=library?.Folders.FirstOrDefault(f=>f.Id==selected);
            if (editing && library!=null && (selected==null || folder?.Role is "owner" or "edit")) return;
            editing=false;
            content.Children.Clear();
            if (library==null) { SettingsHint(content,"AccountOffline"); return; }
            var nav=Row();
            foreach (var f in library.Folders)
                ProfileButton(nav,$"{f.Name} · {f.Items.Length}",()=> { selected=f.Id; error.Text=""; Render(); },selected==f.Id);
            if (profile.Team.Capacity>0)
                ProfileButton(nav,"+ "+L["NewCategory"],()=> { selected=null; Edit(null); });
            if (folder==null) return;
            var revision=folder.Revision;
            var owner=folder.Role=="owner";
            var edit=owner || folder.Role=="edit";
            ProfileText(content,folder.Name+"  ·  "+L[owner ? "SharedOwner" : edit ? "SharedEdit" : "SharedUse"],16);
            if (owner)
            {
                foreach (var m in profile.Team.Members.Where(m=>m.Active && m.MemberId!=accountId))
                {
                    var row=Row();
                    var label=ProfileText(row,m.Email ?? "#"+m.Slot);
                    label.Margin=new Thickness(0,10,14,0);
                    var current=folder.Grants.GetValueOrDefault(m.MemberId,"none");
                    foreach (var (role,key) in new[]{("none","SharedNone"),("use","SharedUse"),("edit","SharedEdit")})
                    {
                        if (current==role) row.Children.Add(StatusBadge(L[key]));
                        else ProfileButton(row,L[key],()=> _=Write(new {accountId,action="grant",folder=folder.Id,
                            revision,member=m.MemberId,role}));
                    }
                }
            }
            var actions=Row();
            if (edit) ProfileButton(actions,"+ "+L["New"],()=>Edit(folder),true);
            if (owner) ProfileButton(actions,L["Delete"],()=>AskOperation("Delete",folder.Name+"\n"+L["SharedDelete"],
                ()=> _=Write(new {accountId,action="deleteFolder",folder=folder.Id,revision})));
            foreach (var item in folder.Items)
            {
                var row=Row();
                ProfileText(row,item.Name+"   ·   "+item.Trigger+"   ");
                if (edit)
                {
                    ProfileButton(row,L["Edit"],()=>Edit(folder,item)).IsEnabled=item.ToShortcut()!=null;
                    ProfileButton(row,L["Delete"],()=>AskOperation("Delete",item.Name+"\n"+L["ConfirmDelete"],
                        ()=> _=Write(new {accountId,action="remove",folder=folder.Id,revision,item.Id})));
                }
                if (!app.IsSharedActive(item.Id)) SettingsHint(content,"SharedBlocked");
                var body=ProfileText(content,TemplateField.Display(item.Text));
                body.FontWeight=FontWeights.Normal;
                body.MaxHeight=85;
                body.TextTrimming=TextTrimming.CharacterEllipsis;
            }
        }
        card.Loaded+=(_,_)=> { app.LibraryChanged+=Render; Render(); };
        card.Unloaded+=(_,_)=>app.LibraryChanged-=Render;
        Render();
    }
}
