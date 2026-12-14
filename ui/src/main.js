// KA Screen Recorder — interfeys
import { call, on, isHost } from './bridge.js';
import * as store from './store.js';
import { state, S, set, resolveName, TOKENS, DEFAULT_HOTKEYS } from './store.js';
import { h, icon, $, toast, modal, closeModal, modalOpen, fmtDate, fmtTime, fmtDur, fmtSize } from './util.js';
import { PROJECTS, AUTHOR } from './projects.js';

const REPO_URL = 'https://github.com/wmteam95/ka-screen-recorder';

let route = 'rec';
let settingsPage = 'umumiy';
let aboutTab = 'app';
let appInfo = { version: '1.0.0', defaultFolder: '', ffmpeg: true };
let monitors = [];
let devices = { mics: [], outputs: [] };
let encoderInfo = null;
let recState = 'idle';
let savingText = '';
let updateInfo = null;
let projects = PROJECTS;
let levelTimer = null;
let recordings = null;
let search = '';
let capturing = null; // hotkey yozib olinayotgan kalit

const app = () => $('#app');
const open = (url) => call('openExternal', { url });
const folder = () => S().folder || appInfo.defaultFolder;

// ======================= Ishga tushirish =======================
async function init() {
  if (!(await store.load())) store.applyProfile(state.activeProfile);
  try { appInfo = { ...appInfo, ...(await call('appInfo')) }; } catch { /* */ }
  try { monitors = await call('monitors'); } catch { monitors = []; }
  try { devices = await call('audioDevices'); } catch { /* */ }
  if (S().monitor >= monitors.length) set('monitor', 0);
  render();
  applyHotkeys(false);
  call('detectEncoder').then((r) => { encoderInfo = r; if (route === 'settings') render(); }).catch(() => {});
  if (S().autoUpdate) setTimeout(() => checkUpdate(false), 3000);
  refreshProjects();
  if (!appInfo.ffmpeg && isHost) toast("ffmpeg topilmadi — dasturni qayta o'rnating", 'err');
}

on('state', (d) => {
  recState = d.state;
  savingText = d.text || '';
  renderBusy();
  if (recState === 'idle' && route === 'rec') render();
});
on('tick', () => {});
on('hotkeyStart', () => { if (recState === 'idle' && !modalOpen()) startRecording(); });
on('recorded', (r) => onRecorded(r));

async function applyHotkeys(showToast) {
  try {
    const r = await call('applyHotkeys', { map: S().hotkeys });
    if (r?.failed?.length) toast('Bu tugmalar boshqa dastur tomonidan band: ' + r.failed.join(', '), 'err');
    else if (showToast) toast('Tugmalar saqlandi', 'ok');
  } catch (e) { toast(e.message, 'err'); }
}

async function checkUpdate(manual) {
  try {
    const r = await call('checkUpdate');
    updateInfo = r;
    set('lastUpdateCheck', new Date().toISOString());
    if (r.hasUpdate) renderUpdateBanner();
    else if (manual) toast(`Sizda eng so'nggi versiya o'rnatilgan (v${r.current})`, 'ok');
    if (route === 'settings') render();
    return r;
  } catch {
    if (manual) toast("Yangilanishni tekshirib bo'lmadi: internet aloqasini tekshiring", 'err');
    return null;
  }
}

async function installUpdate() {
  if (!updateInfo?.url) return;
  toast('Yangi versiya yuklab olinmoqda…');
  try { await call('installUpdate', { url: updateInfo.url, version: updateInfo.latest }); }
  catch (e) { toast(e.message, 'err'); }
}

function renderUpdateBanner() {
  const b = $('#updateBanner');
  if (!b || !updateInfo?.hasUpdate) return;
  b.innerHTML = '';
  b.append(h('span', null, 'Yangi versiya mavjud: v' + updateInfo.latest),
    h('button', { class: 'btn small primary', onClick: installUpdate }, 'Yangilash'),
    h('button', { class: 'btn small ghost', onClick: () => b.classList.add('hidden') }, 'Keyinroq'));
  b.classList.remove('hidden');
}

// Ro'yxat bitta joydan olinadi: https://wmteam95.github.io (apps.json + projects.json).
// Oxirgi muvaffaqiyatli nusxa saqlanadi, internet bo'lmasa o'shanisi ko'rsatiladi.
const SITE = 'https://wmteam95.github.io';
const PROJ_CACHE = 'projects-cache-v1';
function appsToGroup(list) {
  const all = { abbr: 'VM', title: 'Barcha dasturlar', desc: 'Windows va Android dasturlari bitta sahifada', color: '#0B0D12', links: [{ label: 'Sahifa', url: SITE }] };
  return [all, ...list.filter((a) => a && a.name && a.url).map((a) => ({
    abbr: a.abbr || a.name.slice(0, 2).toUpperCase(),
    title: a.name,
    desc: [a.tagline, a.platform].filter(Boolean).join(' · '),
    color: a.color || '#3E5BD8',
    links: [{ label: 'Yuklab olish', url: a.url }],
  }))];
}
function applyProjects(g, rerender) {
  if (!g || !Array.isArray(g.apps)) return;
  projects = { channels: g.channels || projects.channels, sites: g.sites || projects.sites, apps: g.apps };
  if (rerender && route === 'about' && aboutTab === 'projects') render();
}
try { applyProjects(JSON.parse(localStorage.getItem(PROJ_CACHE) || 'null'), false); } catch { /* bo'sh */ }

async function refreshProjects() {
  if (!navigator.onLine) return;
  try {
    const [ra, rp] = await Promise.all([fetch(SITE + '/apps.json', { cache: 'no-store' }), fetch(SITE + '/projects.json', { cache: 'no-store' })]);
    if (!ra.ok) return;
    const apps = await ra.json();
    const pj = rp.ok ? await rp.json() : {};
    if (!Array.isArray(apps) || !apps.length) return;
    const g = { channels: pj.channels, sites: pj.sites, apps: appsToGroup(apps) };
    try { localStorage.setItem(PROJ_CACHE, JSON.stringify(g)); } catch { /* joy yo'q */ }
    applyProjects(g, true);
  } catch { /* oflayn */ }
}

// ======================= Karkas =======================
const NAV = [['rec', 'rec', 'Yozish'], ['library', 'videos', 'Yozuvlar'], ['settings', 'settings', 'Sozlamalar']];

function go(r) {
  route = r;
  render();
}

function render() {
  stopLevels();
  const root = app();
  root.innerHTML = '';
  const nav = h('nav', { class: 'rail', 'aria-label': 'Asosiy menyu' },
    h('img', { src: 'logo.png', alt: 'KA Screen Recorder', class: 'rail-logo' }),
    NAV.map(([id, ic, label]) => h('button', { class: 'rail-item' + (route === id ? ' active' : '') + (id === 'rec' ? ' rec' : ''), onClick: () => go(id) }, icon(ic, 20), h('span', null, label))),
    h('span', { class: 'spacer' }),
    h('button', { class: 'rail-item' + (route === 'about' ? ' active' : ''), onClick: () => go('about') }, icon('info', 20), h('span', null, 'Haqida')),
    h('span', { class: 'rail-ver' }, 'v' + appInfo.version));
  const main = h('main', { class: 'main', id: 'main' });
  root.append(nav, h('div', { class: 'main-col' }, h('div', { class: 'update-banner hidden', id: 'updateBanner' }), main), h('div', { class: 'busy hidden', id: 'busy' }));
  ({ rec: pageRec, library: pageLibrary, settings: pageSettings, about: pageAbout })[route](main);
  renderUpdateBanner();
  renderBusy();
}

function renderBusy() {
  const b = $('#busy');
  if (!b) return;
  const show = recState === 'saving' || recState === 'recording' || recState === 'paused';
  b.classList.toggle('hidden', !show);
  b.innerHTML = '';
  if (!show) return;
  if (recState === 'saving') b.append(h('div', { class: 'busy-card' }, h('div', { class: 'spinner' }), h('strong', null, savingText || 'Saqlanmoqda…'), h('span', { class: 'muted small' }, 'Video tayyorlanmoqda, dasturni yopmang.')));
  else b.append(h('div', { class: 'busy-card' }, h('span', { class: 'dot ' + (recState === 'paused' ? 'yellow' : 'red') }), h('strong', null, recState === 'paused' ? 'Pauza' : 'Yozilmoqda'),
    h('div', { class: 'row gap8' },
      h('button', { class: 'btn', onClick: () => call('pause') }, recState === 'paused' ? 'Davom ettirish' : 'Pauza'),
      h('button', { class: 'btn danger', onClick: () => call('stop') }, "To'xtatish va saqlash"))));
}

// ======================= UI qismlari =======================
function toggle(on, onClick, label) {
  return h('button', { class: 'switch' + (on ? ' on' : ''), role: 'switch', 'aria-checked': on ? 'true' : 'false', 'aria-label': label, onClick: (e) => { e.stopPropagation(); onClick(!on); } }, h('span', { class: 'knob' }));
}

