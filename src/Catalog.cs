using System;
using System.Collections.Generic;
using System.IO;

namespace QihangStartup
{
    public class CatalogEntry
    {
        public string Title { get; set; }
        public string Description { get; set; }
        public string Impact { get; set; }
        public string Advice { get; set; }
        public string Risk { get; set; }
        public string Glyph { get; set; }
        public string Color { get; set; }
        public string InfoSource { get; set; }
        public string[] Tags { get; set; }

        public CatalogEntry(string title, string description, string impact, string advice, string risk, string glyph, string color, params string[] tags)
        {
            Title = title;
            Description = description;
            Impact = impact;
            Advice = advice;
            Risk = risk;
            Glyph = glyph;
            Color = color;
            InfoSource = "内置知识库";
            Tags = tags ?? new string[0];
        }
    }

    public class TaskInfo
    {
        public string Title { get; set; }
        public string Description { get; set; }
        public string Impact { get; set; }
        public string Advice { get; set; }
        public string Glyph { get; set; }
        public string Color { get; set; }
        public string Risk { get; set; }
        public bool Known { get; set; }
    }

    public static class Catalog
    {
        public static string RiskLabel(string risk)
        {
            if (risk == "low") return "低风险";
            if (risk == "medium") return "需留意";
            if (risk == "high") return "高影响";
            if (risk == "protected") return "系统保护";
            return "需留意";
        }

        private static readonly Dictionary<string, CatalogEntry> RunCatalog = BuildRunCatalog();
        private static readonly Dictionary<string, CatalogEntry> FolderCatalog = BuildFolderCatalog();
        private static readonly Dictionary<string, CatalogEntry> ServiceCatalog = BuildServiceCatalog();
        private static readonly Dictionary<string, TaskInfo> TaskCatalog = BuildTaskCatalog();

