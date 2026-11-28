using System;
using System.Collections.Generic;
using System.Linq;

namespace PromptRecovery
{
    // Made-up example data, for screenshots and to try the app without typing anything.
    // Use with PROMPTRECOVERY_HOME pointing to an empty folder, so it never mixes with your real history.
    public static class Demo
    {
        public static void Seed(Store s)
        {
            var now = DateTime.Now;
            DateTime Ago(double min) => now.AddMinutes(-min);

            PromptSeg P(string app, string title, double startMin, bool pinned, params string[] versions)
            {
                var p = new PromptSeg { App = app, Title = title, Pinned = pinned, Created = Ago(startMin) };
                double step = versions.Length > 1 ? (startMin - Math.Max(0.5, startMin - 6 * versions.Length)) / versions.Length : 0;
                for (int i = 0; i < versions.Length; i++)
                    p.Versions.Add(new PromptVersion { T = Ago(startMin - step * (i + 1)), Text = versions[i] });
                p.Updated = p.Versions[^1].T;
                return p;
            }

            const string checkout = "Refatora o checkout pra usar o Asaas no lugar do Stripe.\n\n" +
                "- Mantém a assinatura mensal e o plano anual com 2 meses grátis\n" +
                "- Gera boleto e Pix na mesma tela, com o QR Code e o copia e cola\n" +
                "- Trata o webhook de pagamento confirmado e o de estorno\n" +
                "- Se o Pix expirar, mostra um botão pra gerar outro sem sair da página";
            const string checkoutFull = checkout +
                "\n- Guarda o id do cliente do Asaas no usuário, pra não criar duplicado\n\n" +
                "Antes de mexer, me mostra o plano e quais arquivos vão mudar. Não apaga o código do Stripe ainda, deixa atrás de uma flag.";

            var prompts = new List<PromptSeg>
            {
                P("Claude", "Claude", 14, false,
                    "Refatora o checkout pra usar o Asaas no lugar do Stripe.",
                    checkout.Substring(0, checkout.IndexOf("- Trata", StringComparison.Ordinal)).TrimEnd(),
                    checkout,
                    checkoutFull,
                    checkoutFull.Substring(0, 120)),
                P("Terminal", "Claude Code", 38, false,
                    "o build do CI quebrou depois do merge da branch de pagamentos. olha o log, acha a causa e corrige sem mexer no tsconfig nem desligar regra do eslint"),
                P("Cursor", "useCart.ts — loja", 75, false,
                    "Cria os testes do hook useCart com Vitest: adicionar item, remover, mudar quantidade, aplicar cupom de 10% e frete grátis acima de R$ 199. Usa os mocks que já existem em __mocks__/api.ts.",
                    "Cria os testes do hook useCart com Vitest: adicionar item, remover, mudar quantidade, aplicar cupom de 10% e frete grátis acima de R$ 199. Usa os mocks que já existem em __mocks__/api.ts. Cobre também o carrinho vazio e o cupom vencido."),
                P("ChatGPT", "ChatGPT", 160, false,
                    "Me explica a diferença entre useEffect e useLayoutEffect com um exemplo de tooltip que mede a posição do botão antes de pintar a tela. Curto, com código."),
                P("Chrome", "Lovable — Editor", 60 * 26, false,
                    "Na landing, troca o hero por uma frase só: \"Sua obra no controle, sem planilha\". Tira o carrossel, deixa um print grande do app e um botão \"Testar grátis\". Mobile primeiro."),
                P("Claude", "Claude", 60 * 27, true,
                    "Você é revisor de código sênior. Para cada arquivo do diff: 1) bugs que quebram em produção, 2) segurança, 3) o que dá pra simplificar. Responda em português, direto, só o que importa, com o trecho e a correção sugerida."),
                P("Gemini", "Gemini", 60 * 50, false,
                    "Resume esse artigo sobre filas com Redis em 5 pontos e diz quando NÃO usar BullMQ."),
            };

            var clips = new List<ClipItem>
            {
                new() { Time = Ago(3), Kind = "text", App = "Code", Text = "export async function criarCobranca(cliente: Cliente, valor: number) {\n  const res = await asaas.post('/payments', {\n    customer: cliente.asaasId,\n    billingType: 'PIX',\n    value: valor,\n    dueDate: hoje(),\n  });\n  return res.data;\n}" },
                new() { Time = Ago(9), Kind = "text", App = "Chrome", Text = "https://docs.asaas.com/reference/criar-nova-cobranca" },
                new() { Time = Ago(22), Kind = "image", App = "SnippingTool", Png = Brand.Png(320), W = 320, H = 320 },
                new() { Time = Ago(41), Kind = "files", App = "Explorer", Files = new List<string> { @"C:\Projetos\loja\docs\checkout-fluxo.png", @"C:\Projetos\loja\docs\webhooks.md" } },
                new() { Time = Ago(60 * 25), Kind = "text", App = "Slack", Text = "Pessoal, o deploy de hoje vai às 18h. Quem tiver PR aberto de pagamentos, me chama antes." },
            };
            foreach (var c in clips) c.Hash = c.Kind + ":" + c.Id;

            // Where each one came from: services opened in the browser/terminal get "via";
            // installed apps get their .exe (for the real icon), when they exist on this PC.
            prompts[0].Exe = Exe("claude");
            prompts[1].App = "Claude Code"; prompts[1].Via = "Terminal"; prompts[1].Exe = Exe("WindowsTerminal");
            prompts[2].Exe = Exe("Cursor");
            prompts[3].Via = "Chrome";
            prompts[4].App = "Lovable"; prompts[4].Via = "Chrome";
            prompts[5].Exe = Exe("claude");
            prompts[6].Via = "Chrome";
            clips[0].Exe = Exe("Code", System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"Programs\Microsoft VS Code\Code.exe"));
            clips[1].Exe = Exe("chrome", @"C:\Program Files\Google\Chrome\Application\chrome.exe");
            clips[3].Exe = Exe("explorer", @"C:\Windows\explorer.exe");

            s.Seed(prompts, clips);
        }

        static string Exe(string proc, string fallback = null)
        {
            try
            {
                var p = System.Diagnostics.Process.GetProcessesByName(proc).FirstOrDefault();
                var path = p == null ? null : Native.ProcessPath((uint)p.Id);
                if (path != null) return path;
            }
            catch { }
            return fallback != null && System.IO.File.Exists(fallback) ? fallback : null;
        }
    }
}
