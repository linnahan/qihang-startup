using System;
using System.IO;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace QihangStartup
{
    internal static class Program
    {
        [STAThread]
        private static int Main(string[] args)
        {
            // Elevated child mode: --apply "<itemId>" <1|0> --result "<file>"
            if (args != null && args.Length >= 3 && args[0] == "--apply")
            {
                string itemId = args[1];
                bool enable = args[2] == "1";
                string resultFile = "";
                for (int i = 3; i < args.Length - 1; i++)
                {
                    if (args[i] == "--result") resultFile = args[i + 1];
                }
                try
                {
                    ApiResponse resp = AppApi.ApplyDirect(0, itemId, enable);
                    string text = resp.Ok ? "OK|" + (resp.Message ?? "") : "ERR|" + (resp.Error ?? "操作失败");
                    if (!string.IsNullOrEmpty(resultFile)) File.WriteAllText(resultFile, text, new UTF8Encoding(false));
                    return resp.Ok ? 0 : 1;
                }
                catch (Exception ex)
                {
                    Log.Error("Program --apply", ex);
                    if (!string.IsNullOrEmpty(resultFile))
                    {
                        try { File.WriteAllText(resultFile, "ERR|" + ex.Message, new UTF8Encoding(false)); } catch { }
                    }
                    return 1;
                }
            }

            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
            Application.ThreadException += delegate(object sender, ThreadExceptionEventArgs e)
            {
                Log.Error("UI ThreadException", e.Exception);
                try { MessageBox.Show("程序遇到了一点问题：" + e.Exception.Message, "启航 · 开机自启管家", MessageBoxButtons.OK, MessageBoxIcon.Warning); } catch { }
            };
            AppDomain.CurrentDomain.UnhandledException += delegate(object sender, UnhandledExceptionEventArgs e)
            {
                Exception ex = e.ExceptionObject as Exception;
                if (ex != null) Log.Error("UnhandledException", ex);
            };

            try
            {
                Application.Run(new MainForm());
                return 0;
            }
            catch (Exception ex)
            {
                Log.Error("Program.Main", ex);
                try { MessageBox.Show("程序启动失败：" + ex.Message, "启航 · 开机自启管家", MessageBoxButtons.OK, MessageBoxIcon.Error); } catch { }
                return 1;
            }
        }
    }
}
