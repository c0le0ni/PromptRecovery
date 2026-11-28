using System;
using System.Collections.Generic;
using System.Collections.Specialized;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

namespace PromptRecovery
{
    // Invisible window: receives the global shortcut and clipboard changes.
    class MessageWindow : NativeWindow, IDisposable
    {
        public event Action Hotkey;
        public event Action ClipboardChanged;

        public MessageWindow()
        {
            CreateHandle(new CreateParams { Parent = new IntPtr(-3) }); // HWND_MESSAGE
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == Native.WM_HOTKEY) Hotkey?.Invoke();
            else if (m.Msg == Native.WM_CLIPBOARDUPDATE) ClipboardChanged?.Invoke();
            base.WndProc(ref m);
        }

        public void Dispose() => DestroyHandle();
    }

    public class TrayApp : ApplicationContext
    {
        public readonly Settings S;
        public readonly Store Store;
        public readonly Capture Capture;
        readonly MessageWindow _msg;
        readonly NotifyIcon _tray;
        readonly MainForm _form;
        readonly System.Windows.Forms.Timer _saveTimer;
        FileSystemWatcher _watcher;
        long _ignoreClipUntil;
        public string HotkeyText = "";
        public static bool StartPaused; // --paused
        public readonly Icon IconOn, IconPaused;
        ToolStripMenuItem _miPause, _miWipe, _miStartup, _miClip;

        const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";

        public TrayApp(bool startHidden, EventWaitHandle showEvent)
        {
            S = Settings.Load();
            Store = new Store(S);
            Store.Load();
            Capture = new Capture(Store);

            IconOn = TrayIcon(false);
            IconPaused = TrayIcon(true);

            _form = new MainForm(this);
            _ = _form.Handle;
            _ = _form.InitAsync();

            _msg = new MessageWindow();
            _msg.Hotkey += ShowMain;
            _msg.ClipboardChanged += OnClipboard;
            RegisterHotkey();
            Native.AddClipboardFormatListener(_msg.Handle);

            _tray = new NotifyIcon { Icon = IconOn, Visible = true, Text = "PromptRecovery" };
            _tray.ContextMenuStrip = BuildMenu();
            _tray.MouseClick += (s, e) => { if (e.Button == MouseButtons.Left) ShowMain(); };

            _saveTimer = new System.Windows.Forms.Timer { Interval = 3000 };
            _saveTimer.Tick += (s, e) => ThreadPool.QueueUserWorkItem(_ => Store.Save());
            _saveTimer.Start();

            SystemEvents.SessionEnding += (s, e) => Store.OnShutdown();
            System.Windows.Forms.Application.ApplicationExit += (s, e) => Store.Save(true);
            WatchSettings();

            var t = new Thread(() =>
            {
                while (true)
                {
                    showEvent.WaitOne();
                    try { _form.BeginInvoke(new Action(ShowMain)); } catch { }
                }
            }) { IsBackground = true };
            t.Start();

            // Screenshot mode (--shot) records nothing: only shows the data already in the folder.
            if (PromptRecovery.MainForm.ShotFile == null) Capture.Start();
            if (StartPaused) SetPaused(true);

            if (startHidden)
                _tray.ShowBalloonTip(3000, "PromptRecovery está guardando", "Abra com " + HotkeyText + " ou clicando no ícone.", ToolTipIcon.Info);
            else
                ShowMain();
        }

        void RegisterHotkey()
        {
            if (Native.RegisterHotKey(_msg.Handle, 1, Native.MOD_WIN | Native.MOD_SHIFT | Native.MOD_NOREPEAT, (uint)Keys.V))
                HotkeyText = "Win+Shift+V";
            else if (Native.RegisterHotKey(_msg.Handle, 1, Native.MOD_CONTROL | Native.MOD_ALT | Native.MOD_NOREPEAT, (uint)Keys.V))
                HotkeyText = "Ctrl+Alt+V";
            else
                HotkeyText = "(atalho ocupado, use o ícone)";
            Settings.Log("hotkey " + HotkeyText);
        }

        ContextMenuStrip BuildMenu()
        {
            var m = new ContextMenuStrip();
            m.Items.Add("Abrir  (" + HotkeyText + ")", null, (s, e) => ShowMain());
            _miPause = new ToolStripMenuItem("Pausar captura", null, (s, e) => SetPaused(!Capture.Paused));
            m.Items.Add(_miPause);
            m.Items.Add(new ToolStripSeparator());
            _miClip = new ToolStripMenuItem("Guardar área de transferência (Ctrl+C)", null, (s, e) =>
            {
                S.CaptureClipboard = !S.CaptureClipboard; S.Save(); RefreshMenu();
            });
            m.Items.Add(_miClip);
            _miWipe = new ToolStripMenuItem("Apagar tudo ao desligar o PC (mantém fixados)", null, (s, e) =>
            {
                S.WipeOnShutdown = !S.WipeOnShutdown; S.Save(); RefreshMenu();
            });
            m.Items.Add(_miWipe);
            _miStartup = new ToolStripMenuItem("Iniciar com o Windows", null, (s, e) => SetStartup(!IsStartup()));
            m.Items.Add(_miStartup);
            m.Items.Add("Configurações (apps, navegadores, terminais)...", null, (s, e) => OpenSettings());
            m.Items.Add("Abrir pasta dos dados", null, (s, e) => Process.Start("explorer.exe", Settings.Dir));
            m.Items.Add(new ToolStripSeparator());
            m.Items.Add("Limpar histórico (mantém fixados)...", null, (s, e) => ClearAll());
            m.Items.Add("Sair", null, (s, e) => Quit());
            m.Opening += (s, e) => RefreshMenu();
            RefreshMenu();
            return m;
        }

        void RefreshMenu()
        {
            if (_miPause == null) return;
            _miPause.Checked = Capture.Paused;
            _miWipe.Checked = S.WipeOnShutdown;
            _miStartup.Checked = IsStartup();
            _miClip.Checked = S.CaptureClipboard;
        }

        public void SetPaused(bool p)
        {
            Capture.Paused = p;
            _tray.Icon = p ? IconPaused : IconOn;
            _tray.Text = p ? "PromptRecovery (pausado)" : "PromptRecovery";
            RefreshMenu();
        }

        public void ClearAll()
        {
            if (MessageBox.Show("Apagar todo o histórico de prompts e da área de transferência?\nOs itens fixados ficam.",
                    "PromptRecovery", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) == DialogResult.Yes)
                Store.ClearUnpinned();
        }

        public static bool IsStartup()
        {
            using var k = Registry.CurrentUser.OpenSubKey(RunKey);
            return k?.GetValue("PromptRecovery") != null;
        }

        public static void SetStartup(bool on)
        {
            using var k = Registry.CurrentUser.CreateSubKey(RunKey);
            if (on) k.SetValue("PromptRecovery", "\"" + Environment.ProcessPath + "\" --tray");
            else k.DeleteValue("PromptRecovery", false);
        }

        public void OpenSettings()
        {
            S.Save();
            Process.Start(new ProcessStartInfo("notepad.exe", "\"" + Settings.FilePath + "\"") { UseShellExecute = true });
        }

        void WatchSettings()
        {
            try
            {
                _watcher = new FileSystemWatcher(Settings.Dir, "settings.json") { NotifyFilter = NotifyFilters.LastWrite | NotifyFilters.Size };
                var debounce = new System.Windows.Forms.Timer { Interval = 500 };
                debounce.Tick += (s, e) =>
                {
                    debounce.Stop();
                    var n = Settings.Load();
                    S.Apps = n.Apps; S.Browsers = n.Browsers; S.BrowserTitleKeywords = n.BrowserTitleKeywords;
                    S.CaptureAllBrowserTabs = n.CaptureAllBrowserTabs; S.Terminals = n.Terminals; S.MinChars = n.MinChars;
                    S.PollMs = n.PollMs; S.CaptureClipboard = n.CaptureClipboard; S.WipeOnShutdown = n.WipeOnShutdown;
                    S.MaxPrompts = n.MaxPrompts; S.MaxClips = n.MaxClips; S.MaxImages = n.MaxImages; S.Debug = n.Debug;
                    S.Theme = n.Theme;
                    RefreshMenu();
                };
                _watcher.Changed += (s, e) => { try { _form.BeginInvoke(new Action(() => { debounce.Stop(); debounce.Start(); })); } catch { } };
                _watcher.EnableRaisingEvents = true;
            }
            catch { }
        }

        public void ShowMain()
        {
            var fg = Native.GetForegroundWindow();
            if (fg != _form.Handle && Native.WindowPid(fg) != (uint)Environment.ProcessId) _form.PrevWindow = fg;
            _form.ShowAndFocus();
        }

        void Quit()
        {
            Store.Save(true);
            _tray.Visible = false;
            Native.RemoveClipboardFormatListener(_msg.Handle);
            _msg.Dispose();
            ExitThread();
            Environment.Exit(0);
        }

        // ---------- clipboard ----------

        void OnClipboard()
        {
            if (!S.CaptureClipboard || Capture.Paused || PromptRecovery.MainForm.ShotFile != null) return;
            if (Environment.TickCount64 < _ignoreClipUntil) return;
            for (int attempt = 0; attempt < 4; attempt++)
            {
                try { ReadClipboard(); return; }
                catch (System.Runtime.InteropServices.ExternalException) { Thread.Sleep(60); }
                catch { return; }
            }
        }

        void ReadClipboard()
        {
            var d = Clipboard.GetDataObject();
            if (d == null) return;
            var fmts = d.GetFormats(false);
            // Password managers flag their copies so they stay out of history. Respect that.
            if (fmts.Contains("ExcludeClipboardContentFromMonitorProcessing") || fmts.Contains("Clipboard Viewer Ignore")) return;
            if (fmts.Contains("CanIncludeInClipboardHistory"))
            {
                if (d.GetData("CanIncludeInClipboardHistory") is MemoryStream ms && ms.Length >= 4 && BitConverter.ToInt32(ms.ToArray(), 0) == 0) return;
            }

            var (ownerName, ownerExe) = OwnerApp();
            var item = new ClipItem { Time = DateTime.Now, App = ownerName, Exe = ownerExe };
            if (Clipboard.ContainsFileDropList())
            {
                var files = Clipboard.GetFileDropList().Cast<string>().ToList();
                if (files.Count == 0) return;
                item.Kind = "files";
                item.Files = files;
                item.Hash = "f:" + string.Join("|", files);
            }
            else if (Clipboard.ContainsText())
            {
                var t = Clipboard.GetText();
                if (string.IsNullOrWhiteSpace(t) || t.Length > 2_000_000) return;
                item.Kind = "text";
                item.Text = t;
                item.Hash = "t:" + Sha(System.Text.Encoding.UTF8.GetBytes(t));
            }
            else if (Clipboard.ContainsImage())
            {
                using var img = Clipboard.GetImage();
                if (img == null) return;
                using var ms = new MemoryStream();
                img.Save(ms, ImageFormat.Png);
                if (ms.Length > 25_000_000) return;
                item.Kind = "image";
                item.Png = ms.ToArray();
                item.W = img.Width;
                item.H = img.Height;
                item.Hash = "i:" + Sha(item.Png);
            }
            else return;
            Store.AddClip(item);
        }

        static string Sha(byte[] b) => Convert.ToHexString(SHA1.HashData(b));

        static (string name, string exe) OwnerApp()
        {
            try
            {
                var h = Native.GetClipboardOwner();
                if (h == IntPtr.Zero) h = Native.GetForegroundWindow();
                var pid = Native.WindowPid(h);
                return (Process.GetProcessById((int)pid).ProcessName, Native.ProcessPath(pid));
            }
            catch { return ("?", null); }
        }

        public void PutOnClipboard(string text)
        {
            if (string.IsNullOrEmpty(text)) return;
            _ignoreClipUntil = Environment.TickCount64 + 700;
            Clipboard.SetDataObject(text, true, 6, 60);
        }

        public void PutOnClipboard(ClipItem c)
        {
            _ignoreClipUntil = Environment.TickCount64 + 700;
            if (c.Kind == "text") Clipboard.SetDataObject(c.Text, true, 6, 60);
            else if (c.Kind == "image")
            {
                using var ms = new MemoryStream(c.Png);
                using var img = Image.FromStream(ms);
                Clipboard.SetImage(img);
            }
            else if (c.Kind == "files")
            {
                var sc = new StringCollection();
                sc.AddRange(c.Files.ToArray());
                Clipboard.SetFileDropList(sc);
            }
            Store.BumpClip(c.Id);
        }

        // Puts it on the clipboard, returns to the previous window and presses Ctrl+V there.
        public void PasteInto(IntPtr target)
        {
            if (target == IntPtr.Zero || !Native.IsWindow(target)) return;
            bool okFg = Native.SetForegroundWindow(target);
            Settings.Log($"paste into {target} setFg={okFg}");
            var t = new System.Windows.Forms.Timer { Interval = 150 };
            t.Tick += (s, e) =>
            {
                t.Stop(); t.Dispose();
                bool front = Native.GetForegroundWindow() == target;
                Settings.Log("paste ctrl+v sent=" + front);
                if (front) SendKeys.SendWait("^v");
            };
            t.Start();
        }

        static Icon TrayIcon(bool paused)
        {
            using var ms = new MemoryStream(Brand.Ico(paused, 16, 20, 24, 32, 40, 48));
            return new Icon(ms, SystemInformation.SmallIconSize);
        }
    }
}