function select(value, options, onChange, attrs = {}) {
  return h('select', { class: 'input', ...attrs, onChange: (e) => onChange(e.target.value) },
    options.map(([v, label]) => h('option', { value: String(v), selected: String(v) === String(value) ? true : null }, label)));
}

function seg(value, options, onChange) {
  return h('div', { class: 'seg', role: 'group' }, options.map(([v, label]) =>
    h('button', { class: 'seg-btn' + (v === value ? ' active' : ''), 'aria-pressed': v === value ? 'true' : 'false', onClick: () => onChange(v) }, label)));
}

const label = (t) => h('div', { class: 'eyebrow' }, t);

// ======================= Yozish =======================
const MODES = [
  ['full', 'Butun ekran', "Monitor to'liq yoziladi"],
  ['region', 'Hudud', "Sichqoncha bilan to'rtburchak chizasiz"],
  ['window', 'Oyna', 'Faqat tanlangan dastur oynasi'],
  ['follow', 'Sichqonchaga ergashish', 'Kadr kursor bilan birga yuradi'],
];

function currentMonitor() { return monitors[S().monitor] || monitors[0] || { width: 1920, height: 1080 }; }

/** Taxminiy chiqish o'lchami (fayl nomi va ko'rsatish uchun) */
function outSize() {
  const s = S();
  if (s.vertical) return [1080, 1920];
  const m = currentMonitor();
  if (s.mode === 'follow') { const hh = Math.min(s.followHeight, m.height); return [Math.round(hh * 16 / 9), hh]; }
  if (s.mode === 'full' && s.outHeight > 0 && s.outHeight < m.height) return [Math.round(m.width * s.outHeight / m.height), s.outHeight];
  if (s.mode === 'full') return [m.width, m.height];
  return null; // hudud/oyna — tanlangandan keyin ma'lum bo'ladi
}

function pageRec(m) {
  const s = S();
  const prof = state.profiles.find((p) => p.id === state.activeProfile);
  const dirty = store.profileDirty();

  // Profil
  const profileRow = h('div', { class: 'row gap10 wrap' },
    h('span', { class: 'muted' }, 'Profil'),
    select(state.activeProfile, state.profiles.map((p) => [p.id, p.name]), (v) => { store.applyProfile(v); render(); }, { 'aria-label': 'Profil', style: { minWidth: '200px' } }),
    dirty && prof ? h('button', { class: 'btn small', onClick: () => { store.updateProfile(prof.id); toast(`"${prof.name}" profili yangilandi`, 'ok'); render(); } }, "O'zgarishlarni profilga saqlash") : null,
    h('button', { class: 'btn small ghost', onClick: newProfile }, icon('plus', 15), 'Yangi profil'));

  // Rejimlar
  const modes = h('div', { class: 'col gap8' }, label('Yozish rejimi'),
    h('div', { class: 'grid4' }, MODES.map(([id, name, desc]) => h('button', { class: 'mode' + (s.mode === id ? ' active' : ''), onClick: () => { set('mode', id); render(); } },
      h('strong', null, name), h('span', null, desc)))));

  // O'lcham
  let sizeLabel = "Chiqish o'lchami";
  let sizeCtl;
  if (s.mode === 'follow') {
    sizeLabel = s.vertical ? 'Kadr balandligi (ekranda)' : "Kadr o'lchami";
    sizeCtl = select(s.followHeight, s.vertical
      ? [[720, '720 px (kattaroq ko\'rinadi)'], [900, '900 px'], [1080, '1080 px (ko\'proq joy)']]
      : [[720, '1280×720 (HD)'], [900, '1600×900'], [1080, '1920×1080 (Full HD)']], (v) => { set('followHeight', +v); render(); });
  } else if (s.vertical) {
    sizeCtl = select('v', [['v', '1080×1920 (vertikal)']], () => {}, { disabled: true });
  } else {
    sizeCtl = select(s.outHeight, [[0, "Asl o'lcham"], [1440, '1440p (2K)'], [1080, '1080p (Full HD)'], [720, '720p (HD)']], (v) => { set('outHeight', +v); render(); });
  }
  const opts = h('div', { class: 'grid3' },
    h('div', { class: 'field' }, h('span', null, 'Format (16:9 / 9:16)'), seg(s.vertical, [[false, 'Gorizontal'], [true, 'Vertikal']], (v) => { set('vertical', v); render(); })),
    h('div', { class: 'field' }, h('span', null, sizeLabel), sizeCtl),
    h('div', { class: 'field' }, h('span', null, 'Kadr tezligi'), seg(s.fps, [[30, '30 fps'], [60, '60 fps']], (v) => { set('fps', v); render(); })));

  // Ovoz
  const audio = h('div', { class: 'col gap8' }, label('Ovoz'),
    audioRow('mic', 'Mikrofon', devices.mics, s.micDevice, s.micEnabled, (v) => set('micDevice', v), (v) => { set('micEnabled', v); render(); },
      h('button', { class: 'chip-btn' + (s.noise > 0 ? ' on' : ''), title: 'Mikrofondagi fon shovqinini kamaytirish', onClick: () => { set('noise', s.noise > 0 ? 0 : 2); render(); } },
        'Shovqin kamaytirish: ' + (s.noise > 0 ? 'yoqilgan' : "o'chiq"))),
    audioRow('speaker', 'Kompyuter ovozi', devices.outputs, s.sysDevice, s.sysEnabled, (v) => set('sysDevice', v), (v) => { set('sysEnabled', v); render(); }, null));

  // Effektlar
  const keyDesc = s.saveSrt ? 'Videoga + .srt faylga' : 'Videoga';
  const eff = [
    ['showKeys', "Hotkey ko'rsatish", keyDesc],
    ['clickEffect', 'Bosish effekti', "Chap sariq, o'ng ko'k doiracha"],
    ['cursorOn', 'Kursor ajratish', STYLE_NAMES[s.mouseStyle] || 'Yumshoq yorug\'lik'],
    ['countdown', '3-2-1 sanoq', "Start'dan keyin 3 soniya"],
    ['focusMode', 'Fokus rejimi', 'Bildirishnoma, ikonkalar yashirin'],
    ['markers', 'Marker', s.hotkeys.marker],
  ];
  const effects = h('div', { class: 'col gap8' }, label('Dars effektlari'),
    h('div', { class: 'grid3' }, eff.map(([k, name, desc]) => h('div', { class: 'effect', onClick: () => { set(k, !s[k]); render(); } },
      h('div', { class: 'grow' }, h('div', { class: 'effect-name' }, name), h('div', { class: 'effect-desc' }, desc)),
      toggle(s[k], (v) => { set(k, v); render(); }, name)))));

  const soon = h('div', { class: 'row gap8 wrap soon' }, h('span', { class: 'soon-tag' }, '2-faza'),
    ['Veb-kamera', 'Ekranga chizish', 'Teleprompter'].map((t) => h('span', { class: 'soon-pill' }, t)));

  // O'ng panel
  const side = h('aside', { class: 'rec-side' },
    monitors.length > 1 ? h('div', { class: 'field' }, h('span', null, 'Monitor'),
      select(s.monitor, monitors.map((mo) => [mo.index, `${mo.name} — ${mo.width}×${mo.height}${mo.primary ? ' (asosiy)' : ''}`]), (v) => { set('monitor', +v); render(); })) : null,
    label("Ko'rinish"),
    preview(),
    h('p', { class: 'muted small note' }, previewNote()),
    h('div', { class: 'field' }, h('span', null, 'Saqlash joyi'),
      h('div', { class: 'row gap6' }, h('div', { class: 'path', title: folder() }, folder()),
        h('button', { class: 'btn small', onClick: pickFolder }, "O'zgartirish"))),
    h('div', { class: 'muted small' }, 'Keyingi fayl: ', h('span', { class: 'text' }, resolveName(S(), sizeStr()) + '.mp4')),
    h('div', { id: 'diskWarn' }),
    h('span', { class: 'spacer' }),
    h('button', { class: 'btn-rec', onClick: startRecording, disabled: recState !== 'idle' ? true : null }, h('span', { class: 'rec-dot' }), 'Yozishni boshlash'),
    h('div', { class: 'keys-hint' },
      h('span', null, h('b', null, s.hotkeys.startStop), ' start/stop'),
      h('span', null, h('b', null, s.hotkeys.pause), ' pauza'),
      s.markers ? h('span', null, h('b', null, s.hotkeys.marker), ' marker') : null));

  m.classList.add('rec-page');
  m.append(h('div', { class: 'rec-main' }, profileRow, modes, opts, audio, effects, soon), side);
  startLevels();
  checkDisk();
}

function sizeStr() {
  const o = outSize();
  return o ? `${o[0]}x${o[1]}` : 'hudud';
}

