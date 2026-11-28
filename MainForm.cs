using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace PromptRecovery
{
    public class MainForm : Form
    {
        readonly TrayApp _app;
        readonly Store _s;
        public IntPtr PrevWindow;

        TextBox _search;
        TabControl _tabs;
        ListView _plist, _clist;
        Label _pInfo, _pVerLabel, _cInfo;
        TrackBar _pVer;
        TextBox _pText, _cText;
        PictureBox _cPic;
        ToolStripStatusLabel _status, _flash;
        readonly System.Windows.Forms.Timer _timer;
        System.Windows.Forms.Timer _flashTimer;

        int _shownVersion = -1;
        string _shownQuery;
        bool _rebuilding;
        string _pSelId, _cSelId;
        int _pSelCount = -1;
        bool _userMovedSlider;
        List<PromptVersion> _versions = new();
        int _bestIndex;

        public MainForm(TrayApp app)
        {
            _app = app;
            _s = app.Store;

            Text = "PromptRecovery";
            Icon = app.IconOn;
            Size = new Size(1180, 740);
            MinimumSize = new Size(720, 420);
            StartPosition = FormStartPosition.CenterScreen;
            KeyPreview = true;
            ShowInTaskbar = true;
            Font = new Font("Segoe UI", 9.5f);

            // ---- search ----
            var top = new Panel { Dock = DockStyle.Top, Height = 42, Padding = new Padding(8, 8, 8, 4) };
            _search = new TextBox
            {
                Dock = DockStyle.Fill,
                Font = new Font("Segoe UI", 11f),
                PlaceholderText = "Buscar...  (Ctrl+F)"
            };
            _search.TextChanged += (s, e) => Rebuild();
            _search.KeyDown += SearchKeyDown;
            var hints = new Label
            {
                Dock = DockStyle.Right, AutoSize = false, Width = 520, TextAlign = ContentAlignment.MiddleRight, ForeColor = Color.DimGray,
                Text = "Enter cola no app  ·  Shift+Enter copia  ·  Alt+←/→ versões  ·  Ctrl+P fixa  ·  Esc fecha"
            };
            top.Controls.Add(_search);
            top.Controls.Add(hints);

            // ---- tabs ----
            _tabs = new TabControl { Dock = DockStyle.Fill, Padding = new Point(14, 5) };
            var tp = new TabPage("Prompts");
            var tc = new TabPage("Área de transferência");
            _tabs.TabPages.Add(tp);
            _tabs.TabPages.Add(tc);
            _tabs.SelectedIndexChanged += (s, e) => { _search.Focus(); };

            // prompts
            _plist = MakeList("Onde");
            _plist.SelectedIndexChanged += (s, e) => { if (!_rebuilding) ShowPrompt(false); };
            var pDetail = new Panel { Dock = DockStyle.Fill, Padding = new Padding(6, 2, 4, 4) };
            _pText = new TextBox
            {
                Dock = DockStyle.Fill, Multiline = true, ScrollBars = ScrollBars.Vertical, WordWrap = true,
                AcceptsReturn = true, AcceptsTab = true, Font = new Font("Consolas", 10.5f), HideSelection = false
            };
            var pButtons = MakeButtons(new (string, Action)[]
            {
                ("Colar no app  (Enter)", () => CopySelected(true)),
                ("Copiar  (Shift+Enter)", () => CopySelected(false)),
                ("Ver maior versão", () => { if (_versions.Count > 0) { _pVer.Value = PeakIndex(); _userMovedSlider = true; ShowVersion(); } }),
                ("Fixar  (Ctrl+P)", TogglePin),
                ("Apagar  (Del)", DeleteSelected),
            });
            var verPanel = new Panel { Dock = DockStyle.Top, Height = 34 };
            _pVer = new TrackBar { Dock = DockStyle.Fill, Minimum = 0, Maximum = 0, TickStyle = TickStyle.None, AutoSize = false, Height = 30 };
            _pVer.Scroll += (s, e) => { _userMovedSlider = true; ShowVersion(); };
            _pVerLabel = new Label { Dock = DockStyle.Right, Width = 330, TextAlign = ContentAlignment.MiddleRight };
            verPanel.Controls.Add(_pVer);
            verPanel.Controls.Add(_pVerLabel);
            _pInfo = new Label { Dock = DockStyle.Top, Height = 46, AutoEllipsis = true, Padding = new Padding(2, 4, 2, 0) };
            pDetail.Controls.Add(_pText);
            pDetail.Controls.Add(pButtons);
            pDetail.Controls.Add(verPanel);
            pDetail.Controls.Add(_pInfo);
            tp.Controls.Add(MakeSplit(_plist, pDetail));

            // clipboard
            _clist = MakeList("De onde");
            _clist.SelectedIndexChanged += (s, e) => { if (!_rebuilding) ShowClip(false); };
            var cDetail = new Panel { Dock = DockStyle.Fill, Padding = new Padding(6, 2, 4, 4) };
            _cText = new TextBox
            {
                Dock = DockStyle.Fill, Multiline = true, ScrollBars = ScrollBars.Vertical, WordWrap = true,
                Font = new Font("Consolas", 10.5f), ReadOnly = false, AcceptsReturn = true, HideSelection = false
            };
            _cPic = new PictureBox { Dock = DockStyle.Fill, SizeMode = PictureBoxSizeMode.Zoom, Visible = false, BackColor = Color.FromArgb(40, 40, 40) };
            var cButtons = MakeButtons(new (string, Action)[]
            {
                ("Colar no app  (Enter)", () => CopySelected(true)),
                ("Copiar  (Shift+Enter)", () => CopySelected(false)),
                ("Fixar  (Ctrl+P)", TogglePin),
                ("Apagar  (Del)", DeleteSelected),
            });
            _cInfo = new Label { Dock = DockStyle.Top, Height = 30, AutoEllipsis = true, Padding = new Padding(2, 6, 2, 0) };
            cDetail.Controls.Add(_cText);
            cDetail.Controls.Add(_cPic);
            cDetail.Controls.Add(cButtons);
            cDetail.Controls.Add(_cInfo);
            tc.Controls.Add(MakeSplit(_clist, cDetail));

            // ---- status ----
            var strip = new StatusStrip();
            _status = new ToolStripStatusLabel { Spring = true, TextAlign = ContentAlignment.MiddleLeft };
            _flash = new ToolStripStatusLabel { ForeColor = Color.FromArgb(0, 128, 0), Font = new Font("Segoe UI", 9.5f, FontStyle.Bold) };
            var pause = new ToolStripStatusLabel { IsLink = true, Text = "pausar/continuar" };
            pause.Click += (s, e) => { _app.SetPaused(!_app.Capture.Paused); UpdateStatus(); };
            strip.Items.Add(_status);
            strip.Items.Add(_flash);
            strip.Items.Add(pause);

            Controls.Add(_tabs);
            Controls.Add(top);
            Controls.Add(strip);

            _timer = new System.Windows.Forms.Timer { Interval = 700 };
            _timer.Tick += (s, e) => { if (Visible) { Rebuild(); UpdateStatus(); } };
            _timer.Start();
        }

        // ---------- building blocks ----------

        static ListView MakeList(string whereCol)
        {
            var lv = new ListView
            {
                Dock = DockStyle.Fill, View = View.Details, FullRowSelect = true, HideSelection = false,
                MultiSelect = false, BorderStyle = BorderStyle.None
            };
            lv.Columns.Add("Quando", 88);
            lv.Columns.Add(whereCol, 130);
            lv.Columns.Add("Tam.", 58, HorizontalAlignment.Right);
            lv.Columns.Add("Prévia", 300);
            // the last column fills the rest (no horizontal scrollbar)
            void Fit()
            {
                int used = 0;
                for (int i = 0; i < lv.Columns.Count - 1; i++) used += lv.Columns[i].Width;
                int w = lv.ClientSize.Width - used - 4;
                if (w > 60) lv.Columns[^1].Width = w;
            }
            lv.Resize += (s, e) => Fit();
            lv.ColumnWidthChanged += (s, e) => { if (e.ColumnIndex != lv.Columns.Count - 1) Fit(); };
            return lv;
        }

        SplitContainer MakeSplit(Control left, Control right)
        {
            var sp = new SplitContainer { Dock = DockStyle.Fill, SplitterWidth = 6, FixedPanel = FixedPanel.None };
            sp.Panel1.Controls.Add(left);
            sp.Panel2.Controls.Add(right);
            left.KeyDown += ListKeyDown;
            left.KeyPress += ListKeyPress;
            ((ListView)left).DoubleClick += (s, e) => CopySelected(true);
            Load += (s, e) => { try { sp.SplitterDistance = (int)(sp.Width * 0.44); } catch { } };
            return sp;
        }

        static FlowLayoutPanel MakeButtons((string, Action)[] defs)
        {
            var p = new FlowLayoutPanel
            {
                Dock = DockStyle.Bottom, Padding = new Padding(0, 6, 0, 2), WrapContents = true,
                AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink
            };
            foreach (var (text, act) in defs)
            {
                var b = new Button { Text = text, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Padding = new Padding(8, 4, 8, 4), Margin = new Padding(0, 0, 6, 4) };
                b.Click += (s, e) => act();
                p.Controls.Add(b);
            }
            return p;
        }

        bool PromptsTab => _tabs.SelectedIndex == 0;
        ListView CurList => PromptsTab ? _plist : _clist;

        static string Fmt(DateTime t) => t.Date == DateTime.Today ? t.ToString("HH:mm:ss") :
            t.Date == DateTime.Today.AddDays(-1) ? "ontem " + t.ToString("HH:mm") : t.ToString("dd/MM HH:mm");

        static string OneLine(string s, int max = 220)
        {
            if (string.IsNullOrEmpty(s)) return "";
            s = s.Replace("\r", " ").Replace("\n", " ⏎ ").Replace("\t", " ");
            return s.Length > max ? s.Substring(0, max) + "…" : s;
        }

        static string Where(string app, string title)
        {
            if (string.IsNullOrWhiteSpace(title) || string.Equals(title, app, StringComparison.OrdinalIgnoreCase)) return app;
            return app + " · " + title;
        }

        static string Crlf(string s) => (s ?? "").Replace("\r\n", "\n").Replace("\n", "\r\n");

        // ---------- show / refresh ----------

        public void ShowAndFocus()
        {
            Rebuild(true);
            UpdateStatus();
            if (!Visible) Show();
            if (WindowState == FormWindowState.Minimized) WindowState = FormWindowState.Normal;
            TopMost = true; TopMost = false;
            Activate();
            _search.Focus();
            _search.SelectAll();
        }

        void Rebuild(bool force = false)
        {
            int v = _s.Version;
            string q = _search.Text.Trim();
            if (!force && v == _shownVersion && q == _shownQuery) return;
            _shownVersion = v;
            _shownQuery = q;

            var prompts = _s.PromptRows()
                .Where(p => Match(q, p.Best, p.App, p.Title))
                .OrderByDescending(p => p.Pinned).ThenByDescending(p => p.Updated).ToList();
            Fill(_plist, prompts.Select(p => Item(p.Id, p.Updated, p.Pinned, Where(p.App, p.Title), p.Best.Length.ToString("N0"), p.Best)).ToList(), _pSelId);

            var clips = _s.ClipRows()
                .Where(c => Match(q, c.Text ?? (c.Files != null ? string.Join(" ", c.Files) : "imagem"), c.App, null))
                .OrderByDescending(c => c.Pinned).ThenByDescending(c => c.Time).ToList();
            Fill(_clist, clips.Select(c => Item(c.Id, c.Time, c.Pinned, c.App,
                c.Kind == "text" ? c.Text.Length.ToString("N0") : c.Kind == "image" ? "img" : c.Files.Count + " arq.",
                c.Kind == "text" ? c.Text : c.Kind == "image" ? $"🖼 imagem {c.W}×{c.H}" : "📄 " + string.Join("  ·  ", c.Files.Select(Path.GetFileName)))).ToList(), _cSelId);

            _tabs.TabPages[0].Text = $"Prompts ({prompts.Count})";
            _tabs.TabPages[1].Text = $"Área de transferência ({clips.Count})";
            ShowPrompt(false);
            ShowClip(false);
        }

        static bool Match(string q, string a, string b, string c)
        {
            if (q.Length == 0) return true;
            foreach (var word in q.Split(' ', StringSplitOptions.RemoveEmptyEntries))
            {
                bool hit = (a ?? "").Contains(word, StringComparison.OrdinalIgnoreCase) ||
                           (b ?? "").Contains(word, StringComparison.OrdinalIgnoreCase) ||
                           (c ?? "").Contains(word, StringComparison.OrdinalIgnoreCase);
                if (!hit) return false;
            }
            return true;
        }

        static ListViewItem Item(string id, DateTime t, bool pinned, string where, string size, string preview)
        {
            var it = new ListViewItem((pinned ? "📌 " : "") + Fmt(t)) { Tag = id };
            it.SubItems.Add(where);
            it.SubItems.Add(size);
            it.SubItems.Add(OneLine(preview));
            return it;
        }

        void Fill(ListView lv, List<ListViewItem> items, string selId)
        {
            _rebuilding = true;
            try
            {
                int topIndex = lv.TopItem?.Index ?? 0;
                lv.BeginUpdate();
                lv.Items.Clear();
                lv.Items.AddRange(items.ToArray());
                var sel = selId == null ? null : items.FirstOrDefault(i => (string)i.Tag == selId);
                sel ??= items.FirstOrDefault();
                if (sel != null) { sel.Selected = true; sel.Focused = true; }
                lv.EndUpdate();
                try { if (topIndex > 0 && topIndex < lv.Items.Count) lv.TopItem = lv.Items[topIndex]; } catch { }
                sel?.EnsureVisible();
            }
            finally { _rebuilding = false; }
        }

        static string SelId(ListView lv) => lv.SelectedItems.Count > 0 ? (string)lv.SelectedItems[0].Tag : null;

        void ShowPrompt(bool force)
        {
            var id = SelId(_plist);
            if (id == null)
            {
                _pSelId = null; _pSelCount = -1; _versions = new();
                _pText.Text = "";
                _pVer.Maximum = 0; _pVerLabel.Text = "";
                _pInfo.Text = _s.Counts().prompts == 0
                    ? "Nada guardado ainda. Escreva num app de IA (Claude, ChatGPT, Cursor, Claude Code no terminal...) e o texto aparece aqui."
                    : "Nada encontrado com essa busca.";
                return;
            }
            var seg = _s.GetPrompt(id);
            if (seg == null) return;
            if (!force && id == _pSelId && seg.Versions.Count == _pSelCount) return;

            bool same = id == _pSelId;
            int prev = _pVer.Value;
            if (!same) _userMovedSlider = false;
            _pSelId = id;
            _pSelCount = seg.Versions.Count;
            _versions = seg.Versions;
            _bestIndex = seg.BestIndex();
            _pVer.Maximum = Math.Max(0, _versions.Count - 1);
            _pVer.Value = same && _userMovedSlider ? Math.Min(prev, _pVer.Maximum) : _bestIndex;
            _pInfo.Text = (seg.Pinned ? "📌 " : "") + Where(seg.App, seg.Title) + "\r\n" +
                          $"Começou {Fmt(seg.Created)}  ·  última mudança {Fmt(seg.Updated)}  ·  " +
                          (seg.Versions.Count == 1 ? "1 versão guardada" : $"{seg.Versions.Count} versões guardadas");
            ShowVersion();
        }

        int PeakIndex()
        {
            int best = 0;
            for (int i = 0; i < _versions.Count; i++) if (_versions[i].Text.Length >= _versions[best].Text.Length) best = i;
            return best;
        }

        void ShowVersion()
        {
            if (_versions.Count == 0) return;
            int i = Math.Min(_pVer.Value, _versions.Count - 1);
            var v = _versions[i];
            _pText.Text = Crlf(v.Text);
            string tag = i == _bestIndex ? "  (sugerida)" : i == PeakIndex() ? "  (maior)" : "";
            _pVerLabel.Text = $"versão {i + 1} de {_versions.Count}  ·  {Fmt(v.T)}  ·  {v.Text.Length:N0} car.{tag}";
        }

        void ShowClip(bool force)
        {
            var id = SelId(_clist);
            if (!force && id == _cSelId) return;
            _cSelId = id;
            var c = id == null ? null : _s.GetClip(id);
            if (c == null)
            {
                _cText.Visible = true; _cPic.Visible = false; _cText.Text = "";
                _cInfo.Text = _s.Counts().clips == 0 ? "Nada copiado ainda. Tudo que você der Ctrl+C (texto, imagem, arquivos) aparece aqui." : "";
                return;
            }
            _cInfo.Text = (c.Pinned ? "📌 " : "") + $"{Fmt(c.Time)}  ·  de {c.App}  ·  " +
                          (c.Kind == "text" ? $"{c.Text.Length:N0} caracteres" : c.Kind == "image" ? $"imagem {c.W}×{c.H}" : $"{c.Files.Count} arquivo(s)");
            if (c.Kind == "image")
            {
                _cPic.Image?.Dispose();
                using (var ms = new MemoryStream(c.Png)) _cPic.Image = new Bitmap(Image.FromStream(ms));
                _cPic.Visible = true; _cText.Visible = false;
            }
            else
            {
                _cPic.Visible = false; _cText.Visible = true;
                _cText.Text = c.Kind == "text" ? Crlf(c.Text) : string.Join("\r\n", c.Files);
            }
        }

        void UpdateStatus()
        {
            var (p, c) = _s.Counts();
            string state = _app.Capture.Paused ? "⏸ Pausado" : "● Guardando";
            string last = string.IsNullOrEmpty(_app.Capture.LastSeen) ? "" : "  ·  último campo lido: " + _app.Capture.LastSeen;
            _status.Text = $"{state}  ·  {p} prompts  ·  {c} cópias  ·  abrir: {_app.HotkeyText}  ·  " +
                           (_app.S.WipeOnShutdown ? "apaga ao desligar (menos fixados)" : "guarda mesmo depois de desligar") + last;
        }

        void Flash(string msg)
        {
            _flash.Text = msg;
            _flashTimer?.Dispose();
            _flashTimer = new System.Windows.Forms.Timer { Interval = 1800 };
            _flashTimer.Tick += (s, e) => { _flash.Text = ""; _flashTimer.Stop(); };
            _flashTimer.Start();
        }

        // ---------- actions ----------

        void CopySelected(bool paste)
        {
            try
            {
                if (PromptsTab)
                {
                    if (_pSelId == null) return;
                    string t = _pText.SelectionLength > 0 ? _pText.SelectedText : _pText.Text;
                    _app.PutOnClipboard(t);
                }
                else
                {
                    var c = _cSelId == null ? null : _s.GetClip(_cSelId);
                    if (c == null) return;
                    if (c.Kind == "text" && _cText.SelectionLength > 0) _app.PutOnClipboard(_cText.SelectedText);
                    else _app.PutOnClipboard(c);
                }
            }
            catch (Exception ex)
            {
                Flash("Não consegui copiar: " + ex.Message);
                return;
            }

            if (paste && PrevWindow != IntPtr.Zero)
            {
                Hide();
                _app.PasteInto(PrevWindow);
            }
            else Flash(paste ? "Copiado (não sei em qual app colar, use Ctrl+V)" : "Copiado ✓");
        }

        void TogglePin()
        {
            var id = SelId(CurList);
            if (id == null) return;
            _s.TogglePin(id);
            if (PromptsTab) _pSelCount = -1; else _cSelId = null;
            Rebuild(true);
        }

        void DeleteSelected()
        {
            var lv = CurList;
            if (lv.SelectedItems.Count == 0) return;
            int idx = lv.SelectedItems[0].Index;
            _s.Delete((string)lv.SelectedItems[0].Tag);
            Rebuild(true);
            if (lv.Items.Count > 0)
            {
                var it = lv.Items[Math.Min(idx, lv.Items.Count - 1)];
                it.Selected = true; it.Focused = true; it.EnsureVisible();
            }
        }

        // ---------- keyboard ----------

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            switch (keyData)
            {
                case Keys.Escape: Hide(); return true;
                case Keys.Control | Keys.F: _search.Focus(); _search.SelectAll(); return true;
                case Keys.Control | Keys.P: TogglePin(); return true;
                case Keys.Control | Keys.D1: _tabs.SelectedIndex = 0; return true;
                case Keys.Control | Keys.D2: _tabs.SelectedIndex = 1; return true;
                case Keys.Control | Keys.Tab: _tabs.SelectedIndex = 1 - _tabs.SelectedIndex; return true;
                case Keys.Alt | Keys.Left: StepVersion(-1); return true;
                case Keys.Alt | Keys.Right: StepVersion(1); return true;
            }
            bool inDetail = _pText.Focused || _cText.Focused;
            if (!inDetail)
            {
                if (keyData == Keys.Enter) { CopySelected(true); return true; }
                if (keyData == (Keys.Shift | Keys.Enter)) { CopySelected(false); return true; }
                if (keyData == (Keys.Control | Keys.C) && !(_search.Focused && _search.SelectionLength > 0)) { CopySelected(false); return true; }
            }
            else if (keyData == (Keys.Control | Keys.Enter)) { CopySelected(true); return true; }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        void StepVersion(int d)
        {
            if (!PromptsTab || _versions.Count == 0) return;
            _pVer.Value = Math.Clamp(_pVer.Value + d, 0, _pVer.Maximum);
            _userMovedSlider = true;
            ShowVersion();
        }

        void SearchKeyDown(object sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Down || e.KeyCode == Keys.Up || e.KeyCode == Keys.PageDown || e.KeyCode == Keys.PageUp)
            {
                var lv = CurList;
                if (lv.Items.Count == 0) return;
                int i = lv.SelectedItems.Count > 0 ? lv.SelectedItems[0].Index : -1;
                int step = e.KeyCode == Keys.Down ? 1 : e.KeyCode == Keys.Up ? -1 : e.KeyCode == Keys.PageDown ? 10 : -10;
                i = Math.Clamp(i + step, 0, lv.Items.Count - 1);
                lv.Items[i].Selected = true; lv.Items[i].Focused = true; lv.Items[i].EnsureVisible();
                e.Handled = true; e.SuppressKeyPress = true;
            }
        }

        void ListKeyDown(object sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Delete) { DeleteSelected(); e.Handled = true; }
        }

        // typing in the list goes to the search box
        void ListKeyPress(object sender, KeyPressEventArgs e)
        {
            if (char.IsControl(e.KeyChar)) return;
            _search.Focus();
            _search.SelectionStart = _search.TextLength;
            _search.SelectedText = e.KeyChar.ToString();
            e.Handled = true;
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (e.CloseReason == CloseReason.UserClosing) { e.Cancel = true; Hide(); return; }
            base.OnFormClosing(e);
        }
    }
}
