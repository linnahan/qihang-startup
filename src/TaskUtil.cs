using System;
using System.Diagnostics;
using System.Reflection;
using System.Runtime.InteropServices;

namespace QihangStartup
{
    public static class TaskUtil
    {
        public static string FolderPathOf(string taskPath)
        {
            string p = (taskPath ?? "").Trim();
            int idx = p.LastIndexOf('\\');
            if (idx <= 0) return "\\";
            return p.Substring(0, idx);
        }

        public static string NameOf(string taskPath)
        {
            string p = (taskPath ?? "").Trim();
            int idx = p.LastIndexOf('\\');
            if (idx < 0) return p;
            return p.Substring(idx + 1);
        }

        public static bool SetTaskEnabled(string taskPath, bool enabled, out string error)
        {
            error = null;
            string comError = null;
            try
            {
                Type type = Type.GetTypeFromProgID("Schedule.Service");
                if (type != null)
                {
                    object svc = Activator.CreateInstance(type);
                    try
                    {
                        dynamic dsvc = svc;
                        dsvc.Connect();
                        dynamic folder = dsvc.GetFolder(FolderPathOf(taskPath));
                        dynamic task = folder.GetTask(NameOf(taskPath));
                        task.Enabled = enabled;
                        return true;
                    }
                    finally
                    {
                        try { Marshal.FinalReleaseComObject(svc); } catch { }
                    }
                }
            }
            catch (Exception ex)
            {
                comError = ex.Message;
                Log.Error("TaskUtil.SetTaskEnabled(COM)", ex);
            }

            // Fallback to schtasks.exe if COM failed.
            try
            {
                ProcessStartInfo psi = new ProcessStartInfo();
                psi.FileName = "schtasks.exe";
                psi.Arguments = "/Change /TN \"" + taskPath + "\" " + (enabled ? "/ENABLE" : "/DISABLE");
                psi.UseShellExecute = false;
                psi.CreateNoWindow = true;
                psi.RedirectStandardOutput = true;
                psi.RedirectStandardError = true;
                psi.StandardOutputEncoding = System.Text.Encoding.Default;
                psi.StandardErrorEncoding = System.Text.Encoding.Default;
                using (Process p = Process.Start(psi))
                {
                    string stdout = p.StandardOutput.ReadToEnd();
                    string stderr = p.StandardError.ReadToEnd();
                    p.WaitForExit(10000);
                    if (p.ExitCode == 0) return true;
                    error = "修改计划任务失败：" + (string.IsNullOrWhiteSpace(stderr) ? stdout : stderr).Trim();
                    if (error.Length > 300) error = error.Substring(0, 300);
                    return false;
                }
            }
            catch (Exception ex2)
            {
                error = "修改计划任务失败：" + (comError ?? ex2.Message);
                Log.Error("TaskUtil.SetTaskEnabled(fallback)", ex2);
                return false;
            }
        }
    }
}
