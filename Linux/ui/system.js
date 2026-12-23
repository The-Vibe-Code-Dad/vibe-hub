const $ = (s) => document.querySelector(s),
  $$ = (s) => [...document.querySelectorAll(s)],
  bridge = chrome.webview;
let requests = new Map(),
  seq = 0,
  toastTimer;
function api(op, params = {}) {
  return new Promise((resolve, reject) => {
    const id = ++seq;
    requests.set(id, { resolve, reject });
    try {
      bridge.postMessage({ op, id, profile: window.profileScope || '', ...params });
    } catch (error) {
      requests.delete(id);
      reject(error);
    }
  });
}
bridge.addEventListener('message', ({ data }) => {
  let cb = requests.get(data.id);
  if (cb) {
    requests.delete(data.id);
    if (data.error) cb.reject(new Error(data.error));
    else cb.resolve(data.response);
    return;
  }
  if (data.updateAvailable) {
    const note = document.createElement('div');
    note.setAttribute('role', 'status');
    note.setAttribute('aria-live', 'polite');
    note.style.cssText = 'position:fixed;bottom:6.25%;left:50%;transform:translateX(-50%);' +
      'width:min(320px,96vw);height:72px;display:flex;align-items:center;gap:18px;' +
      'z-index:10000;pointer-events:none;background:#181927f7;color:#ffb587;' +
      'border-left:4px solid currentColor;padding-left:18px;font:14px system-ui';
    note.innerHTML = icon('download', 28) +
      '<div style="color:#cfcde1"><b style="display:block;color:white;font-size:17px">Update available</b><span></span></div>';
    document.body.append(note);
    note.querySelector('span').textContent = 'VibeHub & Pad  ·  v' + data.updateAvailable;
    setTimeout(() => note.remove(), 4000);
    return;
  }
  window.receive?.(data);
});
const esc = (t) =>
  String(t ?? '').replace(
    /[&<>"']/g,
    (k) => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;' })[k]
  );
const icon = (id, n = 21) =>
  `<svg width="${n}" height="${n}" class="icon" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.9" stroke-linejoin="round" stroke-linecap="round" aria-hidden="true">${iconNames.has(id) ? '<use href="symbols.svg#' + id + '"></use>' : ''}</svg>`;
function toast(msg) {
  let t = $('#toast');
  t.textContent = msg;
  t.classList.add('show');
  clearTimeout(toastTimer);
  toastTimer = setTimeout(() => t.classList.remove('show'), 3550);
}
window.onunhandledrejection = (e) => toast(e.reason?.message || 'Please try again');
window.onerror = (m) => toast(String(m).slice(0, 160));
document.addEventListener('click', (e) => {
  let b = e.target.closest('[data-api]');
  if (b) api(b.dataset.api);
});
// Installed by Hub and Guide only, never by the keyboard, apps or media pages.
function bindBackNavigation(navigate) {
  document.addEventListener('keydown', (event) => {
    if (event.defaultPrevented || event.isComposing) return;
    const backKey = ['Escape', 'BrowserBack', 'GoBack'].includes(event.key);
    if (!backKey && !(event.altKey && !event.ctrlKey && !event.metaKey && event.key === 'ArrowLeft'))
      return;
    event.preventDefault();
    if (!event.repeat) navigate();
  });
  // A side-button press can emit several mouse events. Navigate only on release.
  for (const type of ['mousedown', 'mouseup', 'auxclick'])
    document.addEventListener(type, (event) => {
      if (event.button !== 3 || event.defaultPrevented) return;
      event.preventDefault();
      if (type === 'mouseup') navigate();
    });
}
const brand = (app) =>
  `<div class="brand"><svg viewBox="0 0 54 50" height="40" fill="none"><g transform="rotate(-32 27 25)"><circle cx="27" cy="25" r="16" fill="currentColor"/><ellipse cx="27" cy="25" rx="25" ry="7" stroke="currentColor" stroke-width="3"/><path d="M12 30Q27 35 42 30" stroke="#111820" stroke-width="2.4"/><circle cx="44" cy="11" r="3.4" fill="#f9fafb"/></g></svg>Vibe${app == 'Pad' ? ' ' : ''}<span>${app}</span></div>`;
// Internal names are physical positions. Never change game input to change a prompt.
const padGuide = (() => {
  const titles = { xbox: 'Xbox', ps: 'PlayStation', switch: 'Nintendo Switch', generic: 'Gamepad' };
  const layout = {
    ps: {
      A: '×',
      B: '○',
      X: '□',
      Y: '△',
      LB: 'L1',
      RB: 'R1',
      LT: 'L2',
      RT: 'R2',
      View: 'Create',
      Menu: 'Options',
    },
    switch: {
      A: 'B',
      B: 'A',
      X: 'Y',
      Y: 'X',
      LB: 'L',
      RB: 'R',
      LT: 'ZL',
      RT: 'ZR',
      View: '−',
      Menu: '+',
    },
  };
  let family = 'generic';
  const label = (k) =>
    String(k).replace(/\b(?:LT|RT|LB|RB|A|B|X|Y|View|Menu)\b/g, (s) => layout[family]?.[s] || s);
  function set(value) {
    if (!Object.hasOwn(titles, value) || family === value) return;
    family = value;
    document.documentElement.dataset.family = family;
    for (const el of $$('[data-padkey]')) el.textContent = label(el.dataset.padkey);
  }
  return { set, label, title: () => titles[family], family: () => family };
})();
const ctrl = (key, text) =>
  `<div class="legend"><kbd data-padkey="${esc(key)}">${esc(padGuide.label(key))}</kbd>${text}</div>`;
