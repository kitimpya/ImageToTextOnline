const $ = (s, e = document) => e.querySelector(s), $$ = (s, e = document) => [...e.querySelectorAll(s)], SHOW = { KES: 'Ksh 200', USD: '$2' };
// ---------- price ----------
const keep = { get() { try { return localStorage.getItem('currency'); } catch { return null; } }, set(v) { try { localStorage.setItem('currency', v); } catch { } } };
const zone = Intl.DateTimeFormat().resolvedOptions().timeZone || '';
let currency = keep.get() || (zone === 'Africa/Nairobi' ? 'KES' : 'USD'); if (!SHOW[currency]) currency = 'KES';
function price() { $$('[data-price]').forEach(e => e.textContent = SHOW[currency]); $$('input[name=currency]').forEach(i => i.checked = i.value === currency); }
$$('input[name=currency]').forEach(i => i.addEventListener('change', () => { currency = i.value; keep.set(currency); price(); })); price();

async function send(form, url, body) {
  const b = $('button[type=submit]', form), o = $('.oops', form), was = b.innerHTML; o.hidden = true; b.disabled = true; b.textContent = 'One moment…';
  try { const r = await fetch(url, { method: 'POST', headers: { 'content-type': 'application/json' }, body: JSON.stringify(body) }), j = await r.json().catch(() => ({})); if (!r.ok) throw new Error(j.error || 'That did not work. Please try again.'); return j; }
  catch (e) { o.textContent = e instanceof TypeError ? 'You seem to be offline. Check your connection and try again.' : e.message; o.hidden = false; b.innerHTML = was; b.disabled = false; price(); return null; }
}
$$('[data-buy]').forEach(f => f.addEventListener('submit', async e => { e.preventDefault(); const q = new URLSearchParams(location.search), j = await send(f, '/api/checkout', { email: f.email.value, currency, source: q.get('utm_source') || document.referrer }); if (j?.url) location.href = j.url; }));
addEventListener('pageshow', e => { if (e.persisted) location.reload(); });
$$('[data-again]').forEach(f => f.addEventListener('submit', async e => { e.preventDefault(); const j = await send(f, '/api/resend', { email: f.email.value }); if (j) { const p = document.createElement('p'); p.setAttribute('role', 'status'); p.textContent = 'If this address has an order, the link is on its way. Check your spam folder too.'; f.replaceWith(p); } }));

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
        const a = document.createElement('a'); a.className = 'btn'; a.href = j.download; a.textContent = 'Download for Windows'; const l = document.createElement('ol'); l.innerHTML = '<li>Open <b>PandaSetup.exe</b> on your Windows computer.</li><li>If Windows says it protected your PC, click <b>More info</b>, then <b>Run anyway</b>. This appears because the app is new.</li><li>Select a file and click the panda.</li>'; order.append(a, l); return;
      }
      if (j.state === 'failed' || j.state === 'abandoned' && n > 4) { say('The payment did not go through', 'Nothing was charged for this order. You can try again.'); const a = document.createElement('a'); a.className = 'btn'; a.href = '/#buy'; a.textContent = 'Try again'; order.append(a); return; }
    } catch { }
    if (++n < 40) setTimeout(look, n < 10 ? 3000 : 8000); else say('Still waiting for your payment', 'You can close this page. The download comes to your email as soon as the payment arrives.');
  }; look();
}

// ---------- tools ----------
const tabs = $$('[role=tab]'); function pick(t) { tabs.forEach(x => { const on = x === t; x.setAttribute('aria-selected', on); x.tabIndex = on ? 0 : -1; $('#' + x.getAttribute('aria-controls')).hidden = !on; }); }
tabs.forEach((t, i) => { t.addEventListener('click', () => pick(t)); t.addEventListener('keydown', e => { const d = e.key === 'ArrowRight' ? 1 : e.key === 'ArrowLeft' ? -1 : 0; if (d) { const x = tabs[(i + d + tabs.length) % tabs.length]; pick(x); x.focus(); } }); });
const bar = $('#bar'); if (bar && 'IntersectionObserver' in window) { const seen = new Set(), o = new IntersectionObserver(l => { l.forEach(x => x.isIntersecting ? seen.add(x.target) : seen.delete(x.target)); bar.classList.toggle('off', seen.size > 0); }); $$('[data-buy]').forEach(f => o.observe(f)); }

