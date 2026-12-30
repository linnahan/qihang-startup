using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;
using Microsoft.Win32;

namespace QihangStartup
{
    public static class NativeMethods
    {
        public const int WM_NCLBUTTONDOWN = 0xA1;
        public const int HTCAPTION = 2;
        public const int HTLEFT = 10;
        public const int HTRIGHT = 11;
        public const int HTTOP = 12;
        public const int HTTOPLEFT = 13;
        public const int HTTOPRIGHT = 14;
        public const int HTBOTTOM = 15;
        public const int HTBOTTOMLEFT = 16;
        public const int HTBOTTOMRIGHT = 17;

        [DllImport("user32.dll")]
        public static extern bool ReleaseCapture();

        [DllImport("user32.dll")]
        public static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        public static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, StringBuilder lParam);

        [DllImport("user32.dll")]
        public static extern bool SetForegroundWindow(IntPtr hWnd);

        [DllImport("user32.dll")]
        public static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);

        [DllImport("shlwapi.dll", CharSet = CharSet.Unicode)]
        private static extern int SHLoadIndirectString(string pszSource, StringBuilder pszOutBuf, int cchOutBuf, IntPtr ppvReserved);

        public static string ResolveIndirectString(string value)
        {
            if (string.IsNullOrEmpty(value)) return "";
            string s = value.Trim();
            if (!s.StartsWith("@") && !s.StartsWith("$(")) return s;
            if (s.StartsWith("$(") && s.EndsWith(")")) s = s.Substring(2, s.Length - 3).Trim();
            try
            {
                StringBuilder sb = new StringBuilder(1024);
                int hr = SHLoadIndirectString(s, sb, sb.Capacity, IntPtr.Zero);
                if (hr == 0 && sb.Length > 0) return sb.ToString();
            }
            catch { }
            return value;
        }

        [DllImport("advapi32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        private static extern IntPtr OpenSCManager(string machineName, string databaseName, uint desiredAccess);

        [DllImport("advapi32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        private static extern IntPtr OpenService(IntPtr hSCManager, string serviceName, uint desiredAccess);

        [DllImport("advapi32.dll", SetLastError = true)]
        private static extern bool CloseServiceHandle(IntPtr hSCObject);

        [DllImport("advapi32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        private static extern bool ChangeServiceConfig(IntPtr hService, uint serviceType, uint startType, uint errorControl,
            string binaryPathName, string loadOrderGroup, IntPtr tagId, string dependencies, string serviceStartName,
            string password, string displayName);

        [StructLayout(LayoutKind.Sequential)]
        private struct SERVICE_DELAYED_AUTO_START_INFO
        {
            [MarshalAs(UnmanagedType.Bool)]
            public bool fDelayedAutostart;
        }

        [DllImport("advapi32.dll", SetLastError = true)]
        private static extern bool ChangeServiceConfig2(IntPtr hService, uint infoLevel, ref SERVICE_DELAYED_AUTO_START_INFO info);

        private const uint SC_MANAGER_CONNECT = 0x0001;
        private const uint SERVICE_CHANGE_CONFIG = 0x0002;
        private const uint SERVICE_NO_CHANGE = 0xFFFFFFFF;
        private const uint SERVICE_AUTO_START = 0x00000002;
        private const uint SERVICE_DEMAND_START = 0x00000003;
        private const uint SERVICE_CONFIG_DELAYED_AUTO_START_INFO = 3;

        public static void SetServiceStartMode(string serviceName, bool auto, bool delayed, out string error)
        {
            error = null;
            IntPtr scm = IntPtr.Zero;
            IntPtr svc = IntPtr.Zero;
            try
            {
                scm = OpenSCManager(null, null, SC_MANAGER_CONNECT);
                if (scm == IntPtr.Zero)
                {
                    error = "无法连接服务管理器：" + new Win32Exception(Marshal.GetLastWin32Error()).Message;
                    return;
                }
                svc = OpenService(scm, serviceName, SERVICE_CHANGE_CONFIG);
                if (svc == IntPtr.Zero)
                {
                    error = "无法打开服务 " + serviceName + "：" + new Win32Exception(Marshal.GetLastWin32Error()).Message;
                    return;
                }
                uint startType = auto ? SERVICE_AUTO_START : SERVICE_DEMAND_START;
                // Delayed auto-start is only meaningful for automatic services; set it after the start type.
                bool ok = ChangeServiceConfig(svc, SERVICE_NO_CHANGE, startType, SERVICE_NO_CHANGE, null, null, IntPtr.Zero, null, null, null, null);
                if (!ok)
                {
                    int code = Marshal.GetLastWin32Error();
                    error = "修改服务启动类型失败：" + new Win32Exception(code).Message + "（错误码 " + code + "）";
                    return;
                }
                SERVICE_DELAYED_AUTO_START_INFO info = new SERVICE_DELAYED_AUTO_START_INFO();
                info.fDelayedAutostart = auto && delayed;
                if (!ChangeServiceConfig2(svc, SERVICE_CONFIG_DELAYED_AUTO_START_INFO, ref info))
                {
                    int code = Marshal.GetLastWin32Error();
                    error = "服务启动类型已修改，但设置延迟启动失败：" + new Win32Exception(code).Message + "（错误码 " + code + "）";
                    return;
                }
            }
            catch (Exception ex)
            {
                error = ex.Message;
            }
            finally
            {
                if (svc != IntPtr.Zero) CloseServiceHandle(svc);
                if (scm != IntPtr.Zero) CloseServiceHandle(scm);
            }
        }
    }

    public static class RegistryUtil
    {
        public static RegistryKey OpenBase(RegistryHive hive)
        {
            return RegistryKey.OpenBaseKey(hive, RegistryView.Registry64);
        }

        public static byte[] ReadApproval(RegistryHive hive, string approvalGroup, string valueName)
        {
            try
            {
                using (RegistryKey b = OpenBase(hive))
                using (RegistryKey k = b.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\" + approvalGroup, false))
                {
                    if (k == null) return null;
                    object raw = k.GetValue(valueName);
                    byte[] bytes = raw as byte[];
                    return bytes;
                }
            }
            catch { return null; }
        }

        public static bool IsApprovalEnabled(byte[] bytes)
        {
            if (bytes == null || bytes.Length == 0) return true;
            // Explorer uses 02/06 for enabled and 03 (odd values) for disabled.
            return (bytes[0] & 1) == 0;
        }

        public static void SetApproval(RegistryHive hive, string approvalGroup, string valueName, bool enabled)
        {
            using (RegistryKey b = OpenBase(hive))
            using (RegistryKey k = b.CreateSubKey(@"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\" + approvalGroup))
            {
                if (k == null) throw new InvalidOperationException("无法写入启动审批信息（StartupApproved）。");
                if (enabled)
                {
                    // A missing approval value means enabled; keeping the registry clean also mirrors Windows' own behavior.
                    if (k.GetValue(valueName) != null) k.DeleteValue(valueName, false);
                }
                else
                {
                    byte[] bytes = new byte[12];
                    bytes[0] = 0x03;
                    k.SetValue(valueName, bytes, RegistryValueKind.Binary);
                }
            }
        }

        public static bool ReadDelayedFlag(string serviceName)
        {
            try
            {
                using (RegistryKey b = OpenBase(RegistryHive.LocalMachine))
                using (RegistryKey k = b.OpenSubKey(@"SYSTEM\CurrentControlSet\Services\" + serviceName, false))
                {
                    if (k == null) return false;
                    object v = k.GetValue("DelayedAutostart");
                    if (v is int) return ((int)v) != 0;
                    return false;
                }
            }
            catch { return false; }
        }
    }

    public static class IconLoader
    {
        private static readonly object Gate = new object();
        private static readonly Dictionary<string, string> Cache = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        public static string GetIconDataUrl(string exePath)
        {
            if (string.IsNullOrEmpty(exePath)) return null;
            try
            {
                string p = TextUtil.ExpandEnv(exePath.Trim().Trim('"'));
                if (!File.Exists(p)) return null;
                // Strip ",0" style icon suffix if an executable path carried one.
                int comma = p.LastIndexOf(',');
                if (comma > 2 && !p.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
                {
                    string candidate = p.Substring(0, comma);
                    if (File.Exists(candidate)) p = candidate;
                }
                if (!p.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) return null;
                lock (Gate)
                {
                    string cached;
                    if (Cache.TryGetValue(p, out cached)) return cached;
                }
                string data = null;
                string key = p.ToLowerInvariant();
                if (!Cache.TryGetValue(key, out data))
                {
                    try
                    {
                        using (Icon icon = Icon.ExtractAssociatedIcon(p))
                        {
                            if (icon != null)
                            {
                                using (Bitmap bmp = icon.ToBitmap())
                                using (MemoryStream ms = new MemoryStream())
                                {
                                    bmp.Save(ms, ImageFormat.Png);
                                    data = "data:image/png;base64," + Convert.ToBase64String(ms.ToArray());
                                }
                            }
                        }
                    }
                    catch { data = null; }
                    lock (Gate)
                    {
                        if (!Cache.ContainsKey(key)) Cache[key] = data;
                        if (!Cache.ContainsKey(p)) Cache[p] = data;
                    }
                }
                return data;
            }
            catch { return null; }
        }

        public static void ClearCache()
        {
            lock (Gate) Cache.Clear();
        }
    }
}
