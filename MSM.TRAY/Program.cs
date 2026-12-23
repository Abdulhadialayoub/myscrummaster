namespace MSM.TRAY;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        using var instanceMutex = new Mutex(true, @"Local\MyScrumMasterTrayApp", out var createdNew);
        if (!createdNew)
        {
            MessageBox.Show(
                "MyScrumMaster System Tray is already running in the notification area.",
                "MyScrumMaster",
                MessageBoxButtons.OK,
                MessageBoxIcon.Information);
            return;
        }

        ApplicationConfiguration.Initialize();
        using var context = new TrayApplicationContext();
        Application.Run(context);
    }
}
