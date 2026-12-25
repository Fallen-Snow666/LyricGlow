using System.Net;
using System.Net.Http;
using System.Threading;

namespace QQMusicLyricGlow;

internal static class SourceHttp
{
    internal static readonly HttpClient Client=new(new HttpClientHandler {
        AutomaticDecompression=DecompressionMethods.All
    }) { Timeout=TimeSpan.FromSeconds(9), MaxResponseContentBufferSize=2_000_000 };

    internal static async Task<string> GetStringAsync(string url,CancellationToken token,
        string? referer=null,string? userAgent=null,string? accept=null)
    {
        using var request=new HttpRequestMessage(HttpMethod.Get,url);
        request.Headers.TryAddWithoutValidation("User-Agent",userAgent??"LyricGlow/1.0");
        if(referer!=null) request.Headers.Referrer=new Uri(referer);
        if(accept!=null) request.Headers.TryAddWithoutValidation("Accept",accept);
        using var response=await Client.SendAsync(request,HttpCompletionOption.ResponseHeadersRead,token).ConfigureAwait(false);
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadAsStringAsync(token).ConfigureAwait(false);
    }
}
