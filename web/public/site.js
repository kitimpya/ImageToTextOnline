const $ = (s, e = document) => e.querySelector(s), $$ = (s, e = document) => [...e.querySelectorAll(s)], SHOW = { KES: 'Ksh 200', USD: '$2' };
// ---------- the way through the website ----------
// Counts pages and clicks for the shop's own statistics. What people type is never sent. It stays off when the browser asks not to be followed, and in Europe.
const step = (() => {
  if (navigator.globalPrivacyControl || navigator.doNotTrack === '1' || /^(Europe|Arctic)\/|^Atlantic\/(Reykjavik|Canary|Madeira|Azores|Faroe)|^Asia\/(Nicosia|Famagusta)/.test(Intl.DateTimeFormat().resolvedOptions().timeZone || '') || !crypto.randomUUID) return Object.assign(() => { }, { id: () => undefined });
  const q = new URLSearchParams(location.search), page = location.pathname.replace(/(.)\/+$/, '$1'), host = u => { try { return new URL(u).hostname; } catch { return ''; } }; let s = null, line = [], wait = 0, from = performance.now(), deep = 0;
  try { s = JSON.parse(sessionStorage.getItem('visit')); } catch { } const ref = host(document.referrer), fresh = !s || Date.now() - s.t > 18e5 || q.get('utm_source') && q.get('utm_source') !== s.s;
  if (fresh) { let old = false; try { old = !!localStorage.getItem('seen'); localStorage.setItem('seen', '1'); } catch { } s = { v: crypto.randomUUID(), r: ref === location.hostname ? '' : ref, s: q.get('utm_source') || (q.get('fbclid') ? 'facebook' : ''), c: q.get('utm_campaign') || '', o: old }; }
  const hold = () => { s.t = Date.now(); try { sessionStorage.setItem('visit', JSON.stringify(s)); } catch { } };
  const send = b => { if (!navigator.sendBeacon?.('/api/step', b)) fetch('/api/step', { method: 'POST', body: b, keepalive: true }).catch(() => { }); };
  // a message sent while the page closes can get lost, so the next page sends it once more; the shop counts it once
  const go = last => { clearTimeout(wait); wait = 0; if (!line.length) return; const now = Date.now(), b = { n: crypto.randomUUID(), v: s.v, r: s.r, s: s.s, c: s.c, o: s.o, e: line.map(({ t, ...e }) => ({ ...e, a: now - t })) }; line = []; hold(); send(JSON.stringify(b)); if (last === true) try { sessionStorage.setItem('left', JSON.stringify({ now, b })); } catch { } };
  try { const l = JSON.parse(sessionStorage.getItem('left')); sessionStorage.removeItem('left'); if (l) send(JSON.stringify({ ...l.b, e: l.b.e.map(e => ({ ...e, a: e.a + Date.now() - l.now })) })); } catch { }
  const add = (k, d) => { line.push({ k, p: page, d, t: Date.now() }); wait ||= setTimeout(() => go(), 2500); }, once = new Set(), act = (name, d = '') => { const x = name + '|' + d; if (once.has(x) || once.size > 40) return; once.add(x); add('act', x); };
  hold(); add('view'); setTimeout(() => go(), 400); const look = () => { deep = Math.max(deep, Math.round((scrollY + innerHeight) / Math.max(1, document.documentElement.scrollHeight) * 100)); }; addEventListener('scroll', look, { passive: true });
  let away = false; const part = () => { if (away) return; away = true; look(); add('leave', Math.min(1800, Math.round((performance.now() - from) / 1000)) + ' ' + Math.min(100, deep)); go(true); };
  addEventListener('pagehide', part); document.addEventListener('visibilitychange', () => { if (document.visibilityState !== 'visible') return part(); away = false; from = performance.now(); });
  document.addEventListener('click', e => { const b = e.target.closest?.('main a.btn, main a.ghost, main a.tool, header a.get, a.bar, .plans a.line'); if (b && !b.closest('.maker')) act('click', b.textContent.trim().replace(/\s+/g, ' ').slice(0, 50)); });
  document.addEventListener('toggle', e => { if (e.target.open && e.target.closest('.qa')) act('question', $('summary', e.target).textContent.slice(0, 80)); }, true);
  document.addEventListener('change', e => { if (e.target.type === 'file') act('free tool', 'file chosen'); });
  document.addEventListener('input', e => { if (e.target.type === 'email' && e.target.closest('[data-buy]')) act('email', 'typed'); });
  addEventListener('panda-step', e => act(e.detail[0], e.detail[1]));
  const buy = $('.price#buy, .till'); if (buy && 'IntersectionObserver' in window) { const o = new IntersectionObserver(l => { if (l.some(x => x.isIntersecting)) { o.disconnect(); act('price', 'seen'); } }, { threshold: .25 }); o.observe(buy); }
  return Object.assign(act, { id: () => s.v, go });
})();

