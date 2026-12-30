using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Windows.Forms;
using Microsoft.Win32;

namespace QihangStartup
{
    public class ApiResponse
    {
        public long Id { get; set; }
        public bool Ok { get; set; }
        public string Error { get; set; }
        public string Message { get; set; }
        public object Data { get; set; }
    }

    public class AppApi
    {
        private static readonly object OpGate = new object();
        private readonly Form host;

        public AppApi(Form form)
        {
            host = form;
        }

        public ApiResponse Handle(ApiRequest req)
        {
            if (req == null) return Fail(0, "无效请求");
            try
            {
                if (req.Cmd == "scan") return Ok(req.Id, "已刷新", Scanner.Scan());
                if (req.Cmd == "setEnabled")
                {
                    if (string.IsNullOrEmpty(req.ItemId)) return Fail(req.Id, "缺少启动项标识");
                    if (!IsAdmin())
                    {
                        string elevMessage, elevError;
                        bool elevated = TryElevate(req.ItemId, req.Enabled, out elevMessage, out elevError);
                        if (!elevated) return Fail(req.Id, elevError);
                        ScanResult afterElev = Scanner.Scan();
                        return Ok(req.Id, elevMessage, afterElev);
                    }
                    return DoSetEnabled(req);
                }
                if (req.Cmd == "openHelp") return OpenHelp(req.Id);
                if (req.Cmd == "openDataDir") return OpenDataDir(req.Id);
                if (req.Cmd == "openLocation") return OpenLocation(req);
                if (req.Cmd == "ping") return Ok(req.Id, "pong", null);
                return Fail(req.Id, "未知命令：" + req.Cmd);
            }
            catch (Exception ex)
            {
                Log.Error("AppApi.Handle(" + req.Cmd + ")", ex);
                return Fail(req.Id, "操作失败：" + ex.Message);
            }
        }

        private static ApiResponse Ok(long id, string message, object data)
        {
            ApiResponse r = new ApiResponse();
            r.Id = id;
            r.Ok = true;
            r.Message = message ?? "";
            r.Data = data;
            return r;
        }

        private static ApiResponse Fail(long id, string error)
        {
            ApiResponse r = new ApiResponse();
            r.Id = id;
            r.Ok = false;
            r.Error = error ?? "操作失败";
            return r;
        }

        public static bool IsAdmin()
        {
            try
            {
                System.Security.Principal.WindowsIdentity id = System.Security.Principal.WindowsIdentity.GetCurrent();
                System.Security.Principal.WindowsPrincipal p = new System.Security.Principal.WindowsPrincipal(id);
                return p.IsInRole(System.Security.Principal.WindowsBuiltInRole.Administrator);
            }
            catch { return false; }
        }

        private static StartupItem FindItem(ScanResult scan, string itemId)
        {
            if (scan == null || scan.Items == null) return null;
            foreach (StartupItem it in scan.Items)
            {
                if (it.Id == itemId) return it;
            }
            return null;
        }

        // Direct (already elevated) path.
        public static ApiResponse ApplyDirect(long requestId, string itemId, bool enabled)
        {
            lock (OpGate)
            {
                try
                {
                    string msg, err;
                    ScanResult after = ApplyChange(itemId, enabled, out msg, out err);
                    if (after == null) return Fail(requestId, err);
                    return Ok(requestId, msg, after);
                }
                catch (Exception ex)
                {
                    Log.Error("AppApi.ApplyDirect", ex);
                    return Fail(requestId, "操作失败：" + ex.Message);
                }
            }
        }

        private ApiResponse DoSetEnabled(ApiRequest req)
        {
            lock (OpGate)
            {
                string msg, err;
                ScanResult after = ApplyChange(req.ItemId, req.Enabled, out msg, out err);
                if (after == null) return Fail(req.Id, err);
                return Ok(req.Id, msg, after);
            }
        }

