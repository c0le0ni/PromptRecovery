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

            string big = "Preciso que você revise o fluxo de checkout do Asaas no Cantéro, confira os webhooks, " +
                         "e depois monte os testes automáticos dos fluxos de dinheiro (3.8). Também quero que...";

            // 1. typing letter by letter
            var s = new Store(new Settings());
            for (int i = 1; i <= big.Length; i++) s.Observe("k", "Claude", "Claude", big.Substring(0, i));
            var rows = s.PromptRows();
            Check("digitando vira 1 prompt", rows.Count == 1, rows.Count.ToString());
            Check("texto completo guardado", rows.Count == 1 && rows[0].Best == big);

            // 2. you cut the text (field emptied) and wrote another prompt
            s.Observe("k", "Claude", "Claude", "");
            string other = "travou? faz quase 1 hora ja, me fala o que está acontecendo";
            for (int i = 1; i <= other.Length; i++) s.Observe("k", "Claude", "Claude", other.Substring(0, i));
            rows = s.PromptRows();
            Check("campo esvaziado + novo prompt = 2 prompts", rows.Count == 2, rows.Count.ToString());
            Check("o prompt grande continua inteiro", rows.Any(r => r.Best == big));

            // 3. held backspace until it emptied
            var s2 = new Store(new Settings());
            for (int i = 1; i <= big.Length; i++) s2.Observe("k", "Claude", "", big.Substring(0, i));
            for (int i = big.Length; i >= 0; i -= 3) s2.Observe("k", "Claude", "", big.Substring(0, i));
            s2.Observe("k", "Claude", "", "");
            rows = s2.PromptRows();
            Check("backspace até o fim: sugere o texto de antes", rows.Count == 1 && rows[0].Best == big, rows.Count > 0 ? rows[0].Best.Length.ToString() : "-");

            // 4. Ctrl+A and pasted something else on top
            var s3 = new Store(new Settings());
            s3.Observe("k", "Claude", "", big);
            s3.Observe("k", "Claude", "", other);
            rows = s3.PromptRows();
            Check("colou outro texto por cima = 2 prompts", rows.Count == 2, rows.Count.ToString());

            // 5. switched session (another draft shows up in the field) and came back
            s3.Observe("k", "Claude", "", big);
            rows = s3.PromptRows();
            Check("voltou pro rascunho antigo = não duplica", rows.Count == 2, rows.Count.ToString());

            // 6. edited in the middle
            var s4 = new Store(new Settings());
            s4.Observe("k", "Claude", "", big);
            s4.Observe("k", "Claude", "", big.Replace("Asaas", "Asaas (sandbox)"));
            rows = s4.PromptRows();
            Check("editar no meio = mesmo prompt", rows.Count == 1, rows.Count.ToString());

            // 7. short text is ignored
            var s5 = new Store(new Settings());
            s5.Observe("k", "Claude", "", "ok");
            Check("texto curto (< 20) é ignorado", s5.PromptRows().Count == 0);

            // 8. Claude Code input box (current style)
            string w = new string('─', 80);
            string screen = string.Join("\n", new[]
            {
                "● Done. The tests pass.", "", w,
                "> preciso que você refatore o módulo de pagamentos e depois",
                "  rode os testes de novo", w,
                "  ? for shortcuts"
            });
            var got = Capture.ExtractInputBox(screen);
            Check("terminal: lê a caixa do Claude Code", got == "preciso que você refatore o módulo de pagamentos e depois\nrode os testes de novo", got ?? "null");

            // 9. box style ╭─╮
            string boxed = string.Join("\n", new[]
            {
                "╭" + new string('─', 40) + "╮",
                "│ > corrige o bug do login              │",
                "╰" + new string('─', 40) + "╯"
            });
            got = Capture.ExtractInputBox(boxed);
            Check("terminal: caixa antiga ╭─╮", got == "corrige o bug do login", got ?? "null");

            // 10. no box on screen
            Check("terminal sem caixa = ignora", Capture.ExtractInputBox("PS C:\\> dir\nfoo\nbar") == null);

            // 11. automatic line wrap inside the box
            string w2 = new string('─', 30);
            string wrapped = string.Join("\n", new[]
            {
                w2,
                "> uma frase bem comprida que",
                "  quebra sozinha na tela",
                w2
            });
            got = Capture.ExtractInputBox(wrapped);
            Check("terminal: junta quebra automática de linha", got == "uma frase bem comprida que quebra sozinha na tela", got ?? "null");

            // 12. encrypted save and load
            try
            {
                var enc = Native.Dpapi(Encoding.UTF8.GetBytes("segredo"), true);
                var dec = Encoding.UTF8.GetString(Native.Dpapi(enc, false));
                Check("criptografia DPAPI ida e volta", dec == "segredo");
            }
            catch (Exception ex) { Check("criptografia DPAPI ida e volta", false, ex.Message); }

            log.AppendLine(fails == 0 ? "TUDO OK" : fails + " FALHA(S)");
            System.IO.File.WriteAllText(outFile, log.ToString());
            return fails;
        }
    }
}
