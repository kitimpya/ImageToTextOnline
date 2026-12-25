// Viral tweet checker. Everything happens in the browser and nothing is sent anywhere.
// The weights follow the order of X's published ranking code (github.com/xai-org/x-algorithm, read on 26 December 2026):
// shares, quotes and replies count for more than likes, and posts that beg for them lose that credit.
// It is a set of writing rules, not X's own model, so the score is an estimate.
const Tweet = (() => {
  const has = (r, s) => r.test(s), clamp = n => Math.max(0, Math.min(100, Math.round(n)));
  const URLS = /https?:\/\/\S+/gi, EMO = /\p{Extended_Pictographic}(?:[\u{1F3FB}-\u{1F3FF}\uFE0F]|\u200D\p{Extended_Pictographic})*/gu, TAGS = /(^|\s)#[\p{L}\p{N}_]+/gu, GAP = /\[[^\]\n]{2,}\]/;
  const BAIT = /\b(?:comment|reply|type|drop)\s+(?:["“']?(?:yes|amen|hi|done|info|link)\b|["“']?1["”']?(?=\s+(?:if|to|for)\b|\s*[.!]|\s*$)|below\b|your (?:handle|username|@))|\b(?:rt|retweet|repost)\s+(?:if|this|to|and|for)\b|\blike (?:if (?:you|u)\b|(?:and|&|\+) (?:rt|retweet|repost|share|follow|comment))|\bshare (?:this\b(?! with (?:me|us)\b)|if you|(?:with|to) \d+)|\btag (?:a (?:friend|person)|someone|\d)|\bfollow (?:me\b|back\b|for follow|4 follow)|\bf4f\b|\bifb\b|\bfollow train\b|\bni-?follow|\bcomment hapa\b/i;
  const SCAM = /\b(?:guaranteed (?:profit|returns?|income)|double your money|free money|get rich|dm me to (?:earn|invest))\b/i;
  const INSULT = /\b(?:idiots?|stupid|fools?|morons?|useless people|mjinga|wajinga|mavi|pumbavu)\b/i;
  const TRIBE = /\b(?:kikuyus?|luos?|luhyas?|mluhya|kambas?|kalenjins?|kisiis?|merus?|somalis?|maasais?|mijikendas?|wakikuyu|wajaluo|waluhya|wakamba)\b/i;
  const WEAK = /^(?:(?:hi|hello|hey|dear)\b[^.!?\n]{0,24}[,.!]\s*|good (?:morning|evening|afternoon)\b[^.!?\n]{0,24}[,.!]\s*|(?:so|well|okay|ok|anyway)[, ]+|i (?:just )?(?:want|wanted) to say (?:that )?|i (?:just )?think (?:that )?|in my (?:humble )?opinion,? |we(?:'re| are) (?:so )?(?:excited|thrilled|happy|pleased|proud) to (?:announce|share)(?: that)?:? |just a (?:quick )?reminder(?: that)?:? )/i;
  const LAZY = /\b(?:thoughts|any thoughts|what do you think|agree|mnaonaje)\s*\?\s*$/i;
  const SW = /\b(?:na|ya|wa|ni|kwa|za|la|hii|hiyo|huyu|watu|mtu|sasa|leo|kesho|jana|bado|lakini|mimi|wewe|sisi|yako|yangu|kama|sana|tu|mbona|kwani|ama|nani|gani|pesa|kazi|nyumbani|ushago|hakuna|iko|niko|uko|tuko|mko|wako|kuna|halafu|ile|vile|kitu|vitu|mathe|shosh|buda|manze|wueh)\b/gi;
  const HOME = /\b(?:mum|mom|mother|dad|father|parents?|auntie|uncle|cousins?|grandma|landlord|neighbou?rs?|boss|teacher|matatu|boda|chapati|ugali|nyama|m-?pesa|fuliza|kplc|tokens?|rent|salary|payday|fare|traffic|school fees|january|christmas|nairobi|kenyans?|wakenya|ushago|shosh|guka|mathe|safaricom|everyone|every|ruto|gachagua|raila|sifuna|mbuzi|goat|kila mtu|mtu|watu|room yako|wedding|church|kanisa|wifi|electricity|stima)\b/i;
  const PROMO = /\b(?:check out|link in (?:my )?bio|click (?:here|the link)|(?:new|latest) (?:blog|post|article|video|website|episode)|visit our|call us|follow our|website has been)\b/i;
  const USEFUL = /\b(?:how to|here(?:'s| is) how|steps?|tips?|lessons?|mistakes?|things i|checklist|guide|before you|avoid|save|free|cheaper|jinsi ya|vitu \d)\b/i;
  const TURN = /\b(?:but|until|then|instead|turns out|actually|except|yet|not|never|nobody|no one|lakini|kumbe|halafu|hakuna|bila)\b/i;

  const size = s => { let n = 0; s = s.replace(URLS, () => (n += 23, '')).replace(EMO, () => (n += 2, '')); for (const c of s.normalize('NFC')) { const k = c.codePointAt(0); n += k <= 4351 || k >= 8192 && k <= 8205 || k >= 8208 && k <= 8223 || k >= 8242 && k <= 8247 ? 1 : 2; } return n; };
  const lines = s => s.split(/\n+/).map(x => x.trim()).filter(Boolean), parts = s => lines(s).flatMap(l => /^(?:\d+[.)]|[-•])\s/.test(l) ? [l] : l.split(/(?<=[.!?…])\s+/)).filter(Boolean);
  const swahili = s => { const w = s.match(/[\p{L}'-]+/gu) || []; return w.length > 0 && (s.match(SW) || []).length / w.length > .18; };
  const shout = s => { const l = s.replace(URLS, '').match(/\p{L}/gu) || []; return l.length > 14 && l.filter(c => c !== c.toLowerCase()).length / l.length > .6; };

  function check(text, { media = 'none', now = false } = {}) {
    const s = text.trim(), n = size(s), first = lines(s)[0] || '', all = parts(s), open = all[0] || '', ask = /\?/.test(s.replace(URLS, '')), end = /\?["”')\s]*(?:\p{Extended_Pictographic}|\uFE0F|\s)*$/u.test(s), list = lines(s).filter(l => /^(?:\d+[.)]|[-•])\s/.test(l)).length;
    const tags = (s.match(TAGS) || []).length, emo = (s.match(EMO) || []).length, links = (s.match(URLS) || []).length, home = has(HOME, s), num = /\d/.test(s.replace(URLS, '')), turn = has(TURN, s), weak = has(WEAK, s), lazy = has(LAZY, s), good = [], fix = [];
    if (!s) return { score: 0, size: 0, good, fix, parts: {}, verdict: '', bait: false };
    const words = (s.match(/[\p{L}\p{N}'-]+/gu) || []).length, bait = has(BAIT, s);

    let hook = 38; const ol = size(open);
    if (ol <= 70) hook += 22; else if (ol <= 110) hook += 12; else hook -= 12;
    if (/\d/.test(open)) hook += 12; if (/\?/.test(open)) hook += 14; if (has(TURN, open)) hook += 12; if (/[:…]$/.test(first)) hook += 8; if (/["“]/.test(open)) hook += 6; if (/\b(?:you|your|yako|wewe|una|uko)\b/i.test(open)) hook += 8;
    if (weak) hook -= 28; if (words < 4) hook -= 25;
    let reply = 30; if (ask) reply += lazy ? 10 : 30; if (end && !lazy) reply += 10; if (home) reply += 14; if (/\b(?:or|ama|vs|versus)\b[^?\n]*\?/i.test(s)) reply += 8; if (/\b(?:unpopular opinion|overrated|worth it|hot take|change my mind)\b/i.test(s)) reply += 14; if (n <= 160) reply += 6; if (words < 4) reply -= 15;
    let share = 28; if (home) share += 18; if (has(USEFUL, s)) share += 18; if (list >= 2) share += 16; if (turn) share += 12; if (num) share += 6; if (n <= 140 && words >= 5) share += 10; if (words < 4) share -= 15;
    let read = 40; if (n > 90) read += 12; if (lines(s).length > 1) read += 16; if (list >= 2) read += 12; if (n > 160 && lines(s).length === 1) read -= 25; if (media === 'video') read += 22; else if (media === 'photo') read += 12;
    let fresh = 35; if (now) fresh += 40; if (media === 'video') fresh += 22; if (media === 'photo') fresh += 14; if (media === 'copied') fresh -= 25;
    if (swahili(s) && home) { reply += 8; share += 12; hook += 6; } if (/["“][^"”\n]{12,}["”]/.test(s)) { share += 12; hook += 8; }
    if (bait) { reply = Math.min(reply, 10); share = Math.min(share, 10); }
    const p = { hook: clamp(hook), reply: clamp(reply), share: clamp(share), read: clamp(read), fresh: clamp(fresh) };
    let score = p.hook * .24 + p.reply * .25 + p.share * .26 + p.read * .1 + p.fresh * .15;

    const risk = (cost, m) => { score -= cost; fix.push([cost + 20, m]); };
    if (bait) risk(18, 'Remove the part that begs for likes, replies, shares or follows. X can stop counting them, or hide the post from people who do not follow you.');
    if (has(SCAM, s)) risk(25, 'This reads like a money scam. Remove the promise, or people will report it.');
    if (has(INSULT, s)) risk(12, 'Take out the insult. Mutes, blocks and reports pull a post down hard.');
    if (has(TRIBE, s)) risk(5, 'You name a community. If it sounds like a stereotype, some people will mute or report it.');
    if (has(PROMO, s)) risk(9, 'It reads like an advert. Say what is surprising or useful in it first.');
    if (tags > 2) risk(6, `Use one hashtag at most. You have ${tags}.`);
    if (shout(s)) risk(8, 'Do not write in capital letters. It looks like shouting.');
    if (emo > 4) risk(4, 'Use fewer emojis. One or two are enough.');
    if (/[!?]{3,}/.test(s)) risk(3, 'Use one ! or ? at a time.');
    if (media === 'copied') risk(5, 'Use your own photo or video. X keeps only one copy of a repeated picture in a person’s feed.');
    if (has(GAP, s)) risk(15, 'Fill in the parts in [brackets] with your own words.');
    if (links && n < 60) risk(5, 'Say why the link matters before you add it.');
    if (words < 4) fix.push([30, 'Say a little more. There is not enough here to react to.']);
    if (weak) fix.push([26, 'Start with the point. The first words are a warm-up.']);
    else if (ol > 110) fix.push([22, 'Shorten the first sentence, so people understand it at a glance.']);
    if (!ask && !bait) fix.push([19, 'Give people something to answer. A real question works well.']); else if (lazy) fix.push([17, 'Ask something more exact than “thoughts?”.']);
    if (!home && !has(USEFUL, s)) fix.push([15, 'Add a detail people know from their own life, or something useful to save.']);
    if (n > 160 && lines(s).length === 1) fix.push([14, 'Break it into short lines.']);
    if (media === 'none') fix.push([7, 'Add your own photo or short video if you have one.']);
    if (!now) fix.push([6, 'Post it while the topic is happening.']);
    if (n > 280) fix.push([24, `It is ${n - 280} characters over the free limit of 280.`]);
    if (p.hook >= 65) good.push('The opening is quick and clear.'); if (ask && !lazy && !bait) good.push('It gives people something to answer.'); if (home) good.push('It uses a detail people know from their own life.'); if (list >= 2 || has(USEFUL, s)) good.push('It looks useful, so people may send or save it.'); if (turn && !bait) good.push('There is a contrast or a turn in it.'); if (now) good.push('The timing is right.'); if (media === 'photo' || media === 'video') good.push('Your own picture or video helps people stop.');
    if (bait) score = Math.min(score, 30); if (has(SCAM, s)) score = Math.min(score, 20); if (words < 4) score = Math.min(score, 30); if (has(GAP, s)) score = Math.min(score, 50);
    score = Math.max(1, Math.min(96, Math.round(score)));
    return { score, size: n, parts: p, bait, good: good.slice(0, 4), fix: fix.sort((a, b) => b[0] - a[0]).slice(0, 4).map(x => x[1]), verdict: score >= 75 ? 'Strong chance' : score >= 58 ? 'Good chance' : score >= 40 ? 'Fair chance' : 'Low chance' };
  }

  // ---------- tweak: only changes the wording that is there, it never invents a fact ----------
  const KEEP = new Set('KPLC IEBC KRA NHIF SHIF SHA NSSF HELB KCSE KCPE CBC DCI CEO USA UK UN AI TV CV PDF ATM SMS SIM NGO JKIA SGR EPL VAT GDP KNH UON KU ODM UDA DCP KES KSH USD'.split(' '));
  const up = s => s.replace(/^(["“'(]*)(\p{Ll})/u, (m, a, b) => a + b.toUpperCase());
  const ASK = [
    [/\b(?:blog|article|newsletter|podcast|episode)\b/i, 'What should I cover next?', 'Niongelee nini next?'],
    [/\b(?:i sell|we sell|for sale|in stock|order now|our (?:shop|store|products?)|tunauza|nauza)\b/i, 'Which one would you pick?', 'Wewe ungechagua gani?'],
    [/\b(?:m-?pesa|fuliza|money|salary|payday|loan|savings?|budget|pesa|mshahara|deni)\b/i, 'Has this happened to you?', 'Imewahi kukutokea?'],
    [/\b(?:rent|landlord|house|caretaker|nyumba)\b/i, 'What is the strangest thing a landlord has told you?', 'Landlord wako amewahi kukuambia nini cha ajabu?'],
    [/\b(?:fare|matatu|boda|traffic|travel|flight|sgr|bus|safari|ushago|barabara)\b/i, 'What was your worst trip?', 'Safari yako mbaya zaidi ilikuwa gani?'],
    [/\b(?:food|chapati|ugali|nyama|pilau|cook(?:ing)?|eat|goat|mbuzi|chakula)\b/i, 'What is on your plate today?', 'Leo unakula nini?'],
    [/\b(?:school|exam|teacher|student|university|campus|kcse|fees|shule)\b/i, 'What do you remember most from school?', 'Unakumbuka nini zaidi kuhusu shule?'],
    [/\b(?:job|boss|work|office|interview|hired|fired|kazi|mdosi)\b/i, 'What would you have done?', 'Wewe ungefanya nini?'],
    [/\b(?:president|ruto|gachagua|government|election|iebc|mps?|parliament|serikali|vote|kura)\b/i, 'What would you change first?', 'Wewe ungebadilisha nini kwanza?'],
    [/\b(?:mum|mom|dad|parents?|auntie|uncle|cousins?|family|mathe|shosh|familia)\b/i, 'Is your family like this too?', 'Familia yako pia iko hivi?'],
    [/\b(?:app|phone|code|ai|website|laptop|software|internet|wifi)\b/i, 'What do you use instead?', 'Wewe unatumia nini?'],
    [/\b(?:arsenal|chelsea|liverpool|united|city|match|goal|football|gor|afc|harambee)\b/i, 'Who was the best player for you?', 'Nani alicheza vizuri zaidi?']];
  const askFor = s => { const k = swahili(s) ? 2 : 1, a = ASK.find(([r]) => has(r, s)); return a ? a[k] : !/\b(?:i|he|she|they|me|my|mimi|nime\w+|nili\w+|ali\w+)\b/i.test(s) || has(PROMO, s) ? '' : k === 2 ? 'Wewe ungefanya nini?' : 'What would you do?'; };
  // the question goes before a closing hashtag, not after it
  const join = (t, q) => { const m = t.match(/\s+(#[\p{L}\p{N}_]+)$/u), b = m ? t.slice(0, m.index) : t; return (/[.!?…:)"”]$|\p{Extended_Pictographic}\uFE0F?$/u.test(b) ? b : b + '.') + '\n\n' + q + (m ? ' ' + m[1] : ''); };
  function clean(text) {
    const did = []; let s = text.trim().replace(/[ \t]+/g, ' ').replace(/ *\n */g, '\n');
    const kept = s.split('\n').map(l => parts(l).filter(x => !has(BAIT, x)).join(' ')).join('\n').replace(/\n{3,}/g, '\n\n').trim(); if (kept !== s && kept) { if (has(BAIT, s)) did.push('removed the begging'); s = kept; }
    for (let i = 0; i < 3 && has(WEAK, s) && s.replace(WEAK, '').trim().split(/\s+/).length > 3; i++) { s = up(s.replace(WEAK, '').trim()); if (!did.includes('starts with the point')) did.push('starts with the point'); }
    if (shout(s)) { let start = true; s = s.replace(/https?:\/\/\S+|[@#][\p{L}\p{N}_]+|[\p{L}'’]+|[.!?\n]/gu, w => { if (/^[.!?\n]$/.test(w)) { start = true; return w; } if (/^(?:http|[@#])/.test(w) || KEEP.has(w)) { start = false; return w; } const r = w === 'I' || /^I['’]/.test(w) ? 'I' + w.slice(1).toLowerCase() : start ? w[0] + w.slice(1).toLowerCase() : w.toLowerCase(); start = false; return r; }); did.push('no more shouting (check the names)'); }
    if ((s.match(TAGS) || []).length > 1) { s = s.replace(/(?:\s+#[\p{L}\p{N}_]+){2,}\s*$/u, m => ' ' + m.trim().split(/\s+/)[0]); let k = 0; s = s.replace(TAGS, (m, a) => k++ ? a + m.trim().slice(1) : m); did.push('one hashtag'); }
    if ((s.match(EMO) || []).length > 2) { let k = 0; s = s.replace(EMO, m => k++ < 2 ? m : ''); did.push('fewer emojis'); }
    s = s.replace(/([!?])[!?]{2,}/g, '$1').replace(/ {2,}/g, ' ').replace(/ +([,.!?])/g, '$1').replace(/ +$/gm, '').trim();
    return { text: up(s), did };
  }
  const airy = s => { if (s.includes('\n') || size(s) < 100) return s; const a = parts(s); return a.length < 2 ? s : a[0] + '\n\n' + a.slice(1).join(' '); };
  function tweak(text, o) {
    if (!text.trim()) return [];
    const was = check(text, o).score, c = clean(text), base = c.text, say = c.did, out = [], add = (name, t, did) => { t = t.trim(); if (t && t !== text.trim() && !out.some(x => x.text === t)) out.push({ name, text: t, did: did.filter(Boolean), score: check(t, o).score }); };
    const a = airy(base), split = a !== base && 'short lines'; add('Cleaner', a, [...say, split]);
    const bare = base.replace(LAZY, '').trim(), noAsk = !/\?/.test(bare.replace(URLS, '')), q = askFor(base);
    if (q && noAsk && bare && !has(GAP, base)) add('Starts a conversation', join(airy(bare), q), [...say, split, 'a question people can answer']);
    const l = parts(base); if (l.length > 1 && !/^\d+[.)]/m.test(base)) {
      const k = l.findIndex((x, i) => i && size(x) <= 100 && /\?$|\d/.test(x) && !/^(?:and|but|so|then|because|it|he|she|they|this|that|which|na|lakini|halafu)\b/i.test(x)); if (k > 0) add('Strongest line first', l[k] + '\n\n' + l.filter((_, i) => i !== k).join(' '), [...say, 'the strongest line is now first']);
      if (size(base) > 160) { let t = l[0]; for (const x of l.slice(1)) if (size(t + ' ' + x) <= 150) t += ' ' + x; else break; if (size(t) <= 170) { add('Short and sharp', t, [...say, 'shorter: check that nothing important was cut']); if (q && !/\?/.test(t)) add('Short, with a question', join(t, q), [...say, 'shorter: check that nothing important was cut', 'a question people can answer']); } }
    }
    return out.filter(x => x.score > was).sort((x, y) => y.score - x.score).slice(0, 3);
  }

  // ---------- write: {t} is the topic, {T} the topic with a capital, [..] is for the person to fill in ----------
  const IDEAS = {
    question: { en: ['What is one thing about {t} that nobody warned you about?', '{T}: worth it or overrated?', 'When you hear “{t}”, who is the first person you think of?', 'What would you tell a friend who is dealing with {t} for the first time?'], sw: ['Ni mimi pekee yangu nasumbuliwa na {t}?', '{T}: iko worth it ama ni hype tu?', 'Ukisikia “{t}”, unafikiria nani kwanza?', 'Ni kitu gani kuhusu {t} hakuna mtu alikuambia mapema?'] },
    funny: { en: ['Me: I am calm.\n\n{T}: are you sure?', 'I had a plan for {y}. Then I remembered {t}.', 'Nobody:\n\nMe at 2 AM: thinking about {t}.', '{T} did not ask how I was doing. It just arrived.'], sw: ['Mimi: niko sawa.\n\n{T}: una uhakika?', 'Nilikuwa na plan ya {y}. Halafu nikakumbuka {t}.', 'Saa nane usiku na bado nafikiria {t}. Wewe je?', '{T} haikuuliza kama niko tayari. Ilifika tu.'] },
    opinion: { en: ['We need to stop pretending {t} is normal.\n\nWhat would you change first?', 'The problem is not {t}. It is how we talk about it.\n\nWhere am I wrong?', 'Unpopular opinion: {t} is overrated.\n\nWhat changed your mind about it?'], sw: ['Tuache kujifanya {t} ni kitu normal.\n\nWewe ungebadilisha nini kwanza?', 'Shida si {t}. Shida ni vile tunaichukulia.\n\nNimekosea wapi?', 'Ukweli usemwe: {t} ni overrated.\n\nAma ni mimi tu?'] },
    problem: { en: ['Why is {t} still this hard in {y}?\n\nOne fix: [your idea].\n\nWhat am I missing?', '{T} costs people time and money.\n\nWhat would help today: [your idea].\n\nWho should fix it first?'], sw: ['Mbona {t} bado ni ngumu hivi {y}?\n\nSuluhisho moja: [wazo lako].\n\nWewe ungefanya nini?', '{T} inatumalizia pesa na muda.\n\nKitu kimoja kitasaidia: [wazo lako].\n\nNani anafaa kuanza?'] },
    list: { en: ['3 things I wish I knew earlier about {t}:\n\n1. [first lesson]\n2. [second lesson]\n3. [the one that surprised you]', 'Before you spend money on {t}, check these 3 things:\n\n1. [first check]\n2. [second check]\n3. [the mistake to avoid]'], sw: ['Vitu 3 natamani ningejua mapema kuhusu {t}:\n\n1. [funzo la kwanza]\n2. [funzo la pili]\n3. [lile lilikushangaza]', 'Kabla utumie pesa kwa {t}, angalia vitu 3:\n\n1. [cha kwanza]\n2. [cha pili]\n3. [kosa la kuepuka]'] },
    story: { en: ['I got {t} completely wrong.\n\nWhat happened: [your story in two short lines]\n\nWhat I do now: [one line]', 'I almost gave up on {t}.\n\nThen [what changed].\n\nWhat would you have done?'], sw: ['Nilikosea kabisa kuhusu {t}.\n\nIlikuwa hivi: [hadithi yako kwa mistari miwili]\n\nSasa hivi: [mstari mmoja]', 'Karibu niache {t}.\n\nHalafu [kilichobadilika].\n\nWewe ungefanya nini?'] } };
  function write(topic, kind, lang, year = new Date().getFullYear()) { const t = topic.trim().replace(/\s+/g, ' ').replace(/[.!?]+$/, '').slice(0, 80); return t ? IDEAS[kind][lang].map(x => up(x.replaceAll('{t}', t).replaceAll('{T}', up(t)).replaceAll('{y}', year))) : []; }
  return { check, tweak, write, size, IDEAS };
})();

if (typeof document !== 'undefined' && document.querySelector('#tw')) {
  const q = s => document.querySelector(s), box = q('#tw'), opt = () => ({ media: q('#tw-media').value, now: q('#tw-now').checked }), el = (t, c, s) => { const e = document.createElement(t); if (c) e.className = c; if (s != null) e.textContent = s; return e; };
  let old = null, turn = 0, wait;
  const NAMES = { hook: 'Opening', reply: 'Replies', share: 'Shares', read: 'Reading time', fresh: 'Timing and picture' };
  const tell = m => q('#tw-say').textContent = m, fill = (id, l) => q(id).replaceChildren(...l.map(x => el('li', '', x)));
  function show() {
    const r = Tweet.check(box.value, opt()), on = !!box.value.trim(); q('#tw-count').textContent = `${r.size} of 280 characters`; q('#tw-count').classList.toggle('over', r.size > 280);
    q('#tw-res').hidden = !on; for (const b of ['#tw-fix', '#tw-copy']) q(b).disabled = !on; const go = q('#tw-post'); go.hidden = !on; go.href = 'https://x.com/intent/post?text=' + encodeURIComponent(box.value); if (!on) return;
    q('#tw-score').textContent = r.score; q('#tw-verdict').textContent = r.verdict;
    q('#tw-bars').replaceChildren(...Object.entries(r.parts).map(([k, v]) => { const d = el('div'), m = el('i'); m.style.setProperty('--v', v + '%'); m.setAttribute('aria-hidden', 'true'); d.append(el('dt', '', NAMES[k]), el('dd', '', v), m); return d; }));
    fill('#tw-good', r.good); q('#tw-goodbox').hidden = !r.good.length; fill('#tw-todo', r.fix); q('#tw-todobox').hidden = !r.fix.length;
  }
  const put = (t, m) => { old = box.value; box.value = t; q('#tw-undo').hidden = !old.trim(); q('#tw-alts').replaceChildren(); show(); tell(m); };
  const cards = l => q('#tw-alts').replaceChildren(...l.map(x => { const d = el('article'), h = el('h3', '', x.name), b = el('button', 'ghost', 'Use this one'); b.type = 'button'; b.setAttribute('aria-label', 'Use this one: ' + x.name); b.onclick = () => { put(x.text, 'Done. You can still change any word.'); box.focus(); }; if (x.score != null) h.append(el('span', '', x.score)); d.append(h, el('p', '', x.text), b); return d; }));
  box.addEventListener('input', () => { clearTimeout(wait); q('#tw-alts').replaceChildren(); tell(''); wait = setTimeout(show, 120); });
  for (const s of ['#tw-media', '#tw-now']) q(s).addEventListener('change', () => { q('#tw-alts').replaceChildren(); show(); });
  q('#tw-fix').onclick = () => { const was = Tweet.check(box.value, opt()).score, l = Tweet.tweak(box.value, opt()); if (!l.length) { q('#tw-alts').replaceChildren(); return tell('The wording is already doing its job. To go higher, follow the tips below.'); } const [b, ...rest] = l; put(b.text, `Score ${was} to ${b.score}. Changed: ${b.did.join(', ') || 'small tidying'}.`); cards(rest); };
  q('#tw-undo').onclick = () => { if (old == null) return; box.value = old; old = null; q('#tw-undo').hidden = true; q('#tw-alts').replaceChildren(); show(); tell('Your earlier words are back.'); };
  q('#tw-copy').onclick = async () => { try { await navigator.clipboard.writeText(box.value); } catch { box.select(); document.execCommand('copy'); } tell('Copied.'); };
  q('#tw-make').addEventListener('submit', e => { e.preventDefault(); const k = q('#tw-kind').value, l = Tweet.write(q('#tw-topic').value, k, q('#tw-lang').value); if (!l.length) return; put(l[turn++ % l.length], 'Here is a start. Press Write my tweet again for another one.'); if (/\[/.test(box.value)) tell('Here is a start. Replace the parts in [brackets] with your own words.'); });
  show();
}
