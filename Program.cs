using SmallBizTrackG4.Models;
using SmallBizTrackG4.Services;
using SmallBizTrackG4.UI;

namespace SmallBizTrackG4
{
    internal static class Program
    {
        [STAThread]
        static void Main()
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.SetHighDpiMode(HighDpiMode.SystemAware);

            string appFolder = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "SmallBizTrack");

            using var logger = new ActivityLogger(Path.Combine(appFolder, "activity.log"));
            var service = new StoreService(new DataStore(), logger);

            // last-resort handlers: show a message instead of the app silently dying
            Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
            Application.ThreadException += (_, e) =>
            {
                service.Log("UNHANDLED UI ERROR: " + e.Exception);
                MessageBox.Show("Something went wrong:\n\n" + e.Exception.Message +
                                "\n\nYour data is auto-saved. If this keeps happening, restart the app.",
                                "SmallBizTrack", MessageBoxButtons.OK, MessageBoxIcon.Error);
            };
            AppDomain.CurrentDomain.UnhandledException += (_, e) =>
                service.Log("UNHANDLED THREAD ERROR: " + e.ExceptionObject);

            try
            {
                service.Load();
            }
            catch (DataStoreException ex)
            {
                MessageBox.Show(ex.Message + "\n\nThe program will close so your data is not overwritten.",
                    "Cannot load data", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }
            if (service.LoadWarning != null)
                MessageBox.Show(service.LoadWarning, "SmallBizTrack", MessageBoxButtons.OK, MessageBoxIcon.Warning);

            using var autoSave = new AutoSaveWorker(service, TimeSpan.FromSeconds(10));
            using var monitor = new LowStockMonitor(service, TimeSpan.FromSeconds(5));
            autoSave.Start();
            monitor.Start();

            Application.Run(new MainForm(service, autoSave, monitor));
        }
    }
}