function audioRow(ic, name, list, value, enabled, onDevice, onToggle, extra) {
  const opts = [['', 'Standart qurilma']].concat((list || []).map((d) => [d.id, d.name + (d.isDefault ? ' (standart)' : '')]));
  return h('div', { class: 'audio-row' + (enabled ? '' : ' off') },
    icon(ic, 18),
    h('div', { class: 'audio-name' }, h('strong', null, name),
      select(value, opts, onDevice, { class: 'input bare', 'aria-label': name + ' qurilmasi' })),
    h('div', { class: 'meter' }, h('div', { class: 'meter-fill', id: 'lvl-' + ic })),
    extra,
    toggle(enabled, onToggle, name));
}

function preview() {
  const s = S();
  const frames = s.vertical ? {
    full: [36, 3, 28, 94], region: [30, 10, 26, 80], window: [30, 10, 26, 80], follow: [38, 12, 22, 70],
  } : {
    full: [2, 3, 96, 94], region: [12, 16, 50, 52], window: [8, 10, 55, 60], follow: [28, 24, 40, 46],
  };
  const [l, t, w, hh] = frames[s.mode];
  return h('div', { class: 'preview' },
    h('div', { class: 'pv-win', style: { left: '8%', top: '10%', width: '55%', height: '60%' } }),
    h('div', { class: 'pv-win b', style: { left: '58%', top: '30%', width: '34%', height: '52%' } }),
    h('div', { class: 'pv-frame', style: { left: l + '%', top: t + '%', width: w + '%', height: hh + '%' } }),
    s.mode === 'follow' ? h('span', { class: 'pv-cursor' }, icon('cursor', 14)) : null);
}

function previewNote() {
  const s = S();
  const m = currentMonitor();
  const notes = {
    full: `Monitor to'liq yoziladi (${m.width}×${m.height}).`,
    region: "Start bosilganda ekran xiralashadi, kerakli hududni sichqoncha bilan belgilaysiz.",
    window: "Ro'yxatdan oyna tanlanadi (masalan, Excel). Oyna surilsa ham kadr unga ergashadi.",
    follow: "Bandicam'dagi kabi: kursor kadr chetiga yaqinlashsa, kadr silliq suriladi.",
  };
  let n = notes[s.mode];
  if (s.vertical) n += ' Natija: 1080×1920 (Shorts/Reels).';
  return n;
}

function startLevels() {
  stopLevels();
  if (!isHost && false) return;
  levelTimer = setInterval(async () => {
    if (route !== 'rec' || recState !== 'idle') return;
    try {
      const r = await call('audioLevels', { mic: S().micDevice, output: S().sysDevice });
      const set2 = (id, v, en) => { const el = $('#' + id); if (el) el.style.width = (en ? Math.round(Math.min(1, v * 1.4) * 100) : 0) + '%'; };
      set2('lvl-mic', r.mic, S().micEnabled);
      set2('lvl-speaker', r.sys, S().sysEnabled);
    } catch { /* */ }
  }, 150);
}

function stopLevels() {
  if (levelTimer) { clearInterval(levelTimer); levelTimer = null; call('stopLevels').catch(() => {}); }
}

async function checkDisk() {
  try {
    const r = await call('diskSpace', { folder: folder() });
    const el = $('#diskWarn');
    if (el && r.free >= 0 && r.free < 5e9) el.append(h('div', { class: 'warn small' }, icon('warn', 15), `Diskda ${fmtSize(r.free)} joy qoldi`));
  } catch { /* */ }
}

async function pickFolder() {
  try {
    const r = await call('pickFolder', { current: folder() });
    if (r.path) { set('folder', r.path); render(); }
  } catch (e) { toast(e.message, 'err'); }
}

function newProfile() {
  const inp = h('input', { class: 'input', placeholder: 'Masalan: SQL darsi', maxlength: '40' });
  const ok = () => {
    const name = inp.value.trim();
    if (!name) return;
    store.addProfile(name);
    closeModal();
    toast(`"${name}" profili saqlandi`, 'ok');
    render();
  };
  inp.addEventListener('keydown', (e) => { if (e.key === 'Enter') ok(); });
  modal('Yangi profil', h('div', { class: 'col gap10' }, h('p', { class: 'muted' }, "Joriy sozlamalar (rejim, o'lcham, ovoz, effektlar, fayl nomi) yangi profil sifatida saqlanadi."), inp),
    [h('button', { class: 'btn ghost', onClick: closeModal }, 'Bekor qilish'), h('button', { class: 'btn primary', onClick: ok }, 'Saqlash')]);
  setTimeout(() => inp.focus(), 50);
}

function recordOptions(extra = {}) {
  const s = S();
  return {
    mode: s.mode, vertical: s.vertical, monitor: s.monitor, outHeight: s.outHeight, followHeight: s.followHeight, fps: s.fps,
    quality: s.quality, encoder: s.encoder,
    micEnabled: s.micEnabled, micDevice: s.micDevice, micVolume: s.micVolume, noise: s.noise,
    sysEnabled: s.sysEnabled, sysDevice: s.sysDevice, sysVolume: s.sysVolume,
    showKeys: s.showKeys, keysAll: s.keysAll, keyPos: s.keyPos, keySize: s.keySize, keyMs: s.keyMs, saveSrt: s.saveSrt,
    clickEffect: s.clickEffect, mouseStyle: s.cursorOn ? s.mouseStyle : 'none', showCursor: s.showCursor, followSmooth: s.followSmooth, captureLayered: s.captureLayered,
    hlColor: s.hlColor, hlSize: s.hlSize, hlOpacity: s.hlOpacity, leftColor: s.leftColor, rightColor: s.rightColor, holdEffect: s.holdEffect, cursorScale: s.cursorScale,
    captureMethod: s.captureMethod, scaleQuality: s.scaleQuality,
    countdown: s.countdown, focusIcons: s.focusMode && s.focusIcons, focusNotifications: s.focusMode && s.focusNotifications,
    markers: s.markers, hideWindow: s.hideWindow,
    folder: folder(), fileName: resolveName(s, sizeStr()),
    ...extra,
  };
}

async function startRecording() {
  if (recState !== 'idle') return;
  if (S().mode === 'window') { pickWindow(); return; }
  doStart({});
}

async function doStart(extra) {
  try {
    recState = 'busy';
    stopLevels();
    const r = await call('start', { options: recordOptions(extra) });
    if (!r?.started) { recState = 'idle'; render(); }
  } catch (e) {
    recState = 'idle';
    toast(e.message, 'err');
    render();
  }
}

async function pickWindow() {
  let list = [];
  try { list = await call('listWindows'); } catch (e) { toast(e.message, 'err'); return; }
  const body = h('div', { class: 'win-list' }, list.length
    ? list.map((w) => h('button', { class: 'win-item', onClick: () => { closeModal(); doStart({ windowHandle: w.handle }); } },
      h('strong', null, w.title), h('span', { class: 'muted small' }, `${w.process || ''} · ${w.width}×${w.height}`)))
    : h('p', { class: 'muted' }, 'Ochiq oynalar topilmadi.'));
  modal('Qaysi oynani yozamiz?', body, [h('button', { class: 'btn ghost', onClick: closeModal }, 'Bekor qilish')]);
}

function onRecorded(r) {
  recordings = null;
  if (!r || !r.ok) {
    toast('Yozib bo\'lmadi: ' + (r?.error || "noma'lum xato"), 'err');
    if (route === 'rec') render();
    return;
  }
  if ((S().template || '').includes('{nn}')) set('counter', (S().counter || 1) + 1);
  const name = r.path.split('\\').pop();
  const stem = name.replace(/\.[^.]+$/, '');
  const nameInp = h('input', { class: 'input', value: stem });
  let current = r.path;
  const rename = async () => {
    const v = nameInp.value.trim();
    if (!v || v === stem) return true;
    try { current = (await call('renameRecording', { path: current, name: v })).path; return true; }
    catch (e) { toast(e.message, 'err'); return false; }
  };
  const body = h('div', { class: 'col gap12' },
    h('div', { class: 'result' }, icon('check', 20), h('div', { class: 'col' }, h('strong', null, 'Video saqlandi'),
      h('span', { class: 'muted small' }, `${fmtDur(r.duration)} · ${fmtSize(r.size)} · ${r.width}×${r.height}` + (r.markers ? ` · ${r.markers} ta marker` : '')))),
    S().askName ? h('div', { class: 'field' }, h('span', null, 'Fayl nomi'), nameInp) : h('div', { class: 'path' }, name),
    (r.warnings || []).map((w) => h('div', { class: 'warn small' }, icon('warn', 15), w)),
    r.dupPercent > 3 ? h('div', { class: 'slow-box' }, icon('warn', 18),
      h('div', { class: 'col gap4 grow' }, h('strong', null, `Kompyuter ulgurmadi: kadrlarning ${String(r.dupPercent).replace('.', ',')}% takrorlandi`),
        h('span', { class: 'small' }, "Video biroz \"qotib\" ko'rinishi mumkin. Keyingi safar 30 fps yoki 720p'ni tanlang yoki Tezlik sinovini o'tkazing.")),
      h('button', { class: 'btn small ghost', onClick: () => { closeModal(); settingsPage = 'tezlik'; go('settings'); } }, 'Tezlik sinovi')) : null);
  modal('Tayyor', body, [
    h('button', { class: 'btn ghost', onClick: async () => { if (await rename()) { call('showInFolder', { path: current }); closeModal(); } } }, 'Papkada ko\'rsatish'),
    h('button', { class: 'btn primary', onClick: async () => { if (await rename()) { call('openFile', { path: current }); closeModal(); } } }, icon('play', 15), 'Ochish'),
  ]);
  $('#modalClose').onclick = async () => { await rename(); closeModal(); if (route === 'rec') render(); };
  if (route === 'rec' || route === 'library') render();
}

