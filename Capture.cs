using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Automation;

namespace PromptRecovery
{
    // Every few hundred ms, reads the text of the focused field (Windows UI Automation),
    // only in the apps on the list. It does not record keystrokes.
    public class Capture
    {
        readonly Store _s;
        Thread _t;
        public volatile bool Paused;
        public volatile string LastSeen = "";
        readonly int _selfPid = Environment.ProcessId;
        readonly Dictionary<uint, string> _procs = new();
        DateTime _procsReset = DateTime.Now;
        long _lastTerminalRead;

        // Field names that mean "secret", in English and Portuguese: those fields are never read.
        static readonly Regex Sensitive =new(@"pass|senha|passwd|token|secret|segredo|api.?key|chave|otp|2fa|cvv|cart[aã]o|card.?number|pin\b", RegexOptions.IgnoreCase);

        static readonly Dictionary<string, string> Friendly = new()
        {
            ["claude"] = "Claude", ["chatgpt"] = "ChatGPT", ["codex"] = "Codex", ["cursor"] = "Cursor", ["windsurf"] = "Windsurf",
            ["code"] = "VS Code", ["code - insiders"] = "VS Code Insiders", ["antigravity"] = "Antigravity", ["kiro"] = "Kiro",
            ["trae"] = "Trae", ["zed"] = "Zed", ["perplexity"] = "Perplexity", ["copilot"] = "Copilot",
            ["chrome"] = "Chrome", ["msedge"] = "Edge", ["firefox"] = "Firefox", ["brave"] = "Brave", ["opera"] = "Opera",
            ["vivaldi"] = "Vivaldi", ["arc"] = "Arc", ["zen"] = "Zen", ["comet"] = "Comet",
            ["windowsterminal"] = "Terminal", ["openconsole"] = "Terminal", ["conhost"] = "Console", ["wezterm-gui"] = "WezTerm",
            ["alacritty"] = "Alacritty", ["powershell"] = "PowerShell", ["pwsh"] = "PowerShell", ["cmd"] = "Prompt de Comando",
            ["warp"] = "Warp", ["tabby"] = "Tabby", ["hyper"] = "Hyper"
        };

        public Capture(Store s) { _s = s; }

        public void Start()
        {
            _t = new Thread(Loop) { IsBackground = true, Name = "capture" };
            _t.SetApartmentState(ApartmentState.MTA);
            _t.Start();
        }

        void Loop()
        {
            while (true)
            {
                try { if (!Paused) Tick(); } catch (Exception ex) { Dbg("erro: " + ex.GetType().Name + " " + ex.Message); }
                Thread.Sleep(_s.S.PollMs);
            }
        }

        string _lastDbg;
        // Diagnostics (only if "Debug": true in settings.json). Never writes the typed text.
        void Dbg(string msg)
        {
            if (!_s.S.Debug || msg == _lastDbg) return;
            _lastDbg = msg;
            try { System.IO.File.AppendAllText(System.IO.Path.Combine(Settings.Dir, "debug.log"), DateTime.Now.ToString("HH:mm:ss.fff ") + msg + "\n"); } catch { }
        }

        string ProcName(uint pid)
        {
            if ((DateTime.Now - _procsReset).TotalSeconds > 60) { _procs.Clear(); _paths.Clear(); _procsReset = DateTime.Now; }
            if (_procs.TryGetValue(pid, out var n)) return n;
            try { n = Process.GetProcessById((int)pid).ProcessName.ToLowerInvariant(); } catch { n = null; }
            _procs[pid] = n;
            return n;
        }

