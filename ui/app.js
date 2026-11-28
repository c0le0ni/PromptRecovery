// PromptRecovery — interface. Draws only; the app (C#) owns the data and does copy/paste.
(() => {
  'use strict';
  const $ = (s) => document.querySelector(s);
  const host = window.chrome && window.chrome.webview;
  const send = (cmd, o = {}) => host && host.postMessage({ cmd, ...o });

  // ---------- icons ----------
  const ICON_MAP = {
    history: 'RiHistoryLine', search: 'RiSearchLine', pin: 'RiPushpinLine', pinf: 'RiPushpinFill',
    delete: 'RiDeleteBinLine', copy: 'RiFileCopyLine', settings: 'RiSettings3Line', image: 'RiImageLine',
    file: 'RiFileLine', paste: 'RiCornerDownLeftLine', close: 'RiCloseLine', chat: 'RiChatQuoteLine',
    clip: 'RiClipboardLine', folder: 'RiFolderOpenLine', moon: 'RiMoonLine', sun: 'RiSunLine',
    left: 'RiArrowLeftSLine', right: 'RiArrowRightSLine', check: 'RiCheckLine', inbox: 'RiInboxLine',
    text: 'RiFileList3Line', expand: 'RiExpandUpDownLine'
  };
  $('#sprite').innerHTML = Object.entries(ICON_MAP)
    .map(([k, v]) => `<symbol id="i-${k}" viewBox="0 0 24 24"><path d="${window.ICONS[v]}"/></symbol>`).join('');
  const ic = (n, cls = '') => `<svg class="${cls}" viewBox="0 0 24 24" aria-hidden="true"><use href="#i-${n}"/></svg>`;

  // ---------- state ----------
  let S = {};
  let prompts = [], clips = [];
  let tab = 'prompts';
  const sel = { prompts: null, clips: null };
  let query = '', tokens = [];
  let limit = 200;
  let visible = [];
  let detail = null;      // what is open on the right
  let vIdx = 0;           // version shown
  let edited = false;     // user edited the text box
  let loadedUpdated = 0;  // "updated" of the open prompt when it was loaded

  const list = $('#list'), det = $('#detail'), qInput = $('#q');

  // ---------- helpers ----------
  const esc = (s) => (s || '').replace(/[&<>"']/g, (c) => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;' }[c]));
  const norm = (s) => (s || '').normalize('NFD').replace(/[̀-ͯ]/g, '').toLowerCase();
  const fmtN = (n) => (n || 0).toLocaleString('pt-BR');
  const hm = (ms) => new Date(ms).toLocaleTimeString('pt-BR', { hour: '2-digit', minute: '2-digit' });

  function rel(ms) {
    const d = Date.now() - ms;
    if (d < 60e3) return 'agora';
    if (d < 3600e3) return `há ${Math.floor(d / 60e3)} min`;
    return hm(ms);
  }

  function dayLabel(ms) {
    const d = new Date(ms), t = new Date();
    t.setHours(0, 0, 0, 0);
    const y = new Date(t); y.setDate(t.getDate() - 1);
    if (d >= t) return 'Hoje';
    if (d >= y) return 'Ontem';
    return d.toLocaleDateString('pt-BR', { weekday: 'short', day: 'numeric', month: 'short' }).replace(/\./g, '');
  }

  function whenFull(ms) {
    const day = dayLabel(ms);
    return (day === 'Hoje' ? '' : day.toLowerCase() + ', ') + hm(ms);
  }

  const APP_NAMES = {
    chrome: 'Chrome', msedge: 'Edge', firefox: 'Firefox', brave: 'Brave', code: 'VS Code', cursor: 'Cursor',
    windowsterminal: 'Terminal', explorer: 'Explorador', claude: 'Claude', chatgpt: 'ChatGPT', notepad: 'Bloco de notas',
    winword: 'Word', snippingtool: 'Ferramenta de Captura', excel: 'Excel', slack: 'Slack', discord: 'Discord', whatsapp: 'WhatsApp', figma: 'Figma', '?': 'App desconhecido'
  };
  const appName = (a) => APP_NAMES[(a || '?').toLowerCase()] || (a ? a.charAt(0).toUpperCase() + a.slice(1) : 'App desconhecido');
  const initial = (a) => esc((appName(a).match(/[A-Za-zÀ-ÿ0-9]/) || ['?'])[0].toUpperCase());

  // Logos of AI services (ui/brands: Lobe Icons, MIT; Simple Icons, CC0). [file, single-color?]
  const BRANDS = {
    'claude': ['claude-color'], 'claude code': ['claudecode-color'], 'anthropic': ['claude-color'],
    'chatgpt': ['openai', 1], 'openai': ['openai', 1], 'codex': ['codex-color'],
    'gemini': ['gemini-color'], 'gemini cli': ['geminicli-color'], 'ai studio': ['aistudio', 1],
    'perplexity': ['perplexity-color'], 'cursor': ['cursor', 1], 'windsurf': ['windsurf', 1],
    'copilot': ['copilot-color'], 'github copilot': ['githubcopilot', 1], 'mistral': ['mistral-color'], 'le chat': ['mistral-color'],
    'deepseek': ['deepseek-color'], 'grok': ['grok', 1], 'qwen': ['qwen-color'], 'kimi': ['kimi', 1], 'manus': ['manus', 1],
    'notebooklm': ['notebooklm', 1], 'lovable': ['lovable-color'], 'v0': ['v0', 1], 'replit': ['replit-color'], 'poe': ['poe', 1],
    'lm studio': ['lmstudio', 1], 'ollama': ['ollama', 1], 'trae': ['trae-color'], 'kiro': ['kiro-color'],
    'antigravity': ['antigravity-color'], 'meta ai': ['metaai-color'], 'jules': ['jules', 1], 'firebase studio': ['firebase', 1], 'bolt': ['bolt', 1]
  };
  const brand = (a) => BRANDS[(a || '').toLowerCase()] || BRANDS[appName(a).toLowerCase()];
  const brandHtml = (b) => b[1]
    ? `<span class="av logo"><i class="mono" style="-webkit-mask-image:url(brands/${b[0]}.svg)"></i></span>`
    : `<span class="av logo"><img src="brands/${b[0]}.svg" alt=""></span>`;

  // Avatar: the AI service's logo when it came through a browser or terminal; otherwise the app's own icon
  // (taken from its .exe). Falls back to the logo, then to the initial (or the kind of item, for copies).
  function avatar(it, fallback) {
    const b = brand(it.app);
    const fb = b ? brandHtml(b) : (fallback || `<span class="av">${initial(it.app)}</span>`);
    if (it.via && b) return fb;
    if (it.icon) return `<span class="av logo exe"><img src="${it.icon}" alt="" data-fb="${encodeURIComponent(fb)}"></span>`;
    return fb;
  }
  document.addEventListener('error', (e) => {
    const t = e.target;
    if (t.tagName === 'IMG' && t.dataset.fb && t.parentElement) t.parentElement.outerHTML = decodeURIComponent(t.dataset.fb);
  }, true);

  const appLabel = (it) => `<span class="app">${esc(appName(it.app))}</span>${it.via ? `<span class="via">via ${esc(it.via)}</span>` : ''}`;

  // Highlights the search words (accent-insensitive) inside an already-picked piece of text.
  function hl(text) {
    if (!tokens.length) return esc(text);
    const n = norm(text);
    if (n.length !== text.length) return esc(text);
    const marks = [];
    for (const t of tokens) {
      let i = n.indexOf(t);
      while (i >= 0) { marks.push([i, i + t.length]); i = n.indexOf(t, i + t.length); }
    }
    if (!marks.length) return esc(text);
    marks.sort((a, b) => a[0] - b[0]);
    let out = '', pos = 0;
    for (const [a, b] of marks) {
      if (a < pos) continue;
      out += esc(text.slice(pos, a)) + '<mark>' + esc(text.slice(a, b)) + '</mark>';
      pos = b;
    }
    return out + esc(text.slice(pos));
  }

  // Preview: collapses whitespace; when searching, starts close to the first match.
  function snippet(text) {
    let t = (text || '').replace(/\s+/g, ' ').trim();
    if (tokens.length) {
      const i = norm(t).indexOf(tokens[0]);
      if (i > 80) t = '…' + t.slice(i - 40);
    }
    return hl(t.slice(0, 320));
  }

  // ---------- data ----------
  function setData(m) {
    prompts = m.prompts || [];
    clips = m.clips || [];
    for (const p of prompts) p._n = norm(p.text + ' ' + p.app + ' ' + (p.via || '') + ' ' + (p.title || ''));
    for (const c of clips) c._n = norm((c.text || '') + ' ' + (c.files || []).join(' ') + ' ' + appName(c.app) + ' ' + c.kind);
    $('#cPrompts').textContent = fmtN(prompts.length);
    $('#cClips').textContent = fmtN(clips.length);
    renderList();

    // The open prompt changed (you are still typing it in the other app): reload it, unless you are editing here.
    if (detail && detail.dk === 'prompt') {
      const row = prompts.find((p) => p.id === detail.id);
      if (row && row.updated !== loadedUpdated && !edited && document.activeElement?.id !== 'dt') send('getPrompt', { id: row.id });
      if (row && row.pinned !== detail.pinned) { detail.pinned = row.pinned; renderTools(); }
    } else if (detail && detail.dk === 'clip') {
      const row = clips.find((c) => c.id === detail.id);
      if (row && row.pinned !== detail.pinned) { detail.pinned = row.pinned; renderTools(); }
    }
  }

  const matches = (it) => tokens.every((t) => it._n.includes(t));

  function filtered(which) {
    const arr = (which === 'prompts' ? prompts : clips).filter(matches);
    const key = which === 'prompts' ? 'updated' : 'time';
    return arr.sort((a, b) => (b.pinned - a.pinned) || (b[key] - a[key]));
  }

  // ---------- list ----------
  function renderList() {
    const items = filtered(tab);
    visible = items.slice(0, limit);
    if (!visible.some((i) => i.id === sel[tab])) sel[tab] = visible[0] ? visible[0].id : null;

    if (!items.length) {
      list.innerHTML = emptyList();
      showDetail(null);
      return;
    }

    let html = '', group = null;
    for (const it of visible) {
      const t = tab === 'prompts' ? it.updated : it.time;
      const g = it.pinned ? 'Fixados' : dayLabel(t);
      if (g !== group) { html += `<div class="group-h">${g}</div>`; group = g; }
      html += tab === 'prompts' ? promptRow(it) : clipRow(it);
    }
    if (items.length > visible.length)
      html += `<button class="more" type="button" data-more>Mostrar mais ${fmtN(Math.min(200, items.length - visible.length))} de ${fmtN(items.length - visible.length)}</button>`;
    list.innerHTML = html;

    const cur = detail && detail.id;
    if (sel[tab] !== cur) openSelected();
  }

  function promptRow(p) {
    return `<div class="item${p.id === sel.prompts ? ' sel' : ''}" data-id="${p.id}" role="option">
      <div class="item-top">${avatar(p)}${appLabel(p)}<span>${rel(p.updated)}</span><span class="spacer"></span>${p.pinned ? ic('pinf', 'pin') : ''}</div>
      <div class="preview">${snippet(p.text)}</div>
      <div class="meta"><span>${fmtN(p.len)} car.</span>${p.count > 1 ? `<span>${p.count} versões</span>` : ''}</div>
    </div>`;
  }

  function clipRow(c) {
    const kindIcon = c.kind === 'image' ? 'image' : c.kind === 'files' ? 'folder' : 'text';
    let body;
    if (c.kind === 'image') body = `<img class="thumb" loading="lazy" src="clip/${c.id}.png" alt="">`;
    else if (c.kind === 'files') body = `<div class="preview">${hl((c.files || []).map((f) => f.split('\\').pop()).join(', '))}</div>`;
    else body = `<div class="preview">${snippet(c.text)}</div>`;
    const meta = c.kind === 'image' ? `${c.w} × ${c.h}` : c.kind === 'files' ? `${(c.files || []).length} arquivo${(c.files || []).length === 1 ? '' : 's'}` : `${fmtN(c.len)} car.`;
    return `<div class="item${c.id === sel.clips ? ' sel' : ''}" data-id="${c.id}" role="option">
      <div class="item-top">${avatar(c, `<span class="av">${ic(kindIcon)}</span>`)}${appLabel(c)}<span>${rel(c.time)}</span><span class="spacer"></span>${c.pinned ? ic('pinf', 'pin') : ''}</div>
      ${body}
      <div class="meta"><span>${meta}</span></div>
    </div>`;
  }

  function emptyList() {
    if (query) {
      const other = tab === 'prompts' ? 'clips' : 'prompts';
      const n = filtered(other).length;
      const tip = n ? `Tem ${fmtN(n)} em ${other === 'clips' ? 'Copiados' : 'Prompts'}. Ctrl+Tab troca de aba.` : 'Tente outra palavra.';
      return `<div class="empty-state"><div class="big">${ic('search')}</div><h3>Nada com “${esc(query)}”</h3><p>${tip}</p></div>`;
    }
    if (tab === 'prompts')
      return `<div class="empty-state"><div class="big">${ic('inbox')}</div><h3>Nada guardado ainda</h3>
        <p>${S.paused ? 'A captura está pausada. Clique em “Pausado”, lá em cima, pra voltar a guardar.' : 'Escreva num app de IA, como o Claude ou o ChatGPT, e o texto aparece aqui. Se apagar sem querer, é só voltar e colar.'}</p></div>`;
    return `<div class="empty-state"><div class="big">${ic('clip')}</div><h3>Nada copiado ainda</h3>
      <p>${S.captureClipboard === false ? 'Guardar o Ctrl+C está desligado nos ajustes.' : 'O que você copiar com Ctrl+C aparece aqui: texto, imagens e arquivos.'}</p></div>`;
  }

  function select(id, scroll = true) {
    if (!id) return;
    sel[tab] = id;
    for (const el of list.querySelectorAll('.item.sel')) el.classList.remove('sel');
    const el = list.querySelector(`.item[data-id="${id}"]`);
    if (el) { el.classList.add('sel'); if (scroll) el.scrollIntoView({ block: 'nearest' }); }
    openSelected();
  }

  function move(delta) {
    if (!visible.length) return;
    let i = visible.findIndex((x) => x.id === sel[tab]);
    i = Math.max(0, Math.min(visible.length - 1, (i < 0 ? 0 : i) + delta));
    select(visible[i].id);
  }

  // ---------- detail ----------
  function openSelected() {
    const id = sel[tab];
    if (!id) { showDetail(null); return; }
    edited = false;
    if (tab === 'prompts') {
      const row = prompts.find((p) => p.id === id);
      if (!row) return;
      // Draws right away with what the list has; the full versions arrive next.
      showDetail({ dk: 'prompt', id, app: row.app, via: row.via, icon: row.icon, title: row.title, created: row.created, updated: row.updated, pinned: row.pinned,
        versions: [{ t: row.updated, text: row.text }], best: 0, peak: 0, partial: true });
      send('getPrompt', { id });
    } else {
      const row = clips.find((c) => c.id === id);
      if (!row) return;
      showDetail({ ...row, dk: 'clip', partial: true });
      send('getClip', { id });
    }
  }

  function showDetail(d) {
    detail = d;
    det.className = 'detail';
    if (!d) {
      det.classList.add('empty');
      const has = (tab === 'prompts' ? prompts : clips).length > 0;
      det.innerHTML = `<div class="empty-state"><div class="big">${ic('history')}</div>
        <h3>${has ? 'Escolha um item' : 'Seus prompts ficam aqui'}</h3>
        <p>${has ? 'Use as setas pra navegar e Enter pra colar no app em que você estava.' : `Abra esta janela com ${esc(S.hotkey || 'o atalho')} de qualquer lugar.`}</p></div>`;
      return;
    }
    if (d.dk === 'prompt') return renderPrompt(d);
    renderClip(d);
  }

  function head(avatar, title, sub) {
    return `<div class="d-head">${avatar}
      <div class="grow"><div class="d-title">${title}</div><div class="d-sub">${sub}</div></div>
      <div class="d-tools" id="tools"></div></div>`;
  }

  function renderTools() {
    const t = $('#tools');
    if (!t || !detail) return;
    t.innerHTML = `<button class="icon-btn${detail.pinned ? ' on' : ''}" type="button" data-act="pin" title="${detail.pinned ? 'Desafixar' : 'Fixar'} (Ctrl+P)" aria-label="Fixar">${ic(detail.pinned ? 'pinf' : 'pin')}</button>
      <button class="icon-btn danger" type="button" data-act="delete" title="Apagar (Del)" aria-label="Apagar">${ic('delete')}</button>`;
  }

  function actions(hint) {
    return `<div class="d-actions">
      <button class="btn primary" type="button" data-act="paste">${ic('paste')}Colar no app <kbd>↵</kbd></button>
      <button class="btn" type="button" data-act="copy">${ic('copy')}Copiar <kbd>Shift ↵</kbd></button>
      <span class="hint">${hint}</span></div>`;
  }

  function renderPrompt(d) {
    const n = d.versions.length;
    vIdx = Math.min(d.best, n - 1);
    const sub = [d.via ? `via ${esc(d.via)}` : '', d.title && d.title !== d.app ? esc(d.title) : '', `começou ${whenFull(d.created)}`].filter(Boolean).join(' · ');
    det.innerHTML = head(avatar(d), esc(appName(d.app)), sub) +
      `<div class="versions">
        ${n > 1 ? `<div class="range-wrap">
          <button class="icon-btn" type="button" data-act="prev" title="Versão anterior (Alt+←)" aria-label="Versão anterior">${ic('left')}</button>
          <input type="range" id="vr" min="0" max="${n - 1}" step="1" value="${vIdx}" aria-label="Versão">
          <button class="icon-btn" type="button" data-act="next" title="Próxima versão (Alt+→)" aria-label="Próxima versão">${ic('right')}</button>
        </div>` : ''}
        <span class="v-label" id="vl"></span>
        <button class="btn ghost" type="button" data-act="peak" id="peakBtn" hidden>${ic('expand')}Maior versão</button>
      </div>
      <textarea class="d-text" id="dt" spellcheck="false"></textarea>` +
      actions('Selecione um trecho pra levar só ele');
    renderTools();
    loadedUpdated = d.updated;
    setVersion(vIdx, true);
  }

  function setVersion(i, force) {
    if (!detail || detail.dk !== 'prompt') return;
    const n = detail.versions.length;
    i = Math.max(0, Math.min(n - 1, i));
    if (i === vIdx && !force) return;
    vIdx = i;
    edited = false;
    const v = detail.versions[i];
    const ta = $('#dt');
    ta.value = v.text;
    ta.scrollTop = 0;
    const r = $('#vr');
    if (r) { r.value = i; r.style.setProperty('--p', n > 1 ? (i / (n - 1)) * 100 + '%' : '100%'); }
    let chips = '';
    if (n > 1 && i === detail.best) chips += ' <span class="chip">sugerida</span>';
    if (n > 1 && i === detail.peak && detail.peak !== detail.best) chips += ' <span class="chip neutral">maior</span>';
    $('#vl').innerHTML = (n > 1 ? `Versão <b>${i + 1}</b> de ${n} · ` : '') + `${whenFull(v.t)} · ${fmtN(v.text.length)} caracteres${chips}`;
    const pb = $('#peakBtn');
    if (pb) pb.hidden = !(n > 1 && detail.peak !== i);
  }

  function renderClip(d) {
    det.classList.add('clip');
    const name = esc(appName(d.app));
    if (d.kind === 'image') {
      det.innerHTML = head(avatar(d, `<span class="av">${ic('image')}</span>`), 'Imagem copiada', `de ${name} · ${whenFull(d.time)} · ${d.w} × ${d.h}`) +
        `<div class="d-scroll"><img src="clip/${d.id}.png" alt="Imagem copiada"></div>` + actions('Cola a imagem do jeito que você copiou');
    } else if (d.kind === 'files') {
      const files = d.files || [];
      det.innerHTML = head(avatar(d, `<span class="av">${ic('folder')}</span>`), files.length === 1 ? 'Arquivo copiado' : `${files.length} arquivos copiados`, `de ${name} · ${whenFull(d.time)}`) +
        `<div class="d-scroll">${files.map((f) => `<div class="file">${ic('file')}<span>${esc(f)}</span></div>`).join('')}</div>` +
        actions('Cola os arquivos, como no Explorador');
    } else {
      det.innerHTML = head(avatar(d, `<span class="av">${ic('text')}</span>`), 'Texto copiado', `de ${name} · ${whenFull(d.time)} · ${fmtN((d.text || '').length)} caracteres`) +
        `<textarea class="d-text" id="dt" spellcheck="false"></textarea>` + actions('Selecione um trecho pra levar só ele');
      $('#dt').value = d.text || '';
      // Looks like code (indented lines + symbols): monospaced font.
      if (/^(\t| {2,})\S/m.test(d.text || '') && /[{};=<>]/.test(d.text || '')) $('#dt').classList.add('mono');
    }
    renderTools();
  }

  // ---------- actions ----------
  function doPaste(copyOnly) {
    if (!detail) return;
    const cmd = copyOnly ? 'copy' : 'paste';
    const ta = $('#dt');
    if (ta) {
      const t = ta.selectionEnd > ta.selectionStart ? ta.value.slice(ta.selectionStart, ta.selectionEnd) : ta.value;
      if (!t) return;
      send(cmd, { text: t });
    } else send(cmd, { id: detail.id });
  }

  function act(a) {
    if (!detail && a !== 'more') return;
    switch (a) {
      case 'paste': doPaste(false); break;
      case 'copy': doPaste(true); break;
      case 'pin':
        detail.pinned = !detail.pinned;
        renderTools();
        send('pin', { id: detail.id });
        toast(detail.pinned ? 'Fixado. Não some quando o PC desliga.' : 'Desafixado');
        break;
      case 'delete': {
        const i = visible.findIndex((x) => x.id === detail.id);
        const next = visible[i + 1] || visible[i - 1];
        const id = detail.id;
        if (tab === 'prompts') prompts = prompts.filter((p) => p.id !== id); else clips = clips.filter((c) => c.id !== id);
        sel[tab] = next ? next.id : null;
        detail = null;
        renderList();
        send('delete', { id });
        break;
      }
      case 'prev': setVersion(vIdx - 1); break;
      case 'next': setVersion(vIdx + 1); break;
      case 'peak': if (detail.dk === 'prompt') setVersion(detail.peak); break;
    }
  }

  let toastTimer;
  function toast(text) {
    const t = $('#toast');
    t.textContent = text;
    t.classList.add('on');
    clearTimeout(toastTimer);
    toastTimer = setTimeout(() => t.classList.remove('on'), 1800);
  }

  function setTab(t) {
    if (t === tab) return;
    tab = t;
    limit = 200;
    for (const b of document.querySelectorAll('.tab')) b.classList.toggle('on', b.dataset.tab === tab);
    detail = null;
    list.scrollTop = 0;
    renderList();
  }

  function setQuery(v) {
    query = v.trim();
    tokens = norm(query).split(/\s+/).filter(Boolean);
    if (qInput.value !== v) qInput.value = v;
    limit = 200;
    list.scrollTop = 0;
    sel[tab] = null;
    renderList();
  }

  function focusSearch(selectAll) {
    qInput.focus();
    if (selectAll) qInput.select();
  }

  // ---------- settings ----------
  function applyState(m) {
    S = m;
    document.documentElement.classList.toggle('dark', m.theme !== 'light');
    const st = $('#status');
    st.classList.toggle('paused', !!m.paused);
    $('#statusText').textContent = m.paused ? 'Pausado' : 'Guardando';
    st.title = m.paused ? 'Captura pausada. Clique pra voltar a guardar.' : 'Guardando o que você escreve. Clique pra pausar.';
    $('#last').textContent = m.lastSeen ? `Último campo lido: ${m.lastSeen}` : '';
    $('#ver').textContent = m.version || '';
    for (const sw of document.querySelectorAll('[data-setting]')) sw.checked = !!m[sw.dataset.setting];
    for (const b of document.querySelectorAll('#theme button')) b.classList.toggle('on', b.dataset.theme === (m.theme || 'dark'));
    const hk = $('#hk');
    if (hk) hk.innerHTML = `<kbd>${esc((m.hotkey || '').replace(/\+/g, ' '))}</kbd> abre`;
    if (!detail) showDetail(null);
  }

  function openSheet() { $('#sheet').hidden = false; $('#scrim').hidden = false; $('#btnClose').focus(); }
  function closeSheet() { $('#sheet').hidden = true; $('#scrim').hidden = true; resetClear(); qInput.focus(); }

  let clearArmed = false, clearTimer;
  function resetClear() {
    clearArmed = false;
    $('#btnClear').classList.remove('confirm');
    $('#clearLabel').textContent = 'Limpar histórico';
    $('#clearHint').textContent = 'Os itens fixados ficam.';
  }

  // ---------- events ----------
  list.addEventListener('click', (e) => {
    if (e.target.closest('[data-more]')) { limit += 200; renderList(); return; }
    const it = e.target.closest('.item');
    if (it) select(it.dataset.id, false);
  });
  list.addEventListener('dblclick', (e) => { if (e.target.closest('.item')) doPaste(false); });
  list.addEventListener('scroll', () => {
    const o = Math.min(1, list.scrollTop / 24);
    for (const l of document.querySelectorAll('#fade i')) l.style.opacity = o;
  }, { passive: true });

  det.addEventListener('click', (e) => { const b = e.target.closest('[data-act]'); if (b) act(b.dataset.act); });
  det.addEventListener('input', (e) => {
    if (e.target.id === 'vr') setVersion(+e.target.value);
    else if (e.target.id === 'dt') edited = true;
  });

  for (const b of document.querySelectorAll('.tab')) b.addEventListener('click', () => setTab(b.dataset.tab));
  qInput.addEventListener('input', () => setQuery(qInput.value));
  $('#status').addEventListener('click', () => send('pause'));
  $('#btnSettings').addEventListener('click', openSheet);
  $('#btnClose').addEventListener('click', closeSheet);
  $('#scrim').addEventListener('click', closeSheet);
  for (const sw of document.querySelectorAll('[data-setting]'))
    sw.addEventListener('change', () => send('setting', { name: sw.dataset.setting, value: sw.checked }));
  for (const b of document.querySelectorAll('#theme button'))
    b.addEventListener('click', () => {
      document.documentElement.classList.toggle('dark', b.dataset.theme !== 'light');
      send('setting', { name: 'theme', value: b.dataset.theme });
    });
  $('#btnApps').addEventListener('click', () => send('openSettings'));
  $('#btnData').addEventListener('click', () => send('openData'));
  $('#btnClear').addEventListener('click', () => {
    if (!clearArmed) {
      clearArmed = true;
      $('#btnClear').classList.add('confirm');
      $('#clearLabel').textContent = 'Clique de novo pra apagar';
      $('#clearHint').textContent = 'Apaga prompts e copiados. Os fixados ficam.';
      clearTimeout(clearTimer);
      clearTimer = setTimeout(resetClear, 4000);
      return;
    }
    resetClear();
    send('clear');
    toast('Histórico limpo');
  });
  $('#credit').addEventListener('click', (e) => { e.preventDefault(); send('openUrl', { url: 'https://coleoni.com' }); });

  document.addEventListener('keydown', (e) => {
    const id = e.target && e.target.id;
    const inText = id === 'dt', inSearch = id === 'q';
    const k = e.key, low = k.length === 1 ? k.toLowerCase() : k;

    if (!$('#sheet').hidden) {
      if (k === 'Escape') { e.preventDefault(); closeSheet(); }
      return;
    }
    if (k === 'Escape') {
      e.preventDefault();
      if (inText) { qInput.focus(); return; }
      if (query) { setQuery(''); return; }
      send('hide');
      return;
    }
    if (e.ctrlKey && !e.altKey && low === 'f') { e.preventDefault(); focusSearch(true); return; }
    if (e.ctrlKey && low === 'p') { e.preventDefault(); act('pin'); return; }
    if (e.ctrlKey && k === '1') { e.preventDefault(); setTab('prompts'); return; }
    if (e.ctrlKey && k === '2') { e.preventDefault(); setTab('clips'); return; }
    if (e.ctrlKey && k === 'Tab') { e.preventDefault(); setTab(tab === 'prompts' ? 'clips' : 'prompts'); return; }
    if (e.ctrlKey && k === ',') { e.preventDefault(); openSheet(); return; }
    if (e.altKey && (k === 'ArrowLeft' || k === 'ArrowRight')) { e.preventDefault(); setVersion(vIdx + (k === 'ArrowLeft' ? -1 : 1)); return; }
    if (k === 'Enter') {
      if (inText) { if (e.ctrlKey) { e.preventDefault(); doPaste(e.shiftKey); } return; }
      if (e.target.closest && e.target.closest('button') && !inSearch) return;
      e.preventDefault(); doPaste(e.shiftKey); return;
    }
    if (inText) return;
    if (k === 'ArrowDown' || k === 'ArrowUp') { e.preventDefault(); move(k === 'ArrowDown' ? 1 : -1); return; }
    if (k === 'PageDown' || k === 'PageUp') { e.preventDefault(); move(k === 'PageDown' ? 8 : -8); return; }
    if (!inSearch && (k === 'Home' || k === 'End')) { e.preventDefault(); move(k === 'Home' ? -1e6 : 1e6); return; }
    if (k === 'Delete' && !(inSearch && qInput.value)) { e.preventDefault(); act('delete'); return; }
    if (e.ctrlKey && low === 'c' && !(inSearch && qInput.selectionEnd > qInput.selectionStart) && !String(window.getSelection())) {
      e.preventDefault(); doPaste(true); return;
    }
    // Typing anywhere goes to the search box.
    if (!inSearch && k.length === 1 && !e.ctrlKey && !e.altKey && !e.metaKey) focusSearch(false);
  });

  // ---------- messages from the app ----------
  if (host) host.addEventListener('message', (e) => {
    const m = e.data;
    switch (m.type) {
      case 'state': applyState(m); break;
      case 'data': setData(m); break;
      case 'prompt':
        if (detail && detail.id === m.id && tab === 'prompts') {
          const keep = detail.partial ? null : vIdx;
          const wasLatest = !detail.partial && vIdx === detail.versions.length - 1;
          showDetail({ ...m, dk: 'prompt' });
          // If you were looking at an older version, stay on it.
          if (keep !== null && !wasLatest && keep < m.versions.length) setVersion(keep, true);
        }
        break;
      case 'clip':
        if (detail && detail.id === m.id && tab === 'clips') showDetail({ ...m, dk: 'clip' });
        break;
      case 'shown':
        closeSheetSilently();
        limit = 200;
        list.scrollTop = 0;
        sel[tab] = null;
        renderList();
        focusSearch(true);
        break;
      case 'toast': toast(m.text); break;
    }
  });

  function closeSheetSilently() { $('#sheet').hidden = true; $('#scrim').hidden = true; resetClear(); }

  // Footer: the open shortcut goes first.
  $('.keys').insertAdjacentHTML('afterbegin', '<span id="hk"></span>');

  showDetail(null);
  send('ready');
  focusSearch(false);
})();
