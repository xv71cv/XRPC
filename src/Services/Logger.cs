using System;
using System.Collections.Generic;
using System.IO;

namespace XRPC.Services
{
    public static class Logger
    {
        private static readonly object _lock = new object();
        private static readonly List<string> _lines = new List<string>();
        private static readonly string _logPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "rpc.log");

        public static event Action<string> LogAdded;

        public static void Info(string msg)
        {
            Write("INFO", msg);
        }

        public static void Success(string msg)
        {
            Write("OK", msg);
        }

        public static void Warn(string msg)
        {
            Write("WARN", msg);
        }

        public static void Error(string msg)
        {
            Write("ERR", msg);
        }

        public static string[] GetRecentLines()
        {
            lock (_lock)
            {
                return _lines.ToArray();
            }
        }

        private static void Write(string level, string msg)
        {
            string line = string.Format("[{0}] [{1}] {2}", DateTime.Now.ToString("HH:mm:ss"), level, msg);
            lock (_lock)
            {
                _lines.Add(line);
                if (_lines.Count > 250)
                {
                    _lines.RemoveAt(0);
                }
                try
                {
                    File.AppendAllText(_logPath, line + Environment.NewLine);
                }
                catch { }
            }

            Action<string> handler = LogAdded;
            if (handler != null)
            {
                try { handler(line); } catch { }
            }
        }
    }
}
