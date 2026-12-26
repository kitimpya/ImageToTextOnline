// The shop: serves the page, takes payment with Paystack (Ksh) and Paddle (dollars), emails the download link and serves the installer.
// No packages to install. Settings come from environment variables (see web/README.md).
import http from 'node:http'; import fs from 'node:fs'; import os from 'node:os'; import path from 'node:path'; import crypto from 'node:crypto'; import zlib from 'node:zlib'; import { pipeline } from 'node:stream/promises'; import { Readable } from 'node:stream'; import { fileURLToPath } from 'node:url';

const E = process.env, HERE = path.dirname(fileURLToPath(import.meta.url)), PUB = path.join(HERE, 'public');
const SITE = (E.SITE_URL || '').replace(/\/+$/, ''), PAYSTACK = E.PAYSTACK_API || 'https://api.paystack.co', RESEND = E.RESEND_API || 'https://api.resend.com';
const PRICE = { KES: 20000, USD: 200 }, SHOW = { KES: 'Ksh 200', USD: '$2' };
// Paddle takes dollar payments when its three settings are there. The key says if it is the sandbox. Test cards are free money,
// so a sandbox checkout opens only for the PADDLE_TESTER email address.
const padTest = !(E.PADDLE_API_KEY || '').startsWith('pdl_live_'), padMixed = !!E.PADDLE_API_KEY && !!E.PADDLE_CLIENT_TOKEN && !E.PADDLE_CLIENT_TOKEN.startsWith(padTest ? 'test_' : 'live_'); if (padMixed) console.warn('Paddle is off: one key is for the sandbox and the other for live.');
const PAD = !padMixed && E.PADDLE_API_KEY && E.PADDLE_CLIENT_TOKEN && E.PADDLE_PRICE_ID ? { test: padTest } : null, PADDLE = E.PADDLE_API || (PAD?.test ? 'https://sandbox-api.paddle.com' : 'https://api.paddle.com');
// Dollars are offered only when somebody can take them: live Paddle, or a Paystack account with dollars switched on (PAYSTACK_USD=yes).
const DOLLARS = !!PAD && !PAD.test || E.PAYSTACK_USD === 'yes';
const padFor = email => !!PAD && (!PAD.test || !!E.PADDLE_TESTER && email.toLowerCase() === E.PADDLE_TESTER.trim().toLowerCase());
const need = ['SITE_URL', 'SUPABASE_URL', 'SUPABASE_KEY', 'PANDA_SHOP_KEY', ...(PAD && !PAD.test ? [] : ['PAYSTACK_SECRET_KEY']), 'RESEND_API_KEY', 'EMAIL_FROM'].filter(k => !E[k]);
if (need.length) console.warn('Missing settings: ' + need.join(', ') + '. The page works, but buying stays off until they are set.');
class Say extends Error { constructor(m, code = 400) { super(m); this.code = code; } }   // a message that is safe to show

const call = async (url, o = {}, ms = 15000) => { const r = await fetch(url, { ...o, signal: AbortSignal.timeout(ms) }); const t = await r.text(); let j = null; try { j = JSON.parse(t); } catch { } if (!r.ok) throw new Error(`${new URL(url).host} answered ${r.status}: ${(j?.message || j?.error?.detail || t).slice(0, 200)}`); return j; };
const db = (action, p = {}) => call(`${E.SUPABASE_URL}/rest/v1/rpc/panda_shop`, { method: 'POST', headers: { apikey: E.SUPABASE_KEY, 'content-type': 'application/json' }, body: JSON.stringify({ p_key: E.PANDA_SHOP_KEY, p_action: action, p }) });
const paystack = (p, body) => call(PAYSTACK + p, { method: body ? 'POST' : 'GET', headers: { authorization: 'Bearer ' + E.PAYSTACK_SECRET_KEY, 'content-type': 'application/json' }, body: body && JSON.stringify(body) });

const paddle = async (p, body) => (await call(PADDLE + p, { method: body ? 'POST' : 'GET', headers: { authorization: 'Bearer ' + E.PADDLE_API_KEY, 'content-type': 'application/json', 'paddle-version': '1' }, body: body && JSON.stringify(body) })).data;