// ======================= Yozuvlar =======================
async function pageLibrary(m) {
  const head = h('header', { class: 'page-head row between wrap' },
    h('div', { class: 'col' }, h('h1', null, 'Yozuvlar'), h('span', { class: 'muted', id: 'libInfo' }, folder())),
    h('div', { class: 'row gap8' },
      h('label', { class: 'search' }, icon('search', 16), h('input', { placeholder: 'Qidirish…', value: search, 'aria-label': 'Qidirish', onInput: (e) => { search = e.target.value; drawRows(); } })),
      h('button', { class: 'btn', onClick: () => call('openFolder', { folder: folder() }) }, icon('folder', 16), 'Papkani ochish')));
  const table = h('div', { class: 'table', id: 'libTable' }, h('div', { class: 'muted pad' }, 'Yuklanmoqda…'));
  m.append(head, table, h('p', { class: 'muted small' }, "⋯ menyusi: nomini o'zgartirish · markerlar · .srt fayl · o'chirish (Savatchaga)"));
  try { recordings = await call('listRecordings', { folder: folder() }); } catch (e) { recordings = []; toast(e.message, 'err'); }
  drawRows();
}

function drawRows() {
  const t = $('#libTable');
  if (!t || !recordings) return;
  const list = recordings.filter((r) => !search || r.name.toLowerCase().includes(search.toLowerCase()));
  const total = recordings.reduce((a, r) => a + (r.size || 0), 0);
  const info = $('#libInfo');
  if (info) info.textContent = `${folder()} · ${recordings.length} ta video · ${fmtSize(total)}`;
  t.innerHTML = '';
  t.append(h('div', { class: 'tr th' }, h('span', null, 'Nomi'), h('span', null, 'Sana'), h('span', null, 'Davomiylik'), h('span', null, 'Hajmi'), h('span', null, 'Markerlar'), h('span', null, '')));
  if (!list.length) { t.append(h('div', { class: 'muted pad' }, recordings.length ? 'Hech narsa topilmadi.' : "Hali yozuvlar yo'q. Birinchi videongizni yozing!")); return; }
  for (const r of list) {
    const modeText = ({ full: 'Butun ekran', region: 'Hudud', window: 'Oyna', follow: 'Ergashish' })[r.mode] || r.ext.replace('.', '').toUpperCase();
    t.append(h('div', { class: 'tr' },
      h('div', { class: 'row gap10 name-cell' },
        h('div', { class: 'thumb' + (r.vertical ? ' v' : '') }),
        h('div', { class: 'col grow' }, h('strong', { class: 'ellipsis', title: r.name }, r.name), h('span', { class: 'muted small' }, modeText + (r.vertical ? ' · 9:16' : r.mode ? ' · 16:9' : '')))),
      h('span', null, fmtDate(r.created), h('span', { class: 'muted small' }, ' ' + fmtTime(r.created))),
      h('span', null, fmtDur(r.duration)),
      h('span', null, fmtSize(r.size)),
      h('span', { class: r.markers ? 'marker-count' : 'muted' }, r.markers ? String(r.markers) : '—'),
      h('div', { class: 'row gap6 end' },
        h('button', { class: 'btn small', onClick: () => call('openFile', { path: r.path }) }, 'Ochish'),
        h('button', { class: 'btn small ghost', onClick: () => call('showInFolder', { path: r.path }) }, 'Papkada'),
        h('button', { class: 'icon-btn', 'aria-label': 'Yana', onClick: (e) => rowMenu(e, r) }, icon('more', 18)))));
  }
}

function rowMenu(e, r) {
  e.stopPropagation();
  document.querySelectorAll('.menu').forEach((x) => x.remove());
  const items = [
    ["Nomini o'zgartirish", () => renameRec(r)],
    r.markerFile ? ['Markerlar', () => showMarkers(r)] : null,
    r.srt ? ['.srt faylni ochish', () => call('openFile', { path: r.path.replace(/\.[^.]+$/, '.srt') })] : null,
    ["O'chirish", () => deleteRec(r), 'danger'],
  ].filter(Boolean);
  const menu = h('div', { class: 'menu' }, items.map(([t, fn, cls]) => h('button', { class: 'menu-item ' + (cls || ''), onClick: () => { menu.remove(); fn(); } }, t)));
  document.body.append(menu);
  const b = e.currentTarget.getBoundingClientRect();
  menu.style.top = Math.min(window.innerHeight - menu.offsetHeight - 8, b.bottom + 4) + 'px';
  menu.style.left = (b.right - menu.offsetWidth) + 'px';
  setTimeout(() => document.addEventListener('click', () => menu.remove(), { once: true }), 0);
}

function renameRec(r) {
  const inp = h('input', { class: 'input', value: r.name });
  const ok = async () => {
    try { await call('renameRecording', { path: r.path, name: inp.value.trim() }); closeModal(); go('library'); }
    catch (e) { toast(e.message, 'err'); }
  };
  inp.addEventListener('keydown', (e) => { if (e.key === 'Enter') ok(); });
  modal("Nomini o'zgartirish", h('div', { class: 'col gap8' }, inp, h('span', { class: 'muted small' }, ".srt va markerlar fayli ham birga nomlanadi.")),
    [h('button', { class: 'btn ghost', onClick: closeModal }, 'Bekor qilish'), h('button', { class: 'btn primary', onClick: ok }, 'Saqlash')]);
  setTimeout(() => { inp.focus(); inp.select(); }, 50);
}

async function showMarkers(r) {
  let text = '';
  try { text = await call('readText', { path: r.path.replace(/\.[^.]+$/, '_markerlar.txt') }); } catch (e) { toast(e.message, 'err'); return; }
  modal('Markerlar', h('pre', { class: 'markers' }, text), [h('button', { class: 'btn primary', onClick: closeModal }, 'Yopish')]);
}

function deleteRec(r) {
  modal("Videoni o'chirish", h('p', null, `"${r.name}" va unga tegishli .srt hamda markerlar fayli Savatchaga o'tkaziladi. Kerak bo'lsa, Savatchadan tiklashingiz mumkin.`),
    [h('button', { class: 'btn ghost', onClick: closeModal }, 'Bekor qilish'),
      h('button', { class: 'btn danger', onClick: async () => { try { await call('deleteRecording', { path: r.path }); closeModal(); go('library'); } catch (e) { toast(e.message, 'err'); } } }, "O'chirish")]);
}

// ======================= Sozlamalar =======================
const SETTINGS_PAGES = [
  ['umumiy', 'Umumiy'], ['video', 'Video'], ['ovoz', 'Ovoz'], ['hotkey', "Hotkey'lar"], ['effekt', 'Effektlar'], ['sichqoncha', 'Sichqoncha'], ['tezlik', 'Tezlik'], ['fayl', 'Fayl nomi'], ['yangi', 'Yangilanish'],
];

function pageSettings(m) {
  m.classList.add('settings-page');
  const sub = h('nav', { class: 'subnav', 'aria-label': 'Sozlamalar bo\'limlari' }, label('Sozlamalar'),
    SETTINGS_PAGES.map(([id, name]) => h('button', { class: 'subnav-item' + (settingsPage === id ? ' active' : ''), onClick: () => { settingsPage = id; render(); } }, name)));
  const body = h('div', { class: 'settings-body' });
  ({ umumiy: setUmumiy, video: setVideo, ovoz: setOvoz, hotkey: setHotkey, effekt: setEffekt, sichqoncha: setSichqoncha, tezlik: setTezlik, fayl: setFayl, yangi: setYangi })[settingsPage](body);
  m.append(sub, body);
}

const card = (...rows) => h('section', { class: 'card col' }, ...rows);
const row = (title, desc, ctl) => h('div', { class: 'set-row' }, h('div', { class: 'col grow' }, h('span', null, title), desc ? h('span', { class: 'muted small' }, desc) : null), ctl);
const pageTitle = (t, d) => h('header', { class: 'col gap4' }, h('h1', null, t), d ? h('p', { class: 'muted' }, d) : null);
const sw = (key, after) => toggle(S()[key], (v) => { set(key, v); after ? after(v) : render(); }, key);

