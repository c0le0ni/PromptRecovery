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

            const string checkout = "Refactor the checkout to use Paddle instead of Stripe.\n\n" +
                "- Keep the monthly plan and the yearly plan with 2 months free\n" +
                "- Show card, PayPal and Apple Pay on the same screen\n" +
                "- Handle the payment succeeded and refund webhooks\n" +
                "- If a payment fails, show a retry button without leaving the page";
            const string checkoutFull = checkout +
                "\n- Store the Paddle customer id on the user, so we never create duplicates\n\n" +
                "Before touching anything, show me the plan and which files will change. Don't delete the Stripe code yet, keep it behind a flag.";

            var prompts = new List<PromptSeg>
            {
                P("Claude", "Claude", 14, false,
                    "Refactor the checkout to use Paddle instead of Stripe.",
                    checkout.Substring(0, checkout.IndexOf("- Handle", StringComparison.Ordinal)).TrimEnd(),
                    checkout,
                    checkoutFull,
                    checkoutFull.Substring(0, 120)),
                P("Terminal", "Claude Code", 38, false,
                    "CI broke after merging the payments branch. read the log, find the cause and fix it without touching tsconfig or turning off eslint rules"),
                P("Cursor", "useCart.ts — shop", 75, false,
                    "Write tests for the useCart hook with Vitest: add item, remove, change quantity, apply a 10% coupon and free shipping over $199. Use the mocks that already exist in __mocks__/api.ts.",
                    "Write tests for the useCart hook with Vitest: add item, remove, change quantity, apply a 10% coupon and free shipping over $199. Use the mocks that already exist in __mocks__/api.ts. Also cover the empty cart and an expired coupon."),
                P("ChatGPT", "ChatGPT", 160, false,
                    "Explain the difference between useEffect and useLayoutEffect with a tooltip example that measures the button position before the browser paints. Short, with code."),
                P("Chrome", "Lovable — Editor", 60 * 26, false,
                    "On the landing page, replace the hero with a single line: \"Your build site under control, no spreadsheets\". Remove the carousel, keep one big app screenshot and a \"Try it free\" button. Mobile first."),
                P("Claude", "Claude", 60 * 27, true,
                    "You are a senior code reviewer. For each file in the diff: 1) bugs that break in production, 2) security, 3) what can be simplified. Be direct, only what matters, with the snippet and the suggested fix."),
                P("Gemini", "Gemini", 60 * 50, false,
                    "Summarize this article about Redis queues in 5 points and tell me when NOT to use BullMQ."),
            };

            var clips = new List<ClipItem>
            {
                new() { Time = Ago(3), Kind = "text", App = "Code", Text = "export async function createCharge(customer: Customer, amount: number) {\n  const res = await paddle.post('/transactions', {\n    customer_id: customer.paddleId,\n    items: [{ price_id: PRICE_MONTHLY, quantity: 1 }],\n    currency_code: 'USD',\n  });\n  return res.data;\n}" },
                new() { Time = Ago(9), Kind = "text", App = "Chrome", Text = "https://developer.paddle.com/api-reference/transactions/create-transaction" },
                new() { Time = Ago(22), Kind = "image", App = "SnippingTool", Png = Brand.Png(320), W = 320, H = 320 },
                new() { Time = Ago(41), Kind = "files", App = "Explorer", Files = new List<string> { @"C:\Projects\shop\docs\checkout-flow.png", @"C:\Projects\shop\docs\webhooks.md" } },
                new() { Time = Ago(60 * 25), Kind = "text", App = "Slack", Text = "Heads up: today's deploy goes out at 6pm. If you have an open payments PR, ping me before that." },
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
