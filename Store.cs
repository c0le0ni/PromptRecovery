using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace PromptRecovery
{
    public class PromptVersion
    {
        public DateTime T { get; set; }
        public string Text { get; set; }
    }

    public class PromptSeg
    {
        public string Id { get; set; } = Guid.NewGuid().ToString("N");
        public string App { get; set; }
        public string Via { get; set; }   // browser/terminal it came through (e.g. "Chrome" for Claude in a tab)
        public string Exe { get; set; }   // .exe path of the app, for its icon
        public string Title { get; set; }
        public DateTime Created { get; set; }
        public DateTime Updated { get; set; }
        public bool Pinned { get; set; }
        public List<PromptVersion> Versions { get; set; } = new();

        [JsonIgnore] public string Last => Versions.Count > 0 ? Versions[^1].Text : "";

        public int PeakLen()
        {
            int m = 0;
            foreach (var v in Versions) if (v.Text.Length > m) m = v.Text.Length;
            return m;
        }

        // The version to show by default: the last one. But if the end was a deletion run (backspace)
        // that removed more than 40% of the text, shows the text from before you started deleting.
        public int BestIndex()
        {
            int last = Versions.Count - 1;
            if (last <= 0) return Math.Max(0, last);
            int r = last;
            while (r > 0 && Versions[r - 1].Text.Length > Versions[r].Text.Length &&
                   Versions[r - 1].Text.StartsWith(Versions[r].Text, StringComparison.Ordinal)) r--;
            return Versions[last].Text.Length < Versions[r].Text.Length * 0.6 ? r : last;
        }
    }

    public class ClipItem
    {
        public string Id { get; set; } = Guid.NewGuid().ToString("N");
        public DateTime Time { get; set; }
        public string Kind { get; set; } // text | image | files
        public string Text { get; set; }
        public byte[] Png { get; set; }
        public int W { get; set; }
        public int H { get; set; }
        public List<string> Files { get; set; }
        public string App { get; set; }
        public string Exe { get; set; }
        public string Hash { get; set; }
        public bool Pinned { get; set; }
    }

    public class StoreData
    {
        public DateTime BootUtc { get; set; }
        public List<PromptSeg> Prompts { get; set; } = new();
        public List<ClipItem> Clips { get; set; } = new();
    }

    public class PromptRow
    {
        public string Id, App, Via, Exe, Title, Best;
        public DateTime Created, Updated;
        public bool Pinned;
        public int Count;
    }

    public class Store
    {
        readonly object _l = new();
        StoreData _d = new();
        readonly Dictionary<string, PromptSeg> _open = new();
        volatile int _version;
        bool _dirty;
        public Settings S;

        public int Version => _version;
        public static string DataPath => Path.Combine(Settings.Dir, "store.dat");

        public Store(Settings s) { S = s; }

        static DateTime BootUtc() => DateTime.UtcNow - TimeSpan.FromMilliseconds(Environment.TickCount64);

        void Changed() { _dirty = true; _version++; }

        // ---------- persistence ----------

        public void Load()
        {
            StoreData d = null;
            try
            {
                if (File.Exists(DataPath))
                {
                    var raw = Native.Dpapi(File.ReadAllBytes(DataPath), false);
                    using var ms = new MemoryStream(raw);
                    using var gz = new GZipStream(ms, CompressionMode.Decompress);
                    d = JsonSerializer.Deserialize<StoreData>(gz);
                }
            }
            catch
            {
                try { File.Move(DataPath, DataPath + ".corrompido-" + DateTime.Now.ToString("yyyyMMdd-HHmmss")); } catch { }
            }
            d ??= new StoreData();
            // The PC restarted since the last save (power loss, crash): keep only pinned items.
            if (S.WipeOnShutdown && Math.Abs((d.BootUtc - BootUtc()).TotalMinutes) > 3) KeepPinnedOnly(d);
            d.BootUtc = BootUtc();
            lock (_l) { _d = d; _open.Clear(); Changed(); }
        }

        static void KeepPinnedOnly(StoreData d)
        {
            d.Prompts.RemoveAll(p => !p.Pinned);
            d.Clips.RemoveAll(c => !c.Pinned);
        }

        public void Save(bool force = false)
        {
            byte[] json;
            lock (_l)
            {
                if (!_dirty && !force) return;
                json = JsonSerializer.SerializeToUtf8Bytes(_d);
                _dirty = false;
            }
            try
            {
                using var ms = new MemoryStream();
                using (var gz = new GZipStream(ms, CompressionLevel.Fastest, true)) gz.Write(json, 0, json.Length);
                var enc = Native.Dpapi(ms.ToArray(), true);
                Directory.CreateDirectory(Settings.Dir);
                var tmp = DataPath + ".tmp";
                File.WriteAllBytes(tmp, enc);
                File.Move(tmp, DataPath, true);
            }
            catch { lock (_l) _dirty = true; }
        }

        public void OnShutdown()
        {
            if (S.WipeOnShutdown) lock (_l) { KeepPinnedOnly(_d); _open.Clear(); Changed(); }
            Save(true);
        }

        public void ClearUnpinned()
        {
            lock (_l) { KeepPinnedOnly(_d); _open.Clear(); Changed(); }
            Save(true);
        }

        // ---------- prompts ----------

        static string Normalize(string t)
        {
            if (string.IsNullOrEmpty(t)) return "";
            t = t.Replace("\r\n", "\n").Replace('\r', '\n').Replace("￼", "");
            return t.Trim();
        }

        // Same prompt being edited? (typing, deleting a piece, editing in the middle)
        static bool Similar(string a, string b)
        {
            if (a.Length >= 40 && b.Length < a.Length * 0.4) return false; // most of it vanished at once: field cleared/replaced
            int min = Math.Min(a.Length, b.Length);
            int cp = 0;
            while (cp < min && a[cp] == b[cp]) cp++;
            int cs = 0;
            while (cs < min - cp && a[a.Length - 1 - cs] == b[b.Length - 1 - cs]) cs++;
            return cp + cs >= min * 0.5;
        }

        public void Observe(string key, string app, string title, string text, string via = null, string exe = null)
        {
            text = Normalize(text);
            var now = DateTime.Now;
            lock (_l)
            {
                _open.TryGetValue(key, out var cur);
                if (cur != null && !_d.Prompts.Contains(cur)) { _open.Remove(key); cur = null; }

                if (cur != null)
                {
                    if (text == cur.Last) return;
                    if (text.Length > 0 && Similar(cur.Last, text))
                    {
                        AddVersion(cur, text, title, now);
                        return;
                    }
                    _open.Remove(key); // field emptied or swapped: the prompt is closed, kept as it was
                    cur = null;
                }

                if (text.Length < S.MinChars) return;

                // The field went back to a text we already have (e.g. switched back to another session's draft): continue that one.
                PromptSeg match = null;
                foreach (var p in _d.Prompts)
                    if (p.App == app && p.Last == text && (match == null || p.Updated > match.Updated)) match = p;
                if (match != null) { _open[key] = match; return; }

                var seg = new PromptSeg { App = app, Via = via, Exe = exe, Title = title, Created = now, Updated = now };
                seg.Versions.Add(new PromptVersion { T = now, Text = text });
                _d.Prompts.Add(seg);
                _open[key] = seg;
                TrimPrompts();
                Changed();
            }
        }

        void AddVersion(PromptSeg seg, string text, string title, DateTime now)
        {
            var last = seg.Versions[^1];
            var before = seg.Versions.Count >= 2 ? seg.Versions[^2] : null;
            bool quick = (now - last.T).TotalSeconds < 3;
            // Pure typing in a quick burst: update the last version instead of creating a new one.
            bool typing = quick && text.StartsWith(last.Text, StringComparison.Ordinal);
            // Backspace in a burst: keeps the version from before deleting and updates only the "deleting" one.
            bool deleting = quick && before != null && last.Text.StartsWith(text, StringComparison.Ordinal) &&
                            before.Text.Length > last.Text.Length && before.Text.StartsWith(last.Text, StringComparison.Ordinal);
            if (typing || deleting)
            {
                last.Text = text;
                last.T = now;
            }
            else
            {
                seg.Versions.Add(new PromptVersion { T = now, Text = text });
                if (seg.Versions.Count > 400) Thin(seg);
            }
            seg.Updated = now;
            if (!string.IsNullOrEmpty(title)) seg.Title = title;
            Changed();
        }

        static void Thin(PromptSeg seg)
        {
            int peak = seg.PeakLen();
            bool peakKept = false;
            var keep = new List<PromptVersion>();
            int cut = seg.Versions.Count - 100;
            for (int i = 0; i < seg.Versions.Count; i++)
            {
                var v = seg.Versions[i];
                bool isPeak = !peakKept && v.Text.Length == peak;
                if (isPeak) peakKept = true;
                if (i >= cut || i % 2 == 0 || isPeak) keep.Add(v);
            }
            seg.Versions = keep;
        }

        void TrimPrompts()
        {
            while (_d.Prompts.Count > S.MaxPrompts)
            {
                var old = _d.Prompts.Where(p => !p.Pinned).OrderBy(p => p.Updated).FirstOrDefault();
                if (old == null) break;
                _d.Prompts.Remove(old);
            }
        }

        public List<PromptRow> PromptRows()
        {
            lock (_l)
            {
                return _d.Prompts.Select(p => new PromptRow
                {
                    Id = p.Id, App = p.App, Via = p.Via, Exe = p.Exe, Title = p.Title, Created = p.Created, Updated = p.Updated,
                    Pinned = p.Pinned, Count = p.Versions.Count, Best = p.Versions.Count > 0 ? p.Versions[p.BestIndex()].Text : ""
                }).ToList();
            }
        }

        public PromptSeg GetPrompt(string id)
        {
            lock (_l)
            {
                var p = _d.Prompts.FirstOrDefault(x => x.Id == id);
                if (p == null) return null;
                return new PromptSeg
                {
                    Id = p.Id, App = p.App, Via = p.Via, Exe = p.Exe, Title = p.Title, Created = p.Created, Updated = p.Updated, Pinned = p.Pinned,
                    Versions = p.Versions.Select(v => new PromptVersion { T = v.T, Text = v.Text }).ToList()
                };
            }
        }

        // ---------- clipboard ----------

        public void AddClip(ClipItem c)
        {
            lock (_l)
            {
                var dup = _d.Clips.Where(x => x.Hash == c.Hash && x.Kind == c.Kind).OrderByDescending(x => x.Time).FirstOrDefault();
                if (dup != null) { dup.Time = c.Time; Changed(); return; }
                _d.Clips.Add(c);
                while (_d.Clips.Count > S.MaxClips)
                {
                    var old = _d.Clips.Where(x => !x.Pinned).OrderBy(x => x.Time).FirstOrDefault();
                    if (old == null) break;
                    _d.Clips.Remove(old);
                }
                while (_d.Clips.Count(x => x.Kind == "image") > S.MaxImages)
                {
                    var old = _d.Clips.Where(x => !x.Pinned && x.Kind == "image").OrderBy(x => x.Time).FirstOrDefault();
                    if (old == null) break;
                    _d.Clips.Remove(old);
                }
                Changed();
            }
        }

        public List<ClipItem> ClipRows()
        {
            lock (_l) return _d.Clips.ToList();
        }

        public ClipItem GetClip(string id)
        {
            lock (_l) return _d.Clips.FirstOrDefault(x => x.Id == id);
        }

        public void BumpClip(string id)
        {
            lock (_l)
            {
                var c = _d.Clips.FirstOrDefault(x => x.Id == id);
                if (c != null) { c.Time = DateTime.Now; Changed(); }
            }
        }

        // ---------- common ----------

        public void TogglePin(string id)
        {
            lock (_l)
            {
                var p = _d.Prompts.FirstOrDefault(x => x.Id == id);
                if (p != null) p.Pinned = !p.Pinned;
                var c = _d.Clips.FirstOrDefault(x => x.Id == id);
                if (c != null) c.Pinned = !c.Pinned;
                Changed();
            }
        }

        public void Delete(string id)
        {
            lock (_l)
            {
                _d.Prompts.RemoveAll(x => x.Id == id);
                _d.Clips.RemoveAll(x => x.Id == id);
                foreach (var k in _open.Where(kv => kv.Value.Id == id).Select(kv => kv.Key).ToList()) _open.Remove(k);
                Changed();
            }
        }

        public void Seed(IEnumerable<PromptSeg> ps, IEnumerable<ClipItem> cs)
        {
            lock (_l) { _d.Prompts.AddRange(ps); _d.Clips.AddRange(cs); Changed(); }
            Save(true);
        }

        public (int prompts, int clips) Counts()
        {
            lock (_l) return (_d.Prompts.Count, _d.Clips.Count);
        }
    }
}
