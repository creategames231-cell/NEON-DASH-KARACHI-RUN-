// Karachi street atlas: Urdu shop signs, adverts, shop interiors, windows and vehicle art on one 2048 px texture.
// Run: node Blender/signs/build_atlas.mjs   (uses installed Edge headless for correct Nastaliq shaping)
// Writes Assets/NeonDash/Art/Karachi/Textures/KarachiAtlas.png and Blender/signs/atlas.json (cell rectangles in pixels).
import fs from 'fs'; import path from 'path'; import { execFileSync } from 'child_process'; import os from 'os';
const here = path.dirname(new URL(import.meta.url).pathname.replace(/^\/(\w:)/, '$1')), root = path.resolve(here, '../..');
let seed = 7; const rnd = () => (seed = (seed * 16807) % 2147483647) / 2147483647, pick = a => a[Math.floor(rnd() * a.length)];
const cells = {}, html = [];
const cell = (name, x, y, w, h, inner, style = '') => { cells[name] = [x, y, w, h]; html.push(`<div class=c style="left:${x}px;top:${y}px;width:${w}px;height:${h}px;${style}">${inner}</div>`); };

// Food shops of FB Area, Karachi, between Water Pump and Ayesha Manzil (names from OpenStreetMap and web listings, at the
// user's request; our own lettering and colours, no logos). The order matches SELLS in karachi_kit.py.
const S = [
  ["کراچی بریانی سینٹر","KARACHI BIRYANI CENTRE","#b3121d","#ffe14d","#fff"],
  ["جاوید نہاری","JAVED NIHARI","#8f0f16","#fff","#ffd23a"],
  ["دھمتھل سویٹس","DHAMTHAL SWEETS & NIMCO","#7a1d3c","#ffe9b8","#ffd23a"],
  ["کوئٹہ چائے ہوٹل","QUETTA CHAI HOTEL","#0f6b3a","#fff","#ffe14d"],
  ["میمن فرائز","MEMON FRIES","#ffd23a","#b3121d","#17171c"],
  ["باپو نصیب گول گپے","BAPU NASEEB GOL GAPPAY","#f97316","#fff","#3a0b12"],
  ["نواب نلی بریانی","NAWAB NALI BIRYANI","#0f6b3a","#ffe14d","#fff"],
  ["کندن بروسٹ","KUNDAN BROAST","#b3121d","#fff","#ffe14d"],
  ["پرنس بروسٹ","PRINCE BROAST","#0c3f9e","#fff","#ffd23a"],
  ["ایشین بروسٹ","ASIAN BROAST","#c4501b","#fff","#fff0b3"],
  ["نیشنل میڈیکل اسٹور","MEDICAL STORE 24 HRS","#fff","#c1121f","#0b7a4b"],
  ["پائنیر کباب ہاؤس","PIONEER KABAB HOUSE","#17171c","#ffd23a","#fff"],
  ["انبالہ کباب ہاؤس","AMBALA KABAB HOUSE","#5b1a1a","#ffe14d","#fff"],
  ["دہلی کباب ہاؤس","DELHI KABAB HOUSE","#fff","#b3121d","#0f6b3a"],
  ["خواجہ دربار","KHWAJA DARBAR BBQ DHABA","#3a2410","#ffd56b","#fff"],
  ["اللہ والا بریانی","ALLAH WALA BIRYANI","#0a6f8f","#fff","#ffe14d"],
  ["النور بریانی سینٹر","AL NOOR BIRYANI CENTRE","#ffd23a","#0f6b3a","#b3121d"],
  ["سدا بہار حلیم","SADA BAHAR HALEEM","#0f6b3a","#fff","#ffd23a"],
  ["تبارک حلیم","TABARAK HALEEM","#7a1d3c","#ffe14d","#fff"],
  ["آصف ربڑی ہاؤس","ASIF RABRI HOUSE","#e0457b","#fff","#fff3b0"],
  ["دلپسند ربڑی ہاؤس","DILPASAND RABRI HOUSE","#5b1a6b","#fff","#ffcf5c"],
  ["رائل سویٹس","ROYAL SWEETS & BAKERS","#0c3f9e","#ffd23a","#fff"],
  ["ٹائر پنکچر","TYRE PUNCTURE","#1f2937","#ffd23a","#fff"],
  ["ناصر سویٹس","NASIR SWEETS","#fff","#b3121d","#0c3f9e"],
  ["محمود سویٹس","MAHMOOD SWEETS","#c4501b","#fff","#ffe14d"],
  ["کباب جیز","KABABJEES","#17171c","#fff","#ff5a5f"],
  ["شاہد کلیجی بن کباب","SHAHID KALEJI & BUN KABAB","#b3121d","#ffd23a","#fff"],
  ["غوثیہ چاٹ","GHOUSIA CHAAT & GOL GAPPAY","#1b7f4d","#fff","#ffe14d"],
  ["بسم اللہ ناشتہ","BISMILLAH NASHTA & KACHORI","#ffd23a","#a80f1a","#14213d"],
  ["پہلوان بیکری","PEHLAWAN BAKERY","#7a2e0e","#ffe9b8","#ffd23a"]];