// ---------- price ----------
const keep = { get() { try { return localStorage.getItem('currency'); } catch { return null; } }, set(v) { try { localStorage.setItem('currency', v); } catch { } } };
const zone = Intl.DateTimeFormat().resolvedOptions().timeZone || '';
let currency = { KES: 'KES', USD: 'USD' }[new URLSearchParams(location.search).get('currency')?.toUpperCase()] || keep.get() || (zone === 'Africa/Nairobi' ? 'KES' : 'USD'); if (!SHOW[currency]) currency = 'KES';
function price() { $$('[data-price]').forEach(e => e.textContent = SHOW[currency]); $$('input[name=currency]').forEach(i => i.checked = i.value === currency); }
$$('input[name=currency]').forEach(i => i.addEventListener('change', () => { currency = i.value; keep.set(currency); price(); })); price();

const asked = new URLSearchParams(location.search).get('currency')?.toUpperCase() === 'USD';   // lets the sandbox tester open /checkout?currency=usd
if ($('[data-buy]') && !asked) fetch('/api/shop').then(r => r.json()).then(s => { if (s.dollars) return; currency = 'KES'; $$('.pay').forEach(p => p.hidden = true); $$('.till form h2').forEach((h, i) => i ? h.textContent = 'Where should we send it?' : h.hidden = true); price(); }).catch(() => { });

async function send(form, url, body) {
  const b = $('button[type=submit]', form), o = $('.oops', form), was = b.innerHTML; o.hidden = true; b.disabled = true; b.textContent = 'One moment…';
  try { const r = await fetch(url, { method: 'POST', headers: { 'content-type': 'application/json' }, body: JSON.stringify(body) }), j = await r.json().catch(() => ({})); if (!r.ok) throw new Error(j.error || ([404, 405].includes(r.status) ? 'Buying is not open yet. Please try again a little later.' : '') || 'That did not work. Please try again.'); return j; }
  catch (e) { o.textContent = e instanceof TypeError ? 'You seem to be offline. Check your connection and try again.' : e.message; o.hidden = false; b.innerHTML = was; b.disabled = false; price(); return null; }
}
$$('[data-buy]').forEach(f => f.addEventListener('submit', async e => { e.preventDefault(); window.gtag?.('event', 'begin_checkout', { currency, value: currency === 'KES' ? 200 : 2 }); const q = new URLSearchParams(location.search), j = await send(f, '/api/checkout', { email: f.email.value, currency, source: q.get('utm_source') || document.referrer, visit: step.id() }); if (j?.url) location.href = j.url; if (j?.paddle) try { await tillOpen(j.paddle); again(f); } catch { again(f, 'The payment window could not be opened. Turn off your ad blocker for this page and try again.'); } }));
// ---------- Paddle, for dollar payments ----------
const again = (f, m) => { const b = $('button[type=submit]', f), o = $('.oops', f); b.disabled = false; b.textContent = 'Pay $2'; if (m) { o.textContent = m; o.hidden = false; } };
let till; const tillLoad = c => till ||= new Promise((ok, no) => { const s = document.createElement('script'); s.src = 'https://cdn.paddle.com/paddle/v2/paddle.js'; s.onload = () => { if (c.test) Paddle.Environment.set('sandbox'); Paddle.Initialize({ token: c.token, checkout: { settings: { displayMode: 'overlay', theme: document.documentElement.dataset.theme === 'dark' ? 'dark' : 'light', locale: 'en' } } }); ok(); }; s.onerror = () => { till = null; no(new Error('blocked')); }; document.head.append(s); });
async function tillOpen(c) { await tillLoad(c); Paddle.Checkout.open({ transactionId: c.transaction, customer: { email: c.email }, settings: { allowLogout: false, successUrl: c.done } }); }
if (new URLSearchParams(location.search).get('_ptxn')) fetch('/api/paddle').then(r => r.json()).then(c => c.token && tillLoad(c)).catch(() => { });   // a payment link made by Paddle opens by itself
addEventListener('pageshow', e => { if (e.persisted) location.reload(); });
$$('[data-again]').forEach(f => f.addEventListener('submit', async e => { e.preventDefault(); const j = await send(f, '/api/resend', { email: f.email.value }); if (j) { const p = document.createElement('p'); p.setAttribute('role', 'status'); p.textContent = 'If this address has an order, the link is on its way. Check your spam folder too.'; f.replaceWith(p); } }));

