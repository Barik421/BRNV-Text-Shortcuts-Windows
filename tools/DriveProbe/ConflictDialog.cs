using System.Globalization;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;

internal static class ConflictDialog
{
    public static object? Choose(JsonElement detail,string language)
    {
        object? choice=null;
        Exception? failure=null;
        void Open()
        {
            try {
                var uk=(language=="System"?CultureInfo.CurrentUICulture.Name:language).StartsWith("uk",StringComparison.OrdinalIgnoreCase);
                string T(string en,string ua)=>uk?ua:en;
                var panel=new StackPanel {Margin=new Thickness(18)};
                var window=new Window {Title=T("Choose a version","Вибери версію"),Content=new ScrollViewer{Content=panel},
                    Width=580,Height=510,WindowStartupLocation=WindowStartupLocation.CenterScreen};
                var trigger=new TextBox {Text=";"+Guid.NewGuid().ToString("N")[..8]};
                bool branches=detail.GetProperty("origin").GetString()=="branches";
                foreach(var side in new[]{"left","right"}) {
                    var row=detail.GetProperty(side);
                    var label=branches ? T("Version ","Версія ")+(side=="left"?"1":"2") : side=="left"?"Windows":"Drive";
                    panel.Children.Add(new TextBlock{Text=label,FontWeight=FontWeights.Bold});
                    var text=row.ValueKind==JsonValueKind.Null ? T("Deleted","Видалено") :
                        string.Join(Environment.NewLine,row.EnumerateObject().Where(p=>p.Name!="id").Select(p=>p.Value.ToString()));
                    panel.Children.Add(new TextBox {Text=text,IsReadOnly=true,TextWrapping=TextWrapping.Wrap,MaxHeight=135,VerticalScrollBarVisibility=ScrollBarVisibility.Auto});
                }
                var both=detail.GetProperty("kind").GetString()=="shortcuts" && new[]{"left","right"}.All(k=>detail.GetProperty(k).ValueKind==JsonValueKind.Object);
                if(both){panel.Children.Add(new TextBlock{Text=T("Trigger for second copy","Тригер для другої копії")});panel.Children.Add(trigger);}
                var actions=new WrapPanel(); panel.Children.Add(actions);
                foreach(var (side,label) in new[]{("left",T("Keep first","Залишити першу")),("right",T("Keep second","Залишити другу")),("both",T("Keep both","Зберегти обидві")),("cancel",T("Cancel","Скасувати"))}){
                    if(side=="both"&&!both) continue;
                    var button=new Button{Content=label,Margin=new Thickness(3),Padding=new Thickness(8)};
                    button.Click+=(_,_)=>{
                        if(side=="both" && (trigger.Text.Length is <2 or >64 || trigger.Text.Any(char.IsWhiteSpace))){trigger.Focus();return;}
                        if(side!="cancel") choice=new {detail,side,trigger=trigger.Text,copyId=Guid.NewGuid()};
                        window.Close();
                    }; actions.Children.Add(button);
                }
                window.ShowDialog();
            } catch(Exception ex){failure=ex;}
        }
        var thread=new Thread(Open);thread.SetApartmentState(ApartmentState.STA);thread.Start();thread.Join();
        if(failure!=null) throw new InvalidOperationException("ConflictDialogFailed");
        return choice;
    }
}
