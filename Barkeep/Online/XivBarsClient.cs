// Barkeep: THE ONE PLACE BARKEEP GOES ONLINE. Fetches one saved layout from xivbars.com when you
// press Read it on a saved xivbars link. Sends only the layout number. Read by XivBarsCodec.

using System;
using System.IO;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Barkeep.Layouts;

namespace Barkeep.Online;

/// <summary>
/// Fetches saved layouts from xivbars.com. This is the only thing in Barkeep that goes online,
/// and only when you ask it to load a saved xivbars link. All it sends is the layout's number.
/// </summary>
public sealed class XivBarsClient : IDisposable
{
    private const int MaxReplyBytes = 512 * 1024;

    private readonly HttpClient http;
    private readonly CancellationTokenSource stopping = new();

    public XivBarsClient(string version)
    {
        http = new HttpClient { Timeout = TimeSpan.FromSeconds(15) };
        http.DefaultRequestHeaders.UserAgent.ParseAdd($"Barkeep/{version}");
    }

    /// <summary>Gets a saved layout. Throws <see cref="LayoutFormatException"/> with a plain message if anything goes wrong.</summary>
    public async Task<XivBarsLayout> FetchAsync(int layoutId)
    {
        try
        {
            using var body = new StringContent(XivBarsCodec.BuildReadRequest(layoutId), Encoding.UTF8, "application/json");
            using var reply = await http.PostAsync(XivBarsCodec.ReadApiUrl, body, stopping.Token).ConfigureAwait(false);
            if (!reply.IsSuccessStatusCode)
                throw new LayoutFormatException($"xivbars answered with an error ({(int)reply.StatusCode}). Try again in a bit.");

            if (reply.Content.Headers.ContentLength > MaxReplyBytes)
                throw new LayoutFormatException("xivbars sent back far more than a layout.");

            await using var stream = await reply.Content.ReadAsStreamAsync(stopping.Token).ConfigureAwait(false);
            using var limited = new MemoryStream();
            var buffer = new byte[16 * 1024];
            int read;
            while ((read = await stream.ReadAsync(buffer, stopping.Token).ConfigureAwait(false)) > 0)
            {
                if (limited.Length + read > MaxReplyBytes)
                    throw new LayoutFormatException("xivbars sent back far more than a layout.");
                limited.Write(buffer, 0, read);
            }

            return XivBarsCodec.ParseReadResponse(Encoding.UTF8.GetString(limited.ToArray()));
        }
        catch (HttpRequestException e)
        {
            throw new LayoutFormatException("Couldn't reach xivbars. Check your connection and try again.", e);
        }
        catch (TaskCanceledException e) when (!stopping.IsCancellationRequested)
        {
            throw new LayoutFormatException("xivbars took too long to answer. Try again in a bit.", e);
        }
    }

    public void Dispose()
    {
        stopping.Cancel();
        http.Dispose();
        stopping.Dispose();
    }
}