// ---------- on a phone: send the link to a computer ----------
// The app needs Windows, so people on a phone or tablet can email themselves the page they are reading.
if (/Android|iPhone|iPad|iPod/.test(navigator.userAgent) || /Macintosh/.test(navigator.userAgent) && navigator.maxTouchPoints > 1) {
  const page = location.pathname.replace(/(.)\/+$/, '$1'); let k = 0;
  const put = (at, where) => { if (!at) return; const id = 'later' + ++k, d = document.createElement('div'); d.className = 'later'; d.innerHTML = `<button type="button" class="ghost" aria-expanded="false" aria-controls="${id}">Email me the link for my computer</button><form id="${id}" class="buy" hidden><p>The app is for Windows. We send one email with the link, to open on your computer.</p><div class="field"><label class="sr" for="${id}e">Your email address</label><input id="${id}e" type="email" name="email" placeholder="Your email address" autocomplete="email" inputmode="email" required maxlength="254"><button type="submit">Send the link</button></div><p class="oops" role="alert" hidden></p></form>`; at.insertAdjacentElement(where, d);
    const b = $('button', d), f = $('form', d); b.onclick = () => { const on = f.hidden; f.hidden = !on; b.setAttribute('aria-expanded', on); if (on) { f.email.focus({ preventScroll: true }); f.scrollIntoView({ block: 'center' }); step('later', 'opened'); } };
    f.addEventListener('submit', async e => { e.preventDefault(); if (!await send(f, '/api/later', { email: f.email.value, page, currency })) return; step('later', 'sent'); const p = document.createElement('p'); p.setAttribute('role', 'status'); p.className = 'sentit'; p.textContent = 'Sent. Open the email on your Windows computer. If you do not see it, check your spam folder.'; d.replaceChildren(p); }); };
  put($('.home-top .acts'), 'afterend'); $$('form[data-buy]').forEach(f => put(f, 'afterend'));
}

// ---------- after paying ----------
const order = $('#order');
if (order) {
  const ref = new URLSearchParams(location.search).get('reference') || new URLSearchParams(location.search).get('trxref'); let n = 0; const say = (h, p) => { $('h1', order).textContent = h; $('p', order).textContent = p; };
  const look = async () => {
    try {
      const r = await fetch('/api/order?reference=' + encodeURIComponent(ref || '')), j = await r.json();
      if (r.status === 404) return say('We could not find this order', 'If you have paid, your download is on its way by email. You can also use Find my download below.');
      if (j.status === 'paid') {
        say('Your panda is ready', j.emailed ? `We also sent the link to ${j.email}, so you can open it on your Windows computer.` : 'Download it now. The email may take a few more minutes.');
        const a = document.createElement('a'); a.className = 'btn'; a.href = j.download; a.textContent = 'Download for Windows'; const l = document.createElement('ol'); l.innerHTML = '<li>Open the file on your Windows computer, then click <b>Install</b> and <b>Finish</b>.</li><li>If Windows says it protected your PC, click <b>More info</b>, then <b>Run anyway</b>. This appears because the app is new.</li><li>The launcher opens. Click <b>Install</b> to get your panda.</li>'; order.append(a, l); return;
      }
      if (j.state === 'failed' || j.state === 'abandoned' && n > 4) { say('The payment did not go through', 'Nothing was charged for this order. You can try again.'); const a = document.createElement('a'); a.className = 'btn'; a.href = '/checkout'; a.textContent = 'Try again'; order.append(a); return; }
    } catch { }
    if (++n < 40) setTimeout(look, n < 10 ? 3000 : 8000); else say('Still waiting for your payment', 'You can close this page. The download comes to your email as soon as the payment arrives.');
  }; look();
}