function setUmumiy(b) {
  b.append(pageTitle('Umumiy'),
    card(
      row('Saqlash papkasi', folder(), h('button', { class: 'btn small', onClick: pickFolder }, "O'zgartirish")),
      row('Yozish vaqtida oynani yashirish', 'Dastur oynasi videoga tushmasligi uchun', sw('hideWindow')),
      row('Disk joyi ogohlantirishi', "Diskda 5 GB dan kam joy qolsa, asosiy oynada ogohlantirish chiqadi", h('span', { class: 'ok' }, 'Doim yoqilgan'))),
    h('h2', { class: 'h2' }, 'Profillar'),
    card(state.profiles.map((p) => row(p.name, p.id === state.activeProfile ? 'Hozir tanlangan' : null,
      h('div', { class: 'row gap6' },
        h('button', { class: 'btn small ghost', onClick: () => { store.applyProfile(p.id); toast(`"${p.name}" tanlandi`, 'ok'); render(); } }, 'Tanlash'),
        state.profiles.length > 1 ? h('button', { class: 'icon-btn', 'aria-label': "Profilni o'chirish", onClick: () => { store.deleteProfile(p.id); render(); } }, icon('trash', 16)) : null))),
    h('div', { class: 'set-row' }, h('span', { class: 'muted small' }, "Yangi profil qo'shish uchun Yozish sahifasidagi \"Yangi profil\" tugmasini bosing."))),
    h('div', { class: 'row gap8' }, h('button', { class: 'btn ghost small', onClick: () => call('openLog') }, 'Jurnal faylini ochish')));
}

function setVideo(b) {
  const s = S();
  const encLabel = encoderInfo ? `Avto (${encoderInfo.label} aniqlandi)` : 'Avto';
  b.append(pageTitle('Video'),
    card(
      row('Format', 'Natija MP4 (H.264 video + AAC ovoz) — hamma joyda ochiladi', h('span', { class: 'text' }, 'MP4')),
      row('Kodlovchi', "Videokarta bo'lsa, u ishlatiladi — kompyuter kamroq qiziydi", select(s.encoder, [['auto', encLabel], ['nvenc', 'NVIDIA (NVENC)'], ['amf', 'AMD (AMF)'], ['mf', 'Intel / boshqa (Media Foundation)'], ['x264', 'Protsessor (x264)']], (v) => set('encoder', v))),
      row('Sifat', 'Yuqori — dars uchun tavsiya etiladi', select(s.quality, [['high', 'Yuqori (dars uchun)'], ['medium', "O'rta"], ['small', 'Kichik fayl']], (v) => set('quality', v))),
      row('Kursorni ko\'rsatish', null, sw('showCursor')),
      row('Ergashish silliqligi', "Sichqonchaga ergashish rejimida kadr qanchalik tez surilishi", select(s.followSmooth, [['low', 'Sekin (eng silliq)'], ['mid', "O'rta"], ['high', 'Tez']], (v) => set('followSmooth', v))),
      row('Shaffof oynalarni ham olish', "Menyu yoki maslahat oynalari videoda ko'rinmasa yoqing. Ba'zi kompyuterlarda kursor miltillashi mumkin", sw('captureLayered')),
      row('Xavfsiz yozish', "Tok o'chsa yoki dastur yopilib qolsa ham video .ka-temp papkasida saqlanib qoladi", h('span', { class: 'ok' }, 'Doim yoqilgan'))));
}

function setOvoz(b) {
  const s = S();
  const devs = (list) => [['', 'Standart qurilma']].concat((list || []).map((d) => [d.id, d.name]));
  const vol = (key) => h('div', { class: 'row gap8' }, h('input', { type: 'range', min: '0', max: '200', step: '5', value: String(s[key]), 'aria-label': key, onInput: (e) => { set(key, +e.target.value); e.target.nextSibling.textContent = e.target.value + '%'; } }), h('span', { class: 'vol' }, s[key] + '%'));
  b.append(pageTitle('Ovoz', 'Mikrofon va kompyuter ovozi bitta trekka aralashtiriladi.'),
    card(
      row('Mikrofon qurilmasi', null, select(s.micDevice, devs(devices.mics), (v) => set('micDevice', v))),
      row('Mikrofon balandligi', null, vol('micVolume')),
      row('Shovqinni kamaytirish', 'Fon shovqini, kompyuter guvillashi kabi tovushlarni pasaytiradi', select(s.noise, [[0, "O'chiq"], [1, 'Past'], [2, "O'rta"], [3, 'Kuchli']], (v) => set('noise', +v)))),
    card(
      row('Kompyuter ovozi qurilmasi', 'Dinamik yoki quloqchin — shu qurilmadagi ovoz yoziladi', select(s.sysDevice, devs(devices.outputs), (v) => set('sysDevice', v))),
      row('Kompyuter ovozi balandligi', null, vol('sysVolume'))),
    h('button', { class: 'btn small ghost', onClick: async () => { devices = await call('audioDevices'); render(); toast("Qurilmalar ro'yxati yangilandi", 'ok'); } }, "Qurilmalar ro'yxatini yangilash"));
}

const HOTKEY_ROWS = [['startStop', "Yozishni boshlash / to'xtatish"], ['pause', 'Pauza / davom etish'], ['marker', "Marker qo'yish"], ['cursor', "Kursor ajratishni yoqish/o'chirish"]];

function setHotkey(b) {
  const s = S();
  b.append(pageTitle("Hotkey'lar", "Bu tugmalar dastur yashirin bo'lsa ham ishlaydi va videoda ko'rsatilmaydi."),
    card(HOTKEY_ROWS.map(([k, name]) => row(name, null,
      h('button', { class: 'keycap' + (capturing === k ? ' capturing' : ''), onClick: () => { capturing = k; render(); } }, capturing === k ? 'Tugmalarni bosing… (Esc — bekor)' : s.hotkeys[k])))),
    h('p', { class: 'muted small' }, "Oddiy F8/F9/F10 tavsiya etilmaydi: Excel'da ular band (masalan, F9 — qayta hisoblash)."),
    h('button', { class: 'btn small ghost', onClick: () => { set('hotkeys', { ...DEFAULT_HOTKEYS }); applyHotkeys(true); render(); } }, 'Standart holatga qaytarish'));
}

const CODE_NAMES = { Space: 'Space', Enter: 'Enter', Tab: 'Tab', Home: 'Home', End: 'End', PageUp: 'PgUp', PageDown: 'PgDn', Insert: 'Insert', Delete: 'Delete', Pause: 'Pause' };
document.addEventListener('keydown', (e) => {
  if (capturing) {
    e.preventDefault();
    if (e.key === 'Escape') { capturing = null; render(); return; }
    let key = null;
    if (/^Key[A-Z]$/.test(e.code)) key = e.code.slice(3);
    else if (/^Digit[0-9]$/.test(e.code)) key = e.code.slice(5);
    else if (/^F([1-9]|1[0-9]|2[0-4])$/.test(e.code)) key = e.code;
    else if (CODE_NAMES[e.code]) key = CODE_NAMES[e.code];
    if (!key) return; // faqat modifikator bosildi
    const mods = [e.ctrlKey && 'Ctrl', e.altKey && 'Alt', e.shiftKey && 'Shift', e.metaKey && 'Win'].filter(Boolean);
    if (!mods.length && !/^F\d+$/.test(key)) { toast("Ctrl, Alt yoki Shift bilan birga bosing", 'err'); return; }
    const combo = [...mods, key].join('+');
    const k = capturing;
    capturing = null;
    set('hotkeys', { ...S().hotkeys, [k]: combo });
    applyHotkeys(true);
    render();
    return;
  }
  if (e.key === 'Escape' && modalOpen()) closeModal();
});

function setEffekt(b) {
  const s = S();
  b.append(pageTitle('Effektlar'),
    h('h2', { class: 'h2' }, 'Hotkey overlay'),
    card(
      row("Hotkey'larni ko'rsatish", null, sw('showKeys')),
      row("Ko'rsatiladigan tugmalar", s.keysAll ? "Diqqat: oddiy matn va parollar ham videoga tushadi" : 'Ctrl/Alt/Win + tugma, F1–F24, Esc, Tab, Delete',
        select(s.keysAll ? 'all' : 'combo', [['combo', 'Faqat kombinatsiyalar'], ['all', 'Barcha tugmalar']], (v) => { set('keysAll', v === 'all'); render(); })),
      row('Joylashuv', null, select(s.keyPos, [['bottom-center', 'Pastda, markazda'], ['bottom-left', 'Pastda, chapda'], ['bottom-right', "Pastda, o'ngda"], ['top-center', 'Tepada, markazda']], (v) => set('keyPos', v))),
      row("O'lcham", null, select(s.keySize, [['s', 'Kichik'], ['m', "O'rta"], ['l', 'Katta']], (v) => set('keySize', v))),
      row("Ko'rinish vaqti", null, select(s.keyMs, [[1000, '1 soniya'], [1500, '1,5 soniya'], [2000, '2 soniya'], [3000, '3 soniya']], (v) => set('keyMs', +v))),
      row(".srt faylga ham saqlash", "Montajda hotkey'larni subtitr sifatida qo'yish uchun", sw('saveSrt'))),
    h('h2', { class: 'h2' }, 'Yozish jarayoni'),
    card(
      row('3-2-1 sanoq', null, sw('countdown')),
      row('Marker', `${s.hotkeys.marker} bosilganda vaqt belgisi saqlanadi (_markerlar.txt)`, sw('markers')),
      row('Fokus rejimi', null, sw('focusMode')),
      s.focusMode ? row('— Ish stoli ikonkalarini yashirish', null, sw('focusIcons')) : null,
      s.focusMode ? row("— Windows bildirishnomalarini o'chirish", "Yozish tugagach avvalgi holatiga qaytadi", sw('focusNotifications')) : null));
}

