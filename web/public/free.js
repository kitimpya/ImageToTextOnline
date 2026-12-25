// Free tools. Everything happens in the browser and nothing is sent anywhere.
{
  const q = s => document.querySelector(s), say = (id, m) => q(id).textContent = m;
  const save = (b, name) => { const a = document.createElement('a'); a.href = URL.createObjectURL(b); a.download = name; document.body.append(a); a.click(); a.remove(); setTimeout(() => URL.revokeObjectURL(a.href), 30000); };
  const base = f => f.name.replace(/\.[^.]+$/, ''), blob = (c, t, k) => new Promise((ok, no) => c.toBlob(b => b ? ok(b) : no(new Error('empty')), t, k));
  // a phone photo can be larger than a browser can draw, so very large ones are made smaller
  const draw = async (f, white) => { const b = await createImageBitmap(f), k = Math.min(1, 6000 / Math.max(b.width, b.height), Math.sqrt(16e6 / (b.width * b.height))), c = document.createElement('canvas'); c.width = Math.max(1, Math.round(b.width * k)); c.height = Math.max(1, Math.round(b.height * k)); const x = c.getContext('2d'); if (white) { x.fillStyle = '#fff'; x.fillRect(0, 0, c.width, c.height); } x.drawImage(b, 0, 0, c.width, c.height); b.close(); return c; };
  const bad = f => /\.hei[cf]$/i.test(f.name) ? `${f.name} is an iPhone HEIC photo, and most browsers cannot open it. The Windows app can.` : `${f.name} could not be opened as a picture.`;
  const picks = (inp, go, line) => q(inp).addEventListener('change', e => { const n = e.target.files.length; q(go).disabled = !n; say(line, n ? n === 1 ? e.target.files[0].name : n + ' pictures chosen' : ''); });
  const busy = async (b, f) => { b = q(b); b.disabled = true; try { await f(); } finally { b.disabled = false; } };

  picks('#cv-in', '#cv-go', '#cv-say');
  q('#cv-go').onclick = () => busy('#cv-go', async () => { const t = q('#cv-type').value, no = []; let n = 0; for (const f of q('#cv-in').files) { say('#cv-say', 'Converting ' + f.name); try { save(await blob(await draw(f, t === 'image/jpeg'), t, .92), base(f) + (t === 'image/png' ? '.png' : '.jpg')); n++; await new Promise(r => setTimeout(r, 250)); } catch { no.push(bad(f)); } } say('#cv-say', [n && `${n} saved to your downloads.`, ...no].filter(Boolean).join(' ')); });

  picks('#pd-in', '#pd-go', '#pd-say');
  q('#pd-go').onclick = () => busy('#pd-go', async () => {
    const files = [...q('#pd-in').files].slice(0, 20), a4 = q('#pd-size').value === 'a4', pics = [], no = q('#pd-in').files.length > 20 ? ['Only the first 20 pictures were used.'] : [];
    for (const f of files) { say('#pd-say', 'Adding ' + f.name); try { const c = await draw(f, true); pics.push({ w: c.width, h: c.height, b: new Uint8Array(await (await blob(c, 'image/jpeg', .9)).arrayBuffer()) }); } catch { no.push(bad(f)); } }
    if (!pics.length) return say('#pd-say', no.join(' '));
    const parts = [], at = [], enc = new TextEncoder(); let n = 0; const put = x => { x = typeof x === 'string' ? enc.encode(x) : x; parts.push(x); n += x.length; }, obj = (k, ...x) => { at[k] = n; put(k + ' 0 obj\n'); x.forEach(put); put('\nendobj\n'); }, r = v => +v.toFixed(2);
    put('%PDF-1.4\n'); obj(1, '<</Type/Catalog/Pages 2 0 R>>'); obj(2, `<</Type/Pages/Count ${pics.length}/Kids[${pics.map((_, k) => 3 + k * 3 + ' 0 R').join(' ')}]>>`);
    pics.forEach((p, k) => { const wide = p.w > p.h, W = a4 ? wide ? 841.89 : 595.28 : p.w * .75, H = a4 ? wide ? 595.28 : 841.89 : p.h * .75, m = a4 ? 28 : 0, s = Math.min((W - 2 * m) / p.w, (H - 2 * m) / p.h), w = p.w * s, h = p.h * s, id = 3 + k * 3, c = `q ${r(w)} 0 0 ${r(h)} ${r((W - w) / 2)} ${r((H - h) / 2)} cm /I Do Q`;
      obj(id, `<</Type/Page/Parent 2 0 R/MediaBox[0 0 ${r(W)} ${r(H)}]/Resources<</XObject<</I ${id + 1} 0 R>>>>/Contents ${id + 2} 0 R>>`); obj(id + 1, `<</Type/XObject/Subtype/Image/Width ${p.w}/Height ${p.h}/ColorSpace/DeviceRGB/BitsPerComponent 8/Filter/DCTDecode/Length ${p.b.length}>>\nstream\n`, p.b, '\nendstream'); obj(id + 2, `<</Length ${c.length}>>\nstream\n${c}\nendstream`); });
    const x = n, all = 3 + pics.length * 3; put(`xref\n0 ${all}\n0000000000 65535 f \n${at.slice(1).map(v => String(v).padStart(10, '0') + ' 00000 n \n').join('')}trailer\n<</Size ${all}/Root 1 0 R>>\nstartxref\n${x}\n%%EOF`);
    save(new Blob(parts, { type: 'application/pdf' }), base(files[0]) + '.pdf'); say('#pd-say', [`PDF with ${pics.length} ${pics.length === 1 ? 'page' : 'pages'} saved to your downloads.`, ...no].join(' '));
  });

  const sg = q('#sg'), sx = sg.getContext('2d'); let last, mid, any = false; const K = 3;
  const wipe = () => { sg.width = sg.offsetWidth * K; sg.height = sg.offsetHeight * K; sx.scale(K, K); sx.lineCap = sx.lineJoin = 'round'; sx.lineWidth = 3; any = false; q('#sg-go').disabled = true; };
  const spot = e => ({ x: e.offsetX, y: e.offsetY });
  sg.onpointerdown = e => { sg.setPointerCapture(e.pointerId); last = mid = spot(e); sx.strokeStyle = sx.fillStyle = q('#sg-ink').value; sx.beginPath(); sx.arc(last.x, last.y, 1.5, 0, 7); sx.fill(); any = true; q('#sg-go').disabled = false; };
  sg.onpointermove = e => { if (!last) return; const p = spot(e), m = { x: (last.x + p.x) / 2, y: (last.y + p.y) / 2 }; sx.beginPath(); sx.moveTo(mid.x, mid.y); sx.quadraticCurveTo(last.x, last.y, m.x, m.y); sx.stroke(); last = p; mid = m; };
  sg.onpointerup = sg.onpointercancel = () => last = null; q('#sg-clear').onclick = () => { wipe(); say('#sg-say', ''); }; wipe(); let wide = sg.offsetWidth; addEventListener('resize', () => { if (sg.offsetWidth !== wide && !any) wipe(); wide = sg.offsetWidth; });
  q('#sg-go').onclick = async () => { const d = sx.getImageData(0, 0, sg.width, sg.height), W = d.width; let a = W, b = 0, t = d.height, u = 0; for (let i = 3, k = 0; i < d.data.length; i += 4, k++) if (d.data[i]) { const x = k % W, y = k / W | 0; if (x < a) a = x; if (x > b) b = x; if (y < t) t = y; if (y > u) u = y; } const g = 18, c = document.createElement('canvas'); c.width = b - a + 1 + 2 * g; c.height = u - t + 1 + 2 * g; c.getContext('2d').drawImage(sg, a, t, b - a + 1, u - t + 1, g, g, b - a + 1, u - t + 1); save(await blob(c, 'image/png'), 'signature.png'); say('#sg-say', 'Saved to your downloads, with a clear background.'); };

  let ivName = ''; const iv = q('#iv');
  q('#iv-in').addEventListener('change', async e => { const f = e.target.files[0]; if (!f) return; q('#iv-go').disabled = true; say('#iv-say', 'Working…'); try { const c = await draw(f); iv.width = c.width; iv.height = c.height; const x = iv.getContext('2d'); x.drawImage(c, 0, 0); const d = x.getImageData(0, 0, c.width, c.height), a = d.data; for (let i = 0; i < a.length; i += 4) { a[i] = 255 - a[i]; a[i + 1] = 255 - a[i + 1]; a[i + 2] = 255 - a[i + 2]; } x.putImageData(d, 0, 0); iv.hidden = false; ivName = base(f); q('#iv-go').disabled = false; say('#iv-say', ''); } catch { iv.hidden = true; say('#iv-say', bad(f)); } });
  q('#iv-go').onclick = async () => { save(await blob(iv, 'image/png'), ivName + ' inverted.png'); say('#iv-say', 'Saved to your downloads.'); };

  const wc = q('#wc'), count = () => { const t = wc.value, w = (t.match(/\S+/g) || []).length, n = [...t].length; say('#wc-say', `${w.toLocaleString('en')} ${w === 1 ? 'word' : 'words'}, ${n.toLocaleString('en')} characters`); };
  wc.oninput = count; q('#wc-space').onclick = () => { wc.value = wc.value.replace(/[^\S\n]+/g, ' ').replace(/ *\n */g, '\n').replace(/\n{3,}/g, '\n\n').trim(); count(); };
  q('#wc-lines').onclick = () => { wc.value = wc.value.replace(/\r/g, '').split(/\n\s*\n/).map(p => p.replace(/(\p{L})-\n(?=\p{Ll})/gu, '$1').replace(/\s*\n\s*/g, ' ')).join('\n\n'); count(); };
  q('#wc-copy').onclick = async () => { try { await navigator.clipboard.writeText(wc.value); } catch { wc.select(); document.execCommand('copy'); } say('#wc-say', 'Copied'); };
}
