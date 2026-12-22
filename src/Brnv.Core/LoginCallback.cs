using System.Globalization;
using System.Net;
using System.Text;
using System.Text.Json;

namespace Brnv.Core;

public static class LoginCallback
{
    public static async Task<string> CompleteAsync(GoogleAuthorization flow, Uri callback, Stream stream, CancellationToken ct)
    {
        string? code=null;
        try { code=flow.VerifyCallback(callback); }
        catch (Exception ex) when (ex is InvalidOperationException or ArgumentException or UriFormatException) { }
        await stream.WriteAsync(Response(code!=null,CultureInfo.CurrentUICulture.TwoLetterISOLanguageName),ct);
        return code ?? throw new InvalidOperationException("InvalidOAuthResponse");
    }

    internal static byte[] Response(bool accepted, string language)
    {
        using var resource=typeof(LoginCallback).Assembly.GetManifestResourceStream("Brnv.Core.Callback.json")!;
        var labels=JsonSerializer.Deserialize<Dictionary<string,string[]>>(resource)!;
        if(!labels.ContainsKey(language)) language="en";
        var text=labels[language].Select(WebUtility.HtmlEncode).ToArray();
        var nonce=Guid.NewGuid().ToString("N");
        var html=$$"""
            <!doctype html><html lang="{{language}}"><head><meta charset="utf-8">
            <meta name="viewport" content="width=device-width, initial-scale=1">
            <title>Text Shortcuts</title>
            <script nonce="{{nonce}}">history.replaceState(null,"","/");</script>
            <style nonce="{{nonce}}">
            :root{color-scheme:light dark;--bg:#f4f5f8;--card:white;--line:#dfe3eb;--ink:#181e29;--soft:#525e70}
            @media(prefers-color-scheme:dark){
              :root{--bg:#13161d;--card:#1e242e;--line:#343c49;--ink:#f7f8fb;--soft:#b6c0ce}
            }
            body{margin:0;min-height:100vh;display:grid;place-items:center;background:var(--bg);color:var(--ink);font:16px/1.5 system-ui,sans-serif}
            main{margin:18px;padding:clamp(24px,6vw,48px);max-width:420px;background:var(--card);border:1px solid var(--line);border-radius:24px;text-align:center}
            b{display:inline-grid;place-items:center;width:52px;height:52px;color:#ff535c;background:#f4434b21;border-radius:16px;font:30px Georgia}
            h1{font-size:clamp(23px,5vw,30px);margin:18px 0 8px}p,small{color:var(--soft)}p{margin:0 0 20px}
            </style></head>
            <body><main><b>T</b><h1>{{text[0]}}</h1><p>{{text[accepted?1:2]}}</p><small>{{text[3]}}</small></main>
            <script nonce="{{nonce}}">if({{(accepted?"true":"false")}}) setTimeout(()=>window.close(),1800);</script></body></html>
            """;
        var headers="HTTP/1.1 200 OK\r\nContent-Type: text/html; charset=utf-8\r\nCache-Control: no-store\r\n"+
            "Referrer-Policy: no-referrer\r\nX-Content-Type-Options: nosniff\r\n"+
            $"Content-Security-Policy: default-src 'none'; script-src 'nonce-{nonce}'; style-src 'nonce-{nonce}'; frame-ancestors 'none'; base-uri 'none'\r\n"+
            $"Content-Length: {Encoding.UTF8.GetByteCount(html)}\r\nConnection: close\r\n\r\n";
        return Encoding.UTF8.GetBytes(headers+html);
    }
}
