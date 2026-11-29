// Stands in for the C# app inside the promo video: answers the interface's messages with the
// same made-up sample data as Demo.cs. Nothing here comes from a real history.
(() => {
  'use strict';
  // The clock inside the video is stopped at 4:52 PM, whatever time it is rendered and however long
  // the render takes, so "now" and "38 min ago" stay the same in every frame.
  const RealDate = Date;
  const fixed = new RealDate(); fixed.setHours(16, 52, 0, 0);
  const frozen = fixed.getTime();
  class PromoDate extends RealDate {
    constructor(...a) { if (a.length) super(...a); else super(frozen); }
    static now() { return frozen; }
  }
  window.Date = PromoDate;
  const now = Date.now();
  const ago = (min) => now - min * 60e3;

  const checkout = 'Refactor the checkout to use Paddle instead of Stripe.\n\n' +
    '- Keep the monthly plan and the yearly plan with 2 months free\n' +
    '- Show card, PayPal and Apple Pay on the same screen\n' +
    '- Handle the payment succeeded and refund webhooks\n' +
    '- If a payment fails, show a retry button without leaving the page';
  const checkoutFull = checkout +
    '\n- Store the Paddle customer id on the user, so we never create duplicates\n\n' +
    "Before touching anything, show me the plan and which files will change. Don't delete the Stripe code yet, keep it behind a flag.";
  window.PROMO_TEXT = checkoutFull;

  function P(id, app, via, title, startMin, pinned, versions, best) {
    const step = versions.length > 1 ? (startMin - Math.max(0.5, startMin - 6 * versions.length)) / versions.length : 0;
    const vs = versions.map((text, i) => ({ t: ago(startMin - step * (i + 1)), text }));
    if (best === undefined) best = versions.length - 1;
    let peak = 0;
    vs.forEach((v, i) => { if (v.text.length > vs[peak].text.length) peak = i; });
    return { id, app, via, icon: null, title, created: ago(startMin), updated: vs[vs.length - 1].t, pinned, versions: vs, best, peak };
  }

  const prompts = [
    P('p1', 'Claude', null, 'Claude', 14, false, [
      'Refactor the checkout to use Paddle instead of Stripe.',
      checkout.slice(0, checkout.indexOf('- Handle')).trimEnd(),
      checkout,
      checkoutFull,
      checkoutFull.slice(0, 120)
    ], 3),
    P('p2', 'Claude Code', 'Terminal', 'Claude Code', 38, false, [
      'CI broke after merging the payments branch. read the log, find the cause and fix it without touching tsconfig or turning off eslint rules']),
    P('p3', 'Cursor', null, 'useCart.ts — shop', 75, false, [
      'Write tests for the useCart hook with Vitest: add item, remove, change quantity, apply a 10% coupon and free shipping over $199. Use the mocks that already exist in __mocks__/api.ts.',
      'Write tests for the useCart hook with Vitest: add item, remove, change quantity, apply a 10% coupon and free shipping over $199. Use the mocks that already exist in __mocks__/api.ts. Also cover the empty cart and an expired coupon.']),
    P('p4', 'ChatGPT', 'Chrome', 'ChatGPT', 160, false, [
      'Explain the difference between useEffect and useLayoutEffect with a tooltip example that measures the button position before the browser paints. Short, with code.']),
    P('p5', 'Lovable', 'Chrome', 'Lovable — Editor', 60 * 26, false, [
      'On the landing page, replace the hero with a single line: "Your build site under control, no spreadsheets". Remove the carousel, keep one big app screenshot and a "Try it free" button. Mobile first.']),
    P('p6', 'Claude', null, 'Claude', 60 * 27, true, [
      'You are a senior code reviewer. For each file in the diff: 1) bugs that break in production, 2) security, 3) what can be simplified. Be direct, only what matters, with the snippet and the suggested fix.']),
    P('p7', 'Gemini', 'Chrome', 'Gemini', 60 * 50, false, [
      'Summarize this article about Redis queues in 5 points and tell me when NOT to use BullMQ.'])
  ];

  const clips = [
    { id: 'c1', kind: 'text', time: ago(3), app: 'Code', text: "export async function createCharge(customer: Customer, amount: number) {\n  const res = await paddle.post('/transactions', {\n    customer_id: customer.paddleId,\n    items: [{ price_id: PRICE_MONTHLY, quantity: 1 }],\n    currency_code: 'USD',\n  });\n  return res.data;\n}" },
    { id: 'c2', kind: 'text', time: ago(9), app: 'Chrome', text: 'https://developer.paddle.com/api-reference/transactions/create-transaction' },
    { id: 'c3', kind: 'image', time: ago(22), app: 'SnippingTool', w: 480, h: 320 },
    { id: 'c4', kind: 'files', time: ago(41), app: 'Explorer', files: ['C:\\Projects\\shop\\docs\\checkout-flow.png', 'C:\\Projects\\shop\\docs\\webhooks.md'] },
    { id: 'c5', kind: 'text', time: ago(60 * 25), app: 'Slack', text: "Heads up: today's deploy goes out at 6pm. If you have an open payments PR, ping me before that." }
  ].map((c) => ({ icon: null, pinned: false, ...c }));

  const listeners = [];
  const emit = (data) => setTimeout(() => listeners.forEach((f) => f({ data })), 0);

  window.chrome = window.chrome || {};
  window.chrome.webview = {
    addEventListener: (type, f) => { if (type === 'message') listeners.push(f); },
    postMessage(m) {
      switch (m.cmd) {
        case 'ready':
          emit({ type: 'state', hotkey: 'Ctrl+Alt+V', paused: false, captureClipboard: true, wipeOnShutdown: true, startup: true, theme: 'dark', lastSeen: '', prompts: prompts.length, clips: clips.length, version: '0.2.0' });
          emit({
            type: 'data',
            prompts: prompts.map((p) => {
              const b = p.versions[p.best].text;
              return { id: p.id, app: p.app, via: p.via, icon: null, title: p.title, created: p.created, updated: p.updated, pinned: p.pinned, count: p.versions.length, len: b.length, text: b };
            }),
            clips: clips.map((c) => ({ ...c, len: (c.text || '').length }))
          });
          break;
        case 'getPrompt': { const p = prompts.find((x) => x.id === m.id); if (p) emit({ type: 'prompt', ...p }); break; }
        case 'getClip': { const c = clips.find((x) => x.id === m.id); if (c) emit({ type: 'clip', ...c }); break; }
      }
    }
  };
})();