S.forEach(([u, e, bg, c1, c2], i) => {
  const deco = pick(['', `<i style="position:absolute;inset:4px;border:3px solid ${c2}"></i>`, `<i style="position:absolute;left:0;right:0;bottom:0;height:34px;background:${c1};opacity:.16"></i>`]);
  cell('sign' + i, (i % 4) * 512, Math.floor(i / 4) * 128, 512, 128, `${deco}<b class=u style="color:${c1};font-size:${u.length > 14 ? 38 : 46}px">${u}</b><span style="color:${c2};font-size:${e.length > 22 ? 21 : 23}px">${e}</span>`, `background:linear-gradient(${bg},${bg} 60%,rgba(0,0,0,.18)),${bg}`);
});
cell('work', 1024, 896, 512, 128, `<b class=u style="color:#111;font-size:50px;top:-16px">کام جاری ہے</b><span style="color:#111">WORK IN PROGRESS</span>`, 'background:#ffb515;box-shadow:inset 0 0 0 8px #111');
cell('slow', 1536, 896, 512, 128, `<b class=u style="color:#fff;font-size:50px;top:-16px">آہستہ چلیں</b><span style="color:#fff">GO SLOW</span>`, 'background:#c1121f;box-shadow:inset 0 0 0 8px #fff');
// boards
const road = (u, e, a) => `<tr><td class=ar>${a}</td><td class=en>${e}</td><td class=ur>${u}</td></tr>`;
cell('road', 0, 1024, 512, 256, `<table>${road('عائشہ منزل', 'Ayesha Manzil', '↑')}${road('کریم آباد', 'Karimabad', '↑')}${road('واٹر پمپ', 'Water Pump', '→')}</table>`, 'background:#0b6b3f;box-shadow:inset 0 0 0 6px #0b6b3f,inset 0 0 0 10px #fff');
cell('flag', 512, 1024, 512, 256, `<svg width=512 height=256><rect width=512 height=256 fill="#01411c"/><rect width=112 height=256 fill="#fff"/><g transform="translate(312 104)"><circle r=66 fill="#fff"/><circle cx=20 cy=-16 r=60 fill="#01411c"/><polygon transform="translate(34 -30) rotate(18) scale(1.05)" fill="#fff" points="0,-24 6,-8 23,-8 9,3 14,20 0,10 -14,20 -9,3 -23,-8 -6,-8"/></g></svg><b class=u style="color:#fff;font-size:40px;left:112px;width:400px" data-y0=176 data-y1=250>پاکستان زندہ باد</b>`);
cell('meena', 1024, 1024, 512, 128, `<b style="position:absolute;left:0;right:0;top:34px;font:900 46px Arial;letter-spacing:6px;white-space:nowrap;color:#5b5140;text-align:center">MEENA BAZAR</b>`, 'background:#e4dcc4;box-shadow:inset 0 0 0 6px #8a7c60');
cell('flyover', 1024, 1152, 512, 64, `<b style="position:absolute;left:0;right:0;top:14px;font:900 34px Arial;letter-spacing:2px;color:#1d3f94;text-align:center">WATER PUMP FLYOVER</b>`, 'background:#d5cfc0');
cell('saghir', 1024, 1216, 512, 64, `<b class=u style="color:#fff;font-size:40px" data-y0=4 data-y1=60>صغیر سینٹر</b>`, 'background:#4a4642');
cell('chai', 1536, 1024, 512, 256, `<svg width=512 height=256 style="position:absolute"><g transform="translate(92 132)"><path d="M-56-30H56C56 34 26 58 0 58S-56 34-56-30Z" fill="#fff"/><path d="M52-14c42-8 38 44-6 40" fill="none" stroke="#fff" stroke-width=12 /><ellipse cy=-30 rx=56 ry=13 fill="#b5652a"/><path d="M-16-54c-12-18 12-22 0-42M14-54c-12-18 12-22 0-42" stroke="#fff" stroke-width=6 fill="none" opacity=.7 /></g></svg><b class=u style="color:#fff;font-size:62px;left:170px;width:330px;top:14px">کڑک چائے</b><span style="color:#ffe9b8;left:170px;width:330px;bottom:40px;font-size:18px">DOODH PATTI • 24 GHANTAY</span>`, 'background:linear-gradient(#7a2e0e,#b4481a)');
// interiors
const shelf = (kind) => { let g = `<rect width=512 height=256 fill="#2b231c"/><rect width=512 height=70 fill="#ffe9c0" opacity=.35 />`; for (let r = 0; r < 4; r++) { const y = 18 + r * 60; let x = 6; while (x < 500) { let w = kind === 'cloth' ? 12 + rnd() * 12 : kind === 'jars' ? 20 + rnd() * 10 : kind === 'phones' ? 16 : 30 + rnd() * 14, h = kind === 'cloth' ? 46 : 26 + rnd() * 20; const c = kind === 'jars' ? pick(['#c9822b', '#8a3b12', '#e3c36b', '#5d7a2c', '#d14a2b', '#efe3c4']) : kind === 'phones' ? pick(['#111', '#1b4d8f', '#7a1d3c', '#ddd', '#0f6b5a']) : `hsl(${rnd() * 360},${55 + rnd() * 35}%,${38 + rnd() * 25}%)`; g += `<rect x=${x} y=${y + 48 - h} width=${w} height=${h} rx=${kind === 'jars' ? 6 : 1} fill="${c}"/><rect x=${x + 2} y=${y + 50 - h} width=3 height=${h - 5} fill="#fff" opacity=.25 />`; x += w + (kind === 'phones' ? 7 : 2); } g += `<rect y=${y + 48} width=512 height=6 fill="#6b5136"/>`; } return `<svg width=512 height=256>${g}<rect width=512 height=256 fill="url(#d)"/></svg>`; };
['cloth', 'jars', 'phones', 'boxes'].forEach((k, i) => cell('in_' + k, i * 512, 1280, 512, 256, shelf(k)));
// windows and shutters, 256 px each
const slats = (c, d, n = 16) => Array.from({ length: n }, (_, i) => `<rect y=${i * 256 / n} width=256 height=${256 / n} fill="${c}"/><rect y=${(i + 1) * 256 / n - 4} width=256 height=4 fill="${d}"/>`).join('');
const sv = g => `<svg width=256 height=256>${g}</svg>`;
cell('shutter', 0, 1536, 256, 256, sv(slats('#8d949c', '#5d646c', 20) + '<rect y=226 width=256 height=30 fill="#6a4a30" opacity=.35 />'));
cell('shutterB', 256, 1536, 256, 256, sv(slats('#3f79a6', '#28526f', 20) + '<rect y=226 width=256 height=30 fill="#4a3424" opacity=.4 />'));
cell('green', 512, 1536, 256, 256, sv(slats('#2f6d58', '#17402f', 18) + '<rect x=120 width=16 height=256 fill="#1d4b3a"/><rect width=10 height=256 fill="#1d4b3a"/><rect x=246 width=10 height=256 fill="#1d4b3a"/>'));
cell('window', 768, 1536, 256, 256, sv('<rect width=256 height=256 fill="#33424d"/><rect width=256 height=120 fill="#5f7d8f"/><path d="M0 0h118v256H0z" fill="#b7b09a" opacity=.55 />' + [8, 124, 240].map(x => `<rect x=${x} width=10 height=256 fill="#d9d5c8"/>`).join('') + [0, 80, 246].map(y => `<rect y=${y} width=256 height=10 fill="#d9d5c8"/>`).join('') + Array.from({ length: 9 }, (_, i) => `<rect x=${20 + i * 26} y=10 width=3 height=236 fill="#222" opacity=.7 />`).join('')));
cell('glass', 1024, 1536, 256, 256, sv('<rect width=256 height=256 fill="#24343f"/><path d="M0 0h256L0 200z" fill="#7fa3b5" opacity=.55 /><rect x=124 width=8 height=256 fill="#cfd4d6"/><rect y=60 width=256 height=6 fill="#cfd4d6"/>'));
cell('dark', 1280, 1536, 256, 256, '', 'background:linear-gradient(#0d1114,#2a2622)');
cell('checker', 1536, 1536, 256, 256, sv(Array.from({ length: 64 }, (_, i) => `<rect x=${i % 8 * 32} y=${(i >> 3) * 32} width=32 height=32 fill="${(i + (i >> 3)) % 2 ? '#d7dde2' : '#b3121d'}"/>`).join('')));
cell('sarah', 1792, 1536, 256, 64, `<b style="position:absolute;left:0;right:0;top:4px;font:italic 900 30px Georgia;color:#1b3f8f;text-align:center;white-space:nowrap">Sarah</b><b style="position:absolute;left:0;right:0;top:36px;font:700 17px Arial;color:#1b3f8f;text-align:center;direction:rtl">سارہ جیولرز</b>`, 'background:#f2f2ee;box-shadow:inset 0 0 0 3px #1b3f8f');
cell('apsara', 1792, 1600, 256, 64, `<b style="position:absolute;left:0;right:0;top:4px;font:italic 900 30px Georgia;color:#e7c56a;text-align:center;white-space:nowrap">Apsara</b><b style="position:absolute;left:0;right:0;top:36px;font:700 17px Arial;color:#e7c56a;text-align:center;direction:rtl">اپسرا جیولرز</b>`, 'background:#17171c;box-shadow:inset 0 0 0 3px #e7c56a');
cell('dua', 1792, 1664, 256, 64, `<b style="position:absolute;left:0;right:0;top:4px;font:italic 900 24px Arial;color:#b3121d;text-align:center;white-space:nowrap">DUA GARMENTS</b><b style="position:absolute;left:0;right:0;top:36px;font:700 17px Arial;color:#b3121d;text-align:center;direction:rtl">دعا گارمنٹس</b>`, 'background:#ffffff;box-shadow:inset 0 0 0 3px #b3121d');
cell('maryam', 1792, 1728, 256, 64, `<b style="position:absolute;left:0;right:0;top:4px;font:italic 900 30px Georgia;color:#222;text-align:center;white-space:nowrap">Maryam</b><b style="position:absolute;left:0;right:0;top:36px;font:700 17px Arial;color:#222;text-align:center;direction:rtl">مریم بوتیک</b>`, 'background:#f4d21f;box-shadow:inset 0 0 0 3px #222');
// vehicle art
const flower = (x, y, r, c, m = '#ffd23a') => Array.from({ length: 6 }, (_, i) => `<circle cx=${x + Math.cos(i * 1.047) * r * .62} cy=${y + Math.sin(i * 1.047) * r * .62} r=${r * .42} fill="${c}"/>`).join('') + `<circle cx=${x} cy=${y} r=${r * .34} fill="${m}"/>`;
const strip = (y, h, w, a = ['#e11d48', '#0ea5e9', '#facc15', '#16a34a', '#f97316']) => Array.from({ length: Math.ceil(w / h) }, (_, i) => `<polygon points="${i * h},${y + h} ${i * h + h / 2},${y} ${i * h + h},${y + h}" fill="${a[i % 5]}"/>`).join('');
let bus = `<rect width=1024 height=256 fill="#f4ead2"/><rect y=0 width=1024 height=26 fill="#b3121d"/>${strip(26, 22, 1024)}<path d="M0 120C200 40 300 210 520 120S860 40 1024 130V170C860 80 700 230 520 160S200 90 0 165Z" fill="#b3121d"/><path d="M0 150C200 80 320 230 520 150S860 90 1024 160V186C860 120 700 240 520 186S200 120 0 190Z" fill="#0f7f5a"/><rect y=206 width=1024 height=50 fill="#1d3f94"/>${strip(206, 18, 1024)}`;
for (let i = 0; i < 9; i++) bus += flower(60 + i * 113, i % 2 ? 80 : 198, 24, pick(['#e11d74', '#f97316', '#0ea5e9', '#fff']));
cell('bus', 0, 1792, 1024, 256, `<svg width=1024 height=256>${bus}</svg><b class=u style="color:#fff;font-size:80px" data-y0=54 data-y1=200 data-o=#14213d>واٹر پمپ • کریم آباد</b>`);
cell('busfront', 1024, 1792, 512, 256, `<svg width=512 height=256><rect width=512 height=256 fill="#0f7f5a"/>${strip(0, 32, 512)}<rect y=224 width=512 height=32 fill="#b3121d"/>${strip(196, 28, 512)}${[50, 128, 384, 462].map((x, i) => flower(x, 116, 40, ['#e11d74', '#facc15', '#facc15', '#e11d74'][i], '#fff')).join('')}</svg><b class=u style="color:#ffe14d;font-size:70px" data-y0=44 data-y1=190>کراچی</b>`);
cell('rickback', 1536, 1792, 256, 256, sv(`<rect width=256 height=256 fill="#0f1d2b"/><path d="M20 30H92L128 128 164 30H236L128 236Z" fill="#d6261c"/><path d="M92 30h72l-36 98z" fill="#12a0b8"/>${strip(0, 26, 256)}${flower(44, 206, 26, '#facc15', '#e11d48')}${flower(212, 206, 26, '#facc15', '#e11d48')}`));
cell('crown', 1792, 1792, 256, 128, `<svg width=256 height=128><rect width=256 height=128 fill="#e9e3cf"/>${strip(98, 30, 256)}${strip(0, 22, 256)}${flower(56, 60, 34, '#b3121d')}${flower(200, 60, 34, '#b3121d')}</svg><b class=u style="color:#14213d;font-size:40px" data-y0=24 data-y1=98 data-o=#fff>پاکستان</b>`);
cell('stripe', 1792, 1920, 128, 128, `<svg width=128 height=128>${Array.from({ length: 4 }, (_, i) => `<rect x=${i * 32} width=16 height=128 fill="#c1121f"/><rect x=${i * 32 + 16} width=16 height=128 fill="#f5efe2"/>`).join('')}</svg>`);
cell('plate', 1920, 1920, 128, 128, `<b style="position:absolute;left:0;right:0;top:36px;font:900 34px Arial;color:#111;text-align:center">KHI<br>21</b>`, 'background:#ffd23a;box-shadow:inset 0 0 0 5px #111');

