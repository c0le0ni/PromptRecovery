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
            if (args.Length >= 2 && args[0] == "--make-icon")
            {
                // Regenerates assets/app.ico and assets/logo.png from the mark in Brand.cs.
                System.IO.File.WriteAllBytes(System.IO.Path.Combine(args[1], "app.ico"), Brand.Ico(false, 16, 20, 24, 32, 40, 48, 64, 256));
                System.IO.File.WriteAllBytes(System.IO.Path.Combine(args[1], "logo.png"), Brand.Png(256));
                return;
            }
            if (args.Length >= 2 && args[0] == "--dump")
            {
                // Diagnostics: summary of what is stored (no full text).
                var st = new Store(Settings.Load());
                st.Load();
                var sb = new System.Text.StringBuilder();
                foreach (var r in st.PromptRows())
                    sb.AppendLine($"PROMPT [{r.App}] versions={r.Count} len={r.Best.Length} | {(r.Best.Length > 60 ? r.Best.Substring(0, 60) : r.Best).Replace("\n", " ")}");
                foreach (var c in st.ClipRows())
                    sb.AppendLine($"CLIP [{c.Kind}] from {c.App}");
                System.IO.File.WriteAllText(args[1], sb.ToString());
                return;
            }

            if (args.Length >= 2 && args[0] == "--shot")
            {
                MainForm.ShotFile = args[1];
                MainForm.ShotJs = args.Length >= 3 ? args[2] : null;
            }
            if (args.Length >= 1 && args[0] == "--seed-demo")
            {
                var st = new Store(Settings.Load());
                st.Load();
                Demo.Seed(st);
                return;
            }

            System.Windows.Forms.Application.SetHighDpiMode(System.Windows.Forms.HighDpiMode.PerMonitorV2);
            System.Windows.Forms.Application.EnableVisualStyles();
            System.Windows.Forms.Application.SetCompatibleTextRenderingDefault(false);

            if (args.Length >= 1 && args[0] == "--uninstall")
            {
                Install.Uninstall(args.Contains("--quiet"));
                return;
            }
            // Opened from Downloads: installs itself and hands over to the installed copy.
            if (Install.ShouldInstall(args) && Install.Run()) return;

            using var mutex = new Mutex(true, "PromptRecovery.Single." + InstanceId, out bool first);
            var showEvent = new EventWaitHandle(false, EventResetMode.AutoReset, "PromptRecovery.Show." + InstanceId);
            if (!first)
            {
                showEvent.Set(); // already running: just opens the window
                return;
            }

            TrayApp.StartPaused = args.Contains("--paused");
            TrayApp.Welcome = args.Contains("--welcome");
            System.Windows.Forms.Application.Run(new TrayApp(args.Contains("--tray"), showEvent));
            GC.KeepAlive(mutex);
        }

        // Another data folder (PROMPTRECOVERY_HOME) = another instance, so a demo never touches the real one.
        public static string InstanceId
        {
            get
            {
                string user = Environment.UserName;
                if (!string.IsNullOrEmpty(Environment.GetEnvironmentVariable("PROMPTRECOVERY_HOME")))
                    user += "." + Convert.ToHexString(System.Security.Cryptography.SHA1.HashData(System.Text.Encoding.UTF8.GetBytes(Settings.Dir.ToLowerInvariant()))).Substring(0, 8);
                return user;
            }
        }
    }
}
