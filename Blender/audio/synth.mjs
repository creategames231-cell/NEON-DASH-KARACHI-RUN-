// All game audio, synthesised from scratch (no samples).  Run: node Blender/audio/synth.mjs <ffmpeg>
// Music: an original dholak groove (keherwa, 8 beats) with a plucked tumbi-like line and a harmonium-like reed.
import fs from 'fs'; import path from 'path'; import { execFileSync } from 'child_process';
const here = path.dirname(new URL(import.meta.url).pathname.replace(/^\/(\w:)/, '$1')), out = path.resolve(here, '../../Assets/NeonDash/Audio'), ff = process.argv[2] || 'ffmpeg', SR = 44100, T = 2 * Math.PI;
let sd = 1; const rnd = () => ((sd = (sd * 48271) % 2147483647) / 2147483647) * 2 - 1, reset = s => { sd = s; };
const buf = s => new Float32Array(Math.round(s * SR));
const mix = (dst, src, at, g = 1, wrap = false) => { const o = Math.round(at * SR); for (let i = 0; i < src.length; i++) { let k = o + i; if (k >= dst.length) { if (!wrap) break; k %= dst.length; } dst[k] += src[i] * g; } };
const make = (s, f) => { const b = buf(s); for (let i = 0; i < b.length; i++) b[i] = f(i / SR, i); return b; };
const lp = (b, fc) => { const a = 1 - Math.exp(-T * fc / SR); let y = 0; return b.map(x => y += a * (x - y)); }, hp = (b, fc) => { const l = lp(b, fc); return b.map((x, i) => x - l[i]); };
const fade = (b, s = .01) => { const n = Math.min(b.length, s * SR | 0); for (let i = 0; i < n; i++) b[b.length - 1 - i] *= i / n; return b; };
const norm = (b, p = .85) => { let m = 0; for (const x of b) m = Math.max(m, Math.abs(x)); return b.map(x => x / m * p); };
const only = process.env.ONLY?.split(',');      // ONLY=bus_loop,whoosh writes just these
const save = (n, b, p, q = 5) => { if (only && !only.includes(n)) return; b = norm(b, p); const w = Buffer.alloc(44 + b.length * 2); w.write('RIFF', 0); w.writeUInt32LE(36 + b.length * 2, 4); w.write('WAVEfmt ', 8); w.writeUInt32LE(16, 16); w.writeUInt16LE(1, 20); w.writeUInt16LE(1, 22); w.writeUInt32LE(SR, 24); w.writeUInt32LE(SR * 2, 28); w.writeUInt16LE(2, 32); w.writeUInt16LE(16, 34); w.write('data', 36); w.writeUInt32LE(b.length * 2, 40); b.forEach((x, i) => w.writeInt16LE(Math.round(Math.max(-1, Math.min(1, x)) * 32767), 44 + i * 2)); const f = path.join(out, n + '.wav'); if (n.startsWith('music')) { const t = path.join(out, n + '_tmp.wav'); fs.writeFileSync(t, w); execFileSync(ff, ['-v', 'error', '-y', '-i', t, '-c:a', 'libvorbis', '-q:a', String(q), path.join(out, n + '.ogg')]); fs.unlinkSync(t); } else fs.writeFileSync(f, w); let r = 0; for (const x of b) r += x * x; console.log(n, (b.length / SR).toFixed(2) + ' s', 'rms', (20 * Math.log10(Math.sqrt(r / b.length))).toFixed(1) + ' dB'); };
// ---------------------------------------------------------------- instruments
const chirp = (s, f0, f1, k, d) => { let ph = 0; return make(s, t => { ph += T * (f1 + (f0 - f1) * Math.exp(-t * k)) / SR; return Math.sin(ph) * Math.exp(-t * d); }); };
const ge = (g = 1) => { const b = chirp(.42, 150, 68, 16, 8); mix(b, lp(make(.02, () => rnd()), 900), 0, .5); return b.map(x => Math.tanh(x * 1.6) * g); };            // bass side
const gliss = () => { let ph = 0; return make(.4, t => { ph += T * (70 + 70 * Math.min(1, t / .16)) / SR; return Math.sin(ph) * Math.exp(-t * 7) * Math.min(1, t * 200); }); };       // pressed bass slide
const na = () => { const b = make(.2, t => (Math.sin(T * 392 * t) + .7 * Math.sin(T * 588 * t) + .4 * Math.sin(T * 1010 * t)) * Math.exp(-t * 26)); mix(b, hp(make(.018, t => rnd() * Math.exp(-t * 200)), 1500), 0, 1.1); return b; };
const ti = () => { const b = make(.07, t => Math.sin(T * 520 * t) * Math.exp(-t * 70) * .5); mix(b, hp(make(.03, t => rnd() * Math.exp(-t * 130)), 1800), 0, .8); return b; };
const clap = () => { const b = buf(.16); for (const o of [0, .011, .021]) mix(b, make(.12, t => rnd() * Math.exp(-t * (o > .02 ? 32 : 120))), o); return hp(lp(b, 3800), 700); };
const shake = () => hp(make(.06, t => rnd() * Math.exp(-t * 60)), 6000);
const pluck = (f, s = .5, br = .5) => { const N = SR / f, n = Math.floor(N), fr = N - n, d = new Float32Array(n + 2); for (let i = 0; i < d.length; i++) d[i] = rnd(); let p = 0, y = 0; return fade(make(s, () => { const a = d[p], q = d[(p + 1) % d.length]; y = y * (1 - br) + (a * (1 - fr) + q * fr) * br; d[p] = y * .996; p = (p + 1) % d.length; return a; }), .03); };
const saw = (f, t) => { let s = 0; for (let k = 1; k * f < 5200 && k < 14; k++) s += Math.sin(T * k * f * t) / k / (1 + k * .16); return s; };
const reed = (f, s) => make(s, t => { const v = 1 + .0025 * Math.sin(T * 5 * t) * Math.min(1, t * 2), e = Math.min(1, t * 22) * Math.min(1, (s - t) * 16); return (saw(f * v, t) + .8 * saw(f * 1.004, t) + .35 * saw(f * 2.003, t)) * e; });
const bass = (f, s) => make(s, t => (Math.sin(T * f * t) + .4 * Math.sin(T * 2 * f * t)) * Math.min(1, t * 120) * Math.exp(-t * 3) * Math.min(1, (s - t) * 40));
const D = 146.83, SC = [0, 1, 4, 5, 7, 8, 10], note = d => D * 2 ** ((SC[((d % 7) + 7) % 7] + 12 * Math.floor(d / 7)) / 12);       // D, bright minor-second mode
// ---------------------------------------------------------------- music
function run() {
  const bpm = 126, b8 = 60 / bpm / 2, bars = 16, L = bars * 8 * b8, m = buf(L); reset(11);
  const A = [[0, 7], [1, 7], [2, 8], [3, 9], [4, 8], [5, 7], [6, 6], [7, 7]], B = [[0, 9], [1, 10], [2, 11], [3, 10], [4, 9], [5, 8], [6, 9], [7, 8]], C = [[0, 11], [2, 11], [3, 12], [4, 11], [5, 10], [6, 9], [7, 10]], E = [[0, 9], [1, 8], [2, 7], [4, 7], [5, 6], [6, 7]];
  const tune = [A, A, B, E, A, A, B, E, C, C, B, E, C, C, B, E], roots = [0, 0, 3, 0, 0, 0, 3, 0, 4, 4, 3, 0, 4, 4, 1, 0];
  const reedLine = [null, null, null, null, [[0, 4, 11], [4, 4, 10]], [[0, 8, 9]], [[0, 4, 10], [4, 4, 9]], [[0, 6, 7]], [[0, 3, 11], [3, 1, 12], [4, 4, 13]], [[0, 2, 12], [2, 6, 11]], [[0, 4, 10], [4, 2, 9], [6, 2, 8]], [[0, 8, 7]], [[0, 3, 11], [3, 1, 12], [4, 4, 14]], [[0, 2, 13], [2, 2, 12], [4, 4, 11]], [[0, 2, 10], [2, 2, 9], [4, 2, 8], [6, 2, 9]], [[0, 8, 7]]];
  for (let b = 0; b < bars; b++) {
    const t0 = b * 8 * b8, at = (s, k = 0) => t0 + s * b8 + k * b8 / 2 + (s % 2 ? b8 * .06 : 0);
    // dha ge na ti | na ka dhi na, busier every fourth bar
    for (const s of [0, 1, 4, 6]) mix(m, s === 6 ? gliss() : ge(), at(s), s === 1 ? .55 : .95, true);
    for (const s of [0, 2, 4, 7]) mix(m, na(), at(s), .42, true);
    for (const [s, k] of [[1, 1], [3, 0], [3, 1], [5, 0], [5, 1], [6, 1]]) mix(m, ti(), at(s, k), .34, true);
    if (b % 4 === 3) for (let k = 0; k < 8; k++) mix(m, k % 2 ? ti() : na(), at(4 + (k >> 1), k % 2), .3 + k * .03, true);
    for (const s of [2, 6]) mix(m, clap(), at(s), b < 4 ? .16 : .3, true);
    for (let k = 0; k < 16; k++) mix(m, shake(), at(k >> 1, k % 2), k % 2 ? .05 : .1, true);
    for (const [s, d] of tune[b]) { mix(m, pluck(note(d + 7), .45, .62), at(s), .26, true); mix(m, pluck(note(d), .5, .5), at(s), .2, true); if (s % 2 === 0) mix(m, pluck(note(d + 7), .2, .7), at(s, 1), .12, true); }
    for (const s of [0, 3, 4, 6]) mix(m, bass(note(roots[b] - 7), b8 * (s === 0 ? 2.6 : 1.3)), at(s), .34, true);
    if (reedLine[b]) for (const [s, n, d] of reedLine[b]) mix(m, reed(note(d), n * b8 * .97), t0 + s * b8, .062, true);
  }
  save('music_run', m.map(x => Math.tanh(x * .9)), .8);
}
function menu() {
  const bpm = 88, b8 = 60 / bpm / 2, bars = 8, L = bars * 8 * b8, m = buf(L); reset(23);
  const tune = [[[0, 7], [3, 8], [4, 9], [7, 8]], [[0, 7], [4, 6], [6, 7]], [[0, 9], [3, 10], [4, 11], [6, 10]], [[0, 9], [2, 8], [4, 7]], [[0, 11], [3, 12], [4, 11], [6, 10]], [[0, 9], [3, 10], [4, 9], [6, 8]], [[0, 8], [2, 9], [4, 8], [6, 6]], [[0, 7]]];
  for (let b = 0; b < bars; b++) {
    const t0 = b * 8 * b8; for (const d of [0, 4]) mix(m, reed(note(d), 8 * b8), t0, .035, true);
    for (const [s, d] of tune[b]) { mix(m, pluck(note(d + 7), 1.4, .42), t0 + s * b8, .34, true); mix(m, pluck(note(d), 1.6, .35), t0 + s * b8, .22, true); }
    mix(m, ge(), t0, .5, true); mix(m, gliss(), t0 + 5 * b8, .4, true); for (const s of [2, 4, 7]) mix(m, na(), t0 + s * b8, .16, true); for (const s of [3, 6]) mix(m, ti(), t0 + s * b8, .16, true);
    mix(m, bass(note(b === 4 || b === 5 ? -3 : -7), b8 * 5), t0, .3, true);
  }
  save('music_menu', m.map(x => Math.tanh(x * .9)), .7);
}
run(); menu();
// ---------------------------------------------------------------- effects
reset(5);
const bell = (f, s, d) => make(s, t => (Math.sin(T * f * t) + .5 * Math.sin(T * f * 2.01 * t) + .25 * Math.sin(T * f * 3.02 * t)) * Math.exp(-t * d) * Math.min(1, t * 900));
{ const b = buf(.28); mix(b, bell(1318.5, .1, 30), 0, .8); mix(b, bell(1975.5, .22, 17), .045); save('coin', fade(b), .5); }
save('jump', fade(lp(make(.24, t => rnd()), 1500).map((x, i) => { const t = i / SR; return x * Math.sin(Math.PI * Math.min(1, t / .24)) * .8 + .3 * Math.sin(T * (260 * t + 900 * t * t)) * Math.exp(-t * 11); })), .55);
{ const n = hp(lp(make(.6, () => rnd()), 2600), 300); save('slide', fade(n.map((x, i) => x * Math.min(1, i / SR * 25) * Math.exp(-i / SR * 4.2))), .5); }
{ const b = chirp(.16, 150, 60, 40, 24); mix(b, lp(make(.08, t => rnd() * Math.exp(-t * 60)), 1400), 0, .9); save('land', fade(b), .5); }
for (const k of [1, 2]) { const b = lp(make(.09, t => rnd() * Math.exp(-t * 60)), k === 1 ? 1100 : 1350); mix(b, chirp(.07, 120 + k * 12, 70, 50, 50), 0, .6); save('step' + k, fade(b), .4); }
{ const b = buf(.9); mix(b, chirp(.5, 120, 42, 14, 7), 0, 1.2); mix(b, lp(make(.35, t => rnd() * Math.exp(-t * 14)), 2600), 0, 1); for (const [f, d, a] of [[523, 9, .3], [811, 11, .22], [1290, 13, .16], [1873, 16, .1]]) mix(b, make(.8, t => Math.sin(T * f * t) * Math.exp(-t * d)), .01, a); for (let i = 0; i < 7; i++) mix(b, hp(make(.05, t => rnd() * Math.exp(-t * 90)), 1500), .16 + i * .07 + rnd() * .02, .35 - i * .04); save('crash', fade(b.map(x => Math.tanh(x * 1.4)), .05), .85); }
{ const b = buf(.7); [0, 4, 7, 11].forEach((d, i) => mix(b, bell(note(d + 14), .5, 8), i * .06, .6)); save('power', fade(b, .05), .55); }
{ const b = buf(.5); [11, 7, 4].forEach((d, i) => mix(b, bell(note(d + 7), .3, 12), i * .08, .6)); save('power_end', fade(b, .05), .4); }
{ const b = hp(make(.5, t => rnd() * Math.exp(-t * 11)), 2200); for (const f of [2100, 2870, 3650, 4900]) mix(b, make(.45, t => Math.sin(T * f * t) * Math.exp(-t * 12)), rnd() * .01 + .01, .35); save('shield_break', fade(b, .05), .6); }
save('click', fade(make(.06, t => Math.sin(T * (900 - 5000 * t) * t) * Math.exp(-t * 70))), .45);
{ const b = buf(.55); [7, 9, 11, 14].forEach((d, i) => mix(b, bell(note(d + 7), .35, 11), i * .05, .6)); save('buy', fade(b, .05), .55); }
{ const n = lp(make(.9, () => rnd()), 3000); save('boost', fade(n.map((x, i) => { const t = i / SR; return x * Math.min(1, t * 6) * Math.exp(-t * 2.6) + .35 * Math.sin(T * (110 * t + 260 * t * t)) * Math.exp(-t * 3.5) * Math.min(1, t * 20); }), .1), .6); }
const loop = (s, f) => { const x = .25, r = make(s + x, f), b = r.slice(0, Math.round(s * SR)), n = Math.round(x * SR); for (let i = 0; i < n; i++) { const k = i / n; b[i] = r[i] * Math.sqrt(k) + r[b.length + i] * Math.sqrt(1 - k); } return b; };   // crossfaded ends
{ reset(9); let a = 0, c = 0; save('jet_loop', loop(1.5, t => { a += .22 * (rnd() - a); c += .02 * (rnd() - c); return a * (.7 + .3 * Math.sin(T * 31 * t)) + c * 2; }), .5); }
{ reset(17); let a = 0; const f = 34; save('rickshaw_loop', loop(1.2, t => { const p = (t * f) % 1, q = Math.exp(-p * 7) * (Math.floor(t * f) % 2 ? 1 : .72); a += .35 * (rnd() - a); return Math.tanh((Math.sin(T * 92 * t) + .8 * Math.sin(T * 187 * t) + a * 1.6) * q * 1.8) * .8; }), .5); }
{ const honk = s => make(s, t => { const e = Math.min(1, t * 80) * Math.min(1, (s - t) * 60); return (Math.sign(Math.sin(T * 415 * t)) * .5 + Math.sign(Math.sin(T * 523 * t)) * .5) * e; }), b = buf(.42); mix(b, honk(.12), 0); mix(b, honk(.2), .17); save('horn', fade(lp(b, 2600)), .4); }
{ reset(31); const s = 8, b = buf(s + .5); let a = 0, c = 0; for (let i = 0; i < b.length; i++) { a += .03 * (rnd() - a); c += .004 * (rnd() - c); b[i] = a * .5 + c * 3; }      // street rumble and murmur
  for (let v = 0; v < 26; v++) { const at = (rnd() + 1) / 2 * (s - .6), f = 130 + 110 * (rnd() + 1) / 2, d = .16 + .1 * (rnd() + 1); mix(b, lp(make(d, t => saw(f * (1 + .05 * Math.sin(T * 3 * t)), t) * Math.sin(Math.PI * t / d)), 900), at, .05 + .03 * rnd()); }
  const n = Math.round(.5 * SR), r = b.slice(0, s * SR); for (let i = 0; i < n; i++) { const k = i / n; r[i] = b[i] * Math.sqrt(k) + b[s * SR + i] * Math.sqrt(1 - k); } save('street_loop', r, .5); }
