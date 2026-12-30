using System;
using System.Drawing;
using System.IO;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

namespace QihangStartup
{
    public class WindowStateMessage
    {
        public string type { get; set; }
        public bool maximized { get; set; }
    }

    public class MainForm : Form
    {
        private const int WM_NCLBUTTONDOWN = 0x00A1;
        private const int HTCAPTION = 2;

        private readonly WebView2 webView;
        private readonly AppApi api;
        private bool uiReady = false;

        public MainForm()
        {
            api = new AppApi(this);
            Text = "启航 · 开机自启管家";
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.CenterScreen;
            AutoScaleMode = AutoScaleMode.None;
            BackColor = Color.FromArgb(15, 23, 42);
            DoubleBuffered = true;
            ShowInTaskbar = true;
            try
            {
                using (Icon ico = LoadAppIcon())
                {
                    if (ico != null) Icon = (Icon)ico.Clone();
                }
            }
            catch { }

            webView = new WebView2();
            webView.Dock = DockStyle.Fill;
            webView.Visible = false;
            Controls.Add(webView);

            Load += MainForm_Load;
        }

        private static Icon LoadAppIcon()
        {
            try
            {
                string icoPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "app.ico");
                if (File.Exists(icoPath)) return new Icon(icoPath);
            }
            catch { }
            return null;
        }

        private void MainForm_Load(object sender, EventArgs e)
        {
            try
            {
                Rectangle wa = Screen.PrimaryScreen.WorkingArea;
                int w = Math.Min(1360, Math.Max(1000, wa.Width - 140));
                int h = Math.Min(880, Math.Max(660, wa.Height - 110));
                this.StartPosition = FormStartPosition.Manual;
                this.Size = new Size(w, h);
                this.Location = new Point(wa.Left + (wa.Width - w) / 2, wa.Top + (wa.Height - h) / 2);
            }
            catch { }

            System.Windows.Forms.Timer t = new System.Windows.Forms.Timer();
            t.Interval = 10;
            t.Tick += async delegate(object s, EventArgs args)
            {
                t.Stop();
                t.Dispose();
                await InitWebViewAsync();
            };
            t.Start();
        }

