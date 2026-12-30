using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Management;
using System.Text;
using System.Threading;
using Microsoft.Win32;
using System.Runtime.InteropServices;

namespace QihangStartup
{
    public static class Scanner
    {
        private static readonly string WindowsDir = (Environment.GetFolderPath(Environment.SpecialFolder.Windows) ?? @"C:\Windows").TrimEnd('\\') + "\\";

        private static readonly HashSet<string> CriticalServices = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "rpcss", "dcomlaunch", "rpceptmapper", "bfe", "mpssvc", "dhcp", "dnscache", "eventlog", "schedule", "winmgmt",
            "themes", "audiosrv", "audioendpointbuilder", "spooler", "lanmanserver", "lanmanworkstation", "usermanager",
            "profsvc", "gpsvc", "samss", "cryptsvc", "trustedinstaller", "power", "brokerinfrastructure",
            "systemeventsbroker", "sens", "nsi", "nlasvc", "wcmsvc", "eventsystem", "dps", "mdcoreSvc", "wscsvc",
            "windefend", "securityhealthservice", "appinfo", "applockerfltr", "pcasvc", "plugplay", "wuauserv", "bits",
            "coremessaging", "stateRepository", "tokenbroker", "seclogon", "lsm", "keyiso", "samss", "gpsvc", "wpnservice",
            "wuauserv", "wudfsvc", "usbhub", "usbhub3", "storport", "stornvme", "storahci", "disk", "volmgr", "volsnap",
            "partmgr", "mountmgr", "fvevol", "iorate", "fltmgr", "fileinfo", "filecrypt", "usbstor", "hidusb", "kbdhid",
            "mouhid", "monitor", "afd", "netbt", "tdx", "netio", "nsi", "ndis", "ndisuio", "mssecflt", "wdf01000"
        };

        private class RegRunSpec
        {
            public RegistryHive Hive;
            public string SubKey;
            public string ApprovalGroup;
            public string Source;
            public string SourceKey;
            public string ScopeLabel;
        }

        private static string QuoteIfNeeded(string value)
        {
            string v = (value ?? "").Trim();
            if (v.Length == 0) return "";
            if (v.StartsWith("\"") && v.EndsWith("\"")) return v;
            if (v.IndexOf(' ') >= 0) return "\"" + v + "\"";
            return v;
        }

        private static string BuildCommandLine(string exe, string args)
        {
            string e = QuoteIfNeeded(exe);
            if (string.IsNullOrEmpty(e)) return (args ?? "").Trim();
            if (string.IsNullOrEmpty(args)) return e;
            return e + " " + args.Trim();
        }

        private static bool IsUnderWindows(string exePath)
        {
            string exe = (exePath ?? "").Trim().Trim('"');
            if (exe.Length == 0) return false;
            return exe.StartsWith(WindowsDir, StringComparison.OrdinalIgnoreCase);
        }

        private static string NormExe(string exePath)
        {
            string exe = (exePath ?? "").Trim();
            if (exe.StartsWith("\"") && exe.EndsWith("\"") && exe.Length > 1) exe = exe.Substring(1, exe.Length - 2).Trim();
            return TextUtil.ExpandEnv(exe);
        }

        private static void ApplyCatalog(StartupItem item, CatalogEntry e, string infoOverride)
        {
            item.Title = e.Title;
            item.Description = e.Description;
            item.Impact = e.Impact;
            item.Advice = e.Advice;
            item.Risk = e.Risk;
            item.RiskLabel = Catalog.RiskLabel(e.Risk);
            item.Glyph = string.IsNullOrEmpty(e.Glyph) ? "gear" : e.Glyph;
            item.Color = string.IsNullOrEmpty(e.Color) ? "#5B7C74" : e.Color;
            item.Tags = new List<string>(e.Tags ?? new string[0]);
            item.InfoSource = string.IsNullOrEmpty(infoOverride) ? (e.InfoSource ?? "内置知识库") : infoOverride;
        }

        private static void TrySetIcon(StartupItem item, string exe)
        {
            if (string.IsNullOrEmpty(exe)) return;
            try
            {
                string data = IconLoader.GetIconDataUrl(exe);
                if (!string.IsNullOrEmpty(data)) item.Icon = data;
            }
            catch { }
        }

