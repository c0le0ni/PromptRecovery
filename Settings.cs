using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;

namespace PromptRecovery
{
    public class Settings
    {
        // Process names (lowercase, no .exe) whose text fields are captured.
        public List<string> Apps { get; set; } = new()
        {
            "claude", "chatgpt", "codex", "cursor", "windsurf", "code", "code - insiders", "antigravity",
            "kiro", "trae", "zed", "void", "perplexity", "copilot", "lm studio", "jan", "msty", "t3chat"
        };

        // Browsers: only tabs whose window title contains one of the keywords below.
        public List<string> Browsers { get; set; } = new()
        {
            "chrome", "msedge", "firefox", "brave", "opera", "vivaldi", "arc", "zen", "comet", "dia"
        };

        public List<string> BrowserTitleKeywords { get; set; } = new()
        {
            "Claude", "ChatGPT", "Gemini", "AI Studio", "Copilot", "Perplexity", "DeepSeek", "Grok", "Mistral",
            "Le Chat", "Poe", "Lovable", "Bolt", "v0", "Replit", "Base44", "Manus", "Cursor", "Qwen", "Kimi",
            "NotebookLM", "Jules", "Codex", "Firebase Studio", "Same", "Leap", "Orchids", "Windsurf"
        };

        public bool CaptureAllBrowserTabs { get; set; } = false;

        // Terminals: captures only the input box of Claude Code / similar CLIs (the text between the last two ──── lines).
        public List<string> Terminals { get; set; } = new()
        {
            "windowsterminal", "openconsole", "conhost", "wezterm-gui", "alacritty", "tabby", "hyper", "warp", "cmd", "powershell", "pwsh"
        };

        public int MinChars { get; set; } = 20;
        public int PollMs { get; set; } = 400;
        public bool CaptureClipboard { get; set; } = true;

        // true = erases everything (except pinned items) when Windows shuts down or restarts, like Win+V.
        public bool WipeOnShutdown { get; set; } = true;

        // "dark" (default) or "light".
        public string Theme { get; set; } = "dark";

        public bool Debug { get; set; } = false;

        public int MaxPrompts { get; set; } = 3000;
        public int MaxClips { get; set; } = 1500;
        public int MaxImages { get; set; } = 80;

        // PROMPTRECOVERY_HOME switches the data folder (demo, tests, portable use).
        public static string Dir => Environment.GetEnvironmentVariable("PROMPTRECOVERY_HOME") is { Length: > 0 } h
            ? h : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "PromptRecovery");
        public static string FilePath => Path.Combine(Dir, "settings.json");

        // Window/shortcut diagnostics in debug.log (only with "Debug": true). Never receives typed text.
        public static bool DebugOn;
        public static void Log(string msg)
        {
            if (!DebugOn) return;
            try { File.AppendAllText(Path.Combine(Dir, "debug.log"), DateTime.Now.ToString("HH:mm:ss.fff ") + "[ui] " + msg + "\n"); } catch { }
        }

        static readonly JsonSerializerOptions Opts = new() { WriteIndented = true };

        public static Settings Load()
        {
            Directory.CreateDirectory(Dir);
            Settings s = null;
            try
            {
                if (File.Exists(FilePath)) s = JsonSerializer.Deserialize<Settings>(File.ReadAllText(FilePath));
            }
            catch { }
            if (s == null)
            {
                s = new Settings();
                s.Save();
            }
            s.Normalize();
            DebugOn = s.Debug;
            return s;
        }

        void Normalize()
        {
            Apps = Lower(Apps);
            Browsers = Lower(Browsers);
            Terminals = Lower(Terminals);
            BrowserTitleKeywords ??= new();
            if (PollMs < 150) PollMs = 150;
            if (MinChars < 1) MinChars = 1;
        }

        static List<string> Lower(List<string> l)
        {
            var r = new List<string>();
            if (l == null) return r;
            foreach (var x in l) if (!string.IsNullOrWhiteSpace(x)) r.Add(x.Trim().ToLowerInvariant().Replace(".exe", ""));
            return r;
        }

        public void Save()
        {
            try
            {
                Directory.CreateDirectory(Dir);
                File.WriteAllText(FilePath, JsonSerializer.Serialize(this, Opts));
            }
            catch { }
        }
    }
}