        private static Dictionary<string, CatalogEntry> BuildRunCatalog()
        {
            Dictionary<string, CatalogEntry> d = new Dictionary<string, CatalogEntry>(StringComparer.OrdinalIgnoreCase);
            d["taskbar studio"] = new CatalogEntry("Taskbar Studio",
                "任务栏美化与布局工具，登录后自动在后台运行，让 Windows 任务栏保持你设置好的外观。",
                "关闭后任务栏会恢复为 Windows 默认样式，直到你再次手动打开 Taskbar Studio；不影响系统和其他程序。",
                "只影响任务栏外观。如果喜欢现在的任务栏样式，建议保持开启。", "low", "wand", "#7C5CFC", "任务栏美化");
            d["win10searchbox"] = new CatalogEntry("Win10 搜索盒子",
                "桌面快捷搜索工具 Win10SearchBox，登录后自动出现搜索入口，配合 Everything 快速查找文件。",
                "关闭后桌面搜索盒子不会自动出现，仍可从开始菜单或安装目录手动打开；Everything 服务不受影响。",
                "如果平时依赖桌面搜索，建议保持开启；想减少开机项时可以关闭。", "low", "search", "#0EA5E9", "桌面工具", "搜索");
            d["securityhealth"] = new CatalogEntry("Windows 安全中心托盘",
                "Windows Defender 安全中心的系统托盘图标，用来查看防护状态和安全通知。",
                "关闭后右下角不再显示安全中心图标，但 Defender 的实时防护和病毒库更新仍然照常工作。",
                "只是隐藏托盘图标，并不关闭防护；建议保持开启，便于及时发现安全提醒。", "medium", "shield", "#2563EB", "Windows 安全", "系统组件");
            d["cloudtray"] = new CatalogEntry("CloudTray 云桌面收纳",
                "云桌面收纳工具：常驻托盘、隐藏云电脑入口，用 Alt+Q 在本机和云桌面之间切换。",
                "关闭后云电脑可能重新出现在任务栏，Alt+Q 切换和云桌面的自动隐藏可能失效。",
                "这是云桌面使用体验的关键工具，除非你明确知道后果，否则建议保持开启。", "high", "cloud", "#0EA5E9", "云桌面", "关键工具");
            d["onedrive"] = new CatalogEntry("OneDrive",
                "微软 OneDrive 云盘同步客户端，登录后自动开始同步文件。",
                "关闭后 OneDrive 不会在登录时启动，文件停止自动同步；需要时可从开始菜单手动打开。",
                "如果不用 OneDrive 同步，可以关闭以节省开机资源。", "low", "cloud", "#0284C7", "网盘同步");
            d["wechat"] = new CatalogEntry("微信", "微信电脑版，登录 Windows 后自动启动。", "关闭后微信不会自动启动，需要时手动打开即可。", "按平时使用习惯选择。", "low", "chat", "#22C55E", "即时通讯");
            d["微信"] = d["wechat"];
            d["qq"] = new CatalogEntry("QQ", "腾讯 QQ 电脑版，登录 Windows 后自动启动。", "关闭后 QQ 不会自动启动，需要时手动打开即可。", "按平时使用习惯选择。", "low", "chat", "#0EA5E9", "即时通讯");
            d["steam"] = new CatalogEntry("Steam", "Steam 游戏平台客户端，登录后自动启动。", "关闭后 Steam 不会自动启动，游戏本身仍可手动启动。", "不常玩游戏时可以关闭，减少开机占用。", "low", "game", "#1B2838", "游戏平台");
            d["dingtalk"] = new CatalogEntry("钉钉", "钉钉电脑版，登录后自动启动。", "关闭后钉钉不会自动启动，消息提醒会延迟到手动打开。", "工作沟通依赖钉钉时建议保持开启。", "medium", "chat", "#1677FF", "办公沟通");
            d["wxwork"] = new CatalogEntry("企业微信", "企业微信电脑版，登录后自动启动。", "关闭后企业微信不会自动启动，消息提醒会延迟到手动打开。", "工作沟通依赖企业微信时建议保持开启。", "medium", "chat", "#2563EB", "办公沟通");
            d["feishu"] = new CatalogEntry("飞书", "飞书电脑版，登录后自动启动。", "关闭后飞书不会自动启动，消息提醒会延迟到手动打开。", "工作沟通依赖飞书时建议保持开启。", "medium", "chat", "#3370FF", "办公沟通");
            d["lark"] = d["feishu"];
            d["todesk"] = new CatalogEntry("ToDesk", "ToDesk 远程控制客户端，登录后自动启动。", "关闭后 ToDesk 不会自动启动，别人将无法通过 ToDesk 远程连接这台电脑。", "这台电脑需要被远程维护时，建议保持开启。", "high", "remote", "#3B82F6", "远程控制");
            d["sunloginclient"] = new CatalogEntry("向日葵远程控制", "向日葵远程控制客户端，登录后自动启动。", "关闭后向日葵不会自动启动，远控功能暂时不可用。", "需要远程协助时建议保持开启。", "high", "remote", "#F97316", "远程控制");
            d["clash"] = new CatalogEntry("Clash", "Clash 代理客户端，登录后自动启动。", "关闭后 Clash 不会自动运行，通过它代理的网络访问会失效。", "如果本机网络依赖代理，请保持开启。", "medium", "network", "#6366F1", "网络代理");
            d["baidunetdisk"] = new CatalogEntry("百度网盘", "百度网盘客户端，登录后自动启动。", "关闭后不会自动启动，需要时手动打开即可。", "不常用时可以关闭以节省资源。", "low", "cloud", "#2B7FFF", "网盘同步");
            d["com.tencent.wemeetapp"] = new CatalogEntry("腾讯会议", "腾讯会议客户端，登录后自动启动。", "关闭后不会自动启动，需要开会时手动打开即可。", "按平时使用习惯选择。", "low", "video", "#0EA5E9", "视频会议");
            d["everything"] = new CatalogEntry("Everything", "Everything 文件搜索窗口，登录后自动显示搜索栏。", "关闭后 Everything 搜索窗口不会自动出现，但仍可手动打开。", "按平时使用习惯选择。", "low", "search", "#F59E0B", "桌面工具", "搜索");
            d["taskbarx"] = new CatalogEntry("TaskbarX", "任务栏图标居中/透明效果工具。", "关闭后任务栏图标布局恢复默认，直到手动打开。", "只影响任务栏外观。", "low", "wand", "#64748B", "任务栏美化");
            d["7 taskbar tweaker"] = new CatalogEntry("7+ Taskbar Tweaker", "任务栏增强工具，提供额外的任务栏行为和点击设置。", "关闭后任务栏的增强设置不再生效，直到手动打开。", "只影响任务栏外观与操作。", "low", "wand", "#64748B", "任务栏美化");
            return d;
        }

