using System;
using System.Net;
using System.Threading;
using System.Windows;
using XRPC.Models;
using XRPC.Services;
using XRPC.UI;

namespace XRPC
{
    public static class Program
    {
        private static Mutex _singleInstanceMutex;

        [STAThread]
        public static void Main(string[] args)
        {
            bool smokeTest = false;
            if (args != null)
            {
                foreach (string a in args)
                {
                    if (string.Equals(a, "--smoke-test", StringComparison.OrdinalIgnoreCase))
                    {
                        smokeTest = true;
                    }
                }
            }

            bool createdNew;
            _singleInstanceMutex = new Mutex(true, "Global\\XRPC_xv71cv_SingleInstance_v1", out createdNew);
            if (!createdNew && !smokeTest)
            {
                MessageBox.Show(
                    "XRPC zaten çalışıyor. Sistem tepsisini kontrol edin.",
                    "XRPC",
                    MessageBoxButton.OK,
                    MessageBoxImage.Information);
                return;
            }

            try
            {
                ServicePointManager.SecurityProtocol =
                    SecurityProtocolType.Tls12 | (SecurityProtocolType)3072 | SecurityProtocolType.Tls11;

                RpcConfig cfg = RpcConfig.Load();
                Application app = new Application();
                app.ShutdownMode = ShutdownMode.OnMainWindowClose;

                app.DispatcherUnhandledException += delegate(object s, System.Windows.Threading.DispatcherUnhandledExceptionEventArgs e)
                {
                    Logger.Error("Beklenmeyen arayüz hatası: " + e.Exception.ToString());
                    e.Handled = true;
                    if (smokeTest) app.Shutdown(2);
                };

                MainWindow win = new MainWindow(cfg, smokeTest);
                app.MainWindow = win;

                if (smokeTest)
                {
                    win.Loaded += delegate
                    {
                        win.UpdateLayout();
                        Logger.Success("Smoke test OK: XRPC MainWindow laid out cleanly.");
                        app.Shutdown(0);
                    };
                }

                app.Run(win);
            }
            catch (Exception ex)
            {
                if (!smokeTest)
                {
                    MessageBox.Show("XRPC başlatılamadı:\n" + ex.ToString(), "XRPC", MessageBoxButton.OK, MessageBoxImage.Error);
                }
                Environment.ExitCode = 1;
            }
            finally
            {
                if (_singleInstanceMutex != null)
                {
                    if (createdNew)
                    {
                        try { _singleInstanceMutex.ReleaseMutex(); } catch { }
                    }
                    _singleInstanceMutex.Dispose();
                }
            }
        }
    }
}