function setFayl(b) {
  const s = S();
  const inp = h('input', { class: 'input mono big', value: s.template, 'aria-label': 'Shablon', onInput: (e) => { set('template', e.target.value); upd(); } });
  const out = h('span', { class: 'mono result-name' });
  const upd = () => { out.textContent = resolveName(S(), sizeStr()) + '.mp4'; };
  upd();
  b.append(pageTitle('Fayl nomi', 'Har bir yangi yozuv qanday nomlanishini belgilang.'),
    h('div', { class: 'field' }, h('span', null, 'Shablon'), inp),
    h('div', { class: 'row gap6 wrap' }, h('span', { class: 'muted small' }, "Qo'shish:"),
      TOKENS.map(([code, name]) => h('button', { class: 'token', onClick: () => { const v = (S().template || '') + (S().template ? '_' : '') + code; set('template', v); inp.value = v; upd(); inp.focus(); } }, h('span', { class: 'mono' }, code), ' ', h('span', { class: 'muted' }, name)))),
    h('div', { class: 'result-box' }, h('span', { class: 'small' }, 'Natija'), out),
    h('div', { class: 'grid2' },
      h('div', { class: 'field' }, h('span', null, '{loyiha} qiymati'), h('input', { class: 'input', value: s.project, onInput: (e) => { set('project', e.target.value); upd(); } })),
      h('div', { class: 'field' }, h('span', null, '{nn} keyingi raqam'), h('div', { class: 'row gap6' },
        h('input', { class: 'input', type: 'number', min: '1', max: '999', value: String(s.counter), style: { width: '90px' }, onInput: (e) => { set('counter', Math.max(1, +e.target.value || 1)); upd(); } }),
        h('button', { class: 'btn small ghost', onClick: () => { set('counter', 1); render(); } }, '01 dan boshlash')))),
    card(
      row("Yozish tugagach nomni so'rash", "Saqlangandan so'ng nomni o'zgartirish oynasi chiqadi", sw('askName')),
      row("Bunday nom bor bo'lsa", null, h('span', { class: 'text' }, "Oxiriga (2) qo'shiladi"))));
}

function setYangi(b) {
  const s = S();
  b.append(pageTitle('Yangilanish'),
    card(
      row('Joriy versiya', null, h('span', { class: 'text' }, appInfo.version)),
      row('Oxirgi tekshiruv', null, h('span', { class: 'text' }, s.lastUpdateCheck ? fmtDate(s.lastUpdateCheck) + ' ' + fmtTime(s.lastUpdateCheck) : '—')),
      row('Dastur ochilganda avtomatik tekshirish', null, sw('autoUpdate')),
      updateInfo?.hasUpdate ? row('Yangi versiya: v' + updateInfo.latest, null, h('button', { class: 'btn primary small', onClick: installUpdate }, 'Yangilash')) : null),
    h('div', { class: 'row gap8' },
      h('button', { class: 'btn', onClick: () => checkUpdate(true) }, 'Yangilanishni tekshirish'),
      h('button', { class: 'btn ghost', onClick: () => open(REPO_URL + '/releases') }, icon('external', 15), 'Barcha versiyalar')),
    h('p', { class: 'muted small' }, "Yangilanganda sozlamalar, profillar va yozuvlar ro'yxati saqlanib qoladi."));
}

// ======================= Sichqoncha effektlari =======================
const STYLE_NAMES = { glow: "Yumshoq yorug'lik", ring: 'Halqa', spot: 'Spotlight', dot: 'Nuqta' };
const HL_COLORS = [['#F5B400', 'Sariq'], ['#3FB27F', 'Yashil'], ['#3B82F6', "Ko'k"], ['#EC4899', 'Pushti'], ['#FFFFFF', 'Oq']];
const LEFT_COLORS = [['#E5484D', 'Qizil'], ['#F5B400', 'Sariq'], ['#3FB27F', 'Yashil'], ['#A855F7', 'Binafsha'], ['#FFFFFF', 'Oq']];
const RIGHT_COLORS = [['#3B82F6', "Ko'k"], ['#06B6D4', 'Moviy'], ['#3FB27F', 'Yashil'], ['#F97316', "To'q sariq"], ['#FFFFFF', 'Oq']];
const MOUSE_DEFAULTS = { mouseStyle: 'glow', hlColor: '#F5B400', hlSize: 64, hlOpacity: 45, clickEffect: true, leftColor: '#E5484D', rightColor: '#3B82F6', holdEffect: true, cursorScale: 125 };

function swatches(key, list) {
  const wrap = h('div', { class: 'row gap8' });
  const draw = () => {
    wrap.innerHTML = '';
    list.forEach(([hex, name]) => wrap.append(h('button', { class: 'swatch' + (S()[key] === hex ? ' active' : ''), style: { background: hex }, 'aria-label': name, title: name, onClick: () => { set(key, hex); draw(); } })));
    const custom = h('input', { type: 'color', class: 'swatch-custom', value: S()[key], title: 'Boshqa rang', 'aria-label': 'Boshqa rang', onInput: (e) => set(key, e.target.value.toUpperCase()) });
    wrap.append(custom);
  };
  draw();
  return wrap;
}

function rangeRow(title, key, min, max, step, unit) {
  const val = h('span', { class: 'vol' }, S()[key] + unit);
  return row(title, null, h('div', { class: 'row gap8' },
    h('input', { type: 'range', min: String(min), max: String(max), step: String(step), value: String(S()[key]), 'aria-label': title, onInput: (e) => { set(key, +e.target.value); val.textContent = e.target.value + unit; } }), val));
}

function setSichqoncha(b) {
  const s = S();
  const styleBtns = h('div', { class: 'grid4' }, Object.entries(STYLE_NAMES).map(([id, name]) =>
    h('button', { class: 'style-card' + (s.mouseStyle === id ? ' active' : ''), onClick: () => { set('mouseStyle', id); set('cursorOn', true); render(); } },
      h('span', { class: 'style-ico ' + id }), h('span', null, name))));
  const canvas = h('canvas', { class: 'fx-canvas', width: '680', height: '600', 'aria-label': 'Jonli namuna' });
  b.append(pageTitle('Sichqoncha effektlari', "Effektlar faqat videoda ko'rinadi, ekraningizda emas."),
    h('div', { class: 'fx-layout' },
      h('div', { class: 'col gap12 grow' },
        card(row('Kursorni ajratish', null, sw('cursorOn'))),
        label('Uslub'), styleBtns,
        card(
          row('Rang', null, swatches('hlColor', HL_COLORS)),
          rangeRow("O'lcham", 'hlSize', 30, 120, 2, ' px'),
          rangeRow('Shaffoflik', 'hlOpacity', 15, 90, 5, '%')),
        card(
          row('Bosish effekti', "Bosilgan joydan to'lqin tarqaladi", sw('clickEffect')),
          row('Chap tugma rangi', null, swatches('leftColor', LEFT_COLORS)),
          row("O'ng tugma rangi", null, swatches('rightColor', RIGHT_COLORS)),
          row('Ushlab turish belgisi', "Tugma bosib turilganda (sudrash) halqa to'lib turadi", sw('holdEffect'))),
        card(row("Kursor o'lchami", 'Kichik videolarda (720p, Shorts) kursor yaxshi ko\'rinishi uchun', seg(s.cursorScale, [[100, '100%'], [125, '125%'], [150, '150%'], [200, '200%']], (v) => { set('cursorScale', v); render(); })))),
      h('aside', { class: 'fx-side col gap10' },
        label('Jonli namuna'), canvas,
        h('div', { class: 'row gap12 wrap muted small' },
          h('span', { class: 'row gap6' }, h('span', { class: 'leg', style: { borderColor: s.leftColor } }), 'chap bosish'),
          h('span', { class: 'row gap6' }, h('span', { class: 'leg', style: { borderColor: s.rightColor } }), "o'ng bosish"),
          h('span', { class: 'row gap6' }, h('span', { class: 'leg fill', style: { borderColor: s.leftColor, background: s.leftColor + '66' } }), 'sudrash')),
        h('p', { class: 'muted small' }, "Standart: sariq yorug'lik, chap bosish qizil, o'ng bosish ko'k."),
        h('button', { class: 'btn small ghost', onClick: () => { Object.entries(MOUSE_DEFAULTS).forEach(([k, v]) => set(k, v)); set('cursorOn', true); render(); } }, 'Standart holatga qaytarish'))));
  startFxPreview(canvas);
}