        private static Dictionary<string, CatalogEntry> BuildFolderCatalog()
        {
            Dictionary<string, CatalogEntry> d = new Dictionary<string, CatalogEntry>(StringComparer.OrdinalIgnoreCase);
            d["launch_ort_kdocs_sync.vbs"] = new CatalogEntry("ORT 在测订单自动同步",
                "登录后隐藏运行守护脚本，把 ORT 压测中“在测订单”自动同步到金山文档，不需要时不会弹出窗口。",
                "关闭后新进入 ORT 的在测订单不会自动同步到金山文档，需要手动运行同步脚本；已经同步的数据不受影响。",
                "这是 ORT 压测业务的数据同步脚本，如非明确不需要，建议保持开启。", "high", "sync", "#F59E0B", "ORT 压测", "金山文档同步", "隐藏脚本");
            d["ww 网页版监控.lnk"] = new CatalogEntry("WW 网页版监控",
                "启动待包装监控的网页版服务（本机 8088 端口），供浏览器打开监控页面查看生产线待包装数据。",
                "关闭后下次登录将不会自动启动网页版监控服务，8088 端口的网页无法打开；桌面版监控和远程通道不受影响。",
                "如果日常使用网页版查看待包装数据，建议保持开启；需要时可在 ww 文件夹双击“启动网页版.bat”手动启动。", "medium", "monitor", "#10B981", "待包装监控", "网页服务");
            d["ww 远程通道守护.vbs"] = new CatalogEntry("WW 远程通道守护",
                "隐藏运行远程命令通道守护脚本；通道心跳中断时会自动重启远程代理，保证远程协助和自动化脚本可用。",
                "关闭后这台电脑将失去远程通道的自愈保护；如果当前正通过远程通道操作，重启后将无法再远程连接，需要有人在电脑前双击 ww\\_agent\\start_agent.bat 恢复。",
                "除非你就在电脑前且确定不再需要远程协助，否则强烈建议保持开启。", "high", "link", "#EF4444", "远程协助", "关键", "隐藏脚本");
            d["ww_agent_guard"] = d["ww 远程通道守护.vbs"];
            d["cloudtray.exe"] = new CatalogEntry("CloudTray 云桌面收纳",
                "云桌面收纳工具：常驻托盘、隐藏云电脑入口，用 Alt+Q 在本机和云桌面之间切换。",
                "关闭后云电脑可能重新出现在任务栏，Alt+Q 切换和云桌面的自动隐藏可能失效。",
                "这是云桌面使用体验的关键工具，除非明确知道后果，否则建议保持开启。", "high", "cloud", "#0EA5E9", "云桌面", "关键工具");
            d["taskbar studio.exe"] = new CatalogEntry("Taskbar Studio", "任务栏美化与布局工具，登录后最小化到后台运行。", "关闭后任务栏恢复默认样式，直到手动打开 Taskbar Studio。", "只影响任务栏外观。", "low", "wand", "#7C5CFC", "任务栏美化");
            return d;
        }

