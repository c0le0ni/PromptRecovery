using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

namespace PromptRecovery
{
    // Main window: hosts the interface (ui/ folder, embedded in the .exe) in a WebView2
    // and exchanges JSON messages with it. All logic stays in C#; the page only draws.
    public class MainForm : Form
    {
        const string Origin = "https://promptrecovery.local/";
        static readonly Color Ground = Color.FromArgb(0x1a, 0x1b, 0x1e);
        static readonly Color GroundLight = Color.White;

        readonly TrayApp _app;
        readonly Store _s;
        readonly WebView2 _web;
        readonly System.Windows.Forms.Timer _timer;
        readonly Dictionary<string, string> _res = new(StringComparer.OrdinalIgnoreCase);
        bool _ready, _showPending;
        int _sentVersion = -1;
        string _sentState = "";
        public IntPtr PrevWindow;

        static readonly JsonSerializerOptions J = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };

        public MainForm(TrayApp app)
        {
            _app = app;
            _s = app.Store;
            Text = "PromptRecovery";
            Icon = Brand.Icon();
            StartPosition = FormStartPosition.CenterScreen;
            AutoScaleMode = AutoScaleMode.Dpi;
            ClientSize = new Size(1100, 700);
            MinimumSize = new Size(780, 500);
            BackColor = IsLight ? GroundLight : Ground;
            ShowInTaskbar = true;

            var asm = Assembly.GetExecutingAssembly();
            foreach (var n in asm.GetManifestResourceNames())
                if (n.StartsWith("ui/") || n.StartsWith("ui\\")) _res[n.Replace('\\', '/').Substring(3)] = n;

            _web = new WebView2 { Dock = DockStyle.Fill, DefaultBackgroundColor = BackColor };
            Controls.Add(_web);

            _timer = new System.Windows.Forms.Timer { Interval = 600 };
            _timer.Tick += (s, e) => { if (Visible && _ready) Push(false); };
            _timer.Start();

            HandleCreated += (s, e) => ApplyTitleBar();
        }

        bool IsLight => string.Equals(_app.S.Theme, "light", StringComparison.OrdinalIgnoreCase);

