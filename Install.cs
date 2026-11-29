using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

namespace PromptRecovery
{
    // Per-user install, like most tray apps: the downloaded .exe copies itself to
    // %LOCALAPPDATA%\Programs\PromptRecovery, adds itself to the Start menu, starts with Windows
    // and shows up in Settings > Apps, where it can be uninstalled. No admin rights needed.
    // Only the published single-file .exe does this, and only when opened with no arguments
    // (a double-click); a build run from bin\ never installs itself.
    static class Install
    {
        // PROMPTRECOVERY_INSTALL_DIR installs to another folder under other names, to test without touching a real install.
        static readonly string TestDir = Environment.GetEnvironmentVariable("PROMPTRECOVERY_INSTALL_DIR");
        static bool Test => !string.IsNullOrEmpty(TestDir);

        public const string Site = "https://promptrecovery.vercel.app";
        public static string RunValue => Test ? "PromptRecovery.Test" : "PromptRecovery";
        public static string Dir => Test ? Path.GetFullPath(TestDir)
            : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", "PromptRecovery");
        public static string Exe => Path.Combine(Dir, "PromptRecovery.exe");
        static string Shortcut => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), (Test ? "PromptRecovery (test)" : "PromptRecovery") + ".lnk");
        static string UninstallKey => @"Software\Microsoft\Windows\CurrentVersion\Uninstall\" + RunValue;
        static string Version => typeof(Install).Assembly.GetName().Version.ToString(3);

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern bool DeleteFile(string path);

        static bool SingleFile => string.IsNullOrEmpty(typeof(Install).Assembly.Location);
        static bool Same(string a, string b) => string.Equals(Path.GetFullPath(a), Path.GetFullPath(b), StringComparison.OrdinalIgnoreCase);

        public static bool ShouldInstall(string[] args)
        {
            if (!SingleFile || args.Length > 0) return false;
            if (!Test && !string.IsNullOrEmpty(Environment.GetEnvironmentVariable("PROMPTRECOVERY_HOME"))) return false;
            return !Same(Environment.ProcessPath, Exe);
        }

        // Installs (or updates) and starts the installed copy. False if it couldn't: then this copy just runs from where it is.
        public static bool Run()
        {
            try
            {
                bool update;
                using (var k = Registry.CurrentUser.OpenSubKey(UninstallKey)) update = k != null;
                bool startup = !update || TrayApp.IsStartup();
                StopRunning();
                Directory.CreateDirectory(Dir);
                for (int i = 0; ; i++)
                {
                    try { File.Copy(Environment.ProcessPath, Exe, true); break; }
                    catch (IOException) when (i < 15) { Thread.Sleep(300); }
                }
                // The copy keeps the download's "came from the internet" mark; drop it, as installers do,
                // so Windows doesn't warn again when it starts from the Start menu or with Windows.
                DeleteFile(Exe + ":Zone.Identifier");
                CreateShortcut();
                Register();
                if (startup) TrayApp.SetStartup(true, Exe);
                Process.Start(new ProcessStartInfo(Exe, update ? "" : "--welcome") { UseShellExecute = false, WorkingDirectory = Dir });
                return true;
            }
            catch (Exception ex)
            {
                Settings.Log("install failed: " + ex.Message);
                MessageBox.Show("PromptRecovery couldn't install itself:\n\n" + ex.Message + "\n\nIt will run from where it is for now.",
                    "PromptRecovery", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return false;
            }
        }

        public static void Uninstall(bool quiet)
        {
            if (!quiet && MessageBox.Show("Uninstall PromptRecovery?", "PromptRecovery", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
                return;
            bool wipe = !quiet && MessageBox.Show("Also delete your saved prompts and copies?\n\nChoose No to keep them for a future install.",
                "PromptRecovery", MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) == DialogResult.Yes;

            StopRunning();
            TrayApp.SetStartup(false);
            try { File.Delete(Shortcut); } catch { }
            try { Registry.CurrentUser.DeleteSubKeyTree(UninstallKey, false); } catch { }
            if (wipe) try { Directory.Delete(Settings.Dir, true); } catch { }

            // A running .exe can't delete itself: a hidden cmd removes the folder a moment after this process ends.
            if (Same(Environment.ProcessPath, Exe))
                Process.Start(new ProcessStartInfo("cmd.exe", $"/c ping 127.0.0.1 -n 3 > nul & rmdir /s /q \"{Dir}\"")
                    { UseShellExecute = false, CreateNoWindow = true, WindowStyle = ProcessWindowStyle.Hidden });
            else
                try { Directory.Delete(Dir, true); } catch { }

            if (!quiet) MessageBox.Show("PromptRecovery was uninstalled.", "PromptRecovery", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }

        // Asks the running copy to save and quit, so its .exe can be replaced or removed.
        static void StopRunning()
        {
            using var quit = new EventWaitHandle(false, EventResetMode.AutoReset, "PromptRecovery.Quit." + Program.InstanceId);
            using var running = new Mutex(false, "PromptRecovery.Single." + Program.InstanceId);
            if (Acquire(running, 0)) return;
            quit.Set();
            if (Acquire(running, 6000) || Test) return;
            // A version from before the quit signal existed: close it.
            foreach (var p in Process.GetProcessesByName("PromptRecovery"))
            {
                if (p.Id == Environment.ProcessId) continue;
                try { p.Kill(); p.WaitForExit(3000); } catch { }
            }
        }

        static bool Acquire(Mutex m, int ms)
        {
            bool got;
            try { got = m.WaitOne(ms); } catch (AbandonedMutexException) { got = true; }
            if (got) m.ReleaseMutex();
            return got;
        }

        static void CreateShortcut()
        {
            object shell = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
            try
            {
                dynamic lnk = ((dynamic)shell).CreateShortcut(Shortcut);
                lnk.TargetPath = Exe;
                lnk.WorkingDirectory = Dir;
                lnk.Description = "Keeps every prompt you write in AI apps";
                lnk.IconLocation = Exe + ",0";
                lnk.Save();
                Marshal.FinalReleaseComObject(lnk);
            }
            finally { Marshal.FinalReleaseComObject(shell); }
        }

        static void Register()
        {
            using var k = Registry.CurrentUser.CreateSubKey(UninstallKey);
            k.SetValue("DisplayName", Test ? "PromptRecovery (test)" : "PromptRecovery");
            k.SetValue("DisplayVersion", Version);
            k.SetValue("Publisher", "Coleoni");
            k.SetValue("DisplayIcon", Exe + ",0");
            k.SetValue("InstallLocation", Dir);
            k.SetValue("UninstallString", "\"" + Exe + "\" --uninstall");
            k.SetValue("QuietUninstallString", "\"" + Exe + "\" --uninstall --quiet");
            k.SetValue("URLInfoAbout", Site);
            k.SetValue("InstallDate", DateTime.Now.ToString("yyyyMMdd"));
            k.SetValue("NoModify", 1, RegistryValueKind.DWord);
            k.SetValue("NoRepair", 1, RegistryValueKind.DWord);
            k.SetValue("EstimatedSize", (int)(new FileInfo(Exe).Length / 1024), RegistryValueKind.DWord);
        }
    }
}
