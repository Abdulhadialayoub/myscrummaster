using System.Net;
using MSM.CLI.Concrete;
using MSM.CLI.Config;

namespace MSM.TRAY;

internal sealed class LoginForm : ThemedForm
{
    private readonly TextBox _server = new() { Name = "server", AccessibleName = "Server address", Width = 380, BorderStyle = BorderStyle.FixedSingle, BackColor = Theme.Surface };
    private readonly TextBox _token = new() { Name = "token", AccessibleName = "Access token", Width = 380, UseSystemPasswordChar = true, BorderStyle = BorderStyle.FixedSingle, BackColor = Theme.Surface };
    private readonly Label _error = new() { Name = "error", AutoSize = true, MaximumSize = new Size(380, 0), ForeColor = Theme.Danger };
    private readonly ThemedButton _browser = new("browser", BrowserText, primary: true) { AutoSize = false, Width = 380, Height = 38, Margin = new Padding(3, 12, 3, 0) };
    private readonly ThemedButton _signIn = new("signIn", TokenText);
    private readonly CancellationTokenSource _closed = new();

    private const string BrowserText = "Sign in with &browser";
    private const string TokenText = "&Sign in with token";

    private readonly bool _addServer;

    /// <param name="addServer">Saves a new server next to the current one instead of changing the current one.</param>
    public LoginForm(bool addServer = false) : base(addServer ? "Add a MyScrumMaster server" : "Sign in to MyScrumMaster")
    {
        _addServer = addServer;
        var config = CliConfigStore.Load();
        if (addServer)
            _server.PlaceholderText = "https://msm.example.com";
        else
            _server.Text = config.ServerUrl;
        if (!addServer && !string.IsNullOrWhiteSpace(config.PersonalAccessToken))
            _token.PlaceholderText = "Only needed if the address or account changes";

        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MinimizeBox = false;
        TopMost = true;

        var show = new CheckBox { Text = "Sho&w token", AutoSize = true };
        show.CheckedChanged += (_, _) => _token.UseSystemPasswordChar = !show.Checked;
        var create = new LinkLabel { Text = "No token yet? Open the dashboard and create one under Tokens (PAT)", AutoSize = true, LinkColor = Theme.Muted, ActiveLinkColor = Theme.Text };
        create.LinkClicked += (_, _) =>
        {
            if (TryGetServer(out var server))
                TrayApplicationContext.OpenInBrowser(server);
        };
        var cancel = new ThemedButton("cancel", "Cancel") { DialogResult = DialogResult.Cancel };
        var logo = new PictureBox { Image = Theme.CreateLogo(LogicalToDeviceUnits(44), Theme.Success), SizeMode = PictureBoxSizeMode.AutoSize };
        Disposed += (_, _) => logo.Image?.Dispose();
        _browser.Click += async (_, _) => await SignInAsync(useBrowser: true);
        _signIn.Click += async (_, _) => await SignInAsync(useBrowser: false);
        _token.TextChanged += (_, _) => AcceptButton = _token.TextLength > 0 ? _signIn : _browser;

        var buttons = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.LeftToRight, Margin = new Padding(0, 12, 0, 0) };
        buttons.Controls.AddRange([_signIn, cancel]);
        var layout = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.TopDown, WrapContents = false, Padding = new Padding(20, 16, 20, 14) };
        layout.Controls.AddRange(
        [
            logo, CreateTitle(_addServer ? "Add a server" : "Welcome to MyScrumMaster"),
            new Label { Text = "Server a&ddress", AutoSize = true }, _server,
            _browser,
            new Label { Text = "Or paste an access &token (msm_pat_...)", AutoSize = true, Margin = new Padding(3, 16, 3, 0) }, _token,
            show, create, _error, buttons
        ]);
        Controls.Add(layout);
        AcceptButton = _browser;
        CancelButton = cancel;
        FormClosed += (_, _) => _closed.Cancel();
    }

    private bool TryGetServer(out string server)
    {
        server = _server.Text.Trim().TrimEnd('/');
        if (Uri.TryCreate(server, UriKind.Absolute, out var uri) && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps))
            return true;

        _error.Text = "Enter the full server address, for example https://msm.example.com.";
        return false;
    }

    private async Task SignInAsync(bool useBrowser)
    {
        _error.Text = string.Empty;
        if (!TryGetServer(out var server))
            return;

        // Loaded again so repositories remembered meanwhile are not lost.
        var config = CliConfigStore.Load();
        if (_addServer)
        {
            config.UseServer(server);
        }
        else if (config.OtherServers.Exists(s => s.IsServer(server)))
        {
            _error.Text = "This server is already in your list. Choose it under Servers.";
            return;
        }

        var token = _token.Text.Trim();
        // A saved token is only reused for its own server, never sent to a changed address.
        if (token.Length == 0 && config.IsServer(server))
            token = config.PersonalAccessToken ?? string.Empty;
        if (token.Length == 0 && !useBrowser)
        {
            _error.Text = "Paste your access token for this server.";
            return;
        }

        _signIn.Enabled = _browser.Enabled = _server.Enabled = false;
        (useBrowser ? _browser : _signIn).Text = useBrowser ? "Waiting for your browser. Keep this window open." : "Signing in...";
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(_closed.Token);
        timeout.CancelAfter(BrowserSignIn.TimeLimit);
        try
        {
            if (useBrowser)
            {
                TopMost = false; // Otherwise this window covers the page.
                using var browserClient = new HttpClient { Timeout = TimeSpan.FromSeconds(15) };
                var approved = await BrowserSignIn.RunAsync(
                    new MsmApiClient(browserClient, new CliConfig { ServerUrl = server }),
                    server, Environment.MachineName, TrayApplicationContext.OpenInBrowser, timeout.Token);
                if (approved is null)
                {
                    _error.Text = "You cancelled the sign-in in the browser.";
                    return;
                }

                token = approved;
            }

            config.ServerUrl = server;
            config.PersonalAccessToken = token;
            config.ApiKey = null;

            using var httpClient = new HttpClient { Timeout = TimeSpan.FromSeconds(15) };
            var profile = await new MsmApiClient(httpClient, config).GetMeAsync(_closed.Token);
            config.DeveloperEmail = profile.Email;
            config.DeveloperName = profile.DisplayName;
            CliConfigStore.Save(config);
            DialogResult = DialogResult.OK;
        }
        catch (Exception) when (_closed.IsCancellationRequested)
        {
        }
        catch (OperationCanceledException) when (timeout.IsCancellationRequested)
        {
            _error.Text = "The browser sign-in took too long. Try again.";
        }
        catch (HttpRequestException ex) when (MsmApiClient.IsAccountDisabled(ex))
        {
            _error.Text = "This account has been disabled. Contact your administrator.";
        }
        catch (HttpRequestException ex) when (useBrowser && ex.StatusCode == HttpStatusCode.BadRequest)
        {
            _error.Text = "The browser sign-in expired. Try again.";
        }
        catch (HttpRequestException ex) when (ex.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
        {
            _error.Text = "The server did not accept this token. Create a new one in the dashboard and try again.";
        }
        catch (Exception ex) when (ex is HttpRequestException or OperationCanceledException or System.Text.Json.JsonException)
        {
            _error.Text = $"Could not reach MyScrumMaster at {server}. Check the address and your connection.";
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _error.Text = $"Signed in, but the settings could not be saved: {ex.Message}";
        }
        finally
        {
            if (!IsDisposed)
            {
                _browser.Text = BrowserText;
                _signIn.Text = TokenText;
                _signIn.Enabled = _browser.Enabled = _server.Enabled = true;
                if (useBrowser)
                {
                    TopMost = true;
                    Activate();
                }
            }
        }
    }
}
