using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace PromptRecovery
{
    // PromptRecovery.exe --selftest <output file> : checks the prompt-splitting logic without touching disk or the screen.
    static class SelfTest
    {
        public static int Run(string outFile)
        {
            var log = new StringBuilder();
            int fails = 0;
            void Check(string name, bool ok, string detail = "")
            {
                log.AppendLine((ok ? "OK   " : "FAIL ") + name + (detail.Length > 0 ? "  -> " + detail : ""));
                if (!ok) fails++;
            }

            string big = "Please review the Asaas checkout flow, check the webhooks, and then write automated " +
                         "tests for every money flow (3.8). I also want you to...";

            // 1. typing letter by letter
            var s = new Store(new Settings());
            for (int i = 1; i <= big.Length; i++) s.Observe("k", "Claude", "Claude", big.Substring(0, i));
            var rows = s.PromptRows();
            Check("typing becomes 1 prompt", rows.Count == 1, rows.Count.ToString());
            Check("full text is kept", rows.Count == 1 && rows[0].Best == big);

            // 2. you cut the text (field emptied) and wrote another prompt
            s.Observe("k", "Claude", "Claude", "");
            string other = "stuck? it's been almost an hour, tell me what is going on";
            for (int i = 1; i <= other.Length; i++) s.Observe("k", "Claude", "Claude", other.Substring(0, i));
            rows = s.PromptRows();
            Check("field emptied + new prompt = 2 prompts", rows.Count == 2, rows.Count.ToString());
            Check("the big prompt stays whole", rows.Any(r => r.Best == big));

            // 3. held backspace until it emptied
            var s2 = new Store(new Settings());
            for (int i = 1; i <= big.Length; i++) s2.Observe("k", "Claude", "", big.Substring(0, i));
            for (int i = big.Length; i >= 0; i -= 3) s2.Observe("k", "Claude", "", big.Substring(0, i));
            s2.Observe("k", "Claude", "", "");
            rows = s2.PromptRows();
            Check("backspace to empty: suggests the text from before", rows.Count == 1 && rows[0].Best == big, rows.Count > 0 ? rows[0].Best.Length.ToString() : "-");

            // 4. Ctrl+A and pasted something else on top
            var s3 = new Store(new Settings());
            s3.Observe("k", "Claude", "", big);
            s3.Observe("k", "Claude", "", other);
            rows = s3.PromptRows();
            Check("pasted other text on top = 2 prompts", rows.Count == 2, rows.Count.ToString());

            // 5. switched session (another draft shows up in the field) and came back
            s3.Observe("k", "Claude", "", big);
            rows = s3.PromptRows();
            Check("back to an old draft = no duplicate", rows.Count == 2, rows.Count.ToString());

            // 6. edited in the middle
            var s4 = new Store(new Settings());
            s4.Observe("k", "Claude", "", big);
            s4.Observe("k", "Claude", "", big.Replace("Asaas", "Asaas (sandbox)"));
            rows = s4.PromptRows();
            Check("editing in the middle = same prompt", rows.Count == 1, rows.Count.ToString());

            // 7. short text is ignored
            var s5 = new Store(new Settings());
            s5.Observe("k", "Claude", "", "ok");
            Check("short text (< 20) is ignored", s5.PromptRows().Count == 0);

            // 8. Claude Code input box (current style)
            string w = new string('─', 80);
            string screen = string.Join("\n", new[]
            {
                "● Done. The tests pass.", "", w,
                "> please refactor the payments module and then",
                "  run the tests again", w,
                "  ? for shortcuts"
            });
            var got = Capture.ExtractInputBox(screen);
            Check("terminal: reads the Claude Code box", got == "please refactor the payments module and then\nrun the tests again", got ?? "null");

            // 9. box style ╭─╮
            string boxed = string.Join("\n", new[]
            {
                "╭" + new string('─', 40) + "╮",
                "│ > fix the login bug                    │",
                "╰" + new string('─', 40) + "╯"
            });
            got = Capture.ExtractInputBox(boxed);
            Check("terminal: old ╭─╮ box", got == "fix the login bug", got ?? "null");

            // 10. no box on screen
            Check("terminal without a box = ignored", Capture.ExtractInputBox("PS C:\\> dir\nfoo\nbar") == null);

            // 11. automatic line wrap inside the box
            string w2 = new string('─', 30);
            string wrapped = string.Join("\n", new[]
            {
                w2,
                "> a really long sentence that",
                "  wraps on its own",
                w2
            });
            got = Capture.ExtractInputBox(wrapped);
            Check("terminal: joins automatic line wraps", got == "a really long sentence that wraps on its own", got ?? "null");

            // 12. which AI CLI is in the terminal, by the tab title
            Check("terminal title: Claude Code", Capture.TerminalCli("✳ Fix login") == "Claude Code" && Capture.TerminalCli("Claude Code") == "Claude Code");
            Check("terminal title: Codex / Gemini / plain shell",
                Capture.TerminalCli("codex - repo") == "Codex" && Capture.TerminalCli("Gemini CLI") == "Gemini CLI" && Capture.TerminalCli("PowerShell") == null);

            // 13. encrypted save and load
            try
            {
                var enc = Native.Dpapi(Encoding.UTF8.GetBytes("secret"), true);
                var dec = Encoding.UTF8.GetString(Native.Dpapi(enc, false));
                Check("DPAPI encryption round trip", dec == "secret");
            }
            catch (Exception ex) { Check("DPAPI encryption round trip", false, ex.Message); }

            log.AppendLine(fails == 0 ? "ALL OK" : fails + " FAILED");
            System.IO.File.WriteAllText(outFile, log.ToString());
            return fails;
        }
    }
}