        void Tick()
        {
            var set = _s.S;
            IntPtr fg = Native.GetForegroundWindow();
            if (fg == IntPtr.Zero) return;
            uint pid = Native.WindowPid(fg);
            if (pid == _selfPid) return;
            string proc = ProcName(pid);
            if (proc == null) return;

            bool isTerm = set.Terminals.Contains(proc);
            bool isBrowser = set.Browsers.Contains(proc);
            bool isApp = set.Apps.Contains(proc);
            if (!isTerm && !isBrowser && !isApp) { Dbg("ignorado (app fora da lista): " + proc); return; }

            string title = Native.WindowTitle(fg);
            if (isBrowser && !set.CaptureAllBrowserTabs &&
                !set.BrowserTitleKeywords.Any(k => title.Contains(k, StringComparison.OrdinalIgnoreCase))) { Dbg("navegador, aba fora da lista: " + proc); return; }

            var el = AutomationElement.FocusedElement;
            if (el == null) { Dbg("sem elemento focado: " + proc); return; }
            var c = el.Current;
            string name = c.Name ?? "";
            string aid = c.AutomationId ?? "";
            Dbg($"{proc} foco={c.ControlType.ProgrammaticName} classe={c.ClassName} nome={(name.Length > 30 ? name.Substring(0, 30) : name)} senha={c.IsPassword}");
            if (c.IsPassword) return;
            if (Sensitive.IsMatch(name) || Sensitive.IsMatch(aid)) return;

            string app = Friendly.TryGetValue(proc, out var f) ? f : proc;
            string via = null;
            if (isBrowser)
            {
                // The site goes as the app ("Claude"), the browser as "via". The site name is usually at the end of the title.
                string site = null; int at = -1;
                foreach (var k in set.BrowserTitleKeywords)
                {
                    int i = title.LastIndexOf(k, StringComparison.OrdinalIgnoreCase);
                    if (i > at) { at = i; site = k; }
                }
                if (site != null) { via = app; app = site; }
            }
            else if (isTerm)
            {
                string cli = TerminalCli(title);
                if (cli != null) { via = app; app = cli; }
            }
            string exe = ExePath(pid);
            string text, key;

            if (isTerm)
            {
                // Reading the terminal costs more: at most every 1.2 s.
                long nowMs = Environment.TickCount64;
                if (nowMs - _lastTerminalRead < 1200) return;
                _lastTerminalRead = nowMs;
                text = ReadTerminal(el);
                if (text == null) return;
                key = proc + ":" + fg + ":term";
            }
            else
            {
                var ct = c.ControlType;
                if (ct != ControlType.Edit && ct != ControlType.Document) return;
                if (name.StartsWith("Editor content", StringComparison.OrdinalIgnoreCase)) return; // code editor (VS Code/Cursor), not chat
                text = null;
                if (el.TryGetCurrentPattern(ValuePattern.Pattern, out object vp))
                {
                    var v = (ValuePattern)vp;
                    if (v.Current.IsReadOnly) return;
                    text = v.Current.Value;
                }
                else if (el.TryGetCurrentPattern(TextPattern.Pattern, out object tp))
                {
                    // Web page "Document" (Chrome/Firefox) is the page itself, not a field: skip it.
                    string fw = c.FrameworkId ?? "";
                    if (ct == ControlType.Document && (fw == "Chrome" || fw == "Gecko")) return;
                    text = ((TextPattern)tp).DocumentRange.GetText(60000);
                }
                if (text == null || text.Length > 60000) return;
                // Name doesn't go in the key: in some fields the "name" is the text itself and changes with every letter.
                key = proc + ":" + fg + ":" + aid + ":" + ct.Id;
            }

            LastSeen = app + " " + DateTime.Now.ToString("HH:mm:ss");
            Dbg($"lido {app}: {text.Length} caracteres");
            _s.Observe(key, app, title, text, via, exe);
        }

        readonly Dictionary<uint, string> _paths = new();
        string ExePath(uint pid)
        {
            if (_paths.Count > 200) _paths.Clear();
            if (!_paths.TryGetValue(pid, out var p)) _paths[pid] = p = Native.ProcessPath(pid);
            return p;
        }

        // Which AI CLI is in the terminal, by the tab title. Claude Code puts "✳" in front of the task name.
        public static string TerminalCli(string title)
        {
            if (string.IsNullOrEmpty(title)) return null;
            if (title.Contains("codex", StringComparison.OrdinalIgnoreCase)) return "Codex";
            if (title.Contains("gemini", StringComparison.OrdinalIgnoreCase)) return "Gemini CLI";
            if (title.Contains("claude", StringComparison.OrdinalIgnoreCase) || title.TrimStart().StartsWith("✳")) return "Claude Code";
            return null;
        }

        static string ReadTerminal(AutomationElement el)
        {
            if (!el.TryGetCurrentPattern(TextPattern.Pattern, out object tp)) return null;
            var ranges = ((TextPattern)tp).GetVisibleRanges();
            var sb = new StringBuilder();
            foreach (var r in ranges)
            {
                sb.Append(r.GetText(-1).TrimEnd('\r', '\n'));
                sb.Append('\n');
            }
            return ExtractInputBox(sb.ToString());
        }

        static bool IsSep(string l)
        {
            var t = l.Trim();
            if (t.Length < 8) return false;
            int n = 0;
            foreach (var ch in t) if ("─━═╭╮╰╯┌┐└┘".IndexOf(ch) >= 0) n++;
            return n >= t.Length * 0.9;
        }

        // Claude Code (and similar CLIs) draw the input field between two ──── lines (or inside a ╭─╮ box).
        // Returns the text in that box, or null if there's no box on screen.
        public static string ExtractInputBox(string screen)
        {
            var lines = screen.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
            var seps = new List<int>();
            for (int i = 0; i < lines.Length; i++) if (IsSep(lines[i])) seps.Add(i);
            for (int k = seps.Count - 1; k >= 1; k--)
            {
                int a = seps[k - 1], b = seps[k];
                if (b - a < 2) continue;
                int width = lines[b].Trim().Length;
                var parts = new List<string>();
                bool prevSoft = false;
                for (int i = a + 1; i < b; i++)
                {
                    string raw = lines[i].TrimEnd();
                    string s = raw.TrimStart();
                    if (s.StartsWith("│")) s = s.Substring(1);
                    if (s.EndsWith("│")) s = s.Substring(0, s.Length - 1);
                    s = s.TrimEnd();
                    if (i == a + 1)
                    {
                        var st = s.TrimStart();
                        if (st.StartsWith(">") || st.StartsWith("›") || st.StartsWith("❯")) s = st.Substring(1);
                        if (s.StartsWith(" ")) s = s.Substring(1);
                    }
                    else if (s.StartsWith("  ")) s = s.Substring(2);

                    if (parts.Count > 0 && prevSoft) parts[^1] = parts[^1] + " " + s.TrimStart();
                    else parts.Add(s);
                    // Line that reaches the edge of the box = automatic line wrap, not a newline you typed.
                    prevSoft = raw.Trim().Length >= width - 8 && s.Length > 0;
                }
                var result = string.Join("\n", parts).Trim();
                if (result.StartsWith("Try \"")) return "";
                return result;
            }
            return null;
        }
    }
}
