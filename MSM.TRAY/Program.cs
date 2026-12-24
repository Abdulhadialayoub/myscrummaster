using System.Diagnostics;
using MSM.CLI.Concrete;

namespace MSM.TRAY;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        // Only after the mutex is released, or the new program would say that it is already running.
        if (RunTray() is { } nextProgram)
            Process.Start(new ProcessStartInfo(nextProgram) { UseShellExecute = true });
    }

    /// <returns>The program to start next, after an install or update.</returns>
    private static string? RunTray()
    {
        using var instanceMutex = new Mutex(true, @"Local\MyScrumMasterTrayApp", out var createdNew);
        if (!createdNew)
        {
            MessageBox.Show(
                "MyScrumMaster System Tray is already running in the notification area.",
                "MyScrumMaster",
                MessageBoxButtons.OK,
                MessageBoxIcon.Information);
            return null;
        }

        AppUpdater.DeleteReplaced(AppContext.BaseDirectory);
        ApplicationConfiguration.Initialize();
        using var context = new TrayApplicationContext();
        Application.Run(context);
        return context.RestartPath;
    }
}
