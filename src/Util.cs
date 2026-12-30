using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Web.Script.Serialization;

namespace QihangStartup
{
    public static class AppPaths
    {
        public static string DataDir
        {
            get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "QihangStartup"); }
        }
        public static string StateFile
        {
            get { return Path.Combine(DataDir, "state.json"); }
        }
        public static string AuditFile
        {
            get { return Path.Combine(DataDir, "audit.json"); }
        }
        public static string LogFile
        {
            get { return Path.Combine(DataDir, "logs", "app.log"); }
        }
        public static string UiDir
        {
            get { return Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "ui"); }
        }
        public static string HelpFile
        {
            get { return Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "使用说明.html"); }
        }
    }

    public static class JsonUtil
    {
        private static readonly JavaScriptSerializer Serializer = Create();
        private static JavaScriptSerializer Create()
        {
            JavaScriptSerializer s = new JavaScriptSerializer();
            s.MaxJsonLength = int.MaxValue;
            s.RecursionLimit = 100;
            return s;
        }
        public static string Serialize(object value)
        {
            return Serializer.Serialize(value);
        }
        public static T Deserialize<T>(string json)
        {
            return Serializer.Deserialize<T>(json);
        }
    }

    public static class Log
    {
        private static readonly object Gate = new object();
        public static void Info(string message)
        {
            try
            {
                lock (Gate)
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(AppPaths.LogFile));
                    string line = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "  " + message + Environment.NewLine;
                    File.AppendAllText(AppPaths.LogFile, line, new UTF8Encoding(false));
                }
            }
            catch { }
        }
        public static void Error(string context, Exception ex)
        {
            Info("ERROR [" + context + "] " + (ex == null ? "(null)" : ex.ToString()));
        }
    }

    public static class TextUtil
    {
        public static string MakeId(string kind, string key)
        {
            byte[] bytes = Encoding.UTF8.GetBytes(kind + "|" + key);
            string b64 = Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');
            return kind + "_" + b64;
        }

        public static string ExpandEnv(string value)
        {
            if (string.IsNullOrEmpty(value)) return value;
            try { return Environment.ExpandEnvironmentVariables(value); }
            catch { return value; }
        }

        public static string TrimTo(string value, int max)
        {
            if (string.IsNullOrEmpty(value)) return "";
            value = value.Trim();
            if (value.Length <= max) return value;
            return value.Substring(0, max - 1) + "…";
        }

        // Splits a Windows command line into the executable and the remaining arguments.
        public static void SplitCommand(string command, out string exe, out string args)
        {
            exe = "";
            args = "";
            if (string.IsNullOrEmpty(command)) return;
            string c = command.Trim();
            if (c.StartsWith("\""))
            {
                int end = c.IndexOf('"', 1);
                if (end > 1)
                {
                    exe = c.Substring(1, end - 1);
                    args = c.Substring(end + 1).Trim();
                    return;
                }
            }
            // An unquoted path may contain spaces (e.g. C:\Program Files\App\app.exe --flag).
            int exeIdx = c.IndexOf(".exe", StringComparison.OrdinalIgnoreCase);
            if (exeIdx > 0)
            {
                int cut = exeIdx + 4;
                // include until the first whitespace after .exe
                int space = c.IndexOfAny(new char[] { ' ', '\t' }, cut);
                if (space < 0) { exe = c; args = ""; }
                else { exe = c.Substring(0, space); args = c.Substring(space + 1).Trim(); }
                return;
            }
            int sp = c.IndexOfAny(new char[] { ' ', '\t' });
            if (sp < 0) { exe = c; return; }
            exe = c.Substring(0, sp);
            args = c.Substring(sp + 1).Trim();
        }

        public static string FileVersion(string path)
        {
            try
            {
                if (string.IsNullOrEmpty(path) || !File.Exists(path)) return "";
                System.Diagnostics.FileVersionInfo info = System.Diagnostics.FileVersionInfo.GetVersionInfo(path);
                if (!string.IsNullOrEmpty(info.ProductVersion)) return info.ProductVersion.Trim();
                return info.FileVersion ?? "";
            }
            catch { return ""; }
        }

        public static string FilePublisher(string path)
        {
            try
            {
                if (string.IsNullOrEmpty(path) || !File.Exists(path)) return "";
                System.Diagnostics.FileVersionInfo info = System.Diagnostics.FileVersionInfo.GetVersionInfo(path);
                return (info.CompanyName ?? "").Trim();
            }
            catch { return ""; }
        }

        public static string FriendlyTime(DateTime time)
        {
            return time.ToString("yyyy-MM-dd HH:mm:ss");
        }
    }
}