        public static ScanResult Scan()
        {
            Stopwatch sw = Stopwatch.StartNew();
            AppState state = StateStore.Load();
            ScanResult result = new ScanResult();
            result.GeneratedAt = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
            result.MachineName = Environment.MachineName;
            result.UserName = Environment.UserName;
            result.AppVersion = "1.0.0";
            result.IsAdmin = IsAdministrator();
            result.OsVersion = ReadOsVersion();
            result.Items = new List<StartupItem>();

            try { result.Items.AddRange(ScanRunKeys(state)); }
            catch (Exception ex) { Log.Error("ScanRunKeys", ex); }
            try { result.Items.AddRange(ScanStartupFolders(state)); }
            catch (Exception ex) { Log.Error("ScanStartupFolders", ex); }
            try { result.Items.AddRange(ScanTasks(state)); }
            catch (Exception ex) { Log.Error("ScanTasks", ex); }
            try { result.Items.AddRange(ScanServices(state)); }
            catch (Exception ex) { Log.Error("ScanServices", ex); }

            result.Audit = StateStore.LoadAudit();
            sw.Stop();
            result.ScanSeconds = Math.Round(sw.Elapsed.TotalSeconds, 2);
            return result;
        }

        private static bool IsAdministrator()
        {
            try
            {
                System.Security.Principal.WindowsIdentity id = System.Security.Principal.WindowsIdentity.GetCurrent();
                System.Security.Principal.WindowsPrincipal p = new System.Security.Principal.WindowsPrincipal(id);
                return p.IsInRole(System.Security.Principal.WindowsBuiltInRole.Administrator);
            }
            catch { return false; }
        }

