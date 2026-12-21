using Brnv.Core;
using System.IO;
using System.Net.Http;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Brnv.Desktop;

public partial class MainWindow
{
    private static readonly HttpClient Pictures = new(new HttpClientHandler { AllowAutoRedirect=false, UseCookies=false })
        { Timeout=TimeSpan.FromSeconds(6), MaxResponseContentBufferSize=2_000_000 };

    internal static BitmapSource DecodePhoto(byte[] bytes)
    {
        using var stream=new MemoryStream(bytes);
        var decoder=BitmapDecoder.Create(stream,BitmapCreateOptions.DelayCreation,BitmapCacheOption.None);
        if (decoder is not (JpegBitmapDecoder or PngBitmapDecoder)) throw new InvalidDataException();
        var frame=decoder.Frames[0];
        if ((long)frame.PixelWidth*frame.PixelHeight>32_000_000) throw new InvalidDataException();
        var size=Math.Min(frame.PixelWidth,frame.PixelHeight);
        var crop=new CroppedBitmap(frame,new Int32Rect((frame.PixelWidth-size)/2,(frame.PixelHeight-size)/2,size,size));
        var result=new TransformedBitmap(crop,new ScaleTransform(160d/size,160d/size));
        var copy=new WriteableBitmap(result);
        copy.Freeze();
        return copy;
    }

    internal static string EncodePhoto(BitmapSource image)
    {
        using var stream=new MemoryStream();
        var encoder=new JpegBitmapEncoder { QualityLevel=85 };
        encoder.Frames.Add(BitmapFrame.Create(image));
        encoder.Save(stream);
        if (stream.Length>49152) throw new InvalidDataException();
        return Convert.ToBase64String(stream.ToArray());
    }

    private static async Task DisplayPhoto(Border target, ProfileDashboard data)
    {
        try
        {
            byte[] bytes;
            if (data.Avatar is {} photo) bytes=Convert.FromBase64String(photo);
            else if (Uri.TryCreate(data.GooglePicture,UriKind.Absolute,out var url) &&
                url.Scheme=="https" && url.IsDefaultPort && url.Host.EndsWith(".googleusercontent.com",StringComparison.OrdinalIgnoreCase))
                bytes=await Pictures.GetByteArrayAsync(url);
            else return;
            var image=await Task.Run(()=>DecodePhoto(bytes));
            target.Child=null;
            target.Background=new ImageBrush(image) { Stretch=Stretch.UniformToFill };
        }
        catch (Exception ex) when (ex is not OutOfMemoryException) { /* Keep the default icon. */ }
    }

    private void PhotoControls(StackPanel panel, ProfileDashboard data, Action<ProfileChange> apply, Action login)
    {
        var row=new WrapPanel();
        panel.Children.Add(row);
        var error=ProfileText(panel,L["PhotoError"]);
        error.Visibility=Visibility.Collapsed;
        ProfileButton(row,L["ChoosePhoto"],async ()=>{
            var dialog=new Microsoft.Win32.OpenFileDialog { Filter="JPEG, PNG|*.jpg;*.jpeg;*.png" };
            if (dialog.ShowDialog(this)!=true) return;
            error.Visibility=Visibility.Collapsed;
            row.IsEnabled=false;
            try
            {
                var photo=await Task.Run(()=>{
                    using var file=File.OpenRead(dialog.FileName);
                    if (file.Length>16*1024*1024) throw new InvalidDataException();
                    var bytes=new byte[file.Length];
                    file.ReadExactly(bytes);
                    return EncodePhoto(DecodePhoto(bytes));
                });
                if (panel.IsVisible) apply(new ProfileChange.Photo(data.AccountId,photo));
            }
            catch (Exception ex) when (ex is not OutOfMemoryException) { error.Visibility=Visibility.Visible; }
            finally { row.IsEnabled=true; }
        });
        if (data.Avatar!=null) ProfileButton(row,L["ResetPhoto"],()=>apply(new ProfileChange.Photo(data.AccountId,null)));
        else if (data.GooglePicture==null && data.Email!=null) ProfileButton(row,L["AccountLogin"],login);
        ProfileButton(row,L["Cancel"],()=>panel.Visibility=Visibility.Collapsed);
    }
}