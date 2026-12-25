using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using MSM.CLI.Abstract;
using MSM.COMMON.Dtos;

namespace MSM.CLI.Concrete;

/// <summary>
/// Signs in through the website. The browser only carries a code back to this computer, and the code
/// is useless without the verifier, which stays in this process.
/// </summary>
public static class BrowserSignIn
{
    private const string CallbackPath = "/callback";

    /// <summary>Long enough to create an account or find a two-factor code before approving.</summary>
    public static readonly TimeSpan TimeLimit = TimeSpan.FromMinutes(15);

    /// <returns>The new access token, or null when the user pressed Cancel on the website.</returns>
    public static async Task<string?> RunAsync(
        IMsmApiClient api,
        string serverUrl,
        string deviceName,
        Action<string> openBrowser,
        CancellationToken cancellationToken = default)
    {
        var verifier = RandomText();
        var state = RandomText();
        var challenge = Encode(SHA256.HashData(Encoding.ASCII.GetBytes(verifier)));

        var port = FindFreePort();
        using var listener = new HttpListener();
        listener.Prefixes.Add($"http://127.0.0.1:{port}/");
        listener.Start();
        using var stop = cancellationToken.Register(listener.Stop);

        openBrowser($"{serverUrl.TrimEnd('/')}/connect?port={port}&state={state}&challenge={challenge}&device={Uri.EscapeDataString(deviceName)}");

        while (true)
        {
            HttpListenerContext context;
            try
            {
                context = await listener.GetContextAsync();
            }
            catch (Exception ex) when (ex is HttpListenerException or ObjectDisposedException && cancellationToken.IsCancellationRequested)
            {
                throw new OperationCanceledException(cancellationToken);
            }

            var query = context.Request.QueryString;
            // Browsers also ask for an icon, and any local page could call this address.
            if (context.Request.Url?.AbsolutePath != CallbackPath || query["state"] != state)
            {
                context.Response.StatusCode = (int)HttpStatusCode.NotFound;
                context.Response.Close();
                continue;
            }

            var code = query["code"];
            if (string.IsNullOrEmpty(code))
            {
                await ReplyAsync(context, false, "Sign-in cancelled", "Nothing was connected. To try again, go back to MyScrumMaster on this computer and start the sign-in there.", cancellationToken);
                return null;
            }

            try
            {
                var token = await api.ConnectDeviceAsync(new ConnectDeviceRequestDto(code, verifier), cancellationToken);
                await ReplyAsync(context, true, "MyScrumMaster is connected", "You can close this tab and go back to the app.", cancellationToken);
                return token.PlainTextToken;
            }
            catch (Exception) when (!cancellationToken.IsCancellationRequested)
            {
                // Every failure gets an answer, or the browser shows its own error page.
                await ReplyAsync(context, false, "Sign-in did not finish", "The server did not confirm it. Go back to MyScrumMaster on this computer and start the sign-in there again.", cancellationToken);
                throw;
            }
        }
    }

    private static async Task ReplyAsync(HttpListenerContext context, bool connected, string title, string text, CancellationToken cancellationToken)
    {
        // The logo and its animation are those of StartScreen.tsx: green when it worked, amber when it did not.
        var hub = connected ? "#34D399" : "#FBBF24";
        var ring = connected ? $"""<circle cx="12" cy="16" r="2.5" fill="{hub}" class="ring"/>""" : "";
        var html = Encoding.UTF8.GetBytes(
            $$"""
            <!doctype html>
            <html lang="en">
            <head>
            <meta charset="utf-8">
            <meta name="viewport" content="width=device-width, initial-scale=1">
            <title>{{title}} - MyScrumMaster</title>
            <style>
            body { margin: 0; min-height: 100vh; display: flex; flex-direction: column; align-items: center; justify-content: center; box-sizing: border-box; padding: 24px; background: #09090B; color: #F4F4F5; font-family: Inter, "Segoe UI", sans-serif; text-align: center; }
            svg { width: 96px; height: 96px; overflow: visible; }
            h1 { margin: 32px 0 8px; font-size: 20px; font-weight: 600; }
            p { margin: 0; max-width: 400px; font-size: 14px; line-height: 1.6; color: #A1A1AA; }
            .branch { stroke-dasharray: 1; animation: draw .55s cubic-bezier(.65,0,.35,1) backwards; }
            .hub, .ring { transform-box: fill-box; transform-origin: center; }
            .hub { animation: hub .3s .45s ease-out backwards; }
            .ring { opacity: 0; animation: ring 1.6s .7s ease-out 3; }
            .text { animation: rise .32s .6s cubic-bezier(.22,1,.36,1) backwards; }
            @keyframes draw { from { stroke-dashoffset: 1; } }
            @keyframes hub { from { transform: scale(0); } 60% { transform: scale(1.35); } }
            @keyframes ring { from { transform: scale(1); opacity: .55; } to { transform: scale(4.2); opacity: 0; } }
            @keyframes rise { from { opacity: 0; transform: translateY(10px); } }
            @media (prefers-reduced-motion: reduce) { * { animation: none !important; } }
            </style>
            </head>
            <body>
            <svg viewBox="0 0 24 24" fill="none" aria-hidden="true">
            <g stroke="currentColor" stroke-width="2.5" stroke-linecap="round" stroke-linejoin="round">
            <path pathLength="1" class="branch" d="M4.5 19V6.5L9 11.5"/><path pathLength="1" class="branch" d="M19.5 19V6.5L15 11.5"/>
            </g>
            {{ring}}<circle cx="12" cy="16" r="2.5" fill="{{hub}}" class="hub"/>
            </svg>
            <main class="text"><h1>{{title}}</h1><p>{{text}}</p></main>
            </body>
            </html>
            """);
        context.Response.ContentType = "text/html; charset=utf-8";
        context.Response.ContentLength64 = html.Length;
        try
        {
            await context.Response.OutputStream.WriteAsync(html, cancellationToken);
            context.Response.Close();
        }
        catch (HttpListenerException)
        {
            // The tab was closed early; the sign-in itself is finished.
        }
    }

    private static int FindFreePort()
    {
        using var probe = new TcpListener(IPAddress.Loopback, 0);
        probe.Start();
        return ((IPEndPoint)probe.LocalEndpoint).Port;
    }

    private static string RandomText() => Encode(RandomNumberGenerator.GetBytes(32));

    private static string Encode(byte[] bytes) => Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');
}