        // Starts the WebView with the window still hidden, so the shortcut opens it instantly.
        public async Task InitAsync()
        {
            try
            {
                var env = await CoreWebView2Environment.CreateAsync(null, Path.Combine(Settings.Dir, "webview"));
                await _web.EnsureCoreWebView2Async(env);
            }
            catch (Exception ex)
            {
                MessageBox.Show("Não consegui abrir a interface (WebView2).\n\n" + ex.Message +
                    "\n\nInstale o \"Microsoft Edge WebView2 Runtime\" e abra o PromptRecovery de novo.",
                    "PromptRecovery", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }
            var c = _web.CoreWebView2;
            c.Settings.AreDevToolsEnabled = _app.S.Debug;
            c.Settings.AreBrowserAcceleratorKeysEnabled = false; // Ctrl+F, Ctrl+P, F5… are ours
            c.Settings.IsStatusBarEnabled = false;
            c.Settings.IsZoomControlEnabled = false;
            c.Settings.IsPasswordAutosaveEnabled = false;
            c.Settings.IsGeneralAutofillEnabled = false;
            c.Settings.IsSwipeNavigationEnabled = false;
            c.Settings.IsReputationCheckingRequired = false; // no SmartScreen lookups: the page is local
            c.AddWebResourceRequestedFilter(Origin + "*", CoreWebView2WebResourceContext.All);
            c.WebResourceRequested += Serve;
            c.WebMessageReceived += OnMessage;
            c.NavigationStarting += (s, e) =>
            {
                if (e.Uri.StartsWith(Origin, StringComparison.OrdinalIgnoreCase)) return;
                e.Cancel = true;
                OpenExternal(e.Uri);
            };
            c.NewWindowRequested += (s, e) => { e.Handled = true; OpenExternal(e.Uri); };
            c.Navigate(Origin + "index.html");
        }

        static void OpenExternal(string url)
        {
            if (!Uri.TryCreate(url, UriKind.Absolute, out var u) || (u.Scheme != "https" && u.Scheme != "http")) return;
            try { Process.Start(new ProcessStartInfo(u.AbsoluteUri) { UseShellExecute = true }); } catch { }
        }

        // ---------- serving files ----------

        void Serve(object sender, CoreWebView2WebResourceRequestedEventArgs e)
        {
            var path = new Uri(e.Request.Uri).AbsolutePath.TrimStart('/');
            Stream body = null;
            string type = "application/octet-stream";

            if (path.StartsWith("clip/") && path.EndsWith(".png"))
            {
                var c = _s.GetClip(path.Substring(5, path.Length - 9));
                if (c?.Png != null) { body = new MemoryStream(c.Png); type = "image/png"; }
            }
            else if (path.StartsWith("appicon/") && path.EndsWith(".png"))
            {
                var png = AppIcon(path.Substring(8, path.Length - 12));
                if (png != null) { body = new MemoryStream(png); type = "image/png"; }
            }
            else
            {
                if (path == "") path = "index.html";
                if (_res.TryGetValue(path, out var name))
                {
                    body = Assembly.GetExecutingAssembly().GetManifestResourceStream(name);
                    type = Path.GetExtension(path).ToLowerInvariant() switch
                    {
                        ".html" => "text/html; charset=utf-8",
                        ".css" => "text/css; charset=utf-8",
                        ".js" => "text/javascript; charset=utf-8",
                        ".woff2" => "font/woff2",
                        ".svg" => "image/svg+xml",
                        ".png" => "image/png",
                        _ => type
                    };
                }
            }
            var env = _web.CoreWebView2.Environment;
            e.Response = body == null
                ? env.CreateWebResourceResponse(null, 404, "Not Found", "")
                : env.CreateWebResourceResponse(body, 200, "OK", "Content-Type: " + type + "\nCache-Control: no-store");
        }

        // ---------- app icons (taken from each app's own .exe) ----------

        readonly Dictionary<string, string> _iconPaths = new();     // id → .exe
        readonly Dictionary<string, byte[]> _iconPng = new();       // id → png (null = no icon)

        string IconUrl(string exe)
        {
            if (string.IsNullOrEmpty(exe)) return null;
            var id = Convert.ToHexString(System.Security.Cryptography.SHA1.HashData(System.Text.Encoding.UTF8.GetBytes(exe.ToLowerInvariant()))).Substring(0, 12);
            lock (_iconPaths) _iconPaths[id] = exe;
            return "appicon/" + id + ".png";
        }

        byte[] AppIcon(string id)
        {
            lock (_iconPaths)
            {
                if (_iconPng.TryGetValue(id, out var png)) return png;
                if (!_iconPaths.TryGetValue(id, out var exe)) return null;
                try { png = File.Exists(exe) ? Native.ExeIconPng(exe, 64) : null; } catch { png = null; }
                _iconPng[id] = png;
                return png;
            }
        }

        // ---------- page → app ----------

        void OnMessage(object sender, CoreWebView2WebMessageReceivedEventArgs e)
        {
            JsonElement m;
            try { m = JsonDocument.Parse(e.WebMessageAsJson).RootElement; } catch { return; }
            string cmd = Str(m, "cmd"), id = Str(m, "id"), text = Str(m, "text");
            Settings.Log($"msg {cmd} id={(id != null)} textLen={text?.Length ?? -1} prev={PrevWindow} prevOk={Native.IsWindow(PrevWindow)}");
            switch (cmd)
            {
                case "ready":
                    _ready = true;
                    Push(true);
                    if (_showPending) { _showPending = false; Post(new { type = "shown" }); }
                    if (ShotFile != null) _ = TakeShot();
                    break;
                case "getPrompt": SendPrompt(id); break;
                case "getClip": SendClip(id); break;
                case "paste":
                case "copy":
                    if (!string.IsNullOrEmpty(text)) _app.PutOnClipboard(text);
                    else if (!string.IsNullOrEmpty(id)) { var c = _s.GetClip(id); if (c != null) _app.PutOnClipboard(c); }
                    else break;
                    if (cmd == "paste" && PrevWindow != IntPtr.Zero && Native.IsWindow(PrevWindow)) { Hide(); _app.PasteInto(PrevWindow); }
                    else Post(new { type = "toast", text = cmd == "paste" ? "Copiado. Cole com Ctrl+V onde quiser." : "Copiado" });
                    break;
                case "pin": _s.TogglePin(id); Push(true); break;
                case "delete": _s.Delete(id); Push(true); break;
                case "hide": Hide(); break;
                case "pause": _app.SetPaused(!_app.Capture.Paused); Push(true); break;
                case "setting": SetSetting(Str(m, "name"), m); break;
                case "openSettings": _app.OpenSettings(); break;
                case "openData": try { Process.Start("explorer.exe", Settings.Dir); } catch { } break;
                case "clear": _s.ClearUnpinned(); Push(true); break;
                case "openUrl": OpenExternal(Str(m, "url")); break;
            }
        }

        void SetSetting(string name, JsonElement m)
        {
            bool on = m.TryGetProperty("value", out var v) && v.ValueKind == JsonValueKind.True;
            var S = _app.S;
            switch (name)
            {
                case "captureClipboard": S.CaptureClipboard = on; S.Save(); break;
                case "wipeOnShutdown": S.WipeOnShutdown = on; S.Save(); break;
                case "startup": TrayApp.SetStartup(on); break;
                case "theme":
                    S.Theme = v.ValueKind == JsonValueKind.String ? v.GetString() : "dark"; S.Save();
                    BackColor = IsLight ? GroundLight : Ground;
                    _web.DefaultBackgroundColor = BackColor;
                    ApplyTitleBar();
                    break;
            }
            Push(true);
        }

        static string Str(JsonElement m, string k) =>
            m.ValueKind == JsonValueKind.Object && m.TryGetProperty(k, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;

        // ---------- app → page ----------

        void Post(object o)
        {
            if (!_ready || _web.CoreWebView2 == null) return;
            try { _web.CoreWebView2.PostWebMessageAsJson(JsonSerializer.Serialize(o, J)); } catch { }
        }

        static long Ms(DateTime d) => new DateTimeOffset(d).ToUnixTimeMilliseconds();

        // Sends the state (always, if changed) and the lists (only if the store changed).
        void Push(bool force)
        {
            var S = _app.S;
            var (np, nc) = _s.Counts();
            var state = new
            {
                type = "state",
                hotkey = _app.HotkeyText,
                paused = _app.Capture.Paused,
                captureClipboard = S.CaptureClipboard,
                wipeOnShutdown = S.WipeOnShutdown,
                startup = TrayApp.IsStartup(),
                theme = IsLight ? "light" : "dark",
                lastSeen = _app.Capture.LastSeen,
                prompts = np,
                clips = nc,
                version = Application.ProductVersion.Split('+')[0]
            };
            var js = JsonSerializer.Serialize(state, J);
            if (force || js != _sentState) { _sentState = js; Post(state); }

            int v = _s.Version;
            if (!force && v == _sentVersion) return;
            _sentVersion = v;
            Post(new
            {
                type = "data",
                prompts = _s.PromptRows().Select(p => new
                {
                    id = p.Id, app = p.App, via = p.Via, icon = IconUrl(p.Exe), title = p.Title, created = Ms(p.Created), updated = Ms(p.Updated),
                    pinned = p.Pinned, count = p.Count, len = p.Best.Length,
                    text = p.Best.Length > 20000 ? p.Best.Substring(0, 20000) : p.Best
                }),
                clips = _s.ClipRows().Select(c => new
                {
                    id = c.Id, kind = c.Kind, time = Ms(c.Time), app = c.App, icon = IconUrl(c.Exe), pinned = c.Pinned, w = c.W, h = c.H,
                    len = c.Text?.Length ?? 0,
                    text = c.Text == null ? null : c.Text.Length > 4000 ? c.Text.Substring(0, 4000) : c.Text,
                    files = c.Files
                })
            });
        }

        void SendPrompt(string id)
        {
            var p = _s.GetPrompt(id);
            if (p == null) return;
            int peak = 0;
            for (int i = 0; i < p.Versions.Count; i++) if (p.Versions[i].Text.Length > p.Versions[peak].Text.Length) peak = i;
            Post(new
            {
                type = "prompt", id = p.Id, app = p.App, via = p.Via, icon = IconUrl(p.Exe), title = p.Title, created = Ms(p.Created), updated = Ms(p.Updated),
                pinned = p.Pinned, best = p.BestIndex(), peak,
                versions = p.Versions.Select(x => new { t = Ms(x.T), text = x.Text })
            });
        }

        void SendClip(string id)
        {
            var c = _s.GetClip(id);
            if (c == null) return;
            Post(new { type = "clip", id = c.Id, kind = c.Kind, time = Ms(c.Time), app = c.App, icon = IconUrl(c.Exe), pinned = c.Pinned, text = c.Text, files = c.Files, w = c.W, h = c.H });
        }

        // ---------- screenshot (--shot file [js]), for the README ----------

        public static string ShotFile, ShotJs;

        async Task TakeShot()
        {
            await Task.Delay(1500);
            if (!string.IsNullOrEmpty(ShotJs)) { await _web.CoreWebView2.ExecuteScriptAsync(ShotJs); await Task.Delay(900); }
            using (var fs = File.Create(ShotFile))
                await _web.CoreWebView2.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Png, fs);
            Environment.Exit(0);
        }

        // ---------- window ----------

        public void ShowAndFocus()
        {
            Settings.Log($"show ready={_ready} visible={Visible} prev={PrevWindow}");
            if (!Visible) Show();
            if (WindowState == FormWindowState.Minimized) WindowState = FormWindowState.Normal;
            TopMost = true; TopMost = false;
            bool fg = Native.ForceForeground(Handle);
            Activate();
            FocusWeb();
            // The WebView only takes keyboard focus after the window is really in front: try again right after.
            BeginInvoke(new Action(() => { Native.ForceForeground(Handle); FocusWeb(); Settings.Log("refocus fg=" + (Native.GetForegroundWindow() == Handle)); }));
            Settings.Log($"shown fg={fg}");
            if (_ready) { Push(true); Post(new { type = "shown" }); }
            else _showPending = true;
        }

        // WinForms skips Focus() when it thinks the WebView already has it; clearing first forces
        // the WebView to really take the keyboard.
        void FocusWeb()
        {
            ActiveControl = null;
            _web.Focus();
        }

        [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);

        // Title bar in the same color as the app (Windows 11; on Windows 10 only dark/light).
        void ApplyTitleBar()
        {
            if (!IsHandleCreated) return;
            int dark = IsLight ? 0 : 1;
            DwmSetWindowAttribute(Handle, 20, ref dark, 4);
            var c = BackColor;
            int caption = c.R | (c.G << 8) | (c.B << 16);
            DwmSetWindowAttribute(Handle, 35, ref caption, 4);
            int text = IsLight ? 0x00262221 : 0x00ECE9E9;
            DwmSetWindowAttribute(Handle, 36, ref text, 4);
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (e.CloseReason == CloseReason.UserClosing) { e.Cancel = true; Hide(); return; }
            base.OnFormClosing(e);
        }
    }
}