        private static string RunKeySpec(string sourceKey, out RegistryHive hive, out string subKey, out string approvalGroup)
        {
            if (sourceKey == "run-hkcu") { hive = RegistryHive.CurrentUser; subKey = @"Software\Microsoft\Windows\CurrentVersion\Run"; approvalGroup = "Run"; return null; }
            if (sourceKey == "run-hkcu32") { hive = RegistryHive.CurrentUser; subKey = @"Software\WOW6432Node\Microsoft\Windows\CurrentVersion\Run"; approvalGroup = "Run32"; return null; }
            if (sourceKey == "run-hklm") { hive = RegistryHive.LocalMachine; subKey = @"Software\Microsoft\Windows\CurrentVersion\Run"; approvalGroup = "Run"; return null; }
            if (sourceKey == "run-hklm32") { hive = RegistryHive.LocalMachine; subKey = @"Software\WOW6432Node\Microsoft\Windows\CurrentVersion\Run"; approvalGroup = "Run32"; return null; }
            hive = RegistryHive.CurrentUser; subKey = ""; approvalGroup = ""; return "未知的登录启动项来源";
        }

        // Does the real change and audit. Returns the refreshed scan, or null with error.
        private static ScanResult ApplyChange(string itemId, bool enabled, out string message, out string error)
        {
            message = ""; error = "";
            ScanResult before = Scanner.Scan();
            StartupItem item = FindItem(before, itemId);
            if (item == null) { error = "未找到该启动项，它可能已被删除，请刷新后重试。"; return null; }
            if (item.IsProtected) { error = item.ProtectedReason ?? "这是系统保护项，不支持关闭。"; return null; }
            if (!item.CanToggle) { error = string.IsNullOrEmpty(item.ProtectedReason) ? "该项目前不支持从本工具切换。" : item.ProtectedReason; return null; }
            if (!IsAdmin()) { error = "修改开机自启需要管理员权限，请关闭程序后右键选择“以管理员身份运行”。"; return null; }

            string now = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
            string auditAction = enabled ? (item.DisabledByApp ? "恢复" : "开启") : "关闭";
            string auditDetail = "";
            bool changed = false;
            string target = item.Title;

            if (item.Kind == "run")
            {
                RegistryHive hive; string subKey, group;
                string specErr = RunKeySpec(item.SourceKey, out hive, out subKey, out group);
                if (specErr != null) { error = specErr; return null; }
                try
                {
                    if (enabled)
                    {
                        // Missing approval value is the default "enabled" state.
                        RegistryUtil.SetApproval(hive, group, item.Name, true);
                    }
                    else
                    {
                        RegistryUtil.SetApproval(hive, group, item.Name, false);
                    }
                    changed = true;
                }
                catch (Exception ex)
                {
                    Log.Error("ApplyChange(run:" + item.Name + ")", ex);
                    error = "修改登录启动项失败：" + ex.Message;
                    return null;
                }
                AppState st = StateStore.Load();
                if (enabled) st.ChangedItems.Remove(itemId);
                else st.ChangedItems[itemId] = now;
                StateStore.Save(st);
                auditDetail = item.Source + " · " + (enabled ? "已恢复为登录时自启，下次登录生效" : "已标记为禁止自启，下次登录生效");
            }
            else if (item.Kind == "folder")
            {
                RegistryHive hive = item.SourceKey == "folder-common" ? RegistryHive.LocalMachine : RegistryHive.CurrentUser;
                try
                {
                    RegistryUtil.SetApproval(hive, "StartupFolder", item.Name, enabled);
                    changed = true;
                }
                catch (Exception ex)
                {
                    Log.Error("ApplyChange(folder:" + item.Name + ")", ex);
                    error = "修改启动文件夹项目失败：" + ex.Message;
                    return null;
                }
                AppState st = StateStore.Load();
                if (enabled) st.ChangedItems.Remove(itemId);
                else st.ChangedItems[itemId] = now;
                StateStore.Save(st);
                auditDetail = item.Source + " · " + (enabled ? "已恢复为登录时自启，下次登录生效" : "已标记为禁止自启，下次登录生效");
            }
            else if (item.Kind == "task")
            {
                string err;
                bool ok = TaskUtil.SetTaskEnabled(item.TechnicalName, enabled, out err);
                if (!ok) { error = string.IsNullOrEmpty(err) ? "修改计划任务失败（可能需要管理员权限）。" : err; return null; }
                changed = true;
                AppState st = StateStore.Load();
                if (enabled) st.ChangedItems.Remove(itemId);
                else st.ChangedItems[itemId] = now;
                StateStore.Save(st);
                auditDetail = item.Location + " · " + (enabled ? "已启用计划任务，下次触发时生效" : "已停用计划任务，下次触发时生效");
            }
            else if (item.Kind == "service")
            {
                AppState st = StateStore.Load();
                ServiceRecord rec;
                st.Services.TryGetValue(item.Name, out rec);
                string err = "";
                if (!enabled)
                {
                    bool autoNow = item.Enabled;
                    if (autoNow)
                    {
                        ServiceRecord fresh = new ServiceRecord();
                        fresh.OriginalStart = 2; // SERVICE_AUTO_START
                        bool delayedNow = false;
                        try { delayedNow = RegistryUtil.ReadDelayedFlag(item.Name); } catch { delayedNow = item.StartMode.IndexOf("延迟", StringComparison.Ordinal) >= 0; }
                        fresh.OriginalDelayed = delayedNow;
                        fresh.DisabledByApp = true;
                        fresh.ChangedAt = now;
                        NativeMethods.SetServiceStartMode(item.Name, false, false, out err);
                        if (!string.IsNullOrEmpty(err))
                        {
                            // If the start type itself changed but only the delayed flag failed, the disable did take effect.
                            bool stillAuto = true;
                            try
                            {
                                using (Microsoft.Win32.RegistryKey bk = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64))
                                using (Microsoft.Win32.RegistryKey sk = bk.OpenSubKey(@"SYSTEM\CurrentControlSet\Services\" + item.Name, false))
                                {
                                    object sv = sk == null ? null : sk.GetValue("Start");
                                    stillAuto = sv != null && Convert.ToInt32(sv) == 2;
                                }
                            }
                            catch { stillAuto = false; }
                            if (stillAuto)
                            {
                                error = "修改服务启动类型失败：" + (string.IsNullOrEmpty(err) ? "系统拒绝修改（可能需要管理员权限）。" : err);
                                return null;
                            }
                        }
                        st.Services[item.Name] = fresh;
                        changed = true;
                    }
                    else
                    {
                        // Already disabled (managed by us): just ensure the record is present.
                        if (rec == null)
                        {
                            rec = new ServiceRecord();
                            rec.OriginalStart = 2;
                            rec.OriginalDelayed = false;
                            rec.DisabledByApp = true;
                            rec.ChangedAt = now;
                            st.Services[item.Name] = rec;
                        }
                    }
                    st.ChangedItems[itemId] = now;
                }
                else
                {
                    if (rec != null && rec.DisabledByApp)
                    {
                        bool targetAuto = rec.OriginalStart == 2;
                        NativeMethods.SetServiceStartMode(item.Name, targetAuto, targetAuto && rec.OriginalDelayed, out err);
                        if (!string.IsNullOrEmpty(err))
                        {
                            bool nowAuto = false, nowDelayed = false;
                            try
                            {
                                using (Microsoft.Win32.RegistryKey bk = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64))
                                using (Microsoft.Win32.RegistryKey sk = bk.OpenSubKey(@"SYSTEM\CurrentControlSet\Services\" + item.Name, false))
                                {
                                    object sv = sk == null ? null : sk.GetValue("Start");
                                    nowAuto = sv != null && Convert.ToInt32(sv) == (targetAuto ? 2 : 3);
                                    nowDelayed = RegistryUtil.ReadDelayedFlag(item.Name);
                                }
                            }
                            catch { nowAuto = false; }
                            if (!nowAuto || (targetAuto && nowDelayed != rec.OriginalDelayed))
                            {
                                error = "恢复服务启动类型失败：" + (string.IsNullOrEmpty(err) ? "系统拒绝修改（可能需要管理员权限）。" : err);
                                return null;
                            }
                        }
                        st.Services.Remove(item.Name);
                        changed = true;
                    }
                    st.ChangedItems.Remove(itemId);
                }
                StateStore.Save(st);
                auditDetail = "服务（services.msc） · " + (enabled ? "已恢复为开机自动启动，下次开机生效（不会立即启动该服务）" : "启动类型改为手动启动，下次开机生效（不会停止当前运行的服务）");
            }
            else
            {
                error = "不支持的启动项类型：" + item.Kind;
                return null;
            }

            AuditEntry entry = new AuditEntry();
            entry.Time = now;
            entry.Action = auditAction;
            entry.Title = target;
            entry.Kind = item.Kind;
            entry.Source = item.Source;
            entry.Detail = auditDetail;
            StateStore.AppendAudit(entry);

            ScanResult after = Scanner.Scan();
            string verb = enabled ? "已开启" : "已关闭";
            message = verb + "「" + target + "」的开机自启，" + EffectiveWords(item, enabled);
            return after;
        }

        private static string EffectiveWords(StartupItem item, bool enabled)
        {
            if (item.Kind == "service") return enabled ? "下次开机生效（不会立即启动该服务）。" : "下次开机生效，不会停止当前正在运行的服务。";
            if (item.Kind == "task") return "下次触发时生效。";
            return "下次登录时生效。";
        }

        private static ApiResponse OpenHelp(long id)
        {
            try
            {
                if (File.Exists(AppPaths.HelpFile))
                {
                    Process.Start(new ProcessStartInfo(AppPaths.HelpFile) { UseShellExecute = true });
                    return Ok(id, "已打开使用说明", null);
                }
                return Fail(id, "未找到使用说明文件：" + AppPaths.HelpFile);
            }
            catch (Exception ex) { return Fail(id, "打开使用说明失败：" + ex.Message); }
        }

        private static ApiResponse OpenDataDir(long id)
        {
            try
            {
                Directory.CreateDirectory(AppPaths.DataDir);
                Process.Start(new ProcessStartInfo("explorer.exe", "\"" + AppPaths.DataDir + "\"") { UseShellExecute = true });
                return Ok(id, "已打开数据与操作记录目录", null);
            }
            catch (Exception ex) { return Fail(id, "打开目录失败：" + ex.Message); }
        }

        private ApiResponse OpenLocation(ApiRequest req)
        {
            ScanResult scan = Scanner.Scan();
            StartupItem item = FindItem(scan, req.ItemId);
            if (item == null) return Fail(req.Id, "未找到该项，请刷新后重试。");
            try
            {
                string file, args = "";
                if (item.Kind == "service") { file = "services.msc"; }
                else if (item.Kind == "task") { file = "taskschd.msc"; }
                else if (item.Kind == "folder") { file = "explorer.exe"; args = "\"" + item.Location + "\""; }
                else { file = "regedit.exe"; }
                Process.Start(new ProcessStartInfo(file, args) { UseShellExecute = true });
                string what = item.Kind == "service" ? "服务" : item.Kind == "task" ? "任务计划程序" : item.Kind == "folder" ? "启动文件夹" : "注册表编辑器";
                return Ok(req.Id, "已打开 Windows " + what + "，可在其中查看或手动调整。", null);
            }
            catch (Exception ex) { return Fail(req.Id, "打开系统位置失败：" + ex.Message); }
        }

        // Child-process elevation fallback (normally the app already runs as administrator).
        private static bool TryElevate(string itemId, bool enabled, out string message, out string error)
        {
            message = ""; error = "";
            string resultFile = Path.Combine(Path.GetTempPath(), "QihangStartup_elev_" + Guid.NewGuid().ToString("N") + ".txt");
            try
            {
                string exePath = Process.GetCurrentProcess().MainModule.FileName;
                string args = "--apply \"" + itemId + "\" " + (enabled ? "1" : "0") + " --result \"" + resultFile + "\"";
                ProcessStartInfo psi = new ProcessStartInfo(exePath, args);
                psi.UseShellExecute = true;
                psi.Verb = "runas";
                psi.WindowStyle = ProcessWindowStyle.Hidden;
                using (Process p = Process.Start(psi))
                {
                    if (p == null) { error = "未能启动管理员授权进程。"; return false; }
                    p.WaitForExit(180000);
                }
                if (File.Exists(resultFile))
                {
                    string text = File.ReadAllText(resultFile, Encoding.UTF8).Trim();
                    try { File.Delete(resultFile); } catch { }
                    if (text.StartsWith("OK|")) { message = text.Substring(3); return true; }
                    error = text.StartsWith("ERR|") ? text.Substring(4) : "修改失败（未知错误）。";
                    return false;
                }
                error = "未获得管理员授权或操作未完成，修改已取消。";
                return false;
            }
            catch (System.ComponentModel.Win32Exception ex)
            {
                if (ex.NativeErrorCode == 1223) error = "你取消了管理员授权，未做任何修改。";
                else error = "需要管理员权限：" + ex.Message;
                return false;
            }
            catch (Exception ex)
            {
                error = "提权操作失败：" + ex.Message;
                return false;
            }
            finally
            {
                try { if (File.Exists(resultFile)) File.Delete(resultFile); } catch { }
            }
        }
    }
}
