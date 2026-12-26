// Writes a name as a signature in the browser, with the same strokes as the Windows app (src/Panda.Core/Signature.cs and Arabic.cs).
// {{data}} is filled in from the app's own letter files by web/build/build.mjs, so the website and the app always match.
const Pen2 = (() => {
  const D = {{data}};
  const O = (X, Y) => ({ X, Y }), pt = s => { const q = s.replace('!', '').split(','); return O(+q[0], +q[1]); }, sharpOf = c => c.map(x => x.endsWith('!')), rows = f => D[f].map(l => l.split('|')), dist = (a, b) => Math.hypot(a.X - b.X, a.Y - b.Y);
  const Looks = [[1.00, 1.00, .068, .00, 1.00, .00, .10, 0, "", "over", 1.00, false],
    [1.02, 1.00, .068, .00, 1.04, .06, .02, 0, "under", "long", 1.05, false],
    [1.00, .96, .070, .00, 1.00, .35, .62, 0, "", "rise", 1.00, true],
    [1.00, 1.00, .070, .00, 1.00, .02, .04, 0, "return", "rise", 1.08, false],
    [1.00, 1.00, .066, .00, 1.00, -.02, .04, .13, "embrace", "rise", 1.00, true],
    [.92, .94, .072, .04, 1.12, .00, -.08, 0, "", "line", 1.10, false],
    [1.10, 1.08, .072, -.04, .90, .00, .00, 0, "", "curl", 1.05, false],
    [1.00, 1.00, .072, .00, 1.00, .00, .04, 0, "rule", "curl", 1.10, true],
    [.92, .96, .074, .08, 1.06, .14, .06, 0, "return", "line", 1.45, true],
    [1.04, 1.02, .088, .03, 1.08, .00, .02, .03, "", "halo", 1.00, false, 1.15],
    [1.00, .98, .092, .06, 1.12, .12, .10, .05, "return", "line", 1.00, true, 1.15],
    [1.06, 1.00, .084, .00, 1.18, .00, .00, 0, "under", "halo", 1.05, false, 1.15],
    [.98, .96, .096, .08, 1.04, .40, .55, .06, "", "long", 1.00, false, 1.15],
    [1.02, 1.00, .086, .04, 1.14, .04, .02, .09, "embrace", "curl", 1.00, false, 1.10],
    [.96, .96, .100, .10, 1.10, .00, .02, .05, "mark", "rise", 1.05, true, 1.20],
    [1.08, .92, .090, .02, 1.20, .16, .16, 0, "embrace", "line", 1.05, true, 1.10],
    [1.00, 1.04, .094, .07, .98, .28, .42, .07, "return", "rise", 1.00, false, 1.15],
    [1.10, 1.06, .080, .05, 1.06, .00, .06, .10, "under", "rise", 1.00, true, 1.10],
    [.94, .96, .098, .12, 1.16, .08, .04, 0, "rule", "halo", 1.05, false, 1.15],
    [1.04, .98, .090, .09, 1.08, .46, .62, .10, "embrace", "long", 1.00, false, 1.10]].map(([One, Two, Small, Lean, Stretch, Drop, Tuck, Climb, Sweep, End, Pen, Alt, Bold = 1]) => ({ One, Two, Small, Lean, Stretch, Drop, Tuck, Climb, Sweep, End, Pen, Alt, Bold }));
  const Hands = [[1.35, 0.12, 0.55, 1.5, 0.1, 1.0, "oval", 1.1],
    [1.7, 0.2, 0.45, 1.4, 0.08, 1.6, "blade", 1.15],
    [1.4, 0.12, 1.3, 2.9, 0.12, 0.6, "lines", 1.1],
    [1.8, 0.08, 0.6, 1.6, 0.05, 0.8, "swan", 1.05],
    [1.6, 0.18, 0.7, 1.8, 0.1, 1.4, "peak", 1.1],
    [1.45, 0.06, 1.5, 3.1, 0.08, 0.8, "crest", 1.05],
    [1.35, 0.14, 0.7, 1.8, 0.1, 1.2, "under", 1.25],
    [1.8, 0.22, 0.5, 1.5, 0.1, 1.0, "hook", 1.0],
    [1.5, 0.1, 1.1, 2.6, 0.04, 1.6, "ribbon", 1.1],
    [1.6, 0.14, 0.4, 1.3, 0.12, 2.2, "double", 1.1],
    [2.0, 0.1, 0.8, 2.0, 0.06, 1.0, "infinity", 1.0],
    [1.55, 0.24, 0.3, 1.2, 0.16, 1.8, "swan", 1.15],
    [1.9, 0.16, 1.4, 3.0, 0.08, 0.6, "oval", 1.0],
    [2.1, 0.18, 0.3, 1.2, 0.05, 2.0, "under", 1.1],
    [1.45, 0.1, 0.5, 1.5, 0.14, 1.2, "infinity", 1.15],
    [1.85, 0.22, 1.2, 2.7, 0.1, 0.8, "blade", 1.05],
    [1.95, 0.12, 0.5, 1.5, 0.08, 1.4, "crest", 1.0],
    [1.35, 0.2, 0.9, 2.2, 0.14, 2.4, "lines", 1.0],
    [1.75, 0.06, 0.2, 1.0, 0.06, 1.0, "double", 1.05],
    [2.0, 0.2, 1.0, 2.4, 0.12, 1.2, "peak", 1.0]].map(([Tall, Lean, Up, Over, Climb, Long, Sweep, Pen]) => ({ Tall, Lean, Up, Over, Climb, Long, Sweep, Pen }));
  const Caps = Object.fromEntries(rows('capitals').map(p => [p[0], { Join: pt(p[1]), S: p.slice(2).map(s => { const c = s.replace(/[>\]]$/, '').split(' '); return { Out: s.endsWith('>'), Full: s.endsWith(']'), P: c.map(pt), Sharp: sharpOf(c) }; }) }]));
  const Small = Object.fromEntries(rows('scribble').map(p => [p[0].split(' ')[0], { Next: +p[0].split(' ')[1], S: p.slice(1).map(s => { const c = s.split(' '); return [c.map(pt), sharpOf(c)]; }) }]));
  const Letters = Object.fromEntries(rows('arabic').map(p => { const h = p[0].split(' '), c = p[1].split(' '); return [h[0] + ' ' + h[1], { Wide: +h[2], P: c.map(pt), Sharp: sharpOf(c), More: p.slice(2).map(s => s.split(' ').map(pt)) }]; }));
  const Names = Object.fromEntries(rows('names').flatMap(p => p[1].split(' ').map(n => [n, p[0]]))), Alphabet = {'ا':[null,"alif",0],'أ':[null,"alif",9],'إ':[null,"alif",-9],'آ':[null,"alif",8],'ٱ':[null,"alif",0],'ب':["tooth","beh",-1],'پ':["tooth","beh",-3],'ت':["tooth","beh",2],'ث':["tooth","beh",3],'ٹ':["tooth","beh",9],'ن':["tooth","noon",1],'ں':["tooth","noon",0],'ي':["tooth","yeh",-2],'ی':["tooth","yeh",-2],'ى':["tooth","yeh",0],'ے':["tooth","yeh",0],'ئ':["tooth","yeh",9],'ج':["hah","hah",-1],'چ':["hah","hah",-3],'ح':["hah","hah",0],'خ':["hah","hah",1],'د':[null,"dal",0],'ذ':[null,"dal",1],'ڈ':[null,"dal",9],'ر':[null,"reh",0],'ز':[null,"reh",1],'ژ':[null,"reh",3],'ڑ':[null,"reh",9],'س':["seen","seen",0],'ش':["seen","seen",3],'ص':["sad","sad",0],'ض':["sad","sad",1],'ط':["tah","tah",0],'ظ':["tah","tah",1],'ع':["ain","ain",0],'غ':["ain","ain",1],'ف':["feh","feh",1],'ڤ':["feh","feh",3],'ق':["feh","qaf",2],'ك':["kaf","kaf",0],'ک':["kaf","kaf",0],'گ':["kaf","kaf",0],'ل':["lam","lam",0],'م':["meem","meem",0],'ه':["heh","heh",0],'ہ':["heh","heh",0],'ھ':["heh","heh",0],'ة':[null,"heh",2],'و':[null,"waw",0],'ؤ':[null,"waw",9],'ء':["","hamza",0]}, Pairs = { KB: [4, 2, true], YP: [3, 2, true], OE: [1, 1, false] }, Sounds = [["sh", "ش"], ["ch", "تش"], ["kh", "خ"], ["gh", "غ"], ["th", "ث"], ["dh", "ذ"], ["ph", "ف"], ["ng'", "نغ"], ["ck", "ك"], ["ou", "و"], ["oo", "و"], ["ee", "ي"], ["ai", "اي"], ["ay", "اي"], ["aa", "ا"], ["b", "ب"], ["c", "ك"], ["d", "د"], ["f", "ف"], ["g", "ج"], ["h", "ه"], ["j", "ج"], ["k", "ك"], ["l", "ل"], ["m", "م"], ["n", "ن"], ["p", "ب"], ["q", "ق"], ["r", "ر"], ["s", "س"], ["t", "ت"], ["v", "ف"], ["w", "و"], ["x", "كس"], ["y", "ي"], ["z", "ز"], ["a", "ا"], ["e", "ي"], ["i", "ي"], ["o", "و"], ["u", "و"]];
  const has = (o, k) => Object.prototype.hasOwnProperty.call(o, k), most = l => l.reduce((a, b) => b.P.length > a.P.length ? b : a);

  /** The same "random" numbers as .NET gives for a seed, so a name has the same small wobbles here and in the app. */
  function rand(seed) {
    const M = 2147483647, a = new Int32Array(56); let mj = 161803398 - (seed === -2147483648 ? M : Math.abs(seed)) | 0, mk = 1, ii = 0, x = 0, y = 21; a[55] = mj;
    for (let i = 1; i < 55; i++) { if ((ii += 21) >= 55) ii -= 55; a[ii] = mk; mk = mj - mk | 0; if (mk < 0) mk = mk + M | 0; mj = a[ii]; }
    for (let k = 1; k < 5; k++) for (let i = 1; i < 56; i++) { let n = i + 30; if (n >= 55) n -= 55; a[i] = a[i] - a[1 + n]; if (a[i] < 0) a[i] = a[i] + M; }
    return () => { if (++x >= 56) x = 1; if (++y >= 56) y = 1; let r = a[x] - a[y] | 0; if (r === M) r--; if (r < 0) r += M; a[x] = r; return r * (1 / M); };
  }
  const stable = s => { let h = 17; for (let i = 0; i < s.length; i++) h = Math.imul(h, 31) + s.charCodeAt(i) | 0; return h; };
  const plain = s => s.replace(/[łŁøØđĐ]/g, c => ({ ł: 'l', Ł: 'L', ø: 'o', Ø: 'O', đ: 'd', Đ: 'D' })[c]).normalize('NFD').replace(/\p{Mn}/gu, '');

  // ---------- the pen ----------
  function spline(p) {
    const n = p.length; if (n === 2) return [p[0], p[1]]; const t = [0]; for (let i = 1; i < n; i++) t[i] = t[i - 1] + Math.max(1e-4, dist(p[i], p[i - 1])) ** .7;
    const second = k => { const m = Array(n).fill(0), u = Array(n).fill(0); for (let i = 1; i < n - 1; i++) { const q = (t[i] - t[i - 1]) / (t[i + 1] - t[i - 1]), z = q * m[i - 1] + 2; m[i] = (q - 1) / z; const d = (p[i + 1][k] - p[i][k]) / (t[i + 1] - t[i]) - (p[i][k] - p[i - 1][k]) / (t[i] - t[i - 1]); u[i] = (6 * d / (t[i + 1] - t[i - 1]) - q * u[i - 1]) / z; } for (let i = n - 2; i >= 0; i--) m[i] = m[i] * m[i + 1] + u[i]; return m; }, X = second('X'), Y = second('Y'), r = [];
    for (let i = 0; i < n - 1; i++) { const h = t[i + 1] - t[i]; for (let j = 0; j < 40; j++) { const b = j / 40, a = 1 - b, k = (a * a * a - a) * h * h / 6, l = (b * b * b - b) * h * h / 6; r.push(O(a * p[i].X + b * p[i + 1].X + k * X[i] + l * X[i + 1], a * p[i].Y + b * p[i + 1].Y + k * Y[i] + l * Y[i + 1])); } }
    r.push(p[n - 1]); return r;
  }
  function even(q, step) {
    let all = 0; for (let i = 1; i < q.length; i++) all += dist(q[i], q[i - 1]); const n = Math.max(3, Math.round(all / step) + 1), r = Array(n), gap = all / (n - 1); r[0] = q[0]; r[n - 1] = q[q.length - 1]; let walked = 0, k = 1;
    for (let i = 1; i < q.length && k < n - 1; i++) { const l = dist(q[i], q[i - 1]); while (k < n - 1 && walked + l >= k * gap) { const z = l > 0 ? (k * gap - walked) / l : 0; r[k++] = O(q[i - 1].X + (q[i].X - q[i - 1].X) * z, q[i - 1].Y + (q[i].Y - q[i - 1].Y) * z); } walked += l; }
    while (k < n - 1) r[k++] = q[q.length - 1]; return r;
  }
  function smooth(r, times) { const n = r.length; for (let k = 0; k < times; k++) { let was = r[0]; for (let i = 1; i < n - 1; i++) { const now = r[i]; r[i] = O((was.X + 2 * now.X + r[i + 1].X) / 4, (was.Y + 2 * now.Y + r[i + 1].Y) / 4); was = now; } } }
  function curve(p, sharp, step, soft, pins) {
    const all = []; let from = 0; for (let to = 1; to < p.length; to++) { if (to < p.length - 1 && !(sharp && sharp[to])) continue; const part = even(spline(p.slice(from, to + 1)), step); smooth(part, Math.trunc(soft * soft / (step * step) * 2 + 1e-4)); if (all.length) { pins.push(all.length - 1); all.push(...part.slice(1)); } else all.push(...part); from = to; } return all;
  }
  function blur(v, k) { if (k < 1) return; const n = v.length, s = new Float64Array(n + 1); for (let pass = 0; pass < 3; pass++) { for (let i = 0; i < n; i++) s[i + 1] = s[i] + v[i]; for (let i = 0; i < n; i++) { const a = Math.max(0, i - k), b = Math.min(n - 1, i + k); v[i] = (s[b + 1] - s[a]) / (b - a + 1); } } }
  const turn = x => { const t = 2 * Math.PI; return x - t * Math.round(x / t); };
  /** ink is a list of rings: a stroke's outline, or [x, y, radius] for a dot. */
  function pen(ink, p, sharp, w, start = .16, finish = .32, small = false, soft = .055, baseline = 0, high = 0) {
    const step = small ? .003 : .010, pins = [], c = curve(p, sharp, step, small ? .0035 : soft, pins), n = c.length; if (n < 4) return; const r = Array(n), g = small ? 4 : 5, body = high > 0 ? c.map(q => q.Y < baseline - high * .8 ? .30 : q.Y > baseline + high * 1.6 ? .72 : 1) : null; if (body) blur(body, 8);
    for (let i = 0; i < n; i++) { const a = c[Math.max(0, i - g)], b = c[Math.min(n - 1, i + g)], m = c[i], dx = b.X - a.X, dy = b.Y - a.Y, l = Math.max(1e-5, Math.sqrt(dx * dx + dy * dy)), bend = Math.abs(turn(Math.atan2(b.Y - m.Y, b.X - m.X) - Math.atan2(m.Y - a.Y, m.X - a.X))) / (g * step), u = i / (n - 1); r[i] = small ? .30 + (body ? body[i] : 1) * .62 * Math.max(0, -dy / l) ** .8 + .34 * Math.max(0, 1 - Math.abs(dy) / l) : .38 + .12 * Math.max(0, -dy / l) + .56 * Math.min(1, (bend * .15) ** 1.15) + .05 * Math.sin(u * 7 + 1); }
    for (const k of pins) r[Math.min(n - 1, k)] = small ? .55 : .7; blur(r, Math.trunc((small ? .006 : .085) / step + 1e-4));
    for (let i = 0; i < n; i++) { const u = i / (n - 1); let v = r[i]; if (u < start) v *= .10 + .90 * Math.sin(u / start * Math.PI / 2); if (u > 1 - finish) v *= .05 + .95 * Math.sin((1 - u) / finish * Math.PI / 2); r[i] = v * w / 2; }
    const A = [], B = []; for (let i = 0; i < n; i++) { const a = c[Math.max(0, i - 1)], b = c[Math.min(n - 1, i + 1)], dx = b.X - a.X, dy = b.Y - a.Y, l = Math.max(1e-6, Math.sqrt(dx * dx + dy * dy)), nx = -dy / l * r[i], ny = dx / l * r[i]; A.push(O(c[i].X + nx, c[i].Y + ny)); B.push(O(c[i].X - nx, c[i].Y - ny)); }
    ink.push(B.concat(A.reverse())); for (const k of [...pins, 0, n - 1]) if (k < n) ink.push([c[k].X, c[k].Y, r[k]]);
  }
  /** Turns the name upright, moves it to 0,0 and gives its path and size, 100 units for an initial. */
  function settle(ink, climb) {
    const co = Math.cos(climb), si = Math.sin(climb), P = (x, y) => [(x * co - y * si) * 100, -(x * si + y * co) * 100]; let l = 1e9, t = 1e9, r = -1e9, b = -1e9; const see = (x, y, d = 0) => { l = Math.min(l, x - d); r = Math.max(r, x + d); t = Math.min(t, y - d); b = Math.max(b, y + d); };
    const o = ink.map(k => { if (k.length === 3 && typeof k[0] === 'number') { const [x, y] = P(k[0], k[1]); see(x, y, k[2] * 100); return [x, y, k[2] * 100]; } return k.map(q => { const z = P(q.X, q.Y); see(...z); return z; }); }); if (!o.length) return null;
    return { w: r - l, h: b - t, rings: o, l, t };
  }

  // ---------- English ----------
  function scribble(ink, w, L, x, y, p0, last, rnd) {
    const line = [], sharp = [], extra = [], h = L.Small, n = w.length, N = () => rnd() - .5; let at = x;
    for (let i = 0; i < n; i++) {
      let a; if (L.Alt || Math.trunc(rnd() * 3) === 0) a = has(Small, w[i] + '2') ? Small[w[i] + '2'] : null; if (!a) { if (!has(Small, w[i])) continue; a = Small[w[i]]; }
      const u = n < 3 ? 0 : i / (n - 1), t = h * (1.10 - .22 * u) * (1 + N() * .20), wide = h * (1.12 + .10 * u) * (1 + N() * .12), tall = 1 + N() * .22, up = h * N() * .14, M = (q, jig) => { const far = q.Y > 1.4 || q.Y < -.6, X = at + (far && q.Y < 0 ? .5 + (q.X - .5) * tall : q.X) * wide + L.Lean * q.Y * t + N() * h * jig; return O(X, y + up + q.Y * t * (far ? tall : 1) + N() * h * jig); };
      const [P, S] = a.S[0]; P.forEach((q, j) => { line.push(M(q, q.Y > 1.4 || q.Y < -.6 ? 0 : .08)); sharp.push(S[j]); });
      for (const [q] of a.S.slice(1)) { if (w[i] === 't' && w.indexOf('t') !== i) continue; const dot = q.length === 2 && w[i] !== 'x'; extra.push([q.map(z => M(z, .05)), dot ? 1 : w[i] === 't' ? .50 : .6, dot]); } at += a.Next * wide;
    }
    if (!line.length) return O(x, y); const e = line[line.length - 1], hang = 'gyjzf'.includes(w[n - 1]); let tail;
    { const Q = O, T = (() => { const O = (a, b) => Q(e.X + a, e.Y + b); return { ends: {over:[O(.06, .05), O(.10, -.06), O(.04, -.21), O(-.08, -.26), O(-.16, -.21), O(-.04, -.12), O(.22, -.02), O(.47, .09), O(.58, .19), O(.47, .28), O(.17, .32), O(-.16, .28), O(-.34, .19), O(-.22, .15), O(.08, .15), O(.42, .165), O(.76, .155)],long:[O(.05, .02), O(.13, -.015), O(.28, -.015), O(.52, .02), O(.82, .05)],line:[O(.05, .025), O(.14, .00), O(.40, -.005), O(.80, -.02), O(1.35, -.05)],halo:[O(.08, .03), O(.24, .00), O(.60, .10), O(.92, .36), O(.92, .68), O(.62, .82), O(.24, .70), O(.12, .50), O(.30, .42)],curl:[O(.06, .03), O(.16, .00), O(.30, -.01), O(.46, .03), O(.62, .14)],rise:[O(.05, .03), O(.13, .00), O(.24, .00), O(.42, .06), O(.62, .14)]}, plain: [O(.05, .012), O(.16, .005), O(.32, .01)], low: [O(.16, .09), O(.32, .13), O(.44, .11)] }; })(); tail = !last ? T.plain : hang && L.End !== 'over' ? T.low : T.ends[L.End] || T.ends.rise; }
    line.push(...tail); sharp.push(...tail.map(() => false)); pen(ink, line, sharp, p0 * .70 * L.Bold, .01, last ? .34 : .18, true, .055, y, h); for (const [p, k, dot] of extra) pen(ink, p, null, p0 * k * L.Bold * (dot && L.Bold > 1 ? .8 : 1), dot ? .3 : .35, dot ? .3 : .5, true); return e;
  }
  const band = (p, y) => Math.min(9, ...spline(p).filter(q => q.Y - y > -.04 && q.Y - y < .16).map(q => q.X));
  function sweep(ink, L, list, x0, e, y, p0) {
    const wide = Math.max(1.4, e - x0), Free = (w, a, b, ...p) => pen(ink, p, null, p0 * w, a, b);
    if (list.length) {
      const one = L.Sweep === 'embrace' ? list.length - 1 : 0, [k, q, s] = list[one]; list.forEach((o, n) => { if (n !== one) pen(ink, o[1], o[0].Sharp, p0 * o[2], .16, .5); }); const a = q[q.length - 1], a2 = q[q.length - 2], far = Math.max(a.X + 1.0, e + .75), b = Math.min(a.Y, y - .30) - (L.Sweep === 'embrace' && a.X - a2.X < .2 ? .24 : .06), d = far - a.X;
      let more = {under:[O(a.X + d * .45, b + .05), O(a.X + d * .80, b + .22), O(far, b + .42)],return:[O(a.X + d * .10, b), O(a.X + d * .28, b - .02), O(a.X + d * .60, b + .06), O(far - .12, b + .20), O(far, b + .28), O(far - .16, b + .33), O(far - .70, b + .34), O(Math.max(x0 + .2, a.X - .5), b + .32)],embrace:[O(a.X + d * .16, b + .00), O(a.X + d * .46, b + .06), O(a.X + d * .78, b + .28), O(far - .02, b + .54), O(far, b + .68), O(far - .18, b + .71), O(far - .70, b + .56), O(x0 + wide * .55, b + .20), O(x0 + wide * .20, b + .00), O(x0 - .16, b - .02), O(x0 - .46, b + .13), O(x0 - .54, b + .36), O(x0 - .40, b + .53), O(x0 - .12, b + .52)]}[L.Sweep]; const flat = a.X - a2.X > .2, keep = q.length - (flat ? 1 : 0), f = list[0][1]; if (flat && L.Sweep === 'return') more = more.slice(2);
      if (L.Sweep === 'embrace' && one > 0 && Math.abs(f[0].X - x0) < .45 && f[0].Y < f[3].Y) more = [...more.slice(0, -6), O(x0 + wide * .42, b + .14), O(x0 + wide * .20, b + .02), O(f[1].X + .34, b - .02), O(f[1].X + .05, b + .12), O(f[1].X - .04, f[1].Y), f[2], f[3]];
      pen(ink, [...q.slice(0, keep), ...more], [...k.Sharp.slice(0, keep), ...more.map(() => false)], p0 * s, .10, .34, false, .09);
    } else if (L.Sweep === 'mark') { const far = e + .30, u = y - .20; pen(ink, [O(x0 - .30, u - .13), O(x0 + wide * .30, u - .09), O(far, u + .02)], null, p0 * 1.5, .04, .45); for (const d of [.10, .20]) ink.push([far + d, u + .035, p0 * .46]); }
    else if (L.Sweep === 'under') Free(1, .14, .45, O(x0 + wide * .06, y - .06), O(x0 + wide * .28, y - .26), O(x0 + wide * .58, y - .37), O(e + .10, y - .30), O(e + .58, y - .02));
    else if (L.Sweep === 'return') Free(1, .10, .45, O(x0 + wide * .12, y - .12), O(x0 + wide * .34, y - .33), O(x0 + wide * .62, y - .40), O(e + .20, y - .30), O(e + .58, y - .17), O(e + .68, y - .10), O(e + .50, y - .06), O(e - .20, y - .07), O(x0 + wide * .40, y - .10));
    else if (L.Sweep === 'embrace') Free(1, .12, .28, O(x0 + wide * .60, y - .36), O(x0 + wide * .85, y - .34), O(e + .36, y - .06), O(e + .72, y + .28), O(e + .74, y + .40), O(e + .56, y + .43), O(e + .10, y + .28), O(x0 + wide * .48, y - .16), O(x0 + wide * .20, y - .36), O(x0 - .16, y - .38), O(x0 - .44, y - .22), O(x0 - .48, y + .00), O(x0 - .30, y + .12), O(x0 + .02, y + .06));
    else if (L.Sweep === 'rule') Free(1.1, .06, .70, O(x0 + wide * .32, y - .17), O(x0 + wide * .55, y - .165), O(e + .1, y - .15), O(e + .6, y - .14));
  }
  function english(name, look, weight) {
    const L = Looks[look], ink = []; let words = plain(name).split(/[^\p{L}\p{N}]+/u).filter(w => w); if (!words.length) return null; if (words.length > 3) words = [words[0], words[1].slice(0, 1), words[words.length - 1]];
    let x = 0, y = 0, x0 = 0, end = O(0, 0), held = null; const p0 = .042 * L.Pen * weight, sweeps = [], rnd = rand(stable(name) + look | 0);
    words.forEach((w, i) => {
      let s = i === 0 ? L.One : L.Two; const many = words.length === 3 ? .5 : 1; if (words.length === 3 && i === 1) s *= .82; const c = w[0].toUpperCase(), rest = w.slice(1).toLowerCase(), last = i === words.length - 1, cap = L.Alt && has(Caps, c + '2') ? Caps[c + '2'] : has(Caps, c) ? Caps[c] : null;
      if (cap) {
        const j = cap.Join.Y, low = Math.min(...cap.S.map(k => band(k.P, j))); if (i > 0) { x += (-low * L.Stretch - L.Tuck * many) * s + .10; y -= L.Drop * many; } else x0 = low * s;
        for (const k of cap.S) {
          let q = k.P.map(z => O(x + (z.X * L.Stretch + (z.Y - j) * L.Lean) * s, y + (z.Y - j) * s)), draw = k; const next = last ? '' : c + words[i + 1][0].toUpperCase();
          if (has(Pairs, next) && !(L.Alt && has(Caps, next[0] + '2')) && !(L.Alt && has(Caps, next.slice(1) + '2')) && k === most(cap.S)) { held = [k, q, next]; continue; }
          if (held && k === most(cap.S)) { const [from, to, second] = Pairs[held[2]], A = held[1], SA = held[0].Sharp, B = q, SB = k.Sharp; q = second ? [...B.slice(0, -to), ...A.slice(from)] : [...A.slice(0, -from), ...B.slice(to)]; draw = { Out: second && held[0].Out, Full: false, P: q, Sharp: second ? [...SB.slice(0, -to), ...SA.slice(from)] : [...SA.slice(0, -from), ...SB.slice(to)] }; held = null; }
          if (draw.Out && ['under', 'return', 'embrace'].includes(L.Sweep) && (last || L.Sweep !== 'return')) sweeps.push([draw, q, s]); else pen(ink, q, draw.Sharp, p0 * s, .24, draw.Full ? .02 : draw.Out ? .55 : .32);
        }
        x += cap.Join.X * s * L.Stretch; end = O(x, y); if (rest) { end = scribble(ink, rest, L, x, y, p0, last, rnd); x = end.X; }
      } else { x += .1; end = scribble(ink, w.toLowerCase(), L, x, y, p0, last, rnd); x = end.X; }
      if (!last) x += .04;
    });
    sweep(ink, L, sweeps, x0, end.X, y, p0); return settle(ink, L.Climb);
  }

  // ---------- Arabic ----------
  const isArabic = s => [...s].some(c => has(Alphabet, c));
  function inArabic(name) {
    if (isArabic(name)) return name; return plain(name).toLowerCase().split(/[^a-z']+/).filter(w => w).map(w => {
      if (has(Names, w)) return Names[w]; if (w.startsWith('al') && w.length > 4 && has(Names, w.slice(2))) return 'ال' + Names[w.slice(2)]; let r = '';
      for (let i = 0; i < w.length;) { if (i > 0 && w[i] === w[i - 1] && !'aeiou'.includes(w[i])) { i++; continue; } if (i === 0 && 'ei'.includes(w[0])) { r = 'إ'; i = 1; continue; } if (i === 0 && 'ou'.includes(w[0])) { r = 'أو'; i = 1; continue; } if (i === w.length - 1 && i > 1 && w[i] === 'e') break; const f = Sounds.find(q => w.startsWith(q[0], i)); if (!f) { i++; continue; } r += f[0] === 'e' && i > 0 ? '' : f[1]; i += f[0].length; } return r;
    }).filter(w => w).join(' ');
  }
  function arabic(name, look, weight) {
    const L = Hands[look], ink = [], h = .13, p0 = .036 * L.Pen * weight, lines = [], marks = []; let words = name.split(/[ \-_.،,]/).map(w => [...w].filter(c => has(Alphabet, c))).filter(w => w.length), x = 0; if (!words.length) return null; if (words.length > 3) words = [words[0], words[1], words[words.length - 1]];
    words.forEach((w, n) => {
      const y = n * L.Up * h * 1.6; if (n > 0) x += .5 - L.Over; let line = null, joined = false; const At = (u, v, top) => { if (v > 2) v = 2 + (v - 2) * top; return O(-(x + u) * h + Math.max(0, v) * h * L.Lean, y + v * h); };
      w.forEach((ch, i) => {
        const a = Alphabet[ch], next = i < w.length - 1 && !!a[0] && w[i + 1] !== 'ء', form = joined ? next ? 'M' : 'F' : next ? 'I' : 'S', first = i === 0, end = i === w.length - 1, final = n === words.length - 1; let shape = next ? a[0] : a[1]; if (first && (look & 1) === n % 2 && has(Letters, shape + '2 ' + form)) shape += '2'; let g = Letters[shape + ' ' + form] || Letters[shape + ' S'];
        const big = first ? n === 0 ? /^(alif|lam)/.test(shape) ? 1.12 : 1.9 : 1.3 : 1, tail = end && final && !shape.startsWith('alif') ? 1.45 : 1; if (big !== 1 || tail !== 1) g = { Wide: g.Wide * big, P: g.P.map(q => O(q.X * big * tail, q.Y * big * (tail > 1 ? 1.12 : 1))), Sharp: g.Sharp, More: g.More.map(m => m.map(q => O(q.X * big * tail, q.Y * big))) }; shape = shape.replace('2', '');
        const top = L.Tall * (i === 0 && n === 0 ? 1.28 : 1); if (!joined) { line = { P: [], S: [] }; lines.push(line); } for (let k = joined ? 1 : 0; k < g.P.length; k++) { line.P.push(At(g.P[k].X, g.P[k].Y, top)); line.S.push(g.Sharp[k]); }
        for (const m of g.More) marks.push([m.map(q => At(q.X, q.Y, top)), 1]); dots(shape, form, big * tail, big, a[2], At); let wide = g.Wide; if (next && i === w.length - 2 && final) { wide += L.Long; line.P[line.P.length - 1] = At(wide, 0, 1); } x += wide + (next ? 0 : .25); joined = next;
      });
    });
    function dots(shape, form, sx, sy, n, At) {
      if (!n) return; const up = n > 0, d = Math.abs(n), alone = form === 'F' || form === 'S', cx = sx * ({ beh: 1.9, noon: 1.25, yeh: 1.6, seen: .75, sad: 1.1, tah: 2.0, feh: .65, qaf: .65, hah: alone ? up ? .9 : .7 : 1.0, alif: 0, ain: .8 }[shape] ?? .5), cy = sy * (up ? { alif: 3.2, feh: 2.3, qaf: 2.3, noon: .9, ain: form === 'S' ? 3.0 : form === 'I' ? 2.6 : 1.9, reh: 1.8, tah: 1.8, dal: 2.5, hah: 2.4 }[shape] ?? 1.9 : { hah: alone ? -.75 : -.95, yeh: -2.6, alif: -1.0 }[shape] ?? -.95), T = L.Tall, mark = (w, ...q) => marks.push([q.map(z => At(cx + z[0], cy + z[1], 1)), w]);
      if (d === 1) mark(1.25, [-.16, .12], [0, .02], [.16, -.12]); else if (d === 2) mark(1.1, [-.45, .14], [0, .02], [.45, -.08]); else if (d === 3) mark(1.0, [-.45, -.10], [-.05, .42], [.05, .40], [.45, -.12]); else if (d === 8) mark(.9, [-.9, 2.9 * T], [-.4, 3.2 * T], [.1, 2.9 * T], [.6, 3.2 * T]); else { const o = shape === 'alif' && up ? .55 : 0; mark(.8, [o - .05, .30], [o + .22, .42], [o + .32, .16], [o - .02, .06], [o + .45, -.14]); }
    }
    const all = lines.flatMap(q => q.P), r = Math.max(...all.map(q => q.X)); let l = Math.min(...all.map(q => q.X)); flow(ink, L, lines, p0, l, r);
    for (const [p, w] of marks) if (p.length === 3 && dist(p[0], p[2]) > 3 * h) letter(ink, [O(p[0].X - .035, p[0].Y - .05), ...p], null, p0); else brush(ink, p, null, p0 * w, .12, .35); return settle(ink, L.Climb);
  }
  const brush = (ink, p, s, w, a, b) => pen(ink, p, s, w, a, b, true, .012), letter = (ink, p, s, w) => pen(ink, p, s, w * 1.18, .08, .09, false, .009);
  function flow(ink, L, lines, p0, l, r) {
    const all = lines.flatMap(q => q.P), W = Math.max(.9, r - l), top = Math.max(.72, ...all.map(q => q.Y)), low = Math.min(-.10, ...all.map(q => q.Y)), { P: last, S: turns } = lines[lines.length - 1], e = last[last.length - 1]; if (l > r - W) l = r - W; const c = (l + r) / 2, a = lines[0].P[0];
    const Free = (w, a, b, ...q) => pen(ink, q, null, p0 * 1.25 * w, a, b, false, .05), Pen = (q, s, w, a, b, _, soft) => pen(ink, q, s, w, a, b, false, soft);
    const On = (w, ...q) => { if (last.length > 4 && last[last.length - 1].Y - last[last.length - 2].Y > .05 && e.Y < .30) { last.pop(); turns.pop(); } const z0 = last[last.length - 2], z1 = last[last.length - 1], high = e.Y > .30 || Math.abs(z1.Y - z0.Y) > Math.abs(z1.X - z0.X) * 1.3; pen(ink, [...(high ? [] : last.slice(-2)), ...q], null, p0 * 1.2 * w, high ? .12 : .02, .30, false, .045); };
    const Dash = (x, y) => { brush(ink, [O(x + .10, y + .015), O(x, y), O(x - .10, y - .015)], null, p0 * .9, .1, .3); for (const d of [.19, .26]) brush(ink, [O(x - d + .012, y - .01), O(x - d, y - .02), O(x - d - .012, y - .03)], null, p0 * 1.2, .1, .3); };
    switch (L.Sweep) {
            case "oval": On(.95, O(l - .20, .02), O(l - .34, .34), O(l - .10, .74), O(l + W * .40, .98), O(r + .04, .94), O(r + .34, .62), O(r + .24, .18), O(r - W * .20, low - .16), O(l + W * .20, low - .24), O(l - .30, low - .22)); break;
            case "blade": Free(1.25, .05, .55, O(l - .62, low - .30), O(l - .10, low - .16), O(c, low - .06), O(r + .30, low + .03), O(r + .95, low + .02)); Free(.9, .10, .40, O(l - .60, low - .31), O(l - .40, low - .31), O(l - .16, low - .25)); Free(1.05, .06, .45, O(l + W * .34, top + .16), O(l + W * .12, .36), O(l - .28, low - .12), O(l - .44, low - .30)); break;
            case "lines": for (let k = 0; k < 3; k++) Free(1.35 - k * .22, .05, .30, O(r + .16 - k * .12, low + .02 - k * .085), O(c, low - .08 - k * .085), O(l - .16 + k * .14, low - .16 - k * .080)); On(.9, O(l - .16, .06), O(l - .30, .30), O(l - .16, .60), O(l + W * .30, .80), O(r - W * .10, .84), O(r + .24, .78)); break;
            case "swan": On(.95, O(l - .22, low + .02), O(l - .16, low - .20), O(l + W * .25, low - .36), O(r - W * .15, low - .32), O(r + .38, low - .06), O(r + .85, low + .34)); break;
            case "peak": Pen([O(l - .85, low - .02), O(l - .40, .16), O(l + W * .22, .36), O(l - .05, low + .04), O(l - .50, low - .42), O(l + W * .30, low - .22), O(r + .20, low - .10), O(r + .80, low - .08)], [false, false, true, false, true, false, false, false], p0 * 1.15, .06, .40, false, .04); break;
            case "crest": Free(1, .30, .45, O(r - .02, .10), O(r + .24, top * .60), O(r + .16, top + .16), O(r - W * .20, top + .30), O(l + W * .20, top + .20), O(l - .30, top - .10), O(l - .62, top - .42)); Free(.9, .08, .5, O(l - .20, low - .16), O(c, low - .12), O(r + .45, low - .02)); break;
            case "double": Pen([O(r + .55, low + .06), O(c, low - .06), O(l - .60, low - .22), O(l - .10, low - .18), O(c + W * .2, low - .15), O(r + .35, low - .10)], [false, false, true, false, false, false], p0 * 1.2, .12, .40, false, .04); break;
            case "infinity": On(.95, O(l - .28, .04), O(l - .56, low + .02), O(l - .52, low - .18), O(l - .15, low - .20), O(c, low - .06), O(r + .30, low + .20), O(r + .62, low + .20), O(r + .62, low - .02), O(r + .20, low - .18), O(c, low - .26), O(l - .70, low - .36)); break;
            case "under": Free(1.0, .06, .34, O(r + .22, low - .05), O(c, low - .12), O(l - .26, low - .22)); Dash(c + .10, low - .30); break;
            case "hook":  Free(1, .22, .06, O(l + W * .06, top * .62), O(l + W * .02, top * 1.02), O(l + W * .34, top * 1.24), O(r - W * .14, top * 1.20), O(r + .20, top * .78), O(r + .06, .12), O(c + .06, low - .10), O(l - .16, low - .22), O(l - .58, low - .30)); break;
            case "ribbon": On(.95, O(l - .24, .00), O(l - .46, -.06), O(l - .54, low - .06), O(l - .30, low - .16), O(c, low - .10), O(r + .30, low + .06), O(r + .52, low + .02), O(r + .40, low - .10), O(c + .10, low - .20), O(l + .10, low - .24)); Dash(c - .1, low - .36); break;
    }
    for (const q of lines) letter(ink, q.P, q.S, p0);
  }

  /** The signature as { w, h, rings }, or nothing when the name has no letters. */
  const write = (name, look, weight = 1.12) => isArabic(name) ? arabic(name, look, weight) : english(name, look, weight);
  function draw(ctx, s, z, color) { ctx.save(); ctx.scale(z, z); ctx.translate(-s.l, -s.t); ctx.fillStyle = color; ctx.beginPath(); for (const k of s.rings) if (k.length === 3 && typeof k[0] === 'number') { ctx.moveTo(k[0] + k[2], k[1]); ctx.arc(k[0], k[1], k[2], 0, 2 * Math.PI, true); } else { k.forEach((q, i) => i ? ctx.lineTo(q[0], q[1]) : ctx.moveTo(q[0], q[1])); ctx.closePath(); } ctx.fill(); ctx.restore(); }
  return { write, draw, inArabic, isArabic };
})();