// ---------- orders ----------
const token = ref => crypto.createHmac('sha256', E.PANDA_SHOP_KEY || 'off').update('download:' + ref).digest('base64url').slice(0, 32);
const link = ref => `${SITE}/launcher?order=${ref}&key=${token(ref)}`, whole = ref => `${SITE}/download?order=${ref}&key=${token(ref)}`, code = ref => `${ref}.${token(ref)}`;   // the small launcher, the full installer, and the code to paste
const same = (a, b) => { const x = Buffer.from(String(a)), y = Buffer.from(String(b)); return x.length === y.length && crypto.timingSafeEqual(x, y); };
const goodEmail = s => typeof s === 'string' && s.length <= 254 && /^[^\s@<>(),;:"\\]+@[^\s@<>(),;:"\\]+\.[^\s@<>(),;:"\\]{2,}$/.test(s);
const REF = /^panda-[a-z0-9]{20}$/, TXN = /^(txn_[a-z0-9]{26})\|/;

async function checkout(b, req) {
  if (need.length) throw new Say('Buying is not open yet. Please come back soon.', 503);
  const email = String(b.email || '').trim(), currency = b.currency === 'USD' ? 'USD' : 'KES'; if (!goodEmail(email)) throw new Say('Please enter a full email address, such as name@example.com.');
  const reference = 'panda-' + crypto.randomBytes(16).toString('hex').slice(0, 20);
  const row = { reference, email, currency, amount: PRICE[currency], country: req.headers['cf-ipcountry'] || '', source: String(b.source || '').replace(/^txn_/, '').slice(0, 160) };
  const begun = () => { if (VISIT.test(b.visit || '')) keepStep({ v: b.visit, reference, at: new Date().toISOString(), k: 'act', p: '/checkout', d: 'checkout|' + currency }); };
  if (currency === 'USD' && padFor(email)) try {   // the order remembers its Paddle transaction in front of its source
    const t = await paddle('/transactions', { items: [{ price_id: E.PADDLE_PRICE_ID, quantity: 1 }], custom_data: { reference } }); if (!TXN.test(t.id + '|')) throw new Error('unexpected transaction id');
    await db('create', { ...row, source: t.id + '|' + row.source }); begun(); return { paddle: { transaction: t.id, token: E.PADDLE_CLIENT_TOKEN, test: PAD.test, email, done: `${SITE}/thank-you?reference=${reference}` } };
  } catch (e) { console.error('paddle', e.message); if (!E.PAYSTACK_SECRET_KEY) throw new Say('The payment page could not be opened. Please try again in a minute.', 409); }
  if (!E.PAYSTACK_SECRET_KEY) throw new Say('Payments in Ksh are not open yet. Please choose $2 and pay by card.', 503);
  await db('create', row); begun();
  try { const r = await paystack('/transaction/initialize', { email, amount: PRICE[currency], currency, reference, callback_url: `${SITE}/thank-you`, metadata: { cancel_action: `${SITE}/checkout`, custom_fields: [{ display_name: 'Product', variable_name: 'product', value: 'ImageToText Panda for Windows' }] } }); return { url: r.data.authorization_url }; }
  catch (e) { console.error('checkout', currency, e.message); throw new Say(currency === 'USD' ? 'Dollar payments are not available right now. Please choose Ksh and pay by card or M-PESA.' : 'The payment page could not be opened. Please try again in a minute.', 409); }   // not 502: Cloudflare would hide the message
}
/** Asks Paystack whether the order is really paid, then sends the email once. Safe to call many times. */
const busy = new Map();
function settle(reference) { if (!busy.has(reference)) busy.set(reference, work(reference).finally(() => busy.delete(reference))); return busy.get(reference); }
async function work(reference) {
  let o = await db('get', { reference }); if (!o) return null;
  const txn = TXN.exec(o.source || '')?.[1];
  if (o.status !== 'paid' && txn) {
    if (!PAD) return o; const t = await paddle('/transactions/' + txn);
    if (!['paid', 'completed'].includes(t.status)) return { ...o, state: t.status === 'canceled' ? 'failed' : 'waiting' };
    if (t.custom_data?.reference !== reference || !t.items?.some(i => i.price?.id === E.PADDLE_PRICE_ID)) { console.error('Paddle payment does not match order', reference, txn); return o; }
    o = await db('paid', { reference, channel: 'paddle' + (PAD.test ? ' sandbox' : '') });
  } else if (o.status !== 'paid') {
    if (!E.PAYSTACK_SECRET_KEY) return o;
    let d; try { d = (await paystack('/transaction/verify/' + encodeURIComponent(reference))).data; } catch (e) { if (/40[04]/.test(e.message)) return o; throw e; }
    if (d.status !== 'success') return { ...o, state: d.status }; if (d.reference !== reference || d.amount < o.amount || d.currency !== o.currency) { console.error('Payment does not match order', reference, d.amount, d.currency); return o; }
    o = await db('paid', { reference, channel: d.channel });
  }
  if (!o.emailed_at) try { await mail(o); o = await db('emailed', { reference }); } catch (e) { console.error('email', reference, e.message); }
  return o;
}
async function mail(o, again = false) {
  const url = link(o.reference), html = fs.readFileSync(path.join(HERE, 'emails/download.html'), 'utf8').replaceAll('{{link}}', url).replaceAll('{{code}}', code(o.reference)).replaceAll('{{whole}}', whole(o.reference).replace('&', '&amp;')).replaceAll('{{order}}', o.reference).replaceAll('{{price}}', SHOW[o.currency]).replaceAll('{{site}}', SITE).replaceAll('{{help}}', E.SUPPORT_EMAIL ? `Need help? Write to ${E.SUPPORT_EMAIL}.` : '');
  const text = `Your panda is ready.

Download the ImageToText Panda Launcher (about 1 MB):
${url}

1. Open this email on your Windows computer and download the file.
2. Open it and click Install, then Finish. If Windows says "Windows protected your PC", click More info, then Run anyway. It appears because the app is new.
3. The launcher opens. Click Install to get your panda.

If the launcher asks for your order code, paste this:
${code(o.reference)}

No internet on that computer? Download the full installer instead:
${whole(o.reference)}

Keep this email. It works again if you change computers.

Order ${o.reference}, ${SHOW[o.currency]} paid once.`;
  await call(RESEND + '/emails', { method: 'POST', headers: { authorization: 'Bearer ' + E.RESEND_API_KEY, 'content-type': 'application/json', 'idempotency-key': o.reference + (again ? '-again-' + Math.floor(Date.now() / 600000) : '') }, body: JSON.stringify({ from: E.EMAIL_FROM, to: [o.email], subject: 'Your ImageToText Panda download', html, text, ...(E.SUPPORT_EMAIL ? { reply_to: E.SUPPORT_EMAIL } : {}) }) });
}
/** Sends a phone visitor the link to open on a computer. One email, and the address goes on no list. */
async function later(b, req) {
  const email = String(b.email || '').trim().toLowerCase(); if (!goodEmail(email)) throw new Say('Please enter a full email address, such as name@example.com.'); if (need.length) throw new Say('This is not open yet.', 503);
  limit(req, 'later', 3); const often = (what, max) => limit({ headers: {}, socket: { remoteAddress: 'all' } }, what, max); often('later ' + crypto.createHash('sha256').update(email).digest('base64url'), 1); often('later', 40);
  const page = /^\/[\w\-/]{0,80}$/.test(b.page || '') && files.get(b.page)?.html && !/^\/(thank-you|find-my-download|404|message)/.test(b.page) ? b.page : '/', url = `${SITE}${page}?utm_source=email&utm_campaign=from-phone`, price = SHOW[b.currency] || SHOW.KES, help = E.SUPPORT_EMAIL ? `Questions? Write to ${E.SUPPORT_EMAIL}.` : '';
  const html = fs.readFileSync(path.join(HERE, 'emails/later.html'), 'utf8').replaceAll('{{link}}', url.replace('&', '&amp;')).replaceAll('{{price}}', price).replaceAll('{{site}}', SITE).replaceAll('{{help}}', help);
  await call(RESEND + '/emails', { method: 'POST', headers: { authorization: 'Bearer ' + E.RESEND_API_KEY, 'content-type': 'application/json' }, body: JSON.stringify({ from: E.EMAIL_FROM, to: [email], subject: 'Your ImageToText Panda link', html, text: `Here is your link. Open it on your Windows computer:\n${url}\n\nImageToText Panda turns photos into text, PDF files into Word and Excel, and your name into a signature. ${price}, paid once.\n\nThis is the only email we send for this. We have not added you to any list. If you did not ask for it, you can ignore it. ${help}`, ...(E.SUPPORT_EMAIL ? { reply_to: E.SUPPORT_EMAIL } : {}) }) });
}
/** Finishes orders whose buyer closed the page before coming back. */
async function sweep() { if (need.length) return; try { for (const o of await db('unfinished')) await settle(o.reference).catch(e => console.error('sweep', e.message)); } catch (e) { console.error('sweep', e.message); } }

// ---------- installer ----------
// The newest app is in the ImageToText project in Supabase. It needs no key: the shop sends a random number, and Supabase asks this website if it was really sent.
const FILES = (E.FILES_URL || 'https://aautylhfgowdfqbbivyz.supabase.co').replace(/\/+$/, ''), sent = new Set();
let release;   // the file is fetched once from private storage, checked, then served from this computer's disk
const getRelease = () => release ??= fetchRelease().then(f => { if (f.old) setTimeout(() => { release = null; }, 60000).unref(); return f; }).catch(e => { release = null; throw e; });
const newest = () => ask('panda-files', {});
/** While a new shop is starting, Supabase may still reach the old one. Then the file in the first storage is used and the newest is asked for again a minute later. */
async function fetchRelease() { try { return await fetchFile(await newest()); } catch (e) { console.error('newest installer', e.message); return { ...await fetchFile(await call(`${E.SUPABASE_URL}/functions/v1/panda-files`, { method: 'POST', headers: { 'x-panda-key': E.PANDA_SHOP_KEY, 'content-type': 'application/json' }, body: '{}' })), old: true }; } }
async function fetchFile(m) {
  const file = path.join(os.tmpdir(), `panda-${m.sha256}.exe`);
  if (!(fs.existsSync(file) && fs.statSync(file).size === m.size)) {
    const tmp = file + '.' + process.pid, hash = crypto.createHash('sha256'); fs.writeFileSync(tmp, ''); for (const u of m.urls) { const r = await fetch(u); if (!r.ok) throw new Error('installer part ' + r.status); await pipeline(Readable.fromWeb(r.body), async function* (s) { for await (const c of s) { hash.update(c); yield c; } }, fs.createWriteStream(tmp, { flags: 'a' })); }
    if (hash.digest('hex') !== m.sha256) { fs.rmSync(tmp); throw new Error('installer is damaged'); } fs.renameSync(tmp, file);
  }
  console.log('Installer ready, version ' + m.version); return { file, size: m.size, name: m.name, version: m.version, sha256: m.sha256 };
}
async function download(req, res, q) {
  const ref = q.get('order') || ''; if (!REF.test(ref) || !same(q.get('key') || '', token(ref))) throw new Say('This download link is not complete. Please open it again from your email.', 403);
  const f = await getRelease(); const m = /^bytes=(\d+)-(\d*)$/.exec(req.headers.range || ''); let from = 0, to = f.size - 1; if (m) { from = +m[1]; if (m[2]) to = Math.min(to, +m[2]); if (from > to) { res.writeHead(416, { 'content-range': `bytes */${f.size}` }); return res.end(); } }
  const o = req.method === 'GET' && from === 0 ? await db('downloaded', { reference: ref }) : await db('get', { reference: ref }); if (!o || o.status !== 'paid') throw new Say('This link has been used many times and is now closed. Please ask for a new one.', 403);
  res.writeHead(m ? 206 : 200, { 'content-type': 'application/vnd.microsoft.portable-executable', 'content-length': to - from + 1, 'content-disposition': `attachment; filename="${f.name}"`, 'accept-ranges': 'bytes', 'cache-control': 'private, no-store', ...(m ? { 'content-range': `bytes ${from}-${to}/${f.size}` } : {}) });
  if (req.method === 'HEAD') return res.end(); await pipeline(fs.createReadStream(f.file, { start: from, end: to }), res).catch(() => { });
}

// ---------- the way visitors take through the website ----------
// Steps are gathered here and saved together, a few seconds later. No address, name or email is kept: a visit is only a random number.
const ask = async (fn, b, ms = 20000) => { const nonce = crypto.randomBytes(32).toString('hex'); sent.add(nonce); try { return await call(`${FILES}/functions/v1/${fn}`, { method: 'POST', headers: { 'content-type': 'application/json' }, body: JSON.stringify({ ...b, nonce }) }, ms); } finally { sent.delete(nonce); } };
const VISIT = /^[0-9a-f]{8}-[0-9a-f]{4}-4[0-9a-f]{3}-[89ab][0-9a-f]{3}-[0-9a-f]{12}$/, KINDS = ['view', 'leave', 'act']; const met = new Set(); let steps = [], saving = null, due = null;
const SITES = [[/(^|\.)(facebook|fb)\.com$|^fb$|^facebook/, 'Facebook'], [/(^|\.)(t\.co|twitter\.com|x\.com)$|^x$|^twitter$/, 'X'], [/(^|\.)instagram\.com$|^ig$|^instagram$/, 'Instagram'], [/(^|\.)tiktok\.com$|^tiktok$/, 'TikTok'], [/(^|\.)(whatsapp\.com|wa\.me)$|^whatsapp$/, 'WhatsApp'], [/(^|\.)(youtube\.com|youtu\.be)$|^youtube$/, 'YouTube'], [/(^|\.)linkedin\.com$|(^|\.)lnkd\.in$|^linkedin$/, 'LinkedIn'], [/(^|\.)google\.[a-z.]+$|^google$/, 'Google'], [/(^|\.)bing\.com$|^bing$/, 'Bing'], [/(^|\.)(chatgpt|openai)\.com$|^chatgpt/, 'ChatGPT'], [/^email$/, 'Email link'], [/(^|\.)paystack\.(com|co)$/, '']];
function source(ref, utm, ua) { const own = SITE.replace(/^https?:\/\/(www\.)?/, ''); for (const x of [utm, ref]) { const v = String(x || '').toLowerCase().replace(/^www\./, '').slice(0, 60); if (!v || v === own || !/^[\w.\- ]+$/.test(v)) continue; const k = SITES.find(([r]) => r.test(v)); if (k) { if (k[1]) return k[1]; continue; } return v; } return /FBA[NV]/.test(ua) ? 'Facebook' : /Instagram/.test(ua) ? 'Instagram' : /WhatsApp/.test(ua) ? 'WhatsApp' : /TikTok|musical_ly/.test(ua) ? 'TikTok' : 'Direct'; }
const machine = ua => /iPhone|iPod/.test(ua) ? ['phone', 'iPhone'] : /iPad/.test(ua) ? ['tablet', 'iPad'] : /Android/.test(ua) ? [/Mobile/.test(ua) ? 'phone' : 'tablet', 'Android'] : ['computer', /Windows/.test(ua) ? 'Windows' : /Macintosh/.test(ua) ? 'Mac' : /CrOS/.test(ua) ? 'Chromebook' : 'Linux'];
function keepStep(x) { if (steps.length < 5000) steps.push(x); if (steps.length >= 200) saveSteps(); else due ||= setTimeout(saveSteps, +E.JOURNEY_WAIT || 8000).unref(); }
async function saveSteps() { clearTimeout(due); due = null; if (saving) return saving; if (!steps.length) return; const l = steps.splice(0, 1000); return saving = ask('panda-journey', { save: l }).catch(e => { console.error('journey', e.message); steps = [...l, ...steps].slice(-5000); due ||= setTimeout(saveSteps, 60000).unref(); }).finally(() => { saving = null; if (steps.length && !due) due = setTimeout(saveSteps, 2000).unref(); }); }
async function journey(req, res) {
  limit(req, 'step', 400); const ua = String(req.headers['user-agent'] || ''), b = await read(req); res.writeHead(204, SAFE); res.end();
  // people of the shop, robots and tests are not visitors
  if (!VISIT.test(b.v || '') || !Array.isArray(b.e) || /panda_admin=/.test(req.headers.cookie || '') || !ua || /bot|crawl|spider|slurp|headless|lighthouse|preview|facebookexternalhit|monitor|curl|python/i.test(ua)) return;
  if (VISIT.test(b.n || '')) { if (met.has(b.n)) return; met.add(b.n); if (met.size > 5000) met.delete(met.values().next().value); }   // the same message twice
  const [device, os] = machine(ua), text = (x, n) => x == null ? null : String(x).replace(/[\u0000-\u001f<>]/g, ' ').trim().slice(0, n) || null, country = /^[A-Z]{2}$/.test(req.headers['cf-ipcountry'] || '') ? req.headers['cf-ipcountry'] : null, about = { v: b.v, source: source(b.r, b.s, ua), campaign: text(b.c, 60), country, device, os, again: !!b.o };
  for (const x of b.e.slice(0, 25)) { const page = String(x?.p || ''); if (!KINDS.includes(x?.k) || !/^\/[\w\-/]{0,80}$/.test(page)) continue; keepStep({ ...about, at: new Date(Date.now() - Math.min(36e5, Math.max(0, +x.a || 0))).toISOString(), k: x.k, p: page, d: text(x.d, 90) }); }
}

// ---------- launcher ----------
const LAUNCHER = JSON.parse(fs.readFileSync(path.join(HERE, 'launcher.json'), 'utf8')), NEWS = JSON.parse(fs.readFileSync(path.join(HERE, 'news.json'), 'utf8'));
/** Tells the launcher the newest version. The download address is only given for a paid order. */
async function look(b) {
  if (need.length) throw new Say('The Panda shop is not open yet. Please try again later.', 503); const f = await getRelease(), out = { version: f.version, notes: NEWS[f.version] || [], launcher: LAUNCHER.version, launcherSha256: LAUNCHER.sha256, launcherUrl: '/download/PandaLauncher.msi' };
  const [ref, key] = String(b.code || '').split('.'); if (!REF.test(ref) || !same(key || '', token(ref))) return out; const o = await db('get', { reference: ref }); if (o?.status !== 'paid') return out;
  return { ...out, size: f.size, sha256: f.sha256, url: `/download?order=${ref}&key=${key}` };
}
/** The same file for everybody. Only its name differs: it carries the order code, which the launcher reads. */
function launcher(req, res, q) {
  const ref = q.get('order') || '', key = q.get('key') || '', b = files.get('/download/PandaLauncher.msi')?.b; if (!REF.test(ref) || !same(key, token(ref))) throw new Say('This download link is not complete. Please open it again from your email.', 403); if (!b) throw new Say('The download is not ready yet. Please try again later.', 503);
  res.writeHead(200, { 'content-type': 'application/x-msi', 'content-length': b.length, 'content-disposition': `attachment; filename="PandaLauncher_${ref}.${key}.msi"`, 'cache-control': 'private, no-store', 'x-content-type-options': 'nosniff' }); res.end(req.method === 'HEAD' ? undefined : b);
}

// ---------- web ----------
const TYPES = { '.msi': 'application/x-msi', '.html': 'text/html; charset=utf-8', '.css': 'text/css; charset=utf-8', '.js': 'text/javascript; charset=utf-8', '.webp': 'image/webp', '.mp4': 'video/mp4', '.png': 'image/png', '.svg': 'image/svg+xml', '.woff2': 'font/woff2', '.ico': 'image/x-icon', '.txt': 'text/plain; charset=utf-8', '.xml': 'application/xml', '.docx': 'application/vnd.openxmlformats-officedocument.wordprocessingml.document', '.xlsx': 'application/vnd.openxmlformats-officedocument.spreadsheetml.sheet' };
const files = new Map(); (function load(d, base) { for (const n of fs.readdirSync(d)) { const p = path.join(d, n); if (fs.statSync(p).isDirectory()) { load(p, base + n + '/'); continue; } let b = fs.readFileSync(p); const x = path.extname(n), t = /^\.(html|css|js|svg|txt|xml)$/.test(x); if (x === '.html' || x === '.txt' || x === '.xml') b = Buffer.from(b.toString().replaceAll('https://www.imagetotextonline.co.ke', SITE || 'https://www.imagetotextonline.co.ke').replaceAll('<!--support-->', E.SUPPORT_EMAIL ? `<p>Need help? Write to <a href="mailto:${E.SUPPORT_EMAIL}">${E.SUPPORT_EMAIL}</a>.</p>` : '')); files.set(base + (x === '.html' ? n.slice(0, -5).replace(/^index$/, '') : n), { b, br: t && zlib.brotliCompressSync(b), gz: t && zlib.gzipSync(b), type: TYPES[x] || 'application/octet-stream', html: x === '.html', tag: '"' + crypto.createHash('sha1').update(b).digest('base64url').slice(0, 16) + '"' }); } })(PUB, '/');
const SAFE = { 'x-content-type-options': 'nosniff', 'referrer-policy': 'strict-origin-when-cross-origin', 'x-frame-options': 'DENY', 'permissions-policy': 'camera=(), microphone=(), geolocation=()', 'content-security-policy': "default-src 'self'; img-src 'self' data: https://*.google-analytics.com https://*.googletagmanager.com; style-src 'self' 'unsafe-inline' https://cdn.paddle.com https://sandbox-cdn.paddle.com; script-src 'self' https://www.googletagmanager.com https://cdn.paddle.com; frame-src https://buy.paddle.com https://sandbox-buy.paddle.com; connect-src 'self' https://*.paddle.com https://*.google-analytics.com https://*.analytics.google.com https://*.googletagmanager.com; base-uri 'none'; frame-ancestors 'none'; form-action 'self'", ...(SITE.startsWith('https') ? { 'strict-transport-security': 'max-age=31536000' } : {}) };
function file(req, res, f, code = 200) { const a = req.headers['accept-encoding'] || '', enc = f.br && /\bbr\b/.test(a) ? 'br' : f.gz && /gzip/.test(a) ? 'gzip' : '', b = enc === 'br' ? f.br : enc ? f.gz : f.b; const h = { ...SAFE, 'content-type': f.type, etag: f.tag, vary: 'accept-encoding', 'cache-control': f.html ? 'no-cache' : 'public, max-age=86400' }; if (code === 200 && req.headers['if-none-match'] === f.tag) { res.writeHead(304, h); return res.end(); } if (f.type === 'video/mp4') { h['accept-ranges'] = 'bytes'; const m = /^bytes=(\d*)-(\d*)$/.exec(req.headers.range || ''); if (m && (m[1] || m[2])) { const n = b.length, from = m[1] ? +m[1] : Math.max(0, n - +m[2]), to = m[1] && m[2] ? Math.min(n - 1, +m[2]) : n - 1; if (from > to) { res.writeHead(416, { 'content-range': `bytes */${n}` }); return res.end(); } res.writeHead(206, { ...h, 'content-length': to - from + 1, 'content-range': `bytes ${from}-${to}/${n}` }); return res.end(req.method === 'HEAD' ? undefined : b.subarray(from, to + 1)); } } if (enc) h['content-encoding'] = enc; res.writeHead(code, { ...h, 'content-length': b.length }); res.end(req.method === 'HEAD' ? undefined : b); }
const json = (res, code, b) => { res.writeHead(code, { ...SAFE, 'content-type': 'application/json', 'cache-control': 'no-store' }); res.end(JSON.stringify(b)); };
const raw = req => new Promise((ok, no) => { const c = []; let n = 0; req.on('data', d => { n += d.length; if (n > 100000) { no(new Say('Too large', 413)); req.destroy(); } else c.push(d); }).on('end', () => { ok(Buffer.concat(c)); }).on('error', no); });
const read = async req => { const b = await raw(req); try { return JSON.parse(b.toString() || '{}'); } catch { throw new Say('Bad request'); } };
// Paddle signs "time:body" with the destination's secret. Old messages are refused, so a copied one cannot be sent again later.
function signed(header, body, secret, now = Date.now() / 1000) { const p = String(header || '').split(';').map(x => x.split('=')), ts = p.find(x => x[0] === 'ts')?.[1]; if (!secret || !/^\d+$/.test(ts || '') || Math.abs(now - ts) > 300) return false; const h = crypto.createHmac('sha256', secret).update(ts + ':').update(body).digest('hex'); return p.some(([k, v]) => k === 'h1' && same(v, h)); }
// Paddle's own addresses, asked from Paddle once a day. If the list or the caller's address is not known, the signature alone decides.
let ips = { at: 0, list: null }; async function fromPaddle(req) { if (Date.now() - ips.at > 864e5) try { ips = { at: Date.now(), list: (await call(PADDLE + '/ips', {}, 3000)).data.ipv4_cidrs.map(x => x.replace(/\/32$/, '')) }; } catch (e) { console.error('paddle addresses', e.message); ips.at = Date.now() - 864e5 + 6e5; } const ip = req.headers['cf-connecting-ip']; return !ips.list?.length || !/^\d+(\.\d+){3}$/.test(ip || '') || ips.list.includes(ip); }
const hits = new Map(); const limit = (req, what, max) => { const ip = String(req.headers['x-forwarded-for'] || req.socket.remoteAddress).split(',')[0].trim(), k = what + ip, now = Date.now(), l = (hits.get(k) || []).filter(t => now - t < 600000); if (l.length >= max) throw new Say('Too many tries. Please wait ten minutes.', 429); l.push(now); hits.set(k, l); if (hits.size > 20000) hits.clear(); };

// ---------- admin panel ----------
// Sign-in is a six-digit code by email. Who may enter, and as what, is asked from the database on every request, so removing somebody works at once.
const boss = (action, p = {}) => call(`${E.SUPABASE_URL}/rest/v1/rpc/panda_admin`, { method: 'POST', headers: { apikey: E.SUPABASE_KEY, 'content-type': 'application/json' }, body: JSON.stringify({ p_key: E.PANDA_SHOP_KEY, p_action: action, p }) });
const seal = s => crypto.createHmac('sha256', E.PANDA_SHOP_KEY || 'off').update('admin:' + s).digest('base64url'), codes = new Map(), HOURS = 12;
const often = (what, max) => limit({ headers: {}, socket: { remoteAddress: 'all' } }, what, max);   // counted for everybody together, whatever address they claim
const pass = email => { const s = Buffer.from(JSON.stringify([email, Date.now() + HOURS * 36e5])).toString('base64url'); return s + '.' + seal(s); };
async function whois(req) {
  const [s, mac] = (/(?:^|; )panda_admin=([^;]+)/.exec(req.headers.cookie || '')?.[1] || '').split('.'); if (!mac || !same(mac, seal(s))) return null;
  const [email, until] = JSON.parse(Buffer.from(s, 'base64url')); return Date.now() < until ? await boss('who', { email }) : null;
}
const cookie = (v, age) => `panda_admin=${v}; Path=/; HttpOnly; SameSite=Strict; Max-Age=${age}${SITE.startsWith('https') ? '; Secure' : ''}`;
// Orders that the shop's own people made to test the checkout. They stay in the list, but no total counts them.
const mine = () => ask('panda-journey', { own: {} }).then(l => Array.isArray(l) ? l : []).catch(e => { console.error('own buyers', e.message); return []; });
/** The numbers of the overview without the test orders. */
export function recount(raw, rows, own, now = Date.now()) {
  const day = d => new Intl.DateTimeFormat('en-CA', { timeZone: 'Africa/Nairobi' }).format(new Date(d)), low = e => String(e).toLowerCase(), at = o => o.paid_at || o.created_at, age = d => (now - new Date(d)) / 864e5, l = rows.filter(o => !own.includes(low(o.email))), paid = l.filter(o => o.status === 'paid'), today = day(now), who = x => new Set(x.map(o => low(o.email))).size;
  const total = (x, c) => x.filter(o => o.currency === c).reduce((a, o) => a + o.amount, 0), tally = f => { const m = new Map(); for (const o of paid) m.set(f(o) || '', (m.get(f(o) || '') || 0) + 1); return [...m].sort((a, b) => b[1] - a[1]); }, begun = l.filter(o => age(o.created_at) < 30), first = new Map(); for (const o of paid) { const e = low(o.email); if (!first.has(e) || new Date(at(o)) < new Date(first.get(e))) first.set(e, at(o)); }
  const money = Object.fromEntries(['KES', 'USD'].map(c => [c, { all: total(paid, c), today: total(paid.filter(o => day(at(o)) === today), c), month: total(paid.filter(o => day(at(o)).slice(0, 7) === today.slice(0, 7)), c), last30: total(paid.filter(o => age(at(o)) < 30), c), before30: total(paid.filter(o => age(at(o)) >= 30 && age(at(o)) < 60), c) }])), done = begun.filter(o => o.status === 'paid');
  return { ...raw, money, funnel: { started: begun.length, paid: done.length, emailed: done.filter(o => !('emailed_at' in o) || o.emailed_at).length, downloaded: done.filter(o => o.downloads > 0).length }, days: raw.days.map(d => { const x = paid.filter(o => day(at(o)) === d.d); return { d: d.d, sales: x.length, kes: total(x, 'KES'), usd: total(x, 'USD') }; }), sales: paid.length, customers: first.size, customers30: [...first.values()].filter(d => age(d) < 30).length, downloads: paid.reduce((a, o) => a + (o.downloads || 0), 0), downloaders: who(paid.filter(o => o.downloads > 0)), countries: tally(o => o.country), channels: tally(o => o.channel), last_sale: paid.map(at).sort((a, b) => new Date(b) - new Date(a))[0] || null, tests: rows.length - l.length };
}
async function stats() { const [raw, own, r] = await Promise.all([boss('stats'), mine(), boss('orders', { q: '', limit: 5000, offset: 0, status: '' })]), rows = r?.rows || []; return own.length && rows.length === r.total && rows.some(o => own.includes(String(o.email).toLowerCase())) ? recount(raw, rows, own) : raw; }
async function admin(req, res, p) {
  if (need.length) throw new Say('The shop is not set up yet.', 503); if (req.method !== 'POST' || !/^application\/json/.test(req.headers['content-type'] || '')) throw new Say('Not allowed', 405);
  const b = await read(req), email = String(b.email || '').trim().toLowerCase();
  if (p === '/api/admin/code') {
    limit(req, 'admin', 8); if (!goodEmail(email)) throw new Say('Please enter your email address.'); often('code ' + email, 5); json(res, 200, { ok: true });   // the same answer for everybody
    if (!await boss('who', { email })) return; const code = String(crypto.randomInt(1e6)).padStart(6, '0'); codes.set(email, { mac: seal(email + code), until: Date.now() + 6e5, tries: 0 });
    await call(RESEND + '/emails', { method: 'POST', headers: { authorization: 'Bearer ' + E.RESEND_API_KEY, 'content-type': 'application/json' }, body: JSON.stringify({ from: E.EMAIL_FROM, to: [email], subject: code + ' is your Panda admin code', text: `Your sign-in code is ${code}\n\nIt works for 10 minutes, once. If you did not ask for it, you can ignore this email.` }) }); return;
  }
  if (p === '/api/admin/enter') {
    limit(req, 'enter', 15); const c = codes.get(email); if (!c || Date.now() > c.until || ++c.tries > 5) { codes.delete(email); throw new Say('This code has expired. Please ask for a new one.', 401); }
    if (!same(c.mac, seal(email + String(b.code || '').replace(/\D/g, '')))) throw new Say('That code is not right. Please check the email.', 401); codes.delete(email); const me = await boss('who', { email }); if (!me) throw new Say('This address has no access.', 403);
    res.setHeader('set-cookie', cookie(pass(email), HOURS * 3600)); return json(res, 200, me);
  }
  if (p === '/api/admin/leave') { res.setHeader('set-cookie', cookie('', 0)); return json(res, 200, { ok: true }); }
  const me = await whois(req); if (!me) throw new Say('Please sign in.', 401); const page = { q: String(b.q || ''), limit: Math.min(5000, Math.max(1, +b.limit || 25)), offset: Math.max(0, +b.offset || 0), status: ['paid', 'pending'].includes(b.status) ? b.status : '' };
  if (p === '/api/admin/stats') return json(res, 200, { me, ...await stats(), version: await getRelease().then(r => r.version).catch(() => '') });
  if (p === '/api/admin/orders' || p === '/api/admin/customers') { const [r, own] = await Promise.all([boss(p.slice(11), page), mine()]); return json(res, 200, { ...r, rows: (r.rows || []).map(x => own.includes(String(x.email).toLowerCase()) ? { ...x, own: true } : x) }); }
  if (p === '/api/admin/own') { if (!goodEmail(email)) throw new Say('This address is not right.'); return json(res, 200, { own: await ask('panda-journey', { own: { email, on: b.on === true } }) }); }
  if (p === '/api/admin/journey') { await saveSteps(); return json(res, 200, await ask('panda-journey', REF.test(b.reference || '') ? { reference: b.reference, most: 20 } : { days: [1, 7, 30, 90].includes(b.days) ? b.days : 30, most: 3000 })); }
  if (p === '/api/admin/send') { if (!REF.test(b.reference || '')) throw new Say('This order was not found.', 404); const o = await db('get', { reference: b.reference }); if (o?.status !== 'paid') throw new Say('Only paid orders have a download link.'); await mail(o, true); return json(res, 200, { ok: true }); }
  if (p.startsWith('/api/admin/admins')) {
    if (me.role !== 'superadmin') throw new Say('Only the superadmin can do this.', 403);
    if (p.endsWith('/add')) { if (!goodEmail(email)) throw new Say('Please enter a full email address.'); await boss('admin_add', { email, by: me.email }); }
    if (p.endsWith('/remove') && !(await boss('admin_remove', { email })).ok) throw new Say('This person cannot be removed.');
    return json(res, 200, await boss('admins'));
  }
  return json(res, 404, { error: 'Not found' });
}
const desk = new Map(fs.readdirSync(path.join(HERE, 'admin')).map(n => { const b = fs.readFileSync(path.join(HERE, 'admin', n)); return ['/admin' + (n === 'index.html' ? '' : '/' + n), { b, type: TYPES[path.extname(n)] || 'application/octet-stream', html: true, tag: '"' + crypto.createHash('sha1').update(b).digest('base64url').slice(0, 16) + '"' }]; }));
// each script and style address changes with its content, so no browser or cache runs an old panel with a new page
{ const d = desk.get('/admin'); d.b = Buffer.from(d.b.toString().replace(/\/admin\/(admin\.(?:js|css))/g, (m, n) => `${m}?v=${crypto.createHash('sha256').update(desk.get('/admin/' + n).b).digest('hex').slice(0, 8)}`)); d.tag = '"' + crypto.createHash('sha1').update(d.b).digest('base64url').slice(0, 16) + '"'; }

export const server = http.createServer(async (req, res) => {
  const u = new URL(req.url, 'http://x'), p = u.pathname.length > 1 ? u.pathname.replace(/\/+$/, '') : '/';
  try {
    if (p === '/api/release-check') { const n = u.searchParams.get('n') || ''; return sent.has(n) ? json(res, 200, { sent: n }) : json(res, 404, { error: 'Not found' }); }
    if (p === '/health') return json(res, 200, { ok: true, ready: need.length === 0, paddle: PAD ? PAD.test ? 'sandbox' : 'live' : 'off', paystack: (/^sk_(live|test)_/.exec(E.PAYSTACK_SECRET_KEY || '') || [])[1] || 'off', dollars: DOLLARS });
    if (p.startsWith('/api/admin/')) return await admin(req, res, p);
    if (desk.has(p) && req.method === 'GET') { res.setHeader('x-robots-tag', 'noindex, nofollow'); return file(req, res, desk.get(p)); }
    if (req.method === 'POST') {
      if (p === '/api/checkout') { limit(req, 'buy', 12); const b = await read(req), r = await checkout(b, req); return json(res, 200, r); }
      if (p === '/api/later') { await later(await read(req), req); return json(res, 200, { ok: true }); }
      if (p === '/api/step') return await journey(req, res);
      if (p === '/api/resend') { limit(req, 'again', 4); const b = await read(req), email = String(b.email || '').trim(); if (!goodEmail(email)) throw new Say('Please enter the email address you paid with.'); if (need.length) throw new Say('This is not open yet.', 503); const [o] = await db('by_email', { email }); if (o) await mail(o, true); return json(res, 200, { ok: true }); }
      if (p === '/api/launcher') { limit(req, 'launcher', 60); return json(res, 200, await look(await read(req))); }
      // A webhook is only a nudge: the payment is always confirmed with Paystack before anything is sent.
      if (p === '/api/paystack/webhook') { const b = await read(req), r = b?.data?.reference; if (REF.test(r || '') && !need.length) await settle(r); return json(res, 200, { ok: true }); }
      if (p === '/api/paddle/webhook') {
        const body = await raw(req); if (!PAD || need.length) throw new Say('Not open yet', 503); if (!signed(req.headers['paddle-signature'], body, E.PADDLE_WEBHOOK_SECRET) || !await fromPaddle(req)) { console.error('Refused a Paddle webhook'); throw new Say('Not signed by Paddle', 401); }
        let b; try { b = JSON.parse(body); } catch { throw new Say('Bad request'); } json(res, 200, { ok: true });   // answer first: Paddle waits five seconds
        const r = b.data?.custom_data?.reference; console.log('paddle', b.event_type, b.event_id); if (['transaction.paid', 'transaction.completed'].includes(b.event_type) && REF.test(r || '')) settle(r).catch(e => console.error('paddle', r, e.message)); return;
      }
      return json(res, 404, { error: 'Not found' });
    }
    if (req.method !== 'GET' && req.method !== 'HEAD') return json(res, 405, { error: 'Not allowed' });
    if (p === '/api/shop') return json(res, 200, { dollars: DOLLARS });
    if (p === '/api/paddle') return json(res, 200, PAD ? { token: E.PADDLE_CLIENT_TOKEN, test: PAD.test } : {});
    if (p === '/api/order') { limit(req, 'order', 200); const r = u.searchParams.get('reference') || ''; if (!REF.test(r) || need.length) throw new Say('This order was not found.', 404); const o = await settle(r); if (!o) throw new Say('This order was not found.', 404); const [a, d] = o.email.split('@'); return json(res, 200, { status: o.status, state: o.state, emailed: !!o.emailed_at, email: a.slice(0, 2) + '•••@' + d, download: o.status === 'paid' ? link(r) : undefined }); }
    if (p === '/launcher') return launcher(req, res, u.searchParams);
    if (p === '/download') return await download(req, res, u.searchParams);
    if (p.endsWith('.html') || (u.pathname !== p && files.has(p))) { const to = p.replace(/\.html$/, '').replace(/^\/index$/, '/'); if (files.has(to)) { res.writeHead(301, { ...SAFE, location: to + u.search }); return res.end(); } }   // one address for each page
    const also = { '/terms-of-service': '/terms', '/terms-and-conditions': '/terms', '/privacy-policy': '/privacy', '/refund-policy': '/refunds', '/refund': '/refunds', '/price': '/pricing', '/prices': '/pricing', '/docs': '/documentation', '/doc': '/documentation', '/help': '/documentation', '/comparison': '/compare', '/alternative': '/alternatives', '/use-case': '/use-cases', '/integration': '/integrations', '/free': '/free-tools', '/template': '/templates', '/change-log': '/changelog', '/releases': '/changelog', '/sitemap_index.xml': '/sitemap.xml', '/sitemap-index.xml': '/sitemap.xml' }[p]; if (also) { res.writeHead(301, { ...SAFE, location: also }); return res.end(); }
    const f = files.get(p); if (f) return file(req, res, f); return file(req, res, files.get('/404'), 404);
  } catch (e) {
    if (!(e instanceof Say)) console.error(p, e.message); if (res.headersSent) return res.destroy(); const m = e instanceof Say ? e.message : 'Something went wrong on our side. Please try again in a minute.', code = e.code >= 400 && e.code < 600 ? e.code : 500;
    if (p.startsWith('/api')) return json(res, code, { error: m }); const f = files.get('/message'); const b = f.b.toString().replace('{{message}}', m.replace(/</g, '&lt;')); res.writeHead(code, { ...SAFE, 'content-type': f.type, 'cache-control': 'no-store' }); res.end(b);
  }
});
if (process.argv[1] === fileURLToPath(import.meta.url)) { const port = +E.PORT || 80; server.listen(port, '0.0.0.0', () => console.log('Panda shop on port ' + port)); if (!need.length) { getRelease().catch(e => console.error('installer', e.message)); setInterval(sweep, 120000).unref(); } for (const s of ['SIGTERM', 'SIGINT']) process.on(s, () => { saveSteps().catch(() => { }).finally(() => server.close(() => process.exit(0))); setTimeout(() => process.exit(0), 9000).unref(); }); }
