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
                await ReplyAsync(context, "Sign-in cancelled", cancellationToken);
                return null;
            }

            try
            {
                var token = await api.ConnectDeviceAsync(new ConnectDeviceRequestDto(code, verifier), cancellationToken);
                await ReplyAsync(context, "MyScrumMaster Tray is connected", cancellationToken);
                return token.PlainTextToken;
            }
            catch (HttpRequestException)
            {
                await ReplyAsync(context, "Sign-in did not finish. Try again from the tray app", cancellationToken);
                throw;
            }
        }
    }

    private static async Task ReplyAsync(HttpListenerContext context, string message, CancellationToken cancellationToken)
    {
        var html = Encoding.UTF8.GetBytes(
            $"<!doctype html><html lang=\"en\"><meta charset=\"utf-8\"><title>MyScrumMaster</title>"
            + "<body style=\"font-family:Segoe UI,sans-serif;background:#09090B;color:#F4F4F5;display:grid;place-items:center;min-height:90vh;text-align:center\">"
            + $"<div><h1 style=\"font-size:20px\">{message}.</h1><p style=\"color:#A1A1AA\">You can close this tab.</p></div>");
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