// ---------- tools, photo comparison and signature ----------
$$('[data-show]').forEach(b => b.addEventListener('click', () => { $$('[data-show]').forEach(x => x.setAttribute('aria-pressed', x === b)); $$('#grid li').forEach(l => l.hidden = b.dataset.show !== 'all' && l.dataset.for !== b.dataset.show); }));
const cmp = $('#cmp'); if (cmp) $('input', cmp).addEventListener('input', e => cmp.style.setProperty('--x', e.target.value + '%'));
if ($('#today')) $('#today').textContent = 'Date: ' + new Date().toLocaleDateString('en-GB', { day: 'numeric', month: 'long', year: 'numeric' });
if ($('#clock')) { const t = () => { const d = new Date(); $('#clock').textContent = d.toLocaleTimeString('en-GB', { hour: '2-digit', minute: '2-digit' }) + '\n' + d.toLocaleDateString('en-GB'); }; t(); setInterval(t, 20000); }
const ink = $('#ink'); if (ink) {
  const c = ink.getContext('2d'), wipe = $('#wipe'); let last, mid, w = 3; const fit = () => { const r = ink.getBoundingClientRect(), k = Math.min(3, devicePixelRatio || 1); ink.width = ink.offsetWidth * k; ink.height = ink.offsetHeight * k; c.scale(k, k); c.lineCap = c.lineJoin = 'round'; c.strokeStyle = c.fillStyle = '#1d3fbf'; wipe.hidden = true; }; let sample = 0; fit(); let wide = innerWidth; addEventListener('resize', () => { if (innerWidth !== wide) { wide = innerWidth; fit(); } });
  const at = e => ({ x: e.offsetX, y: e.offsetY, t: e.timeStamp }); ink.addEventListener('pointerdown', e => { ink.setPointerCapture(e.pointerId); if (sample) { cancelAnimationFrame(sample); sample = 0; fit(); } last = mid = at(e); w = 3; c.beginPath(); c.arc(last.x, last.y, 1.5, 0, 7); c.fill(); wipe.hidden = false; });
  ink.addEventListener('pointermove', e => { if (!last) return; for (const q of e.getCoalescedEvents?.() || [e]) { const p = q === e ? at(e) : { x: last.x + (q.clientX - e.clientX) + (e.offsetX - last.x), y: last.y + (q.clientY - e.clientY) + (e.offsetY - last.y), t: q.timeStamp }, d = Math.hypot(p.x - last.x, p.y - last.y); if (d < 1) continue; const v = d / Math.max(1, p.t - last.t), m = { x: (last.x + p.x) / 2, y: (last.y + p.y) / 2 }; w += (Math.max(1.3, 4.2 / (1 + v)) - w) * .3; c.lineWidth = w; c.beginPath(); c.moveTo(mid.x, mid.y); c.quadraticCurveTo(last.x, last.y, m.x, m.y); c.stroke(); last = p; mid = m; } });
  for (const n of ['pointerup', 'pointercancel']) ink.addEventListener(n, () => last = null); wipe.onclick = fit;
  // an example signs itself once, and disappears as soon as someone starts to draw
  const show = () => { const W = Math.min(300, ink.offsetWidth * .55), x0 = 78, y0 = ink.offsetHeight - 62, all = matchMedia('(prefers-reduced-motion:reduce)').matches; let i = 0; const pt = k => { const t = k / 150; return { x: x0 + t * W + 17 * Math.sin(k / 7.5), y: y0 - Math.sin(k / 9) * (46 - t * 30) * (k < 40 ? 1.15 : .8) }; }; const step = () => { for (let n = 0; n < (all ? 150 : 2) && i < 150; n++, i++) { const a = pt(i), b = pt(i + 1); c.lineWidth = 2.3 + 1.1 * Math.sin(i / 9 + 1); c.beginPath(); c.moveTo(a.x, a.y); c.lineTo(b.x, b.y); c.stroke(); } sample = i < 150 ? requestAnimationFrame(step) : -1; }; sample = requestAnimationFrame(step); };
  const eye = new IntersectionObserver(l => { if (l.some(x => x.isIntersecting)) { eye.disconnect(); if (!last && wipe.hidden) show(); } }, { threshold: .6 }); eye.observe(ink);
}
const bar = $('#bar'); if (bar && 'IntersectionObserver' in window) { const seen = new Set(), o = new IntersectionObserver(l => { l.forEach(x => x.isIntersecting ? seen.add(x.target) : seen.delete(x.target)); bar.classList.toggle('off', seen.size > 0); }); $$('[data-buy]').forEach(f => o.observe(f)); }

