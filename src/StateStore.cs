using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace QihangStartup
{
    public static class StateStore
    {
        private static readonly object Gate = new object();

        public static AppState Load()
        {
            lock (Gate)
            {
                try
                {
                    if (!File.Exists(AppPaths.StateFile)) return new AppState();
                    string json = File.ReadAllText(AppPaths.StateFile, Encoding.UTF8);
                    if (string.IsNullOrWhiteSpace(json)) return new AppState();
                    AppState state = JsonUtil.Deserialize<AppState>(json);
                    if (state == null) return new AppState();
                    if (state.Services == null) state.Services = new Dictionary<string, ServiceRecord>(StringComparer.OrdinalIgnoreCase);
                    else state.Services = new Dictionary<string, ServiceRecord>(state.Services, StringComparer.OrdinalIgnoreCase);
                    if (state.ChangedItems == null) state.ChangedItems = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                    else state.ChangedItems = new Dictionary<string, string>(state.ChangedItems, StringComparer.OrdinalIgnoreCase);
                    return state;
                }
                catch (Exception ex)
                {
                    Log.Error("StateStore.Load", ex);
                    return new AppState();
                }
            }
        }

        public static void Save(AppState state)
        {
            lock (Gate)
            {
                Directory.CreateDirectory(AppPaths.DataDir);
                string temp = AppPaths.StateFile + ".tmp";
                string json = JsonUtil.Serialize(state);
                File.WriteAllText(temp, json, new UTF8Encoding(false));
                if (File.Exists(AppPaths.StateFile)) File.Delete(AppPaths.StateFile);
                File.Move(temp, AppPaths.StateFile);
            }
        }

        public static List<AuditEntry> LoadAudit()
        {
            lock (Gate)
            {
                try
                {
                    if (!File.Exists(AppPaths.AuditFile)) return new List<AuditEntry>();
                    string json = File.ReadAllText(AppPaths.AuditFile, Encoding.UTF8);
                    if (string.IsNullOrWhiteSpace(json)) return new List<AuditEntry>();
                    List<AuditEntry> list = JsonUtil.Deserialize<List<AuditEntry>>(json);
                    if (list == null) return new List<AuditEntry>();
                    list.Reverse(); // newest first
                    return list;
                }
                catch (Exception ex)
                {
                    Log.Error("StateStore.LoadAudit", ex);
                    return new List<AuditEntry>();
                }
            }
        }

        public static void AppendAudit(AuditEntry entry)
        {
            lock (Gate)
            {
                try
                {
                    List<AuditEntry> list = new List<AuditEntry>();
                    if (File.Exists(AppPaths.AuditFile))
                    {
                        try
                        {
                            string json = File.ReadAllText(AppPaths.AuditFile, Encoding.UTF8);
                            if (!string.IsNullOrWhiteSpace(json))
                            {
                                List<AuditEntry> loaded = JsonUtil.Deserialize<List<AuditEntry>>(json);
                                if (loaded != null) list = loaded;
                            }
                        }
                        catch { list = new List<AuditEntry>(); }
                    }
                    list.Add(entry);
                    if (list.Count > 120) list.RemoveRange(0, list.Count - 120);
                    Directory.CreateDirectory(AppPaths.DataDir);
                    string temp = AppPaths.AuditFile + ".tmp";
                    File.WriteAllText(temp, JsonUtil.Serialize(list), new UTF8Encoding(false));
                    if (File.Exists(AppPaths.AuditFile)) File.Delete(AppPaths.AuditFile);
                    File.Move(temp, AppPaths.AuditFile);
                }
                catch (Exception ex)
                {
                    Log.Error("StateStore.AppendAudit", ex);
                }
            }
        }
    }
}