        private static Dictionary<string, CatalogEntry> BuildServiceCatalog()
        {
            Dictionary<string, CatalogEntry> d = new Dictionary<string, CatalogEntry>(StringComparer.OrdinalIgnoreCase);
            d["everything"] = new CatalogEntry("Everything 搜索服务",
                "Everything 的后台索引服务，让 NTFS 磁盘上的文件名搜索更快，也是桌面搜索盒子的常用搭档。",
                "关闭后重启电脑 Everything 服务不会自动运行，文件搜索会变慢或无法索引，需要手动启动 Everything。",
                "如果你经常用文件名搜索或 Win10SearchBox，建议保持开启。", "medium", "search", "#F59E0B", "桌面工具", "搜索", "开机常驻");
            d["mysql80"] = new CatalogEntry("MySQL 8.0 数据库",
                "本机的 MySQL 8.0 数据库服务，待包装监控等业务数据依赖它来存取数据。",
                "关闭后下次开机数据库不会自动启动，依赖它的业务系统（如待包装监控）将无法读写数据；正在运行的数据库不会被立刻停止。",
                "这是业务数据库服务，除非你清楚后果，否则请保持开启。", "high", "database", "#0EA5E9", "业务数据库", "开机常驻");
            d["todesk_service"] = new CatalogEntry("ToDesk 远程控制服务",
                "ToDesk 的后台服务，用于远程连接和维护这台电脑。",
                "关闭后重启电脑将无法用 ToDesk 远程连接本机；如果你正通过 ToDesk 操作，重启后将连接不上。",
                "远程运维的关键入口，建议保持开启，除非你只在电脑前本地使用。", "high", "remote", "#3B82F6", "远程控制", "开机常驻");
            d["zte usbip"] = new CatalogEntry("云桌面 USB 重定向",
                "移动云电脑客户端的 USB 重定向服务（ZTE USBIP），把本机的 U 盾、U 盘等 USB 设备映射到云桌面里使用。",
                "关闭后重启电脑，云桌面可能无法识别和使用本机 USB 设备；云桌面本身仍可连接。",
                "经常在云桌面里用 U 盾或 U 盘的话，建议保持开启。", "high", "usb", "#6366F1", "云桌面", "USB 重定向", "开机常驻");
            d["qoe agent"] = new CatalogEntry("云桌面体验服务（QoE Agent）",
                "移动云电脑客户端的网络质量与体验辅助服务，用来保障云桌面连接稳定和画面流畅。",
                "关闭后重启电脑，云桌面的连接质量或画面流畅度可能变差，具体表现取决于云桌面客户端。",
                "云桌面办公依赖的服务，建议保持开启。", "medium", "cloud", "#0EA5E9", "云桌面", "体验优化", "开机常驻");
            d["brave"] = new CatalogEntry("Brave 浏览器更新服务",
                "Brave 浏览器的后台自动更新服务，发现新版本时自动升级。",
                "关闭后 Brave 仍可正常上网，只是不再自动检查更新，需要时手动更新即可。",
                "不影响浏览器使用；如果不需要后台自动更新，可以关闭，风险较低。", "low", "browser", "#F97316", "浏览器更新", "开机常驻");
            d["edgeupdate"] = new CatalogEntry("Microsoft Edge 更新服务",
                "Microsoft Edge 浏览器的后台自动更新服务。",
                "关闭后 Edge 仍可正常使用，只是不会自动更新。",
                "若希望浏览器安全补丁及时更新，建议保持开启。", "low", "browser", "#2563EB", "浏览器更新", "开机常驻");
            d["googleupdater"] = new CatalogEntry("Google 软件更新服务",
                "Google 更新器服务（GoogleUpdater），负责 Chrome 等 Google 软件的后台更新。",
                "关闭后 Chrome 等软件仍可正常使用，但不会自动检查更新。",
                "不影响浏览器打开网页；可关闭以减少后台项，记得偶尔手动更新。", "low", "browser", "#EAB308", "浏览器更新", "开机常驻");
            return d;
        }