// ---------- the desktop you can play with ----------
if ($('#demo')) {
  const page = (c, t) => `<svg viewBox="0 0 46 54" aria-hidden="true"><path fill="${c}" d="M7 0h22l17 16v31a7 7 0 0 1-7 7H7a7 7 0 0 1-7-7V7a7 7 0 0 1 7-7z"/><path fill="#ffffff90" d="M29 0l17 16H33a4 4 0 0 1-4-4z"/><text x="23" y="39" text-anchor="middle" font-size="13.5" font-weight="800" fill="#fff" font-family="Urbanist">${t}</text></svg>`;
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
  function choose(f, auto) { clearTimeout(timer); now = f; $$('button', files).forEach((b, i) => b.setAttribute('aria-pressed', F[i] === f)); shut(); slots.replaceChildren(...f.tools.map(t => { const b = document.createElement('button'); b.type = 'button'; b.textContent = t[0].replace(/ to /, ' to\n').replace('Image Tr', 'Image\nTr').replace('Sign P', 'Sign\nP'); b.onclick = () => run(t); return b; })); open(wheel.classList.contains('on')); hint.textContent = 'Now click the panda.'; if (auto) timer = setTimeout(() => { open(true); hint.textContent = 'Pick a tool.'; }, 1100); }
  function run(t) { clearTimeout(timer); open(false); wheel.classList.add('busy'); hint.textContent = t[0] + '…'; shut(); timer = setTimeout(() => { wheel.classList.remove('busy'); hint.textContent = 'Done. Try another file.'; card.innerHTML = '<h3><svg width="26" height="26" viewBox="0 0 26 26" aria-hidden="true"><circle cx="13" cy="13" r="13" fill="#2f7d17"/><path d="M7 13.5l4 4 8-9" fill="none" stroke="#fff" stroke-width="3" stroke-linecap="round" stroke-linejoin="round"/></svg>Converted</h3><p class="name"></p><div class="out"></div><button type="button">Close</button>'; $('.name', card).textContent = t[1]; if (t[3]) $('.out', card).innerHTML = t[2]; else $('.out', card).textContent = t[2]; $('button', card).onclick = () => { shut(); panda.focus(); }; card.hidden = false; demo.classList.add('done'); card.classList.remove('pop'); void card.offsetWidth; card.classList.add('pop'); }, 1000); }
  const files = $('#files'); files.append(...F.map(f => { const b = document.createElement('button'); b.type = 'button'; b.innerHTML = page(f.c, f.t) + f.n; b.setAttribute('aria-pressed', 'false'); b.onclick = () => choose(f); return b; }));
  panda.onclick = () => { if (wheel.classList.contains('busy')) return; if (!now) { hint.textContent = 'Pick a file first.'; return; } clearTimeout(timer); const on = !wheel.classList.contains('on'); open(on); shut(); hint.textContent = on ? 'Pick a tool.' : 'Click the panda.'; };
  let doze; addEventListener('pointermove', e => { const r = panda.getBoundingClientRect(), x = e.clientX - r.left - r.width / 2, y = e.clientY - r.top - r.height * .54, d = Math.hypot(x, y) || 1, k = Math.min(1, d / 160); wheel.classList.add('awake'); pupil.setAttribute('transform', `translate(${x / d * 9 * k} ${y / d * 9 * k})`); clearTimeout(doze); doze = setTimeout(() => wheel.classList.remove('awake'), 1800); }, { passive: true });
  choose(F[0], true); hint.textContent = 'Try it. Click a tool.';
}