        private static string ReadOsVersion()
        {
            try
            {
                using (RegistryKey k = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion"))
                {
                    if (k != null)
                    {
                        string name = Convert.ToString(k.GetValue("ProductName", "Windows"));
                        string ver = Convert.ToString(k.GetValue("DisplayVersion", ""));
                        string build = Convert.ToString(k.GetValue("CurrentBuild", ""));
                        string s = name;
                        if (!string.IsNullOrEmpty(ver)) s += " " + ver;
                        if (!string.IsNullOrEmpty(build)) s += "（内部版本 " + build + "）";
                        return s;
                    }
                }
            }
            catch { }
            return Environment.OSVersion.VersionString;
        }

        // ---------------- Registry Run keys ----------------

        private static List<StartupItem> ScanRunKeys(AppState state)
        {
            List<StartupItem> items = new List<StartupItem>();
            List<RegRunSpec> specs = new List<RegRunSpec>();
            specs.Add(new RegRunSpec { Hive = RegistryHive.CurrentUser, SubKey = @"Software\Microsoft\Windows\CurrentVersion\Run", ApprovalGroup = "Run", Source = "当前用户登录启动项", SourceKey = "run-hkcu", ScopeLabel = "当前用户（" + Environment.UserName + "）" });
            specs.Add(new RegRunSpec { Hive = RegistryHive.CurrentUser, SubKey = @"Software\WOW6432Node\Microsoft\Windows\CurrentVersion\Run", ApprovalGroup = "Run32", Source = "当前用户登录启动项（32 位）", SourceKey = "run-hkcu32", ScopeLabel = "当前用户（" + Environment.UserName + "）" });
            specs.Add(new RegRunSpec { Hive = RegistryHive.LocalMachine, SubKey = @"Software\Microsoft\Windows\CurrentVersion\Run", ApprovalGroup = "Run", Source = "所有用户登录启动项", SourceKey = "run-hklm", ScopeLabel = "所有用户" });
            specs.Add(new RegRunSpec { Hive = RegistryHive.LocalMachine, SubKey = @"Software\WOW6432Node\Microsoft\Windows\CurrentVersion\Run", ApprovalGroup = "Run32", Source = "所有用户登录启动项（32 位）", SourceKey = "run-hklm32", ScopeLabel = "所有用户" });

            foreach (RegRunSpec spec in specs)
            {
                try
                {
                    using (RegistryKey baseKey = RegistryKey.OpenBaseKey(spec.Hive, RegistryView.Registry64))
                    using (RegistryKey key = baseKey.OpenSubKey(spec.SubKey, false))
                    {
                        if (key == null) continue;
                        string[] names = key.GetValueNames();
                        foreach (string name in names)
                        {
                            if (string.IsNullOrEmpty(name)) continue;
                            object raw = key.GetValue(name, null, RegistryValueOptions.DoNotExpandEnvironmentNames);
                            if (raw == null) continue;
                            if (!(raw is string)) continue;
                            string cmd = TextUtil.ExpandEnv(((string)raw).Trim());
                            if (cmd.Length == 0) continue;

                            CatalogEntry cat = Catalog.ForRun(name, cmd);
                            string exe, args;
                            TextUtil.SplitCommand(cmd, out exe, out args);
                            string id = TextUtil.MakeId("run", spec.SourceKey + "|" + name);
                            bool enabled = true;
                            string approvedRaw = "";
                            try
                            {
                                byte[] bytes = RegistryUtil.ReadApproval(spec.Hive, spec.ApprovalGroup, name);
                                enabled = RegistryUtil.IsApprovalEnabled(bytes);
                                approvedRaw = bytes == null ? "" : BitConverter.ToString(bytes);
                            }
                            catch (Exception ex) { Log.Error("ReadApproval(" + name + ")", ex); }

                            StartupItem item = new StartupItem();
                            item.Id = id;
                            item.Kind = "run";
                            item.Category = "logon";
                            item.Name = name;
                            item.TechnicalName = name;
                            item.Source = spec.Source;
                            item.SourceKey = spec.SourceKey;
                            item.Enabled = enabled;
                            item.CanToggle = true;
                            item.IsProtected = false;
                            item.TriggerInfo = "用户登录时";
                            item.UserName = spec.ScopeLabel;
                            item.Location = (spec.Hive == RegistryHive.CurrentUser ? "HKCU\\" : "HKLM\\") + spec.SubKey;
                            item.StartMode = "";
                            item.RunState = "";
                            item.Path = exe;
                            item.Args = args;
                            item.Command = cmd;
                            item.EffectiveNote = "下次登录生效";
                            item.Publisher = TextUtil.FilePublisher(exe);
                            item.Version = TextUtil.FileVersion(exe);
                            if (cat != null) ApplyCatalog(item, cat, null);
                            else
                            {
                                string exeName = "";
                                try { exeName = Path.GetFileName(exe); } catch { }
                                ApplyCatalog(item, Catalog.FallbackRun(name, exeName), null);
                            }
                            TrySetIcon(item, exe);
                            string changedAt = "";
                            item.DisabledByApp = !enabled && state.ChangedItems.TryGetValue(id, out changedAt);
                            item.ChangedAt = item.DisabledByApp ? changedAt : "";
                            items.Add(item);
                        }
                    }
                }
                catch (Exception ex) { Log.Error("ScanRunKeys(" + spec.SubKey + ")", ex); }
            }
            return items;
        }

        // ---------------- Startup folders ----------------

        private static string SafeFolder(Environment.SpecialFolder sf)
        {
            try
            {
                string p = Environment.GetFolderPath(sf);
                if (!string.IsNullOrEmpty(p) && Directory.Exists(p)) return p;
            }
            catch { }
            return "";
        }

        private static string ReadScriptComment(string fullPath, string ext)
        {
            try
            {
                string[] lines = File.ReadAllLines(fullPath, Encoding.Default);
                int limit = Math.Min(lines.Length, 25);
                for (int i = 0; i < limit; i++)
                {
                    string line = (lines[i] ?? "").Trim();
                    if (line.Length == 0) continue;
                    string c = null;
                    if (ext == ".vbs" || ext == ".vbe" || ext == ".js")
                    {
                        if (line.StartsWith("'")) c = line.TrimStart('\'').Trim();
                        else if (line.StartsWith("//")) c = line.TrimStart('/').Trim();
                    }
                    else if (ext == ".bat" || ext == ".cmd")
                    {
                        if (line.StartsWith("::")) c = line.TrimStart(':').Trim();
                        else if (line.StartsWith("REM ", StringComparison.OrdinalIgnoreCase) || line.StartsWith("rem ", StringComparison.OrdinalIgnoreCase))
                            c = line.Substring(4).Trim();
                    }
                    else if (ext == ".ps1")
                    {
                        if (line.StartsWith("#")) c = line.TrimStart('#').Trim();
                    }
                    if (c != null && c.Length > 0)
                    {
                        if (c.StartsWith("Requires", StringComparison.OrdinalIgnoreCase)) continue;
                        if (c.Length > 260) c = c.Substring(0, 260) + "…";
                        return c;
                    }
                }
            }
            catch { }
            return "";
        }

        private static List<StartupItem> ScanStartupFolders(AppState state)
        {
            List<StartupItem> items = new List<StartupItem>();
            ScanOneFolder(Environment.SpecialFolder.Startup, "folder-user", "当前用户启动文件夹", "用户启动文件夹", "folder-user", RegistryHive.CurrentUser, "当前用户（" + Environment.UserName + "）", state, items);
            ScanOneFolder(Environment.SpecialFolder.CommonStartup, "folder-common", "公共启动文件夹", "公共启动文件夹", "folder-common", RegistryHive.LocalMachine, "所有用户", state, items);
            return items;
        }

        private static void ScanOneFolder(Environment.SpecialFolder sf, string idFolderKey, string source, string shortSource, string approvalGroup, RegistryHive approvalHive, string scopeLabel, AppState state, List<StartupItem> items)
        {
            string folder = SafeFolder(sf);
            if (folder.Length == 0) return;

            string[] files;
            try { files = Directory.GetFiles(folder); }
            catch (Exception ex) { Log.Error("ScanStartupFolders(" + folder + ")", ex); return; }
            Array.Sort(files, StringComparer.OrdinalIgnoreCase);

            string shellProgId = "WScript.Shell";
            object shellObj = null;
            try
            {
                Type shellType = Type.GetTypeFromProgID(shellProgId);
                if (shellType != null) shellObj = Activator.CreateInstance(shellType);
            }
            catch { shellObj = null; }

            try
            {
                foreach (string fullPath in files)
                {
                    string fileName = Path.GetFileName(fullPath);
                    if (string.IsNullOrEmpty(fileName)) continue;
                    if (fileName.Equals("desktop.ini", StringComparison.OrdinalIgnoreCase)) continue;
                    try
                    {
                        FileAttributes attr = File.GetAttributes(fullPath);
                        if ((attr & FileAttributes.Hidden) != 0 && (attr & FileAttributes.System) != 0) continue;
                    }
                    catch { }
                    string ext = (Path.GetExtension(fileName) ?? "").ToLowerInvariant();
                    string targetPath = fullPath;
                    string args = "";
                    string shortcutDesc = "";
                    string command = "";
                    string locationDetail = "";

                    if (ext == ".lnk")
                    {
                        try
                        {
                            if (shellObj != null)
                            {
                                dynamic shell = shellObj;
                                dynamic sc = shell.CreateShortcut(fullPath);
                                try
                                {
                                    string t = Convert.ToString(sc.TargetPath);
                                    string a = Convert.ToString(sc.Arguments);
                                    string d = Convert.ToString(sc.Description);
                                    if (!string.IsNullOrEmpty(t)) { targetPath = TextUtil.ExpandEnv(t); args = a ?? ""; command = BuildCommandLine(targetPath, args); }
                                    shortcutDesc = d ?? "";
                                    if (!string.IsNullOrEmpty(shortcutDesc)) shortcutDesc = TextUtil.ExpandEnv(shortcutDesc);
                                }
                                finally { try { Marshal.FinalReleaseComObject(sc); } catch { } }
                            }
                        }
                        catch (Exception ex) { Log.Error("ReadShortcut(" + fullPath + ")", ex); }
                        if (string.IsNullOrEmpty(command)) { command = "\"" + fullPath + "\""; targetPath = fullPath; }
                    }
                    else if (ext == ".url")
                    {
                        command = "\"" + fullPath + "\"";
                        targetPath = fullPath;
                        shortcutDesc = "互联网快捷方式，登录后会自动打开对应网页。";
                    }
                    else
                    {
                        string comment = ReadScriptComment(fullPath, ext);
                        if (!string.IsNullOrEmpty(comment)) shortcutDesc = comment;
                        if (ext == ".vbs" || ext == ".vbe" || ext == ".js")
                            command = "wscript.exe \"" + fullPath + "\"";
                        else
                            command = "\"" + fullPath + "\"";
                        targetPath = fullPath;
                        locationDetail = ext == ".vbs" || ext == ".bat" || ext == ".cmd" || ext == ".ps1" || ext == ".js"
                            ? "脚本文件" : "快捷方式文件";
                    }

                    string id = TextUtil.MakeId("folder", idFolderKey + "|" + fileName);
                    bool enabled = true;
                    try
                    {
                        byte[] bytes = RegistryUtil.ReadApproval(approvalHive, approvalGroup, fileName);
                        enabled = RegistryUtil.IsApprovalEnabled(bytes);
                    }
                    catch (Exception ex) { Log.Error("ReadApproval(folder:" + fileName + ")", ex); }

                    CatalogEntry cat = Catalog.ForFolder(fileName, targetPath, shortcutDesc);
                    StartupItem item = new StartupItem();
                    item.Id = id;
                    item.Kind = "folder";
                    item.Category = "logon";
                    item.Name = fileName;
                    item.TechnicalName = fileName;
                    item.Source = source;
                    item.SourceKey = idFolderKey;
                    item.Enabled = enabled;
                    item.CanToggle = true;
                    item.IsProtected = false;
                    item.TriggerInfo = "用户登录时";
                    item.UserName = scopeLabel;
                    item.Location = folder;
                    item.Path = targetPath;
                    item.Args = args;
                    item.Command = command;
                    item.EffectiveNote = "下次登录生效";
                    item.Publisher = TextUtil.FilePublisher(targetPath);
                    item.Version = TextUtil.FileVersion(targetPath);
                    string info = null;
                    if (cat != null)
                    {
                        info = null;
                        ApplyCatalog(item, cat, info);
                        if (!string.IsNullOrEmpty(shortcutDesc) && (ext == ".vbs" || ext == ".bat" || ext == ".cmd" || ext == ".ps1" || ext == ".js"))
                            item.InfoSource = "内置知识库 + 脚本注释";
                    }
                    else
                    {
                        ApplyCatalog(item, Catalog.FallbackFolder(fileName, targetPath, shortcutDesc), null);
                    }
                    TrySetIcon(item, targetPath);
                    string changedAt = "";
                    item.DisabledByApp = !enabled && state.ChangedItems.TryGetValue(id, out changedAt);
                    item.ChangedAt = item.DisabledByApp ? changedAt : "";
                    items.Add(item);
                }
            }
            finally
            {
                if (shellObj != null) { try { Marshal.FinalReleaseComObject(shellObj); } catch { } }
            }
        }

        // ---------------- Scheduled tasks ----------------

        private static string FormatDelay(string delay)
        {
            string d = (delay ?? "").Trim().ToUpperInvariant();
            if (d.Length == 0) return "";
            if (d == "PT0S" || d == "PT0M" || d == "PT0H") return "";
            try
            {
                System.Xml.XmlConvert.ToTimeSpan(d);
                TimeSpan ts = System.Xml.XmlConvert.ToTimeSpan(d);
                List<string> parts = new List<string>();
                if (ts.Hours > 0) parts.Add(ts.Hours + " 小时");
                if (ts.Minutes > 0) parts.Add(ts.Minutes + " 分钟");
                if (ts.Seconds > 0) parts.Add(ts.Seconds + " 秒");
                if (parts.Count == 0) return "";
                return string.Join(" ", parts.ToArray());
            }
            catch { return d; }
        }

        private static string TaskStateText(int state)
        {
            if (state == 1) return "已禁用";
            if (state == 2) return "排队中";
            if (state == 3) return "就绪";
            if (state == 4) return "运行中";
            return "";
        }

        private static string FriendlyTaskLocation(string folder)
        {
            string f = (folder ?? "\\").Trim();
            if (f == "\\" || f.Length == 0) return "任务计划程序（根目录）";
            return "任务计划程序 › " + f.Trim('\\').Replace("\\", " › ");
        }

        private static List<StartupItem> ScanTasks(AppState state)
        {
            List<StartupItem> items = new List<StartupItem>();
            object svc = null;
            try
            {
                Type type = Type.GetTypeFromProgID("Schedule.Service");
                if (type == null) { Log.Error("ScanTasks", new Exception("Schedule.Service COM type not found")); return items; }
                svc = Activator.CreateInstance(type);
                dynamic dsvc = svc;
                dsvc.Connect();
                dynamic root = dsvc.GetFolder("\\");
                dynamic tasks = root.GetTasks(1);
                int count = 0;
                try { count = Convert.ToInt32(tasks.Count); } catch { count = 0; }

                for (int i = 1; i <= count; i++)
                {
                    try
                    {
                        dynamic task = tasks.Item(i);
                        string taskPath = "";
                        bool taskEnabled = false;
                        int taskState = 0;
                        try
                        {
                            taskPath = Convert.ToString(task.Path);
                            taskEnabled = Convert.ToBoolean(task.Enabled);
                            taskState = Convert.ToInt32(task.State);
                        }
                        catch { continue; }
                        if (string.IsNullOrEmpty(taskPath)) continue;

                        dynamic def = null;
                        try { def = task.Definition; } catch { def = null; }
                        if (def == null) continue;

                        string existingDesc = "";
                        try { existingDesc = Convert.ToString(def.RegistrationInfo.Description) ?? ""; } catch { }
                        string principalUser = "";
                        try { principalUser = Convert.ToString(def.Principal.UserId) ?? ""; } catch { }
                        string runLevel = "";
                        try
                        {
                            int rl = Convert.ToInt32(def.Principal.RunLevel);
                            if (rl == 1) runLevel = "最高权限";
                        }
                        catch { }

                        List<string> triggerParts = new List<string>();
                        bool anyTriggerEnabled = false;
                        bool hasLogonBoot = false;
                        try
                        {
                            dynamic triggers = def.Triggers;
                            int tc = Convert.ToInt32(triggers.Count);
                            for (int j = 1; j <= tc; j++)
                            {
                                int triggerType = 0;
                                bool ten = true;
                                try
                                {
                                    dynamic tr = triggers.Item(j);
                                    triggerType = Convert.ToInt32(tr.Type);
                                    if (triggerType != 8 && triggerType != 9) continue;
                                    try { ten = Convert.ToBoolean(tr.Enabled); } catch { ten = true; }
                                    hasLogonBoot = true;
                                    if (ten) anyTriggerEnabled = true;
                                    string label = triggerType == 8 ? "开机启动" : "用户登录时";
                                    if (triggerType == 9)
                                    {
                                        string uid = "";
                                        try { uid = Convert.ToString(tr.UserId) ?? ""; } catch { }
                                        if (!string.IsNullOrEmpty(uid))
                                        {
                                            int bs = uid.LastIndexOf('\\');
                                            string shortU = bs >= 0 ? uid.Substring(bs + 1) : uid;
                                            if (!string.IsNullOrEmpty(shortU)) label += "（" + shortU + "）";
                                        }
                                    }
                                    string delay = "";
                                    try { delay = Convert.ToString(tr.Delay) ?? ""; } catch { }
                                    string delayText = FormatDelay(delay);
                                    if (delayText.Length > 0) label += "，延迟 " + delayText;
                                    if (!ten) label += "（触发条件已停用）";
                                    triggerParts.Add(label);
                                }
                                catch { }
                            }
                        }
                        catch (Exception ex) { Log.Error("ReadTriggers(" + taskPath + ")", ex); }
                        if (!hasLogonBoot) continue;

                        string primaryExe = "";
                        string primaryArgs = "";
                        List<string> actionParts = new List<string>();
                        try
                        {
                            dynamic actions = def.Actions;
                            int ac = Convert.ToInt32(actions.Count);
                            for (int j = 1; j <= ac; j++)
                            {
                                try
                                {
                                    dynamic a = actions.Item(j);
                                    int at = Convert.ToInt32(a.Type);
                                    if (at == 0)
                                    {
                                        string ap = Convert.ToString(a.Path) ?? "";
                                        string aa = Convert.ToString(a.Arguments) ?? "";
                                        ap = TextUtil.ExpandEnv(ap.Trim());
                                        string cmd = BuildCommandLine(ap, aa);
                                        actionParts.Add(cmd);
                                        if (primaryExe.Length == 0) { primaryExe = ap; primaryArgs = aa; }
                                    }
                                    else if (at == 2)
                                    {
                                        string cls = "";
                                        try { cls = Convert.ToString(a.ClassId) ?? ""; } catch { }
                                        actionParts.Add("COM 处理程序" + (cls.Length > 0 ? " " + cls : ""));
                                    }
                                    else if (at == 5)
                                    {
                                        string h = "";
                                        try { h = Convert.ToString(a.Path) ?? ""; } catch { }
                                        actionParts.Add("显示消息" + (h.Length > 0 ? "：" + h : ""));
                                    }
                                }
                                catch { }
                            }
                        }
                        catch (Exception ex) { Log.Error("ReadActions(" + taskPath + ")", ex); }
                        if (actionParts.Count == 0) actionParts.Add("（未读取到动作）");
                        string command = string.Join("；", actionParts.ToArray());

                        string lastSegment = TaskUtil.NameOf(taskPath);
                        string taskFolder = TaskUtil.FolderPathOf(taskPath);
                        TaskInfo known = Catalog.ForTask(taskPath, lastSegment, existingDesc);
                        string id = TextUtil.MakeId("task", taskPath);

                        bool isProtected = taskPath.StartsWith("\\Microsoft\\", StringComparison.OrdinalIgnoreCase)
                            || IsUnderWindows(primaryExe)
                            || primaryExe.Length == 0;

                        StartupItem item = new StartupItem();
                        item.Id = id;
                        item.Kind = "task";
                        item.Category = "task";
                        item.Name = lastSegment;
                        item.TechnicalName = taskPath;
                        item.Source = "计划任务";
                        item.SourceKey = "task";
                        item.IsProtected = isProtected;
                        item.Location = FriendlyTaskLocation(taskFolder);
                        item.TriggerInfo = triggerParts.Count > 0 ? string.Join("；", triggerParts.ToArray()) : "登录或开机时";
                        item.UserName = !string.IsNullOrEmpty(principalUser) ? principalUser : "—";
                        item.RunState = TaskStateText(taskState);
                        item.EffectiveNote = "下次触发时生效";
                        item.Path = primaryExe;
                        item.Args = primaryArgs;
                        item.Command = command;
                        item.Publisher = TextUtil.FilePublisher(primaryExe);
                        item.Version = TextUtil.FileVersion(primaryExe);
                        item.Enabled = taskEnabled && anyTriggerEnabled;

                        if (isProtected)
                        {
                            if (known != null)
                            {
                                item.Title = known.Title;
                                item.Description = known.Description;
                                item.Impact = known.Impact;
                                item.Advice = known.Advice;
                                item.Glyph = string.IsNullOrEmpty(known.Glyph) ? "shield" : known.Glyph;
                                item.Color = "#64748B";
                                item.Tags = new List<string> { "系统任务" };
                                item.InfoSource = "内置知识库 + 系统任务信息";
                            }
                            else
                            {
                                item.Title = lastSegment;
                                string d = Catalog.CleanDescription(existingDesc);
                                item.Description = string.IsNullOrEmpty(d)
                                    ? "Windows 系统自带或系统组件注册的计划任务，在用户登录或开机时由任务计划程序自动执行。"
                                    : d;
                                item.Impact = "这是系统维护或组件任务，停用后对应的系统功能或自动维护可能无法按计划执行。";
                                item.Advice = "属于 Windows 系统组件，建议保持在 Windows 任务计划程序中管理。";
                                item.Glyph = "shield";
                                item.Color = "#64748B";
                                item.InfoSource = "系统任务信息";
                                item.Tags = new List<string> { "系统任务", "系统组件" };
                            }
                            item.Risk = "protected";
                            item.RiskLabel = "系统保护";
                            item.CanToggle = false;
                            item.ProtectedReason = "Windows 系统任务，为保持系统稳定仅展示，不提供开关。如需调整，请使用 Windows 自带的“任务计划程序”。";
                        }
                        else
                        {
                            if (known != null)
                            {
                                item.Title = known.Title;
                                item.Description = known.Description;
                                item.Impact = known.Impact;
                                item.Advice = known.Advice;
                                item.Risk = string.IsNullOrEmpty(known.Risk) ? "medium" : known.Risk;
                                item.Glyph = string.IsNullOrEmpty(known.Glyph) ? "task" : known.Glyph;
                                item.Color = string.IsNullOrEmpty(known.Color) ? "#8B5CF6" : known.Color;
                                item.Tags = new List<string> { "计划任务" };
                                item.InfoSource = "内置知识库 + 系统任务信息";
                            }
                            else
                            {
                                item.Title = lastSegment;
                                string d = Catalog.CleanDescription(existingDesc);
                                item.Description = string.IsNullOrEmpty(d)
                                    ? "用户或软件创建的计划任务，在用户登录或开机时自动运行。"
                                    : d;
                                item.Impact = "关闭后该任务在下次触发时不会运行，依赖它的功能或提醒可能失效。";
                                item.Advice = "请先根据名称、命令和位置确认它的用途；不确定时建议保持开启。";
                                item.Risk = "medium";
                                item.Glyph = "task";
                                item.Color = "#8B5CF6";
                                item.InfoSource = "系统任务信息 + 通用说明";
                                item.Tags = new List<string> { "计划任务" };
                            }
                            item.RiskLabel = Catalog.RiskLabel(item.Risk);
                            item.CanToggle = anyTriggerEnabled;
                            if (!anyTriggerEnabled)
                                item.ProtectedReason = "该任务的触发条件已被停用，需在 Windows 任务计划程序中启用触发条件后才能切换。";
                            string changedAt = "";
                            item.DisabledByApp = !taskEnabled && state.ChangedItems.TryGetValue(id, out changedAt);
                            item.ChangedAt = item.DisabledByApp ? changedAt : "";
                            TrySetIcon(item, primaryExe);
                        }
                        items.Add(item);
                    }
                    catch (Exception ex)
                    {
                        Log.Error("ScanTasks(item " + i + ")", ex);
                    }
                }
            }
            catch (Exception ex) { Log.Error("ScanTasks", ex); }
            finally
            {
                if (svc != null) { try { Marshal.FinalReleaseComObject(svc); } catch { } }
            }
            return items;
        }

        // ---------------- Auto-start services ----------------

        private static bool IsProtectedService(string name, string exePath, string publisher)
        {
            if (CriticalServices.Contains(name ?? "")) return true;
            string exe = NormExe(exePath);
            if (exe.Length == 0) return true;
            if (IsUnderWindows(exe)) return true;
            if (exe.IndexOf("\\DriverStore\\", StringComparison.OrdinalIgnoreCase) >= 0) return true;
            string pub = (publisher ?? "").ToLowerInvariant();
            if (pub.Contains("intel corporation") || pub.Contains("advanced micro devices") || pub.Contains("nvidia") || pub.Contains("realtek")) return true;
            return false;
        }

        private static string ServiceStateText(string state)
        {
            switch ((state ?? "").Trim())
            {
                case "Running": return "运行中";
                case "Stopped": return "已停止";
                case "Start Pending": return "正在启动";
                case "Stop Pending": return "正在停止";
                case "Continue Pending": return "正在继续";
                case "Pause Pending": return "正在暂停";
                case "Paused": return "已暂停";
                default: return state ?? "";
            }
        }

        private static bool ToBool(object v, bool fallback)
        {
            if (v == null) return fallback;
            try { return Convert.ToBoolean(v); } catch { return fallback; }
        }

        private static List<StartupItem> ScanServices(AppState state)
        {
            List<StartupItem> items = new List<StartupItem>();
            ManagementObjectSearcher searcher = null;
            try
            {
                searcher = new ManagementObjectSearcher("SELECT Name, DisplayName, Description, State, StartMode, DelayedAutoStart, StartName, ProcessId, PathName FROM Win32_Service");
                ManagementObjectCollection coll = searcher.Get();
                foreach (ManagementObject mo in coll)
                {
                    try
                    {
                        string name = Convert.ToString(mo["Name"]) ?? "";
                        if (name.Length == 0) continue;
                        string startMode = Convert.ToString(mo["StartMode"]) ?? "";
                        bool isAuto = string.Equals(startMode, "Auto", StringComparison.OrdinalIgnoreCase);
                        bool delayedFlag = ToBool(mo["DelayedAutoStart"], false);

                        ServiceRecord rec;
                        state.Services.TryGetValue(name, out rec);
                        bool managedDisabled = rec != null && rec.DisabledByApp && !isAuto;
                        if (!isAuto && !managedDisabled) continue;

                        string displayName = Catalog.CleanDescription(Convert.ToString(mo["DisplayName"]) ?? "");
                        if (string.IsNullOrEmpty(displayName)) displayName = name;
                        string wmiDesc = Convert.ToString(mo["Description"]) ?? "";
                        string stateText = ServiceStateText(Convert.ToString(mo["State"]) ?? "");
                        string startName = Convert.ToString(mo["StartName"]) ?? "";
                        string pathNameRaw = Convert.ToString(mo["PathName"]) ?? "";
                        string pathName = TextUtil.ExpandEnv(pathNameRaw.Trim());
                        string exe, args;
                        TextUtil.SplitCommand(pathName, out exe, out args);
                        exe = NormExe(exe);
                        string publisher = TextUtil.FilePublisher(exe);
                        string version = TextUtil.FileVersion(exe);

                        bool isProtected = IsProtectedService(name, exe, publisher);
                        string id = TextUtil.MakeId("service", name);

                        CatalogEntry cat = null;
                        try { cat = Catalog.ForService(name, displayName, exe); } catch { cat = null; }

                        StartupItem item = new StartupItem();
                        item.Id = id;
                        item.Kind = "service";
                        item.Category = "service";
                        item.Name = name;
                        item.TechnicalName = name;
                        item.Source = "自动服务";
                        item.SourceKey = "service";
                        item.UserName = string.IsNullOrEmpty(startName) ? "—" : startName;
                        item.Location = "服务（services.msc）";
                        item.TriggerInfo = "开机时由系统加载";
                        item.Path = exe;
                        item.Args = args;
                        item.Command = pathName;
                        item.Publisher = publisher;
                        item.Version = version;
                        item.RunState = stateText;
                        item.EffectiveNote = "下次开机生效（不会停止当前运行的服务）";
                        item.IsProtected = isProtected;
                        item.Enabled = isAuto;
                        item.DisabledByApp = managedDisabled;
                        item.ChangedAt = managedDisabled ? (rec != null ? rec.ChangedAt : "") : "";

                        if (isAuto)
                            item.StartMode = delayedFlag ? "自动（延迟启动）" : "自动";
                        else
                            item.StartMode = (startMode.Equals("Disabled", StringComparison.OrdinalIgnoreCase) ? "已禁用" : "手动启动") + "（自启已关闭）";

                        if (isProtected)
                        {
                            if (cat != null)
                            {
                                ApplyCatalog(item, cat, "内置知识库 + 系统服务信息");
                                item.Title = cat.Title;
                            }
                            else
                            {
                                item.Title = displayName;
                                string d = Catalog.CleanDescription(wmiDesc);
                                item.Description = string.IsNullOrEmpty(d) ? "Windows 系统自动加载的系统服务，为系统或硬件组件提供基础功能。" : d;
                                item.Impact = "这是系统或硬件组件依赖的服务，停用后相关系统功能、网络、安全或设备可能无法正常工作。";
                                item.Advice = "属于 Windows 系统或硬件组件，建议保持开启，不要关闭。";
                                item.Glyph = "shield";
                                item.Color = "#64748B";
                                item.InfoSource = "系统服务信息 + 通用说明";
                            }
                            item.Risk = "protected";
                            item.RiskLabel = "系统保护";
                            item.Glyph = "shield";
                            item.Color = "#64748B";
                            item.CanToggle = false;
                            item.ProtectedReason = "Windows 系统或硬件组件服务，为保持系统稳定仅展示，不提供开关。如需调整，请使用 Windows 自带的“服务（services.msc）”。";
                            item.Tags = new List<string> { "系统组件" };
                        }
                        else
                        {
                            if (cat != null)
                            {
                                ApplyCatalog(item, cat, "内置知识库 + 系统服务信息");
                            }
                            else
                            {
                                ApplyCatalog(item, Catalog.FallbackService(displayName, wmiDesc, exe), null);
                            }
                            item.CanToggle = true;
                            TrySetIcon(item, exe);
                        }
                        items.Add(item);
                    }
                    catch (Exception ex) { Log.Error("ScanServices(item)", ex); }
                    finally { try { mo.Dispose(); } catch { } }
                }
            }
            catch (Exception ex) { Log.Error("ScanServices", ex); }
            finally
            {
                if (searcher != null) { try { searcher.Dispose(); } catch { } }
            }
            return items;
        }
    }
}