// ---------- the film at the top ----------
const reel = $('#reel');
if (reel) {
  const hold = $('#hold'), loud = $('#loud'), go = () => reel.play().catch(() => { }), show = () => { hold.textContent = reel.paused ? 'Play' : 'Pause'; loud.textContent = reel.muted ? 'Sound on' : 'Sound off'; }; let mine = false;
  if (matchMedia('(prefers-reduced-motion: reduce)').matches || navigator.connection?.saveData) { reel.autoplay = false; reel.pause(); mine = true; }
  loud.addEventListener('click', () => step('video', 'sound')); hold.addEventListener('click', () => { mine = !reel.paused; reel.paused ? go() : reel.pause(); }); loud.addEventListener('click', () => { reel.muted = !reel.muted; if (!reel.muted) { reel.currentTime = 0; mine = false; go(); } show(); });
  ['play', 'pause', 'volumechange'].forEach(n => reel.addEventListener(n, show)); show();
  new IntersectionObserver(([x]) => { if (!x.isIntersecting) reel.pause(); else if (!mine) go(); }, { threshold: .2 }).observe(reel);   // rests while it is out of sight
}
// ---------- the desktop you can play with ----------
if ($('#demo')) {
  const table = '<table><tr><th>Item</th><th>Qty</th><th>Total</th></tr><tr><td>Hammer</td><td>4</td><td>1,400.00</td></tr><tr><td>Drill bits</td><td>12</td><td>1,026.00</td></tr><tr><td>Safety gloves</td><td>6</td><td>720.00</td></tr></table>', sign = '<svg viewBox="0 0 300 96" width="100%" aria-hidden="true"><text x="0" y="16" font-size="15" fill="#1c1b22">The tenant agrees to pay the rent on the</text><text x="0" y="36" font-size="15" fill="#1c1b22">first day of every month.</text><text x="0" y="80" font-size="15" fill="#1c1b22">Tenant</text><path d="M62 78c10-40 28-38 26-12-1 22 14-20 24-18s-2 24 10 22 14-26 24-22 2 22 14 18 10-12 22-14" fill="none" stroke="#1d4ed8" stroke-width="3" stroke-linecap="round"/></svg>';
  const F = [
    { n: 'Prices.jpg', c: '#2f8f3e', t: 'JPG', tools: [['JPG to Excel', 'Prices.xlsx', table, 1], ['Image to Text', 'Prices.txt', 'Hammer 4 1,400.00\nDrill bits 12 1,026.00\nSafety gloves 6 720.00'], ['Image to PDF', 'Prices.pdf', 'Your picture on a clean A4 page.'], ['Image Translator', 'Prices - Swahili.docx', 'Safety gloves\nGlavu za usalama']] },
    { n: 'Letter.png', c: '#2f8f3e', t: 'PNG', tools: [['Image to Text', 'Letter.txt', 'Meeting notes\nThe delivery arrives on Monday morning at nine.\nPlease bring the signed contract and the invoice.'], ['JPG to Word', 'Letter.docx', 'Meeting notes\nThe delivery arrives on Monday morning at nine.'], ['Image to PDF', 'Letter.pdf', 'Your picture on a clean A4 page.'], ['Image Translator', 'Letter - French.docx', 'Meeting notes\nNotes de réunion']] },
    { n: 'Contract.pdf', c: '#dc3545', t: 'PDF', tools: [['Sign PDF', 'Contract - signed.pdf', sign, 1], ['PDF to Word', 'Contract.docx', 'Rental agreement\nThe tenant agrees to pay the rent on the first day of every month.'], ['PDF to JPG', 'Contract.jpg', 'One sharp picture for every page.'], ['PDF to Text', 'Contract.txt', 'Rental agreement\nThe tenant agrees to pay the rent on the first day of every month.']] }];
  const demo = $('#demo'), wheel = $('#wheel'), panda = $('#panda'), slots = $('#slots'), card = $('#card'), hint = $('#hint'), pupil = $('#pupil'); let now = null, timer;
  const G = ['#c9f4d1', '#b3dafb', '#ffc9da', '#d5c1fc'], S = [[-1, -1], [1, -1], [1, 1], [-1, 1]];
  $('#ring').innerHTML = '<circle cx="170" cy="170" r="166" fill="#fafafe"/>' + S.map(([x, y], i) => { const g = 10, r = 154, e = Math.sqrt(r * r - g * g), h = 78, k = Math.sqrt(h * h - g * g), p = (a, b) => `${170 + x * a} ${170 + y * b}`, s = x * y > 0; return `<path d="M${p(g, k)}L${p(g, e)}A${r} ${r} 0 0 ${s ? 0 : 1} ${p(e, g)}L${p(k, g)}A${h} ${h} 0 0 ${s ? 1 : 0} ${p(g, k)}Z" fill="${G[i]}" stroke="${G[i]}" stroke-width="12" stroke-linejoin="round"/>`; }).join('');
  const open = on => { wheel.classList.toggle('on', on); panda.setAttribute('aria-expanded', on); $$('button', slots).forEach(b => b.tabIndex = on ? 0 : -1); };
  const shut = () => { card.hidden = true; demo.classList.remove('done'); };
  function choose(f, auto) { clearTimeout(timer); now = f; $$('button', files).forEach((b, i) => b.setAttribute('aria-pressed', F[i] === f)); shut(); slots.replaceChildren(...f.tools.map(t => { const b = document.createElement('button'); b.type = 'button'; b.textContent = t[0].replace(/ to /, ' to\n').replace('Image Tr', 'Image\nTr').replace('Sign P', 'Sign\nP'); b.onclick = () => run(t); return b; })); open(wheel.classList.contains('on')); hint.textContent = 'Now click the panda'; if (auto) timer = setTimeout(() => { open(true); hint.textContent = 'Pick a tool'; }, 1100); }
  function run(t) { step('panda', t[0]); clearTimeout(timer); open(false); wheel.classList.add('busy'); hint.textContent = t[0] + '…'; shut(); timer = setTimeout(() => { wheel.classList.remove('busy'); hint.textContent = 'Done. Try another file'; card.innerHTML = '<h3><svg width="26" height="26" viewBox="0 0 26 26" aria-hidden="true"><circle cx="13" cy="13" r="13" fill="#2f7d17"/><path d="M7 13.5l4 4 8-9" fill="none" stroke="#fff" stroke-width="3" stroke-linecap="round" stroke-linejoin="round"/></svg>Converted</h3><p class="name"></p><div class="out"></div><button type="button">Close</button>'; $('.name', card).textContent = t[1]; if (t[3]) $('.out', card).innerHTML = t[2]; else $('.out', card).textContent = t[2]; $('button', card).onclick = () => { shut(); panda.focus(); }; card.hidden = false; demo.classList.add('done'); card.classList.remove('pop'); void card.offsetWidth; card.classList.add('pop'); }, 1000); }
  const files = $('#files'); $$('button', files).forEach((b, i) => { b.setAttribute('aria-pressed', 'false'); b.onclick = () => choose(F[i]); });
  panda.onclick = () => { if (wheel.classList.contains('busy')) return; if (!now) { hint.textContent = 'Pick a file first'; return; } clearTimeout(timer); const on = !wheel.classList.contains('on'); open(on); shut(); hint.textContent = on ? 'Pick a tool' : 'Click the panda'; };
  let doze; addEventListener('pointermove', e => { const r = panda.getBoundingClientRect(), x = e.clientX - r.left - r.width / 2, y = e.clientY - r.top - r.height * .54, d = Math.hypot(x, y) || 1, k = Math.min(1, d / 160); wheel.classList.add('awake'); pupil.setAttribute('transform', `translate(${x / d * 9 * k} ${y / d * 9 * k})`); clearTimeout(doze); doze = setTimeout(() => wheel.classList.remove('awake'), 1800); }, { passive: true });
  choose(F[0], true); hint.textContent = 'Try it. Click a tool';
}

// ---------- dark page and the ruler ----------
const root = document.documentElement; $('#mode')?.addEventListener('click', () => { const dark = root.dataset.theme !== 'dark'; if (dark) root.dataset.theme = 'dark'; else delete root.dataset.theme; try { localStorage.setItem('theme', dark ? 'dark' : 'light'); } catch { } });
const mk = $('#mk'); if (mk) { let due = 0; const go = () => { due = 0; const k = Math.min(1, scrollY / Math.max(1, root.scrollHeight - innerHeight)); mk.textContent = String(Math.round(k * 100)).padStart(3, '0') + '%'; mk.style.transform = `translateY(${k * (innerHeight - 74)}px)`; }; addEventListener('scroll', () => due ||= requestAnimationFrame(go), { passive: true }); addEventListener('resize', go); go(); }
$$('.menu a').forEach(a => a.addEventListener('click', () => a.closest('details').open = false));
