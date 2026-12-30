using System;
using System.Collections.Generic;

namespace QihangStartup
{
    public class StartupItem
    {
        public string Id { get; set; }
        public string Kind { get; set; }
        public string Category { get; set; }
        public string Name { get; set; }
        public string Title { get; set; }
        public string TechnicalName { get; set; }
        public string Source { get; set; }
        public string SourceKey { get; set; }
        public bool Enabled { get; set; }
        public bool CanToggle { get; set; }
        public bool IsProtected { get; set; }
        public string ProtectedReason { get; set; }
        public string Risk { get; set; }
        public string RiskLabel { get; set; }
        public string Description { get; set; }
        public string Impact { get; set; }
        public string Advice { get; set; }
        public string Command { get; set; }
        public string Path { get; set; }
        public string Args { get; set; }
        public string Publisher { get; set; }
        public string Version { get; set; }
        public string TriggerInfo { get; set; }
        public string UserName { get; set; }
        public string Location { get; set; }
        public string StartMode { get; set; }
        public string RunState { get; set; }
        public string Icon { get; set; }
        public string Glyph { get; set; }
        public string Color { get; set; }
        public List<string> Tags { get; set; }
        public bool DisabledByApp { get; set; }
        public string ChangedAt { get; set; }
        public string InfoSource { get; set; }
        public string EffectiveNote { get; set; }

        public StartupItem()
        {
            Tags = new List<string>();
            Glyph = "gear";
            Color = "#5B7C74";
            Enabled = true;
            CanToggle = true;
        }
    }

    public class AuditEntry
    {
        public string Time { get; set; }
        public string Action { get; set; }
        public string Title { get; set; }
        public string Kind { get; set; }
        public string Source { get; set; }
        public string Detail { get; set; }
    }

    public class ScanResult
    {
        public string GeneratedAt { get; set; }
        public string MachineName { get; set; }
        public string UserName { get; set; }
        public bool IsAdmin { get; set; }
        public string OsVersion { get; set; }
        public double ScanSeconds { get; set; }
        public string AppVersion { get; set; }
        public List<StartupItem> Items { get; set; }
        public List<AuditEntry> Audit { get; set; }

        public ScanResult()
        {
            Items = new List<StartupItem>();
            Audit = new List<AuditEntry>();
        }
    }

    public class ApiRequest
    {
        public long Id { get; set; }
        public string Cmd { get; set; }
        public string ItemId { get; set; }
        public bool Enabled { get; set; }
        public string Action { get; set; }
        public string Edge { get; set; }
    }

    public class ServiceRecord
    {
        public int OriginalStart { get; set; }
        public bool OriginalDelayed { get; set; }
        public bool DisabledByApp { get; set; }
        public string ChangedAt { get; set; }
    }

    public class AppState
    {
        public Dictionary<string, ServiceRecord> Services { get; set; }
        public Dictionary<string, string> ChangedItems { get; set; }
        public AppState()
        {
            Services = new Dictionary<string, ServiceRecord>(StringComparer.OrdinalIgnoreCase);
            ChangedItems = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        }
    }
}