        private static Dictionary<string, TaskInfo> BuildTaskCatalog()
        {
            Dictionary<string, TaskInfo> d = new Dictionary<string, TaskInfo>(StringComparer.OrdinalIgnoreCase);
            AddTask(d, @"\microsoft\windows\active directory rights management services client\ad rms rights policy template management (automated)",
                "AD RMS 权限策略模板更新（自动）", "自动更新当前用户的 AD RMS 权限策略模板，不弹出凭据提示。");
            AddTask(d, @"\microsoft\windows\active directory rights management services client\ad rms rights policy template management (manual)",
                "AD RMS 权限策略模板更新（手动）", "手动更新当前用户的 AD RMS 权限策略模板，身份验证失败时会提示输入凭据。");
            AddTask(d, @"\microsoft\windows\appid\verifiedpublishercertstorecheck", "验证发布者证书缓存检查",
                "检查 AppID 证书缓存中是否存在无效或已被吊销的证书。");
            AddTask(d, @"\microsoft\windows\appxdeploymentclient\pre-staged app cleanup", "预置应用清理",
                "登录时清理应用商店预置（预安装）应用留下的暂存数据。");
            AddTask(d, @"\microsoft\windows\autochk\proxy", "Autochk 代理（客户体验数据）",
                "在参加 Microsoft 客户体验改善计划时，收集并上传自动检查的 SQM 数据。");
            AddTask(d, @"\microsoft\windows\certificateservicesclient\usertask", "证书服务客户端：用户证书管理",
                "证书服务客户端自动管理用户证书、密钥和凭据，用于注册、漫游等服务。");
            AddTask(d, @"\microsoft\windows\clip\clipesuconsumer", "Clip ESU 资格评估",
                "评估此设备是否符合 Windows 10 扩展安全更新（ESU）的资格。");
            AddTask(d, @"\microsoft\windows\data integrity scan\data integrity check and scan", "数据完整性检查与扫描",
                "扫描容错卷，检查潜在的数据损坏。");
            AddTask(d, @"\microsoft\windows\device information\device user", "设备信息收集（用户）",
                "收集设备信息，供 Windows 更新和兼容性评估使用。");
            AddTask(d, @"\microsoft\windows\directx\directxdatabaseupdater", "DirectX 数据库更新",
                "更新 DirectX 数据库，帮助游戏和图形程序正确识别显卡能力。");
            AddTask(d, @"\microsoft\windows\diskdiagnostic\microsoft-windows-diskdiagnosticresolver", "磁盘诊断（S.M.A.R.T. 告警）",
                "当硬盘的 S.M.A.R.T. 自检报告错误时向用户发出警告。");
            AddTask(d, @"\microsoft\windows\exploitguard\exploitguard mdm policy refresh", "漏洞利用防护策略刷新",
                "应用针对漏洞利用防护（Exploit Guard）设置的 MDM 策略更改。");
            AddTask(d, @"\microsoft\windows\international\synchronize language settings", "同步语言设置",
                "从其他设备同步当前用户的语言设置。");
            AddTask(d, @"\microsoft\windows\languagecomponentsinstaller\installation", "语言组件安装",
                "安装与用户语言列表匹配的语言组件（输入法等）。");
            AddTask(d, @"\microsoft\windows\languagecomponentsinstaller\reconcilelanguageresources", "语言资源协调",
                "协调并补齐当前用户语言列表对应的语言资源。");
            AddTask(d, @"\microsoft\windows\management\autopilot\remediatehardwarechange", "Autopilot 硬件变更修复",
                "检测并修复与硬件变更相关的 Autopilot 配置。");
            AddTask(d, @"\microsoft\windows\management\provisioning\logon", "登录时预配检查",
                "登录时检查并应用剩余的预配（Provisioning）任务。");
            AddTask(d, @"\microsoft\windows\management\provisioning\retry", "预配任务重试",
                "开机时重试之前未完成的预配任务。");
            AddTask(d, @"\microsoft\windows\management\provisioning\runonreboot", "重启后继续预配",
                "重启后继续执行尚未完成的预配任务。");
            AddTask(d, @"\microsoft\windows\multimedia\systemsoundsservice", "系统声音服务",
                "系统声音的用户模式代理，负责播放 Windows 提示音。");
            AddTask(d, @"\microsoft\windows\offline files\logon synchronization", "脱机文件登录同步",
                "用户登录时启动脱机文件同步。");
            AddTask(d, @"\microsoft\windows\plug and play\device install reboot required", "设备安装重启提醒",
                "当新设备安装需要重启才能完成时，提醒用户重启电脑。");
            AddTask(d, @"\microsoft\windows\softwareprotectionplatform\svcrestarttasklogon", "软件保护服务登录重启",
                "在用户登录时重启软件保护平台服务（Windows 激活/许可相关）。");
            AddTask(d, @"\microsoft\windows\spaceport\spaceagenttask", "存储空间代理",
                "存储空间（Storage Spaces）的配置代理任务。");
            AddTask(d, @"\microsoft\windows\spaceport\spacemanagertask", "存储空间管理",
                "存储空间管理器，负责管理存储池和虚拟磁盘。");
            AddTask(d, @"\microsoft\windows\textservicesframework\msctfmonitor", "输入法/文本服务监视",
                "监视文本服务框架（输入法、手写、语音等）的运行状态。");
            AddTask(d, @"\microsoft\windows\windows error reporting\queuereporting", "Windows 错误报告队列",
                "处理并上传排队中的 Windows 错误报告。");
            AddTask(d, @"\microsoft\windows\windowscolorsystem\calibration loader", "显示颜色校准加载",
                "登录时加载并应用显示器的颜色校准设置。");
            AddTask(d, @"\microsoft\windows\windowsupdate\ruxim\plugscheduler", "Windows 更新维护调度",
                "执行 Windows 更新相关的定期维护任务（RUXIM 更新体验）。");
            AddTask(d, @"\microsoft\windows\wininet\cachetask", "WinINet 缓存维护",
                "维护 WinINet（IE/系统网络组件）的缓存。");
            AddTask(d, @"\microsoft\windows\work folders\work folders logon synchronization", "工作文件夹登录同步",
                "登录时同步已设置的工作文件夹。");
            AddTask(d, @"\microsoft\windows\work folders\work folders maintenance work", "工作文件夹维护",
                "对工作文件夹的同步数据执行后台维护。");
            AddTask(d, @"\microsoft\windows\workplace join\automatic-device-join", "工作区加入：自动设备加入",
                "如果电脑加入了 Active Directory 域，则自动注册设备（工作区加入）。");
            AddTask(d, @"\microsoft\windows\workplace join\recovery-check", "工作区加入：恢复检查",
                "对工作区加入（Workplace Join）状态执行恢复检查。");
            AddTask(d, @"\cloudtray", "CloudTray 云桌面收纳",
                "用户登录时启动 CloudTray 托盘程序，隐藏云电脑入口并支持 Alt+Q 在本机和云桌面之间切换。");
            TaskInfo ct = d[@"\cloudtray"];
            ct.Impact = "关闭后云电脑可能重新出现在任务栏，Alt+Q 切换和云桌面的自动隐藏功能可能失效。";
            ct.Advice = "这是云桌面使用体验的关键工具，建议保持开启。";
            ct.Glyph = "cloud";
            ct.Color = "#0EA5E9";
            ct.Risk = "high";
            return d;
        }