function rgba(hex, a) {
  const n = parseInt(hex.slice(1), 16);
  return `rgba(${(n >> 16) & 255},${(n >> 8) & 255},${n & 255},${a})`;
}

/** Jonli namuna: Excel'ga o'xshash fon, kursor harakatlanadi, bosadi va sudraydi. */
function startFxPreview(canvas) {
  const ctx = canvas.getContext('2d');
  const W = 340, H = 300;
  ctx.scale(2, 2);
  const t0 = performance.now();
  const pts = [[90, 90], [230, 112], [118, 200], [250, 230]];
  const clicks = [{ at: 0, x: 90, y: 90, right: false }, { at: 0.25, x: 230, y: 112, right: true }, { at: 0.75, x: 250, y: 230, right: false }];
  const T = 6;
  const frame = () => {
    if (!canvas.isConnected) return;
    const s = S();
    const p = (((performance.now() - t0) / 1000) % T) / T;
    const seg = Math.floor(p * 4), f = (p * 4) % 1;
    const a = pts[seg], bb = pts[(seg + 1) % 4];
    const e = f < 0.5 ? 2 * f * f : 1 - Math.pow(-2 * f + 2, 2) / 2;
    const drag = seg === 2;
    const k = drag ? f : e;
    const x = a[0] + (bb[0] - a[0]) * k, y = a[1] + (bb[1] - a[1]) * k;

    // fon
    ctx.fillStyle = '#fff'; ctx.fillRect(0, 0, W, H);
    ctx.strokeStyle = '#d5d9df'; ctx.lineWidth = 1;
    for (let gx = 0; gx <= W; gx += 68) { ctx.beginPath(); ctx.moveTo(gx + 0.5, 24); ctx.lineTo(gx + 0.5, H); ctx.stroke(); }
    for (let gy = 24; gy <= H; gy += 22) { ctx.beginPath(); ctx.moveTo(0, gy + 0.5); ctx.lineTo(W, gy + 0.5); ctx.stroke(); }
    ctx.fillStyle = '#1f6e43'; ctx.fillRect(0, 0, W, 24);
    ctx.fillStyle = '#fff'; ctx.font = '600 10.5px Inter, Segoe UI, sans-serif'; ctx.fillText('Hisobot.xlsx — Excel', 10, 16);
    // belgilangan kataklar
    const selW = drag ? Math.max(0, x - 118) : seg === 3 ? 132 : 0, selH = drag ? Math.max(0, y - 200) : seg === 3 ? 30 : 0;
    if (selW > 2) { ctx.fillStyle = 'rgba(31,110,67,.15)'; ctx.fillRect(118, 200, selW, selH); ctx.strokeStyle = '#1f6e43'; ctx.lineWidth = 1.5; ctx.strokeRect(118, 200, selW, selH); }

    const on = s.cursorOn;
    const R = s.hlSize / 2, op = s.hlOpacity / 100;
    if (on && s.mouseStyle === 'spot') {
      const g = ctx.createRadialGradient(x, y, R * 1.6, x, y, R * 1.6 + 14);
      g.addColorStop(0, 'rgba(0,0,0,0)'); g.addColorStop(1, `rgba(0,0,0,${0.25 + op * 0.6})`);
      ctx.fillStyle = g; ctx.fillRect(0, 0, W, H);
    }
    if (on && s.mouseStyle === 'glow') {
      const g = ctx.createRadialGradient(x, y, 0, x, y, R);
      g.addColorStop(0, rgba(s.hlColor, op)); g.addColorStop(0.35, rgba(s.hlColor, op * 0.8)); g.addColorStop(0.65, rgba(s.hlColor, op * 0.35)); g.addColorStop(1, rgba(s.hlColor, 0));
      ctx.fillStyle = g; ctx.beginPath(); ctx.arc(x, y, R, 0, Math.PI * 2); ctx.fill();
    }
    if (on && s.mouseStyle === 'ring') {
      const rr = R * 0.7;
      ctx.fillStyle = rgba(s.hlColor, op * 0.45); ctx.beginPath(); ctx.arc(x, y, rr, 0, Math.PI * 2); ctx.fill();
      ctx.strokeStyle = rgba(s.hlColor, Math.min(1, op + 0.35)); ctx.lineWidth = 3; ctx.stroke();
    }
    // bosish to'lqinlari
    if (s.clickEffect) {
      for (const c of clicks) {
        let age = p - c.at; if (age < 0) age += 1;
        const ms = age * T * 1000;
        if (ms >= 600) continue;
        const kk0 = ms / 600, col = c.right ? s.rightColor : s.leftColor;
        for (const d of [0, 0.25]) {
          const kk = Math.max(0, Math.min(1, (kk0 - d) / (1 - d)));
          if (kk <= 0) continue;
          const r = 8 + 30 * kk;
          ctx.beginPath(); ctx.arc(c.x, c.y, r, 0, Math.PI * 2);
          if (d === 0) { ctx.fillStyle = rgba(col, 0.18 * (1 - kk)); ctx.fill(); }
          ctx.strokeStyle = rgba(col, 0.9 * (1 - kk)); ctx.lineWidth = 3; ctx.stroke();
        }
      }
    }
    if (s.holdEffect && drag) {
      ctx.beginPath(); ctx.arc(x, y, 15, 0, Math.PI * 2);
      ctx.fillStyle = rgba(s.leftColor, 0.35); ctx.fill(); ctx.strokeStyle = rgba(s.leftColor, 0.95); ctx.lineWidth = 3; ctx.stroke();
    }
    // kursor
    if (on && s.mouseStyle === 'dot') {
      const r = 9 * s.cursorScale / 100;
      ctx.beginPath(); ctx.arc(x, y, r, 0, Math.PI * 2); ctx.fillStyle = s.hlColor; ctx.fill(); ctx.strokeStyle = '#fff'; ctx.lineWidth = 2; ctx.stroke();
    } else {
      const c = 18 * s.cursorScale / 100 / 24;
      ctx.save(); ctx.translate(x - 4 * c, y - 2 * c); ctx.scale(c, c);
      ctx.beginPath(); ctx.moveTo(4, 2); ctx.lineTo(19, 11.5); ctx.lineTo(12.5, 12.9); ctx.lineTo(9.3, 20); ctx.closePath();
      ctx.fillStyle = '#fff'; ctx.fill(); ctx.strokeStyle = '#000'; ctx.lineWidth = 1.4; ctx.lineJoin = 'round'; ctx.stroke();
      ctx.restore();
    }
    requestAnimationFrame(frame);
  };
  requestAnimationFrame(frame);
}

// ======================= Tezlik =======================
let speedState = { running: false, pct: 0, text: '' };
on('speedProgress', (d) => {
  speedState.pct = d.pct; speedState.text = d.text;
  const bar = $('#speedBar'); if (bar) bar.style.width = d.pct + '%';
  const t = $('#speedText'); if (t) t.textContent = d.text;
});

async function runSpeedTest() {
  if (speedState.running || recState !== 'idle') return;
  speedState = { running: true, pct: 0, text: 'Tayyorlanmoqda…' };
  render();
  try {
    const r = await call('speedTest', { options: recordOptions() });
    set('lastSpeedTest', { ...r, at: new Date().toISOString() });
  } catch (e) { toast(e.message, 'err'); }
  speedState.running = false;
  render();
}

