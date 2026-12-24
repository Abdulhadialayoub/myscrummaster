using System.Diagnostics;
using MSM.CLI.Concrete;

namespace MSM.TRAY;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        // Read now: an update renames the running file.
        var exePath = Environment.ProcessPath!;
        if (!RunTray())
            return;

        // Only after the mutex is released, or the new version would say that it is already running.
        Process.Start(new ProcessStartInfo(exePath) { UseShellExecute = true });
    }

    /// <returns>True when an update was installed and the app must start again.</returns>
    private static bool RunTray()
    {
        using var instanceMutex = new Mutex(true, @"Local\MyScrumMasterTrayApp", out var createdNew);
        if (!createdNew)
        {
            MessageBox.Show(
                "MyScrumMaster System Tray is already running in the notification area.",
                "MyScrumMaster",
                MessageBoxButtons.OK,
                MessageBoxIcon.Information);
            return false;
        }

        AppUpdater.DeleteReplaced(AppContext.BaseDirectory);
        ApplicationConfiguration.Initialize();
        using var context = new TrayApplicationContext();
        Application.Run(context);
        return context.RestartRequested;
    }
}