        private async Task InitWebViewAsync()
        {
            try
            {
                string uiDir = AppPaths.UiDir;
                if (!Directory.Exists(uiDir))
                {
                    MessageBox.Show(this, "未找到界面文件目录：\r\n" + uiDir + "\r\n\r\n请确认已完整解压或安装程序（ui 文件夹应与 exe 放在同一目录）。", "启航 · 开机自启管家", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    Close();
                    return;
                }
                string userDataDir = Path.Combine(AppPaths.DataDir, "WebView2");
                Directory.CreateDirectory(userDataDir);
                CoreWebView2Environment env = await CoreWebView2Environment.CreateAsync(null, userDataDir);
                await webView.EnsureCoreWebView2Async(env);
                if (webView.CoreWebView2 == null)
                {
                    MessageBox.Show(this, "无法初始化界面组件（WebView2）。\r\n请确认系统已安装 Microsoft Edge 或 WebView2 运行时。", "启航 · 开机自启管家", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    Close();
                    return;
                }

                CoreWebView2Settings st = webView.CoreWebView2.Settings;
                try { st.AreDefaultContextMenusEnabled = false; } catch { }
                try { st.AreDevToolsEnabled = false; } catch { }
                try { st.IsStatusBarEnabled = false; } catch { }
                try { st.AreBrowserAcceleratorKeysEnabled = false; } catch { }
                try { st.IsZoomControlEnabled = false; } catch { }
                try { st.IsBuiltInErrorPageEnabled = false; } catch { }
                try { st.IsPasswordAutosaveEnabled = false; } catch { }
                try { st.IsGeneralAutofillEnabled = false; } catch { }

                webView.CoreWebView2.SetVirtualHostNameToFolderMapping("app.qihang.local", uiDir, CoreWebView2HostResourceAccessKind.Allow);
                webView.CoreWebView2.WebMessageReceived += CoreWebView2_WebMessageReceived;
                webView.CoreWebView2.NavigationStarting += delegate(object s, CoreWebView2NavigationStartingEventArgs args)
                {
                    string uri = args.Uri ?? "";
                    if (!uri.StartsWith("https://app.qihang.local/", StringComparison.OrdinalIgnoreCase))
                    {
                        args.Cancel = true;
                    }
                };
                webView.CoreWebView2.NewWindowRequested += delegate(object s, CoreWebView2NewWindowRequestedEventArgs args)
                {
                    args.Handled = true;
                };
                webView.Visible = true;
                webView.CoreWebView2.Navigate("https://app.qihang.local/index.html");
                uiReady = true;
            }
            catch (Exception ex)
            {
                Log.Error("InitWebViewAsync", ex);
                string msg = "界面组件（WebView2）初始化失败：\r\n" + ex.Message + "\r\n\r\n";
                msg += "请确认本机已安装 Microsoft Edge WebView2 Runtime（Windows 10/11 通常已自带），然后重新打开本程序。";
                MessageBox.Show(this, msg, "启航 · 开机自启管家", MessageBoxButtons.OK, MessageBoxIcon.Error);
                Close();
            }
        }

        private void CoreWebView2_WebMessageReceived(object sender, CoreWebView2WebMessageReceivedEventArgs e)
        {
            if (!uiReady) return;
            // 页面只向宿主发送 JSON 对象（ApiRequest）；非对象消息（例如运行时或外部工具发出的字符串）直接忽略。
            string raw = e.WebMessageAsJson;
            if (string.IsNullOrEmpty(raw)) return;
            raw = raw.Trim();
            if (!raw.StartsWith("{", StringComparison.Ordinal)) return;
            ApiRequest req;
            try
            {
                req = JsonUtil.Deserialize<ApiRequest>(raw);
            }
            catch (Exception ex)
            {
                Log.Error("WebMessage parse", ex);
                return;
            }
            if (req == null) return;

            // Window controls are handled synchronously on the UI thread.
            if (req.Cmd == "winDrag")
            {
                try
                {
                    NativeMethods.ReleaseCapture();
                    NativeMethods.SendMessage(this.Handle, WM_NCLBUTTONDOWN, (IntPtr)HTCAPTION, IntPtr.Zero);
                }
                catch { }
                return;
            }
            if (req.Cmd == "winMin")
            {
                this.WindowState = FormWindowState.Minimized;
                return;
            }
            if (req.Cmd == "winMax")
            {
                ToggleMaximize();
                return;
            }
            if (req.Cmd == "winClose")
            {
                Close();
                return;
            }
            if (req.Cmd == "winState")
            {
                PostWindowState();
                return;
            }

            Task.Factory.StartNew(delegate
            {
                ApiResponse resp = api.Handle(req);
                string json = JsonUtil.Serialize(resp);
                try
                {
                    if (IsDisposed || !IsHandleCreated) return;
                    BeginInvoke(new Action(delegate
                    {
                        try
                        {
                            if (webView.CoreWebView2 != null) webView.CoreWebView2.PostWebMessageAsJson(json);
                        }
                        catch (Exception ex) { Log.Error("PostWebMessageAsJson", ex); }
                    }));
                }
                catch (Exception ex) { Log.Error("BeginInvoke(api)", ex); }
            });
        }

        private void ToggleMaximize()
        {
            if (this.WindowState == FormWindowState.Maximized)
            {
                this.WindowState = FormWindowState.Normal;
            }
            else
            {
                try { this.MaximizedBounds = Screen.FromControl(this).WorkingArea; } catch { }
                this.WindowState = FormWindowState.Maximized;
            }
            PostWindowState();
        }

        private void PostWindowState()
        {
            try
            {
                if (webView.CoreWebView2 == null) return;
                WindowStateMessage m = new WindowStateMessage();
                m.type = "windowState";
                m.maximized = this.WindowState == FormWindowState.Maximized;
                webView.CoreWebView2.PostWebMessageAsJson(JsonUtil.Serialize(m));
            }
            catch { }
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            try { webView.Dispose(); } catch { }
            base.OnFormClosed(e);
        }
    }
}