function setTezlik(b) {
  const s = S();
  const r = s.lastSpeedTest;
  const VERD = { ok: ['Mos', 'v-ok'], edge: ['Chegarada', 'v-edge'], bad: ['Ulgurmaydi', 'v-bad'] };
  const test = h('section', { class: 'card col gap12 pad16' },
    h('div', { class: 'row gap12' },
      h('div', { class: 'col grow' }, h('strong', { class: 'big' }, 'Tezlik sinovi'), h('span', { class: 'muted small' }, 'Ekran bir necha soniya sinov uchun yoziladi (saqlanmaydi). Taxminan 15 soniya.')),
      h('button', { class: 'btn primary', onClick: runSpeedTest, disabled: speedState.running ? true : null }, speedState.running ? 'Sinov ketmoqda…' : 'Sinovni boshlash')),
    speedState.running ? h('div', { class: 'col gap6' },
      h('div', { class: 'bar' }, h('div', { class: 'bar-fill', id: 'speedBar', style: { width: speedState.pct + '%' } })),
      h('span', { class: 'muted small', id: 'speedText' }, speedState.text)) : null,
    !speedState.running && r ? [
      h('div', { class: 'grid3' },
        h('div', { class: 'stat' }, h('span', { class: 'muted small' }, 'Ekranni olish usuli'), h('strong', null, r.method === 'DXGI' ? 'Videokarta (DXGI)' : 'Eski usul (GDI)')),
        h('div', { class: 'stat' }, h('span', { class: 'muted small' }, 'Kodlovchi'), h('strong', null, r.encoder)),
        h('div', { class: 'stat' }, h('span', { class: 'muted small' }, 'Bitta kadrni olish'), h('strong', null, String(r.captureMs).replace('.', ',') + ' ms'))),
      h('div', { class: 'speed-table' },
        h('div', { class: 'st-row th' }, h('span', null, 'Sozlama'), h('span', null, 'Kerak'), h('span', null, 'Erishildi'), h('span', null, 'Natija')),
        r.rows.map((x) => h('div', { class: 'st-row' }, h('span', null, x.name), h('span', { class: 'text' }, x.fps + ' fps'), h('span', { class: 'text' }, x.got + ' fps'), h('span', { class: VERD[x.verdict][1] }, VERD[x.verdict][0])))),
      h('div', { class: 'result-box row gap12' },
        h('div', { class: 'col grow' }, h('span', { class: 'small' }, 'Tavsiya · ' + fmtDate(r.at)),
          h('strong', { class: 'rec-name' }, r.recommend.ok ? `${r.recommend.name} — kompyuteringiz bemalol tortadi` : `${r.recommend.name} — eng yengil variant`)),
        h('button', { class: 'btn small', onClick: () => { set('fps', r.recommend.fps); set('outHeight', r.recommend.native ? 0 : r.recommend.height); toast('Tavsiya qilingan sozlama qo\'llandi', 'ok'); } }, "Tavsiyani qo'llash")),
    ] : null);
  b.append(pageTitle('Tezlik', 'Kompyuteringizga qaysi sozlama mos kelishini aniqlang.'), test,
    card(
      row('Ekranni olish usuli', "Avto — videokarta (DXGI). Muammo bo'lsa, eski usulni (GDI) tanlang", select(s.captureMethod, [['auto', 'Avto (tavsiya)'], ['dxgi', 'Videokarta (DXGI)'], ['gdi', 'Eski usul (GDI)']], (v) => set('captureMethod', v))),
      row("O'lchamni kichraytirish sifati", 'Tez — kuchsiz kompyuterlar uchun, farqi deyarli sezilmaydi', select(s.scaleQuality, [['fast', 'Tez (tavsiya)'], ['best', 'Eng yuqori']], (v) => set('scaleQuality', v))),
      row("Ekran o'zgarmasa, kadrni qayta olmaslik", 'Dars videolarida kompyuter yukini ancha kamaytiradi', h('span', { class: 'ok' }, 'Doim yoqilgan'))));
}

// ======================= Haqida =======================
const ABOUT_TABS = [['app', 'Dastur haqida'], ['author', 'Muallif'], ['projects', 'Boshqa loyihalar']];

function pageAbout(m) {
  m.append(h('div', { class: 'tabs' }, ABOUT_TABS.map(([id, name]) => h('button', { class: 'tab' + (aboutTab === id ? ' active' : ''), onClick: () => { aboutTab = id; render(); } }, name))));
  ({ app: aboutApp, author: aboutAuthor, projects: aboutProjects })[aboutTab](m);
}

const why = (title, text) => h('div', { class: 'card col gap8' }, h('strong', { class: 'big' }, title), h('p', { class: 'muted' }, text));

function aboutApp(m) {
  m.append(
    h('section', { class: 'card hero' },
      h('img', { src: 'logo.png', alt: '', class: 'hero-logo' }),
      h('div', { class: 'col gap10 grow' },
        h('span', { class: 'eyebrow' }, 'Bepul · Ochiq kodli · Windows'),
        h('h1', null, 'KA Screen Recorder'),
        h('p', { class: 'lead' }, "Dars va qo'llanma videolari yozadiganlar uchun sodda ekran yozish dasturi. Bosilgan tugmalar kombinatsiyasi va sichqoncha harakatlari videoga avtomatik qo'shiladi, shuning uchun ularni montajda qo'lda qo'yish shart emas."),
        h('div', { class: 'row gap10 wrap' },
          h('button', { class: 'btn ghost', onClick: () => open(REPO_URL) }, icon('external', 16), 'GitHub sahifasi'),
          h('button', { class: 'btn ghost', onClick: () => open(REPO_URL + '/issues') }, 'Taklif yoki xato haqida yozish')))),
    h('h2', { class: 'h2 sec' }, 'Nega aynan KA Screen Recorder?'),
    h('div', { class: 'grid2' },
      why("Hotkey'lar o'zi chiqadi", "Ctrl + Shift + L kabi kombinatsiyalar video pastida chiroyli ko'rinishda chiqadi va alohida .srt faylga ham yoziladi. Oddiy matn (parollar ham) ko'rsatilmaydi."),
      why('Sichqonchaga ergashish', "Bandicam'dagi kabi kadr kursor bilan birga yuradi. Vertikal 9:16 rejimda Shorts, Reels va TikTok uchun tayyor video olasiz."),
      why('Montajni tezlashtiradi', "Marker tugmasi bilan xato yoki muhim joylarni belgilaysiz, bosish effekti va kursor halqasi esa tomoshabinga qayerni bosganingizni ko'rsatadi."),
      why('Bepul va internetsiz', "Dastur to'liq bepul, reklamasiz va ochiq kodli (GPL-3.0). Videolaringiz faqat sizning kompyuteringizda saqlanadi.")),
    h('section', { class: 'card kv' },
      kv('Versiya', 'v' + appInfo.version), kv('Narxi', 'Bepul'), kv('Litsenziya', 'GPL-3.0'), kv('Asos', 'FFmpeg, NAudio, WebView2'), kv('Loyiha', 'Kompyuter Akademiyasi'), kv('Muallif', 'Valijon Maxmudov')));
}
const kv = (k, v) => h('div', { class: 'kv-row' }, h('span', { class: 'muted' }, k), h('b', null, v));

function aboutAuthor(m) {
  const photo = h('div', { class: 'avatar' }, 'VM');
  photo.appendChild(h('img', { src: AUTHOR.photo, alt: '', class: 'avatar-img', onError: (e) => e.target.remove() }));
  m.append(
    h('section', { class: 'card hero' }, photo,
      h('div', { class: 'col gap10 grow' },
        h('span', { class: 'eyebrow' }, 'Dastur muallifi'),
        h('h1', null, AUTHOR.name),
        h('p', { class: 'lead' }, AUTHOR.role),
        h('p', { class: 'muted' }, AUTHOR.goal),
        h('div', { class: 'row gap8 wrap' }, AUTHOR.links.map((l) => h('button', { class: 'btn small ghost', onClick: () => open(l.url) }, l.label, ' ↗'))))),
    h('h2', { class: 'h2 sec' }, 'Men haqimda'),
    h('section', { class: 'card col gap12 bio' }, AUTHOR.bio.map((p) => h('p', null, p))),
    h('h2', { class: 'h2 sec' }, "Nimalarni o'rgataman"),
    h('div', { class: 'chips' }, AUTHOR.skills.map((t) => h('span', { class: 'chip' }, t))));
}

function aboutProjects(m) {
  const col = (title, sub, list) => h('section', { class: 'col gap10' },
    h('div', { class: 'col' }, h('h2', { class: 'h2' }, title), h('span', { class: 'muted small' }, sub)),
    (list || []).map((p) => h('div', { class: 'card proj-card' },
      h('div', { class: 'row gap12 top' },
        h('span', { class: 'proj-logo', style: { background: p.color || '#3E5BD8' } }, p.abbr || p.title.slice(0, 2)),
        h('div', { class: 'col grow' }, h('strong', null, p.title), h('span', { class: 'muted small' }, p.desc))),
      h('div', { class: 'row gap8 wrap' }, (p.links || []).map((l) => h('button', { class: 'btn small ghost', onClick: () => open(l.url) }, l.label, ' ↗'))))));
  m.append(
    h('p', { class: 'muted' }, "Muallifning ta'limiy kanallari, botlari, saytlari va dasturlari. Ro'yxat internet bo'lganda avtomatik yangilanadi."),
    h('div', { class: 'grid3 top' },
      col('Kanal va botlar', 'Telegram va YouTube', projects.channels),
      col('Saytlar', 'Kurslar va xizmatlar', projects.sites),
      col('Dasturlar', 'Bepul, GitHub orqali yuklab olinadi', projects.apps)));
}

window.addEventListener('focus', async () => {
  // Qurilma ulangan/uzilgan bo'lishi mumkin
  if (route === 'rec' && recState === 'idle') {
    try { devices = await call('audioDevices'); } catch { /* */ }
  }
});

init();