        private static void AddTask(Dictionary<string, TaskInfo> d, string path, string title, string description)
        {
            TaskInfo t = new TaskInfo();
            t.Title = title;
            t.Description = description;
            t.Impact = "这是 Windows 自带的后台维护任务，用于保证系统功能正常；关闭后可能影响对应功能，一般无需改动。";
            t.Advice = "系统组件，受保护只读；建议保持系统默认。";
            t.Glyph = "shield";
            t.Color = "#64748B";
            t.Risk = "protected";
            t.Known = true;
            d[path] = t;
        }

        public static CatalogEntry ForRun(string name, string command)
        {
            CatalogEntry e;
            string key = (name ?? "").Trim();
            if (RunCatalog.TryGetValue(key, out e)) return e;
            string exe, args;
            TextUtil.SplitCommand(command ?? "", out exe, out args);
            string exeName = Path.GetFileNameWithoutExtension(TextUtil.ExpandEnv(exe ?? "")).Trim();
            if (!string.IsNullOrEmpty(exeName) && RunCatalog.TryGetValue(exeName, out e)) return e;
            return null;
        }

        public static CatalogEntry ForFolder(string fileName, string targetPath, string shortcutDescription)
        {
            CatalogEntry e;
            string fn = (fileName ?? "").Trim();
            string lower = fn.ToLowerInvariant();
            if (FolderCatalog.TryGetValue(lower, out e)) return e;
            string stem = Path.GetFileNameWithoutExtension(fn);
            if (FolderCatalog.TryGetValue(stem + ".exe", out e)) return e;
            if (FolderCatalog.TryGetValue(stem, out e)) return e;
            string targetExe = Path.GetFileName(TextUtil.ExpandEnv((targetPath ?? "").Trim()));
            if (!string.IsNullOrEmpty(targetExe))
            {
                if (FolderCatalog.TryGetValue(targetExe, out e)) return e;
                string tstem = Path.GetFileNameWithoutExtension(targetExe);
                if (FolderCatalog.TryGetValue(tstem, out e)) return e;
            }
            return null;
        }

        public static CatalogEntry ForService(string name, string displayName, string exePath)
        {
            CatalogEntry e;
            string key = (name ?? "").Trim().ToLowerInvariant();
            if (ServiceCatalog.TryGetValue(key, out e)) return e;
            if (key.StartsWith("googleupdater")) return ServiceCatalog["googleupdater"];
            string exeName = Path.GetFileNameWithoutExtension(TextUtil.ExpandEnv((exePath ?? "").Trim().Trim('"')));
            string exeKey = (exeName ?? "").Trim().ToLowerInvariant();
            if (ServiceCatalog.TryGetValue(exeKey, out e)) return e;
            if (exeKey.StartsWith("googleupdater")) return ServiceCatalog["googleupdater"];
            return null;
        }

        public static TaskInfo ForTask(string taskPath, string lastSegment, string existingDescription)
        {
            TaskInfo t;
            string key = (taskPath ?? "").Trim().ToLowerInvariant();
            if (TaskCatalog.TryGetValue(key, out t)) return t;
            if (TaskCatalog.TryGetValue((lastSegment ?? "").Trim().ToLowerInvariant(), out t)) return t;
            // Common root tasks by executable/name.
            string lowerName = (lastSegment ?? "").Trim().ToLowerInvariant();
            if (lowerName == "cloudtray") return TaskCatalog[@"\cloudtray"];
            return null;
        }

