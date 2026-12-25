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
        ApplicationConfiguration.Initialize();
        Application.SetColorMode(SystemColorMode.Dark);
        ToolStripManager.Renderer = new MenuRenderer();
        using var instanceMutex = new Mutex(true, @"Local\MyScrumMasterTrayApp", out var createdNew);
        if (!createdNew)
        {
            MessageDialog.ShowInfo("MyScrumMaster is already running. Its icon is next to the clock; open the ^ arrow if you do not see it.");
            return null;
        }

        var updated = AppUpdater.DeleteReplaced(AppContext.BaseDirectory);
        using var context = new TrayApplicationContext(updated);
        Application.Run(context);
        return context.RestartPath;
    }
}
