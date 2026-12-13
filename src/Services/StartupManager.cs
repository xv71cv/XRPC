using System;
using System.Reflection;
using Microsoft.Win32;

namespace XRPC.Services
{
    public static class StartupManager
    {
        private const string RunKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string AppValueName = "XRPC";

        public static bool IsEnabled()
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(RunKeyPath, false))
                {
                    if (key == null) return false;
                    object val = key.GetValue(AppValueName);
                    return val != null && !string.IsNullOrWhiteSpace(Convert.ToString(val));
                }
            }
            catch
            {
                return false;
            }
        }

        public static void SetEnabled(bool enabled)
        {
            using (RegistryKey key = Registry.CurrentUser.OpenSubKey(RunKeyPath, true))
            {
                if (key == null) return;
                if (enabled)
                {
                    string exePath = Assembly.GetExecutingAssembly().Location;
                    key.SetValue(AppValueName, string.Format("\"{0}\"", exePath));
                }
                else
                {
                    if (key.GetValue(AppValueName) != null)
                    {
                        key.DeleteValue(AppValueName, false);
                    }
                }
            }
        }
    }
}
