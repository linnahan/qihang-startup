# 启航 · 开机自启管家（v1.0.0）

面向 Windows 10 / 11 x64 的可视化开机自启管理工具：展示登录启动项、计划任务（登录/开机触发）、系统服务、启动文件夹四类自启项，逐项给出「它是什么 / 对开机的影响 / 使用建议」，并提供受保护的开关、操作记录、撤销与全局反向恢复。

**技术选型**：C#（.NET Framework 4.8，WinForms 宿主，`csc.exe` 编译为单 exe）+ WebView2 承载 HTML/CSS/JS 界面。系统读写全部在 C# 后端（Win32 注册表 / `schtasks` / WMI / 服务控制管理器 / 计划任务 COM）完成；前端只通过 `window.chrome.webview.postMessage` 通信，无网络请求、无外部服务。

## 目录

| 路径 | 用途 |
|---|---|
| `src\` | C# 后端：`Program.cs` 入口、`MainForm.cs` 宿主与消息桥、`Scanner.cs` 四类扫描与知识库/风险、`AppApi.cs` 开关/撤销/恢复接口、`StateStore.cs` 状态与审计、`Catalog.cs` 常识解释、`Native.cs`、`TaskUtil.cs` 等。 |
| `ui\` | 前端：`index.html`、`styles.css`、`app.js`（总览/列表/详情抽屉/确认框/撤销/操作记录/深色模式）。 |
| `assets\` | 图标源文件与应用图标。 |
| `pack\` | 发布包装素材：`install.ps1`、`uninstall.ps1`、中英文批处理入口、`guide.template.html`、以及生成的 `使用说明.html`。 |
| `build.ps1` | 构建 `dist\`（`csc.exe` 编译 `src\*.cs`，复制 WebView2 DLL、图标与界面）。 |
| `build-guide.py` | 将 `guide.template.html` 中的界面截图内嵌为 self-contained HTML；参数：`build-guide.py <输出.html> <截图目录>`。 |

> `dist\`、`release\`、`vendor\`（WebView2 SDK，>50 MB）与 `test\`（验证证据和截图）为本机构建/验证产物，不随仓库提交。

## 重新构建 / 打包

要求：Windows 10/11 x64；.NET Framework 4.8 自带 `csc.exe`；Microsoft.Web.WebView2 NuGet 包解压到 `vendor\webview2\pkg\`（需包含 `lib\net462\Microsoft.Web.WebView2.Core.dll`、`lib\net462\Microsoft.Web.WebView2.WinForms.dll`、`runtimes\win-x64\native\WebView2Loader.dll`）。

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\build.ps1
```

生成 `dist\QihangStartup.exe` 及依赖 DLL、`dist\ui\`。随后把 `dist\*`、`pack\install.ps1`、`pack\uninstall.ps1`、中英文 cmd 入口和 `pack\使用说明.html` 复制到发布目录，生成 `SHA256SUMS.txt` 并压缩为 zip 即可（打包产物见 GitHub Releases，若有）。

如需从干净截图重新生成指南：`python build-guide.py <输出.html> <截图目录>`（干净截图不随仓库提交；`pack\使用说明.html` 已内嵌截图）。

## 注意事项

- 程序清单要求管理员（`requireAdministrator`），读取服务和修改系统级项都需要权限；首次启动会出现 UAC 提示。
- 关闭自启 ≠ 卸载：只停止下次开机/登录自动运行，程序本体保留；服务关闭 = 启动类型设为手动，撤销或恢复时还原原启动类型与延迟标记。
- 系统保护项（核心/驱动/OEM/关键服务）只读、开关灰显；高影响项关闭需二次确认，默认「先不关闭」。
- 卸载默认保留数据目录（`state.json`/`audit.json`/日志/WebView2 缓存）；若仍有「本工具已关闭」的项，先恢复再卸载。

## 许可

本项目采用 MIT License，Copyright (c) 2026 linnahan，详见 `LICENSE`。
