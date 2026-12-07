using System;
using System.IO;
using System.Threading;
using System.Windows;

namespace MusicPillWidget
{
    public static class Program
    {
        [STAThread]
        public static int Main()
        {
            bool createdNew;
            using (var mutex = new Mutex(true, "MusicPillWidget.SingleInstance", out createdNew))
            {
                if (!createdNew)
                {
                    return 0;
                }

                var store = SettingsStore.Load();
                var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
                app.DispatcherUnhandledException += (sender, args) =>
                {
                    LogError(args.Exception);
                    args.Handled = true;
                };
                AppDomain.CurrentDomain.UnhandledException += (sender, args) =>
                {
                    var ex = args.ExceptionObject as Exception;
                    if (ex != null)
                    {
                        LogError(ex);
                    }
                };

                var window = new MainWindow(store);
                window.Closed += (sender, args) => app.Shutdown();
                app.Run(window);
                return 0;
            }
        }

        public static void LogError(Exception ex)
        {
            if (ex == null)
            {
                return;
            }
            try
            {
                Directory.CreateDirectory(SettingsStore.DataDirectory);
                File.AppendAllText(
                    Path.Combine(SettingsStore.DataDirectory, "error.log"),
                    DateTime.Now.ToString("u") + " " + ex + Environment.NewLine);
            }
            catch
            {
            }
        }
    }
}