// Nastaliq ink rises far above its line box: draw it on a canvas, scaled and centred by its real ink bounds.
const fit = `document.fonts.load('700 40px N','کراچی').then(()=>{for(const b of document.querySelectorAll('.u')){const c=b.parentElement,cs=getComputedStyle(b),W=b.offsetWidth,sp=c.querySelector('span'),tall=c.offsetHeight>200;
const y0=+b.dataset.y0||8,y1=+b.dataset.y1||(sp?sp.offsetTop-(tall?6:0):c.offsetHeight-8);const k=document.createElement('canvas');k.width=W;k.height=c.offsetHeight;k.style='position:absolute;top:0;left:'+b.offsetLeft+'px';
const g=k.getContext('2d');g.direction='rtl';g.textAlign='center';let z=parseFloat(cs.fontSize)*1.25,m;for(;;){g.font='700 '+z+'px N';m=g.measureText(b.textContent);if(m.actualBoundingBoxAscent+m.actualBoundingBoxDescent<=y1-y0&&m.actualBoundingBoxLeft+m.actualBoundingBoxRight<=W-24)break;z*=.97}
const h=m.actualBoundingBoxAscent+m.actualBoundingBoxDescent,y=y0+(y1-y0-h)/2+m.actualBoundingBoxAscent;if(b.dataset.o){g.lineWidth=8;g.strokeStyle=b.dataset.o;g.strokeText(b.textContent,W/2,y)}g.fillStyle=cs.color;g.fillText(b.textContent,W/2,y);b.replaceWith(k)}})`;
const page = `<!doctype html><meta charset=utf8><style>@font-face{font-family:N;font-weight:700;src:url("file:///${root.replaceAll('\\', '/')}/Blender/fonts/NotoNastaliqUrdu-Bold.ttf")}
*{margin:0;box-sizing:border-box}body{width:2048px;height:2048px;position:relative;background:#444;overflow:hidden}.c{position:absolute;overflow:hidden}svg{display:block;position:absolute;left:0;top:0}
.u{position:absolute;left:0;right:0;top:-14px;font-family:N;direction:rtl;text-align:center;white-space:nowrap;line-height:2.2}
span{position:absolute;left:0;right:0;bottom:7px;text-align:center;font:800 23px Arial;letter-spacing:1px}
table{width:100%;height:100%;color:#fff;border-collapse:collapse;padding:8px}td{padding:0 18px;border-bottom:3px solid #ffffff66}.ur{font:700 28px N;direction:rtl;text-align:right;line-height:1.5}.en{font:700 25px Arial}.ar{font:900 44px Arial;width:60px}</style>
<svg width=0 height=0><defs><linearGradient id=d x2=0 y2=1><stop stop-opacity=0 /><stop offset=1 stop-opacity=.55 /></linearGradient></defs></svg>${html.join('')}<script>${fit}</script>`;
const tmp = path.join(os.tmpdir(), 'nd_atlas.html'); fs.writeFileSync(tmp, page);
const out = path.join(root, 'Assets/NeonDash/Art/Karachi/Textures'); fs.mkdirSync(out, { recursive: true });
const edge = ['C:/Program Files (x86)/Microsoft/Edge/Application/msedge.exe', 'C:/Program Files/Microsoft/Edge/Application/msedge.exe'].find(fs.existsSync);
execFileSync(edge, ['--headless=new', '--disable-gpu', '--hide-scrollbars', '--allow-file-access-from-files', '--window-size=2048,2048', '--force-device-scale-factor=1', '--virtual-time-budget=4000', '--user-data-dir=' + path.join(os.tmpdir(), 'nd_edge'), '--screenshot=' + path.join(out, 'KarachiAtlas.png'), 'file:///' + tmp.replaceAll('\\', '/')], { stdio: 'ignore', timeout: 60000 });
fs.writeFileSync(path.join(here, 'atlas.json'), JSON.stringify(cells)); console.log(Object.keys(cells).length, 'cells');
