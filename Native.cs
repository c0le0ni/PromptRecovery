using System;
using System.Runtime.InteropServices;
using System.Text;

namespace PromptRecovery
{
    static class Native
    {
        [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetWindowText(IntPtr h, StringBuilder sb, int max);
        [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
        [DllImport("user32.dll")] public static extern bool RegisterHotKey(IntPtr h, int id, uint mods, uint vk);
        [DllImport("user32.dll")] public static extern bool UnregisterHotKey(IntPtr h, int id);
        [DllImport("user32.dll")] public static extern bool AddClipboardFormatListener(IntPtr h);
        [DllImport("user32.dll")] public static extern bool RemoveClipboardFormatListener(IntPtr h);
        [DllImport("user32.dll")] public static extern IntPtr GetClipboardOwner();
        [DllImport("user32.dll")] public static extern bool IsWindow(IntPtr h);
        [DllImport("kernel32.dll")] static extern IntPtr LocalFree(IntPtr p);

        public const int WM_HOTKEY = 0x0312;
        public const int WM_CLIPBOARDUPDATE = 0x031D;
        public const uint MOD_ALT = 1, MOD_CONTROL = 2, MOD_SHIFT = 4, MOD_WIN = 8, MOD_NOREPEAT = 0x4000;

        public static string WindowTitle(IntPtr h)
        {
            var sb = new StringBuilder(512);
            GetWindowText(h, sb, 512);
            return sb.ToString();
        }

        [DllImport("user32.dll")] static extern bool BringWindowToTop(IntPtr h);
        [DllImport("user32.dll", SetLastError = true)] static extern uint SendInput(uint n, INPUT[] inputs, int size);

        [StructLayout(LayoutKind.Sequential)]
        struct INPUT { public uint type; public MOUSEINPUT mi; }
        [StructLayout(LayoutKind.Sequential)]
        struct MOUSEINPUT { public int dx, dy; public uint mouseData, dwFlags, time; public IntPtr extra; }

        // Windows only lets a process come to the front if it received the last input.
        // An empty mouse event (no movement, no click) gives us that, without touching the other window's focus.
        public static bool ForceForeground(IntPtr h)
        {
            if (GetForegroundWindow() == h) return true;
            SendInput(1, new[] { new INPUT { type = 0 } }, Marshal.SizeOf<INPUT>());
            BringWindowToTop(h);
            SetForegroundWindow(h);
            return GetForegroundWindow() == h;
        }

        public static uint WindowPid(IntPtr h)
        {
            GetWindowThreadProcessId(h, out var pid);
            return pid;
        }

        // DPAPI: encrypts with the current Windows user's key. Only this user on this PC can read it.
        [StructLayout(LayoutKind.Sequential)]
        struct BLOB { public int cb; public IntPtr pb; }

        [DllImport("crypt32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        static extern bool CryptProtectData(ref BLOB i, string d, IntPtr e, IntPtr r, IntPtr p, int f, ref BLOB o);

        [DllImport("crypt32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        static extern bool CryptUnprotectData(ref BLOB i, IntPtr d, IntPtr e, IntPtr r, IntPtr p, int f, ref BLOB o);

        public static byte[] Dpapi(byte[] data, bool protect)
        {
            var inB = new BLOB { cb = data.Length, pb = Marshal.AllocHGlobal(Math.Max(1, data.Length)) };
            Marshal.Copy(data, 0, inB.pb, data.Length);
            var outB = new BLOB();
            try
            {
                bool ok = protect
                    ? CryptProtectData(ref inB, "PromptRecovery", IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, 1, ref outB)
                    : CryptUnprotectData(ref inB, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, 1, ref outB);
                if (!ok) throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error());
                var res = new byte[outB.cb];
                Marshal.Copy(outB.pb, res, 0, outB.cb);
                return res;
            }
            finally
            {
                Marshal.FreeHGlobal(inB.pb);
                if (outB.pb != IntPtr.Zero) LocalFree(outB.pb);
            }
        }
    }
}