// ---------- the panel: type a name and see it signed ----------
for (const box of document.querySelectorAll('[data-maker]')) {
  const $1 = s => box.querySelector(s), name = $1('.mk-name'), arab = $1('.mk-ar'), spell = $1('.mk-spell'), grid = $1('.mk-grid'), big = $1('.mk-big'), more = $1('.mk-more'), say = $1('.mk-say'), calm = matchMedia('(prefers-reduced-motion: reduce)').matches; let lang = box.dataset.maker || 'en', weight = 1.12, color = '#101014', look = +(box.dataset.look || 1), shown = 6, wait = 0, run = 0, seen = false;
  const text = () => { const n = name.value.trim() || name.placeholder; return lang === 'ar' && !Pen2.isArabic(n) ? arab.value.trim() : n; };
  function paint(c, s, pad) { const d = Math.min(2, devicePixelRatio || 1), w = c.clientWidth, h = c.clientHeight; c.width = w * d; c.height = h * d; if (!s || !w) return null; const x = c.getContext('2d'), z = Math.min((w - pad * 2) / s.w, (h - pad * 2) / s.h), at = [(w - s.w * z) / 2, (h - s.h * z) / 2]; x.scale(d, d); x.translate(...at); Pen2.draw(x, s, z, color); return { x: at[0], w: s.w * z }; }
  /** The chosen one, written onto the page from its first letter to its last. */
  function sign() {
    const t = text(), s = Pen2.write(t, look, weight), at = paint(big, s, 10), me = ++run; big.setAttribute('aria-label', s ? 'Signature of ' + t : 'No signature yet'); say.textContent = s ? 'Style ' + (look + 1) + ' of 20' : 'Type at least one letter.'; if (!at || calm || !seen) { big.style.clipPath = ''; return; }
    const rtl = Pen2.isArabic(t), from = performance.now(), W = big.clientWidth, all = 1100; (function step(now) { if (me !== run) return; const u = Math.min(1, (now - from) / all), e = 1 - (1 - u) ** 2, x = at.w * e + 6; big.style.clipPath = u === 1 ? '' : rtl ? `inset(0 0 0 ${Math.max(0, at.x + at.w - x)}px)` : `inset(0 ${Math.max(0, W - at.x - x)}px 0 0)`; if (u < 1) requestAnimationFrame(step); })(from);
  }
  function tiles() {
    const t = text(); while (grid.children.length < shown) { const k = grid.children.length, b = document.createElement('button'), c = document.createElement('canvas'), n = document.createElement('span'); b.type = 'button'; n.textContent = 'Style ' + (k + 1); b.append(c, n); b.setAttribute('aria-label', 'Style ' + (k + 1)); b.onclick = () => { look = k; mark(); sign(); }; grid.append(b); }
    [...grid.children].forEach((b, k) => paint(b.firstChild, Pen2.write(t, k, weight), 8)); mark();
  }
  const mark = () => [...grid.children].forEach((b, k) => b.setAttribute('aria-pressed', k === look));
  function all() { const own = Pen2.isArabic(name.value); spell.hidden = !(lang === 'ar' && !own && name.value.trim()); box.querySelectorAll('[data-lang]').forEach(b => { b.setAttribute('aria-pressed', own ? b.dataset.lang === 'ar' : b.dataset.lang === lang); b.disabled = own && b.dataset.lang === 'en'; }); tiles(); sign(); }
  const later = () => { clearTimeout(wait); wait = setTimeout(all, 90); };
  const tell = (a, b) => dispatchEvent(new CustomEvent('panda-step', { detail: [a, b] }));   // says that a signature was tried, never the name
  name.addEventListener('input', () => { tell('signature', 'typed a name'); arab.value = Pen2.inArabic(name.value.trim() || name.placeholder); later(); }); arab.addEventListener('input', later); arab.value = Pen2.inArabic(name.value || name.placeholder);
  box.querySelectorAll('[data-lang]').forEach(b => b.onclick = () => { lang = b.dataset.lang; tell('signature', lang === 'ar' ? 'Arabic' : 'English'); all(); });
  for (const [q, set] of [['data-pen', v => weight = +v], ['data-ink', v => color = v]]) box.querySelectorAll(`[${q}]`).forEach(b => b.onclick = () => { set(b.getAttribute(q)); box.querySelectorAll(`[${q}]`).forEach(o => o.setAttribute('aria-pressed', o === b)); all(); });
  more.onclick = () => { tell('signature', 'all 20 styles'); shown = 20; more.hidden = true; grid.classList.add('all'); tiles(); };
  let size = 0; new ResizeObserver(() => { if (box.clientWidth !== size) { size = box.clientWidth; run++; big.style.clipPath = ''; tiles(); paint(big, Pen2.write(text(), look, weight), 10); } }).observe(box);
  new IntersectionObserver((l, o) => { if (l.some(x => x.isIntersecting)) { o.disconnect(); seen = true; sign(); } }, { threshold: .3 }).observe(big); all();
}