        public static CatalogEntry FallbackService(string displayName, string description, string exePath)
        {
            string title = !string.IsNullOrEmpty(displayName) ? displayName.Trim() : Path.GetFileNameWithoutExtension(exePath ?? "第三方服务");
            if (string.IsNullOrEmpty(title)) title = "第三方服务";
            string desc = CleanDescription(description);
            if (string.IsNullOrEmpty(desc)) desc = "第三方自动服务，随 Windows 启动时自动运行。";
            CatalogEntry e = new CatalogEntry(title, desc,
                "关闭后该服务不会在下次开机时自动启动，依赖它的软件功能可能不可用。",
                "这是第三方服务，请先确认它的用途；不确定时建议保持开启。", "medium", "gear", "#5B7C74", "第三方服务", "开机常驻");
            e.InfoSource = "系统服务描述 + 通用说明";
            return e;
        }

        public static CatalogEntry FallbackRun(string name, string exeName)
        {
            CatalogEntry e = new CatalogEntry(name,
                "登录 Windows 时自动启动的程序" + (string.IsNullOrEmpty(exeName) ? "。" : "（" + exeName + "）。"),
                "关闭后它不会在登录时自动运行；需要时仍可从桌面或开始菜单手动打开。",
                "如果不确定它的用途，可以先查看下方的启动命令或询问软件提供方，再决定是否关闭。", "medium", "app", "#64748B", "登录启动");
            e.InfoSource = "系统启动项 + 通用说明";
            return e;
        }

        public static CatalogEntry FallbackFolder(string fileName, string targetPath, string shortcutDescription)
        {
            string stem = Path.GetFileNameWithoutExtension(fileName);
            string ext = (Path.GetExtension(fileName) ?? "").ToLowerInvariant();
            bool isScript = ext == ".vbs" || ext == ".bat" || ext == ".cmd" || ext == ".ps1" || ext == ".js";
            bool isLink = ext == ".lnk" || ext == ".url";
            CatalogEntry e;
            if (isLink)
            {
                string clean = CleanDescription(shortcutDescription);
                string desc = !string.IsNullOrEmpty(clean) ? clean : "登录时自动打开或启动的快捷方式" + (string.IsNullOrEmpty(targetPath) ? "。" : "，指向 " + Path.GetFileName(targetPath) + "。");
                e = new CatalogEntry(stem, desc,
                    "关闭后这个快捷方式不会在登录时自动运行，对应程序可以用时再手动打开。",
                    "先确认快捷方式指向的程序是否是你需要的；不确定时建议保持开启。", "medium", "shortcut", "#64748B", "启动文件夹");
                e.InfoSource = "快捷方式信息 + 通用说明";
            }
            else if (isScript)
            {
                string comment = CleanDescription(shortcutDescription);
                string desc = "登录时自动执行的脚本" + (string.IsNullOrEmpty(comment) ? "，负责运行脚本里定义的任务。" : "：" + comment);
                e = new CatalogEntry(stem, desc,
                    "关闭后这段脚本不会在登录时自动运行，脚本负责的功能可能失效。",
                    "脚本可能涉及自动同步、监控或系统设置，建议先确认用途再关闭；不确定时保持开启。", "medium", "script", "#8B5CF6", "启动脚本");
                e.InfoSource = "脚本信息 + 通用说明";
            }
            else
            {
                e = new CatalogEntry(stem, "放在启动文件夹里的程序，登录 Windows 时会自动运行。",
                    "关闭后它不会在登录时自动运行，需要时可手动打开。",
                    "确认用途后再决定是否关闭。", "medium", "app", "#64748B", "启动文件夹");
                e.InfoSource = "启动文件夹 + 通用说明";
            }
            return e;
        }

        public static string CleanDescription(string text)
        {
            if (string.IsNullOrEmpty(text)) return "";
            string s = text.Trim();
            if (s.StartsWith("$(") || s.StartsWith("@")) s = NativeMethods.ResolveIndirectString(s);
            s = s.Trim();
            if (s.StartsWith("@") || s.StartsWith("$(")) return "";
            return s;
        }
    }
}
