// JS <-> C# (WebView2) ko'prigi. Oddiy brauzerda (sinov uchun) — mock javoblar.
const host = window.chrome && window.chrome.webview;
export const isHost = !!host;

const pending = new Map();
const handlers = new Map();
let seq = 0;

if (host) {
  host.addEventListener('message', (e) => {
    const m = e.data;
    if (!m) return;
    if (m.event) { (handlers.get(m.event) || []).forEach((fn) => fn(m.data)); return; }
    const p = pending.get(m.id);
    if (!p) return;
    pending.delete(m.id);
    if (m.ok) p.resolve(m.result);
    else p.reject(new Error(m.error || "Noma'lum xato"));
  });
}

/** C# dan keladigan hodisalar: state, tick, recorded, hotkeyStart */
export function on(event, fn) {
  if (!handlers.has(event)) handlers.set(event, []);
  handlers.get(event).push(fn);
}

export function call(cmd, args = {}) {
  if (!host) return mock(cmd, args);
  return new Promise((resolve, reject) => {
    const id = ++seq;
    pending.set(id, { resolve, reject });
    host.postMessage({ id, cmd, args });
  });
}

// ---------------- Mock (brauzerda sinash uchun) ----------------
const KEY = 'ka-screen-recorder-data';
async function mock(cmd, args) {
  switch (cmd) {
    case 'appInfo': return { version: '1.0.0', dataDir: '(brauzer)', ffmpeg: true, defaultFolder: 'C:\\Users\\Valijon\\Videos\\KA Screen Recorder', state: 'idle' };
    case 'loadData': try { return localStorage.getItem(KEY); } catch { return null; }
    case 'saveData': try { localStorage.setItem(KEY, args.json); } catch { /* */ } return true;
    case 'monitors': return [{ index: 0, name: 'Monitor 1', primary: true, x: 0, y: 0, width: 1920, height: 1080 }];
    case 'listWindows': return [{ handle: 1, title: 'Hisobot_dekabr.xlsx - Excel', process: 'EXCEL', width: 1600, height: 900 }, { handle: 2, title: 'SQL Server Management Studio', process: 'Ssms', width: 1500, height: 880 }];
    case 'audioDevices': return { mics: [{ id: 'm1', name: 'Mikrofon (Fifine K669)', isDefault: true }], outputs: [{ id: 'o1', name: 'Dinamiklar (Realtek)', isDefault: true }] };
    case 'audioLevels': return { mic: Math.random() * 0.6, sys: Math.random() * 0.3 };
    case 'stopLevels': return true;
    case 'detectEncoder': return { id: 'nvenc', label: 'NVIDIA (NVENC)' };
    case 'diskSpace': return { free: 120e9, total: 500e9 };
    case 'listRecordings': return [
      { path: 'C:\\v\\Excel-darsi_07_11-12-2026.mp4', name: 'Excel-darsi_07_11-12-2026', ext: '.mp4', created: '2026-12-11T09:15:00', duration: 768, size: 612e6, markers: 3, mode: 'follow', vertical: false, srt: true, markerFile: true },
      { path: 'C:\\v\\Shorts_09-12-2026.mp4', name: 'Shorts_09-12-2026', ext: '.mp4', created: '2026-12-09T18:00:00', duration: 52, size: 41e6, markers: 0, mode: 'follow', vertical: true, srt: false, markerFile: false },
    ];
    case 'applyHotkeys': return { failed: [] };
    case 'pickFolder': return { path: null };
    case 'checkUpdate': return { current: '1.0.0', latest: '1.0.0', hasUpdate: false };
    case 'projects': return (await fetch('portfolio-namuna.json')).text();
    case 'openExternal': window.open(args.url, '_blank'); return true;
    case 'start': setTimeout(() => fire('recorded', { ok: true, path: 'C:\\v\\Test.mp4', duration: 12, size: 5e6, markers: 1, warnings: [] }), 1500); return { started: true };
    case 'speedTest': {
      for (let i = 0; i <= 4; i++) { fire('speedProgress', { pct: i * 25, text: 'Sinov…' }); await new Promise((r) => setTimeout(r, 200)); }
      return { method: 'DXGI', encoder: 'Intel / boshqa (Media Foundation)', captureMs: 4.2, rows: [
        { name: '1080p · 60 fps', fps: 60, got: 41, verdict: 'bad' }, { name: '1080p · 30 fps', fps: 30, got: 44, verdict: 'ok' },
        { name: '720p · 60 fps', fps: 60, got: 57, verdict: 'edge' }, { name: '720p · 30 fps', fps: 30, got: 61, verdict: 'ok' }],
        recommend: { height: 1080, fps: 30, name: '1080p · 30 fps', ok: true, native: true } };
    }
    case 'readText': return '1. 03:41\n2. 07:12';
    default: return true;
  }
}
function fire(ev, data) { (handlers.get(ev) || []).forEach((fn) => fn(data)); }
