using System;
using System.Linq;
using System.Threading;

namespace PromptRecovery
{
    static class Program
    {
        [STAThread]
        static void Main(string[] args)
        {
            if (args.Length >= 2 && args[0] == "--selftest")
            {
                Environment.Exit(SelfTest.Run(args[1]));
                return;
            }
            if (args.Length >= 2 && args[0] == "--dump")
            {
                // Diagnostics: summary of what is stored (no full text).
                var st = new Store(Settings.Load());
                st.Load();
                var sb = new System.Text.StringBuilder();
                foreach (var r in st.PromptRows())
                    sb.AppendLine($"PROMPT [{r.App}] versoes={r.Count} len={r.Best.Length} | {(r.Best.Length > 60 ? r.Best.Substring(0, 60) : r.Best).Replace("\n", " ")}");
                foreach (var c in st.ClipRows())
                    sb.AppendLine($"CLIP [{c.Kind}] de {c.App}");
                System.IO.File.WriteAllText(args[1], sb.ToString());
                return;
            }

            string user = Environment.UserName;
            using var mutex = new Mutex(true, "PromptRecovery.Single." + user, out bool first);
            var showEvent = new EventWaitHandle(false, EventResetMode.AutoReset, "PromptRecovery.Show." + user);
            if (!first)
            {
                showEvent.Set(); // already running: just opens the window
                return;
            }

            System.Windows.Forms.Application.SetHighDpiMode(System.Windows.Forms.HighDpiMode.PerMonitorV2);
            System.Windows.Forms.Application.EnableVisualStyles();
            System.Windows.Forms.Application.SetCompatibleTextRenderingDefault(false);
            System.Windows.Forms.Application.Run(new TrayApp(args.Contains("--tray"), showEvent));
            GC.KeepAlive(mutex);
        }
    }
}