// rain: steady hiss on the road plus single drops on tin; whistle: the officer's pea whistle, two blasts
{ reset(43); const n = hp(lp(make(6.5, () => rnd()), 5200), 700), s = lp(make(6.5, () => rnd()), 260), b = n.map((x, i) => x * (.8 + .2 * Math.sin(T * i / SR / 3.25)) + s[i] * 1.5);
  for (let i = 0; i < 420; i++) { const f = 900 + 1700 * (rnd() + 1) / 2; mix(b, make(.03, t => Math.sin(T * f * t) * Math.exp(-t * 190)), (rnd() + 1) / 2 * 6.4, .1 + .25 * (rnd() + 1) / 2); }
  save('rain_loop', loop(6.25, (t, i) => b[Math.min(i, b.length - 1)]), .5); }
{ const pea = s => { let ph = 0, q = 0; return make(s, t => { const w = Math.sin(T * 34 * t), e = Math.min(1, t * 70) * Math.min(1, (s - t) * 45); ph += T * (2850 + 90 * w) / SR; q += T * (3420 + 110 * w) / SR; return (Math.sin(ph) + .6 * Math.sin(q) + .25 * rnd()) * (.72 + .28 * w) * e; }); }, b = buf(.95); mix(b, pea(.2), 0); mix(b, pea(.58), .29); save('whistle', fade(b, .03), .45); }
{ reset(71); let a = 0; save('thunder', fade(lp(make(3.2, t => { a += .02 * (rnd() - a); return a * 9 * Math.min(1, t * 9) * (Math.exp(-t * 1.5) + .5 * Math.exp(-((t - .7) ** 2) * 14) + .35 * Math.exp(-((t - 1.5) ** 2) * 9)); }), 420), .5), .6); }
// a diesel bus (slow heavy knock, rattle), a small motorbike, and air pushed aside by something fast
{ reset(101); let a = 0, d = 0; const f = 20; save('bus_loop', loop(2, t => { const p = (t * f) % 1, k = Math.floor(t * f) % 4, q = Math.exp(-p * 4.5) * [1, .78, .9, .7][k]; a += .12 * (rnd() - a); d += .5 * (rnd() - d); return Math.tanh((Math.sin(T * 60 * t) + .9 * Math.sin(T * 100 * t) + .5 * Math.sin(T * 180 * t)) * q * 1.5 + a * 2.6 * q + d * .22 * Math.exp(-p * 16)) * .8; }), .5); }
{ reset(103); let a = 0; const f = 55; save('bike_loop', loop(1.2, t => { const p = (t * f) % 1, q = Math.exp(-p * 5) * (.86 + .14 * Math.sin(T * 5 * t)); a += .5 * (rnd() - a); return Math.tanh((Math.sin(T * 165 * t) + .7 * Math.sin(T * 330 * t) + .4 * Math.sin(T * 495 * t) + a * 1.2) * q * 1.7) * .8; }), .45); }
{ reset(107); const n = make(.75, () => rnd()), lo = lp(hp(n, 120), 620), hi = hp(lp(n, 3600), 900); save('whoosh', fade(lo.map((x, i) => { const t = i / SR, e = Math.exp(-(((t - .2) / (t < .2 ? .085 : .17)) ** 2)); return x * e * 2.2 + hi[i] * e * e * .6; }), .1), .6); }
// feet in a puddle; the police mobile's siren far away; a bus: two-tone horn and air brake; the bell of a push cart; kettle, flame and cups of a tea stall
{ reset(83); const n = lp(hp(make(.38, () => rnd()), 500), 3800), b = n.map((x, i) => { const t = i / SR; return x * Math.min(1, t * 160) * (Math.exp(-t * 17) + .25 * Math.exp(-((t - .13) ** 2) * 900)); }); for (let i = 0; i < 9; i++) mix(b, chirp(.05, 500 + 500 * (rnd() + 1), 1500, 60, 70), .03 + .025 * i, .16); save('splash', fade(b, .05), .5); }
{ let ph = 0; const s = 3; save('siren_loop', lp(make(s, t => { const f = 640 + 480 * (.5 - .5 * Math.cos(T * t / 1.5)); ph += T * f / SR; return Math.tanh(1.8 * Math.sin(ph)) + .3 * Math.sin(2 * ph); }), 1900), .5); }
{ const honk = s => lp(make(s, t => { const e = Math.min(1, t * 30) * Math.min(1, (s - t) * 25); return (saw(233, t) + saw(294, t) * .8 + saw(349, t) * .6) * e; }), 2100), b = buf(1.05); mix(b, honk(.3), 0); mix(b, honk(.55), .42); save('bus_horn', fade(b), .5); }
{ reset(89); const h = hp(lp(make(1.1, () => rnd()), 5200), 1300); save('air_brake', fade(h.map((x, i) => { const t = i / SR; return x * (Math.min(1, t * 14) * Math.exp(-t * 2.4)) + .16 * Math.sin(T * (1750 - 260 * t) * t) * Math.exp(-t * 3.4); }), .1), .45); }
{ const b = buf(1.1); for (const at of [0, .17, .34, .62, .79]) mix(b, bell(2093, .3, 13), at, .7); save('cart_bell', fade(b, .05), .5); }
{ reset(97); const s = 6, b = buf(s + .25), f = lp(hp(make(s + .25, () => rnd()), 260), 900); for (let i = 0; i < b.length; i++) { const t = i / SR; b[i] = f[i] * (.3 + .06 * Math.sin(T * 7 * t)); } for (let i = 0; i < 70; i++) mix(b, chirp(.06, 260 + 160 * (rnd() + 1), 520, 45, 50), (rnd() + 1) / 2 * (s - .1), .1); for (let i = 0; i < 9; i++) { const at = (rnd() + 1) / 2 * (s - .4), g = 2600 + 700 * rnd(); mix(b, bell(g, .18, 32), at, .2); if (i % 2) mix(b, bell(g * 1.04, .16, 36), at + .12, .13); } save('tea_loop', loop(s, (t, i) => b[Math.min(i, b.length - 1)]), .45); }
