// Sozlamalar, profillar va fayl nomi hisoblagichi.
// %LocalAppData%\KAScreenRecorder\data.json da saqlanadi (yangilanishda o'chmaydi).
import { call } from './bridge.js';

export const DEFAULT_HOTKEYS = { startStop: 'Ctrl+Shift+F9', pause: 'Ctrl+Shift+F10', marker: 'Ctrl+Shift+F8', cursor: 'Ctrl+Shift+H' };

const DEFAULTS = {
  settings: {
    // yozish
    mode: 'full', vertical: false, monitor: 0, outHeight: 1080, followHeight: 720, fps: 30, quality: 'high', encoder: 'auto',
    // ovoz
    micEnabled: true, micDevice: '', micVolume: 100, noise: 2, sysEnabled: true, sysDevice: '', sysVolume: 80,
    // effektlar
    showKeys: true, keysAll: false, keyPos: 'bottom-center', keySize: 'm', keyMs: 1500, saveSrt: true,
    clickEffect: true, cursorOn: true, showCursor: true, followSmooth: 'mid', captureLayered: false,
    // sichqoncha (v1.1)
    mouseStyle: 'glow', hlColor: '#F5B400', hlSize: 64, hlOpacity: 45, leftColor: '#E5484D', rightColor: '#3B82F6', holdEffect: true, cursorScale: 125,
    // tezlik (v1.1)
    captureMethod: 'auto', scaleQuality: 'fast', lastSpeedTest: null,
    countdown: true, focusMode: true, focusIcons: true, focusNotifications: true, markers: true,
    // umumiy
    folder: '', hideWindow: true, autoUpdate: true, lastUpdateCheck: null,
    // fayl nomi
    template: '{loyiha}_{nn}_{sana}', project: 'Dars', counter: 1, askName: false,
    hotkeys: { ...DEFAULT_HOTKEYS },
  },
  profiles: [
    { id: 'excel', name: 'Excel darsi', s: { mode: 'full', vertical: false, outHeight: 1080, fps: 30, showKeys: true, clickEffect: true, cursorOn: true, mouseStyle: 'glow', countdown: true, focusMode: true, markers: true, project: 'Excel-darsi' } },
    { id: 'shorts', name: 'YouTube Shorts', s: { mode: 'follow', vertical: true, followHeight: 720, fps: 30, showKeys: true, clickEffect: true, cursorOn: true, mouseStyle: 'glow', countdown: true, focusMode: true, markers: false, project: 'Shorts' } },
    { id: 'plain', name: 'Oddiy yozuv', s: { mode: 'full', vertical: false, outHeight: 1080, fps: 30, showKeys: false, clickEffect: false, cursorOn: false, countdown: false, focusMode: false, markers: true, project: 'Yozuv' } },
  ],
  activeProfile: 'excel',
};

/** Profilga kiradigan sozlamalar */
export const PROFILE_KEYS = ['mode', 'vertical', 'outHeight', 'followHeight', 'fps', 'quality', 'micEnabled', 'sysEnabled', 'showKeys', 'clickEffect', 'cursorOn', 'mouseStyle', 'countdown', 'focusMode', 'markers', 'project', 'template'];

export const state = structuredClone(DEFAULTS);

function merge(target, src) {
  for (const k in src) {
    if (src[k] && typeof src[k] === 'object' && !Array.isArray(src[k]) && target[k] && typeof target[k] === 'object' && !Array.isArray(target[k])) merge(target[k], src[k]);
    else target[k] = src[k];
  }
}

/** Ma'lumotlarni yuklaydi. Birinchi ishga tushishda false qaytaradi. */
export async function load() {
  try {
    const raw = await call('loadData');
    if (raw) { merge(state, migrate(JSON.parse(raw))); return true; }
  } catch (e) { console.warn('loadData', e); }
  return false;
}

/** Eski versiyalardagi sozlamalarni yangisiga moslash (ma'lumot yo'qolmaydi). */
function migrate(d) {
  const styleOf = (m) => (m === 'spotlight' ? 'spot' : m === 'none' ? 'glow' : 'ring');
  const fix = (o) => {
    if (!o) return;
    if ('cursorMode' in o) {
      if (!('mouseStyle' in o)) o.mouseStyle = styleOf(o.cursorMode);
      delete o.cursorMode;
    }
    if (o.encoder === 'qsv') o.encoder = 'mf';
  };
  fix(d.settings);
  (d.profiles || []).forEach((p) => fix(p.s));
  return d;
}

let timer = null;
export function save(now = false) {
  clearTimeout(timer);
  const run = () => call('saveData', { json: JSON.stringify({ ...state, savedAt: new Date().toISOString(), v: 1 }) }).catch((e) => console.warn('saveData', e));
  if (now) return run();
  timer = setTimeout(run, 300);
}

export const S = () => state.settings;

export function set(key, value) {
  state.settings[key] = value;
  save();
}

export function applyProfile(id) {
  const p = state.profiles.find((x) => x.id === id);
  if (!p) return;
  Object.assign(state.settings, structuredClone(p.s));
  state.activeProfile = id;
  save();
}

export function profileSnapshot() {
  const s = {};
  for (const k of PROFILE_KEYS) s[k] = structuredClone(state.settings[k]);
  return s;
}

export function updateProfile(id) {
  const p = state.profiles.find((x) => x.id === id);
  if (p) { p.s = profileSnapshot(); save(); }
}

export function addProfile(name) {
  const id = 'p' + Date.now().toString(36);
  state.profiles.push({ id, name, s: profileSnapshot() });
  state.activeProfile = id;
  save();
  return id;
}

export function deleteProfile(id) {
  state.profiles = state.profiles.filter((x) => x.id !== id);
  if (state.activeProfile === id) state.activeProfile = state.profiles[0]?.id || '';
  save();
}

/** Joriy sozlamalar profildan farq qiladimi */
export function profileDirty() {
  const p = state.profiles.find((x) => x.id === state.activeProfile);
  if (!p) return false;
  return PROFILE_KEYS.some((k) => k in p.s && JSON.stringify(p.s[k]) !== JSON.stringify(state.settings[k]));
}

// ---------------- Fayl nomi shabloni ----------------
const p2 = (n) => String(n).padStart(2, '0');
const MODE_WORD = { full: 'ekran', region: 'hudud', window: 'oyna', follow: 'ergashish' };

export const TOKENS = [
  ['{loyiha}', 'loyiha'], ['{nn}', 'raqam'], ['{sana}', 'sana'], ['{vaqt}', 'vaqt'], ['{rejim}', 'rejim'], ['{olcham}', "o'lcham"],
];

export function resolveName(s = state.settings, size = '1920x1080', date = new Date()) {
  const vals = {
    '{loyiha}': (s.project || 'Dars').trim().replace(/\s+/g, '-'),
    '{nn}': p2(s.counter || 1),
    '{sana}': `${p2(date.getDate())}-${p2(date.getMonth() + 1)}-${date.getFullYear()}`,
    '{vaqt}': `${p2(date.getHours())}-${p2(date.getMinutes())}`,
    '{rejim}': MODE_WORD[s.mode] || 'ekran',
    '{olcham}': size,
  };
  let out = s.template || '{loyiha}_{sana}_{vaqt}';
  for (const [k, v] of Object.entries(vals)) out = out.split(k).join(v);
  out = out.replace(/[\\/:*?"<>|]/g, '-').trim();
  return out || 'Yozuv';
}
