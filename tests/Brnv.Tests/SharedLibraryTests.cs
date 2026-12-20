using Brnv.Core;
using Xunit;

namespace Brnv.Tests;

public class SharedLibraryTests
{
    static SharedLibrary Snapshot(params string[] triggers) => new(Guid.NewGuid(),
        [new(Guid.NewGuid(),"Team",1,"use",triggers.Select(t=>new SharedItem(Guid.NewGuid(),"Team",t,"Reply")).ToArray(),new())]);

    [Fact]
    public void PersonalAliasesWinAndTeamItemsCannotDisableLocalMatching()
    {
        Shortcut local=new(){Name="Personal",Trigger=";ok",Aliases=[";HELLO"],Text="Mine"};
        var data=Snapshot(";hi",";hello",";ok1",";o",";HI",";later");
        var settings=new Settings { IgnoreTriggerCase=true };
        var active=data.Active([local],settings);
        Assert.Equal([";hi",";later"],active.Select(x=>x.Trigger));
        Assert.Null(TriggerMatcher.Conflict(active.Append(local),settings));
        settings.DelimiterMode=true;
        Assert.Equal([";hi",";ok1",";o",";later"],data.Active([local],settings).Select(x=>x.Trigger));
    }

    [Fact]
    public void StyledTeamFieldsExpandOnTheReceivingDevice()
    {
        var data=Snapshot(";status");
        var items=data.Folders[0].Items;
        var status=new TemplateField("Status",true,"",[new("OK","Approved"),new("No","Denied")]);
        items[0]=items[0] with {Version=2,Text="🙂 "+status.Encode()+" ⟦name⟧ ⟦date⟧⟦cursor⟧!",
            Formatting=[new(3,status.Marker.Length,Emphasis.Bold|Emphasis.Italic,Alignment.Center)]};
        var wire=System.Text.Json.JsonSerializerOptions.Web;
        var payload=System.Text.Json.JsonSerializer.Serialize(data,wire);
        var copy=System.Text.Json.JsonSerializer.Deserialize<SharedLibrary>(payload,wire)!;
        var shortcut=Assert.Single(copy.Active([],new()));
        var fields=new Dictionary<string,TemplateField>();
        var source=TemplateField.Unpack(shortcut.Text,fields);
        var answers=new Dictionary<string,string>{{status.Key,fields[status.Key].Options[0].Value},{"name","Sam"}};
        var now=new DateTime(2026,12,20);
        var output=ShortcutTemplate.PrepareInsertion(source,answers,now,"");
        Assert.Equal(("🙂 Approved Sam 20.12.2026!",1),output);
        Assert.Equal(new FormatSpan(3,8,Emphasis.Bold|Emphasis.Italic,Alignment.Center),
            Assert.Single(RichText.Expand(source,shortcut.Formatting,answers,now)));
        Assert.DoesNotContain("Sam",payload);
    }

    [Fact]
    public void RemoteTemplateCannotReadClipboardAndRevokedFolderDropsOut()
    {
        var data=Snapshot(";bad",";good");
        var items=data.Folders[0].Items;
        items[0]=items[0] with {Text=ShortcutTemplate.ClipboardToken,Version=2,Formatting=[]};
        var active=Assert.Single(data.Active([],new()));
        Assert.Equal(items[1].Id,active.Id);
        Assert.Empty((data with {Folders=[]}).Active([],new()));
    }
}
