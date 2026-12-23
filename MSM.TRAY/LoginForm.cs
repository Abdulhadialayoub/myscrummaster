using System.Net;
using MSM.CLI.Concrete;
using MSM.CLI.Config;

namespace MSM.TRAY;

internal sealed class LoginForm : Form
{
    private readonly TextBox _server = new() { Name = "server", AccessibleName = "Server address", Width = 380 };
    private readonly TextBox _token = new() { Name = "token", AccessibleName = "Access token", Width = 380, UseSystemPasswordChar = true };
    private readonly Label _error = new() { Name = "error", AutoSize = true, MaximumSize = new Size(380, 0), ForeColor = Color.Firebrick };
    private readonly Button _signIn = new() { Text = "&Sign in", AutoSize = true };
    private readonly CancellationTokenSource _closed = new();

    private readonly bool _addServer;

    /// <param name="addServer">Saves a new server next to the current one instead of changing the current one.</param>
    public LoginForm(bool addServer = false)
    {
        _addServer = addServer;
        var config = CliConfigStore.Load();
        if (addServer)
            _server.PlaceholderText = "https://msm.example.com";
        else
            _server.Text = config.ServerUrl;
        if (!addServer && !string.IsNullOrWhiteSpace(config.PersonalAccessToken))
            _token.PlaceholderText = "Only needed if the address or account changes";

        Text = addServer ? "Add a MyScrumMaster server" : "Sign in to MyScrumMaster";
        Icon = Icon.ExtractAssociatedIcon(Environment.ProcessPath!);
        AutoScaleMode = AutoScaleMode.Dpi;
        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        TopMost = true;
        Font = new Font("Segoe UI", 9.75f);

        var show = new CheckBox { Text = "Sho&w token", AutoSize = true };
        show.CheckedChanged += (_, _) => _token.UseSystemPasswordChar = !show.Checked;
        var create = new LinkLabel { Text = "No token yet? Open the dashboard and create one under Tokens (PAT)", AutoSize = true };
        create.LinkClicked += (_, _) =>
        {
            if (TryGetServer(out var server))
                TrayApplicationContext.OpenInBrowser(server);
        };
        var cancel = new Button { Text = "Cancel", AutoSize = true, DialogResult = DialogResult.Cancel };
        _signIn.Click += async (_, _) => await SignInAsync();

        var buttons = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.LeftToRight, Margin = new Padding(0, 12, 0, 0) };
        buttons.Controls.AddRange([_signIn, cancel]);
        var layout = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.TopDown, WrapContents = false, Padding = new Padding(16) };
        layout.Controls.AddRange(
        [
            new Label { Text = "Server a&ddress", AutoSize = true }, _server,
            new Label { Text = "Access &token (msm_pat_...)", AutoSize = true, Margin = new Padding(3, 10, 3, 0) }, _token,
            show, create, _error, buttons
        ]);
        Controls.Add(layout);
        AcceptButton = _signIn;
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

    private async Task SignInAsync()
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
        if (token.Length == 0)
        {
            _error.Text = "Paste your access token for this server.";
            return;
        }

        _signIn.Enabled = false;
        _signIn.Text = "Signing in...";
        try
        {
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
                _signIn.Text = "&Sign in";
                _signIn.Enabled = true;
            }
        }
    }
}
