const colors = [
  '#ffa870',
  '#76ead3',
  '#8bc4ff',
  '#c3a0ff',
  '#ffa6c2',
  '#f5db77',
  '#99de97',
  '#f98176',
];
const covers = [
  ['#22669b', '#10243d'],
  ['#7a62b7', '#352359'],
  ['#307d88', '#163848'],
  ['#5c73d9', '#374785'],
  ['#5f6d81', '#222d40'],
  ['#30a1e2', '#174a80'],
  ['#cc7169', '#572e5b'],
  ['#37a78b', '#175465'],
];
const tabs = [
  ['Home', 'house'],
  ['Library', 'library'],
  ['Collections', 'layers'],
  ['Media', 'tv-minimal-play'],
  ['Activity', 'chart-no-axes-column'],
];
const $main = $('main'),
  overlay = $('#overlay'),
  dialog = $('.dialog'),
  uid = () => crypto.randomUUID();
const player = (name = 'Player 1', color = colors[0]) => ({
  name,
  id: uid(),
  color,
  fav: [],
  dock: [],
  quickHidden: [],
  hidden: [],
  folders: [],
  orders: {},
  log: [],
  meta: {},
  layout: 'Grid',
  cols: 6,
  rows: 3,
  sort: 'Default',
  wall: '',
  music: '',
  sfx: false,
  menu: 'VibeHub',
});
let lastPlatform = '',
  fromHome = false;
let db,
  P,
  lib,
  G,
  byID,
  appStart,
  padStart = false,
  launchFull = true,
  full,
  tab = 'Home',
  filter = 'All',
  folder = '',
  query = '',
  page = 0,
  selected = new Set(),
  bulk = false,
  active = {},
  modal = '',
  prev,
  focusId = '',
  settingsTab = 'Appearance',
  drag = '',
  lastStatus = {},
  context = '',
  stepBack = null,
  gameTab = 'Overview',
  lastPad = false,
  audioCtx;
const q = esc,
  nm = (g) => P.meta[g.id]?.name || g.name,
  sortedLog = () => [...P.log].sort((a, b) => b.begin - a.begin);

// Profiles can change in place. Keep lookups local and always sort a copy.
function withIds(games, ids) {
  if (!ids.length) return [];
  const wanted = new Set(ids);
  return games.filter((g) => wanted.has(g.id));
}
function shown() {
  if (!P.hidden.length) return G.slice();
  const hidden = new Set(P.hidden);
  return G.filter((g) => !hidden.has(g.id));
}
function recent() {
  const hidden = new Set(P.hidden);
  return [...new Set(sortedLog().map((x) => x.id))]
    .map((id) => byID[id])
    .filter((g) => g && !hidden.has(g.id));
}
const time = (s) =>
  !Number.isFinite(s)
    ? '0s'
    : s >= 3600
      ? Math.floor(s / 3600) + 'h ' + Math.floor((s % 3600) / 60) + 'm'
      : s >= 60
        ? Math.floor(s / 60) + 'm ' + (s % 60) + 's'
        : s + 's';
const sum = (a) => a.reduce((n, e) => n + e.seconds, 0);
const date = (t) => new Date(t).toLocaleDateString(undefined, { month: 'short', day: 'numeric' }),
  today = () =>
    new Date().toLocaleDateString(undefined, { weekday: 'long', month: 'long', day: 'numeric' });
const img = (x) => (/^\/media\/[a-z0-9.]+$/i.test(x || '') ? 'https://assets.vibe.local' + x : '');
const col = (x) => (colors.includes(x) ? x : colors[0]),
  flip = (a, k) => (a.includes(k) ? a.splice(a.indexOf(k), 1) : a.push(k));
const data = (a, v = '') => `data-a="${a}" data-v="${q(v)}"`;
const btn = (a, v, ic, txt = '', cl = '', title = '') =>
  `<button ${data(a, v)} class="${cl} ${txt ? '' : 'square'}" ${title ? `aria-label="${q(title)}" title="${q(title)}"` : ''}>${ic ? icon(ic, 20) : ''}${q(txt)}</button>`;
const option = (a, v, ic, title, sub = '', on = false) =>
  `<button ${data(a, v)} class="opt ${on ? 'active' : ''}">${icon(ic, 22)}<div class="grow">${q(title)}${sub ? `<small>${q(sub)}</small>` : ''}</div></button>`;
const platformLabel = name => name === 'PlayStation' ? 'PlayStation (PS1)' : name;
function libraryMatch(g, text) {
  const alias = text.replace(/[ -]/g, '');
  if (g.platform === 'PlayStation' && ['ps1', 'psx', 'psone', 'playstation1'].includes(alias)) return true;
  if (marks[g.platform] === alias) return true;
  return [g.name, nm(g), g.platform, g.path?.split(/[\\/]/).pop(), P.meta[g.id]?.notes]
    .join(' ').toLowerCase().includes(text);
}
const select = (id, items, value) =>
  `<select id="${id}" aria-label="${id}">${items.map((x) => `<option ${x == value ? 'selected' : ''} value="${q(x)}">${q(id === 'filter' ? platformLabel(x) : x)}</option>`).join('')}</select>`;
const sect = (title, tail = '') =>
  `<div class="section row between"><h2>${q(title)}</h2>${tail}</div>`;
const empty = (ic, t, body = '', action = '') =>
  `<div class="empty">${icon(ic, 40)}<h2>${q(t)}</h2><p>${q(body)}</p>${action}</div>`;
const avatar = (p) => picker.avatar(p);
// The host has already checked source removal, content and owner. Both copies
// may have activity from the period when they were linked independently.
function mergeDriveHistory() {
  if (!P || P.id !== lib.driveOwner || !lib.driveAliases) return false;
  const aliases = new Map(Object.entries(lib.driveAliases));
  if (!aliases.size) return false;
  let changed = false;
  function mergeIds(ids) {
    if (!Array.isArray(ids) || !ids.some((id) => aliases.has(id))) return;
    const unique = new Set(ids.map((id) => aliases.get(id) || id));
    ids.length = 0;
    for (const id of unique) ids.push(id);
    changed = true;
  }
  for (const ids of [P.fav, P.dock, P.hidden, P.quickHidden, ...Object.values(P.orders)]) mergeIds(ids);
  for (const folder of P.folders) mergeIds(folder.ids);
  for (const row of P.log) {
    if ((!row.owner || row.owner === P.id) && aliases.has(row.id)) {
      row.id = aliases.get(row.id);
      changed = true;
    }
  }
  for (const [copy, original] of aliases) {
    if (!P.meta[copy]) continue;
    const previous = P.meta[original] || {};
    const combined = { ...P.meta[copy], ...previous };
    if (P.meta[copy].notes && P.meta[copy].notes !== previous.notes) {
      combined.notes = [previous.notes, P.meta[copy].notes].filter(Boolean).join('\n\n');
    }
    if (previous.shots && P.meta[copy].shots) {
      combined.shots = [...new Set([...previous.shots, ...P.meta[copy].shots])];
    }
    P.meta[original] = combined;
    delete P.meta[copy];
    changed = true;
  }
  return changed;
}
function setLib(v) {
  lib = { suggestions: {}, review: {}, counts: {}, ...v };
  G = lib.games;
  byID = Object.fromEntries(G.map((g) => [g.id, g]));
  if (mergeDriveHistory()) save();
}
const save = () => api('save', { v: P });
function useDb(raw) {
  scannedSystems.clear();
  emulatorOrigin = null;
  homeFocus.clear();
  classicPositions.clear();
  classicGroup = null;
  classicIndex = 0;
  db = raw?.players?.length ? raw : { players: [player()], current: '' };
  db.players = db.players.map((x) => ({ ...player(), ...x }));
  P = db.players.find((x) => x.id == db.current) || db.players[0];
  db.current = P.id;
  mergeDriveHistory();
  integrations.enter();
  media.init();
  checkpoints = {};
  refreshResume();
  save();
  music(false);
}
function status(d = lastStatus) {
  lastStatus = d;
  padGuide.set(d.family);
  if (!$('#status')) return;
  $('#status').innerHTML =
    `<span class="row ${d.connected ? 'online' : ''}" title="${q([d.connected ? padGuide.title() : 'Disconnected', d.device, d.charge].filter(Boolean).join(' · '))}">${icon('gamepad-2', 22)}${d.connected ? '<i class="dot"></i>' : ''}</span>${icon(d.network ? 'wifi' : 'wifi-off', 18)}${d.pc >= 0 ? d.pc + '%' : ''}<b id="clock">${new Date().toLocaleTimeString([], { hour: 'numeric', minute: '2-digit' })}</b>`;
}
function chromeUI() {
  document.documentElement.style.setProperty('--ac', col(P.color));
  document.documentElement.style.setProperty('--cols', displayTools.columns());
  if (launchPage.active()) return launchPage.chrome();
  $('header').innerHTML =
    brand('Hub') +
    `<nav>${tabs.map(([t, ic]) => btn('nav', t, ic, t, t == tab ? 'active' : '')).join('')}</nav><div class="grow"></div><div class="row tools">${btn('search', '', 'search', '', 'ghost', 'Search') + btn('settings', '', 'settings-2', '', 'ghost', 'Settings') + btn('quick', '', 'panels-top-left', '', 'ghost', 'Quick panel')}<button class="profile" ${data('profiles')}>${avatar(P)}<span>${q(P.name)}</span>${icon('chevron-down', 16)}</button></div>`;
  $('footer').innerHTML =
    `<div class="row">${(tab === 'Media' ? ctrl('A', 'Open') + ctrl('Hold A', 'Options') + ctrl('B', 'Back') : ctrl('A', bulk ? 'Select' : 'Open') + (tab === 'Home' ? ctrl('Menu', 'Quick panel') : ctrl('B', 'Back')) + ctrl('X', 'Favorite') + ctrl('Y', 'Details')) + ctrl('LB  RB', 'Tabs')}</div><div class="row"><div class="row connection" id="status"></div>${btn('full', '', full ? 'minimize' : 'maximize', '', '', 'Full screen · F11') + btn('min', '', 'minus', '', '', 'Minimize') + btn('close', '', 'x', '', '', 'Hide Hub in tray')}</div></div>`;
  status();
}
function cover(g, caption = '') {
  if (g.kind === 'media') return media.cover(g);
  const m = P.meta[g.id] || {},
    art = displayTools.coverArt(g),
    logo = img(m.logo) || img(g.logo),
    i = G.indexOf(g),
    c = covers[Math.max(0, i) % covers.length];
  return `<div class="cover${displayTools.parts(g) ? ' dt-stack' : ''}" data-cover-for="${q(g.id)}" style="--c1:${c[0]};--c2:${c[1]}"><div class="pattern"></div>${
    art
      ? `<img loading="lazy" class="art" alt="" src="${art}">`
      : logo
        ? `<img class="logo" alt="" src="${logo}">`
        : `<div aria-hidden="true" class="monogram${caption.length > 20 ? ' long' : ''}">${q(
            caption ||
              nm(g)
                .split(/\s+/)
                .filter((x) => /[a-z0-9]/i.test(x))
                .slice(0, 2)
                .map((x) => x[0])
                .join('')
                .toUpperCase()
          )}</div>`
  }${!g.online ? `<div class="badge">${icon('hard-drive', 14)}Offline</div>` : active[g.id] ? '<div class="badge">' + (active[g.id].needsCheck ? (active[g.id].opening ? 'Check Dolphin' : 'Check launcher') : active[g.id].detached ? 'Opening' : 'Running') + '</div>' : ''}${displayTools.favorite(g) ? `<div class="badge fav">${icon('star', 15)}</div>` : ''}</div>`;
}
function tile(g, compact = false) {
  const title = displayTools.label(g);
  const ratio = !compact && libraryCoverRatio(g);
  const badge = displayTools.badge(g);
  const platform = ratio ? `<span class="ell">${q(g.platform)}</span>${badge}` : q(g.platform);
  const size = ratio ? `data-library-cover style="--ratio:${ratio}"` : '';
  return `<button ${size} class="tile ${selected.has(g.id) ? 'chosen' : ''}" ${data('game', g.id)} title="${q(title)} · ${q(displayTools.caption(g))} · Hold ${padGuide.label('A')}, press ${padGuide.label('Y')} or right-click for options" draggable="true">${cover(g)}${ratio ? '' : badge}<b>${q(title)}</b>${compact ? '' : `<small>${platform}</small>`}</button>`;
}
function byPlatform(games) {
  const groups = new Map();
  for (const game of games) {
    if (!groups.has(game.platform)) groups.set(game.platform, []);
    groups.get(game.platform).push(game);
  }
  return groups;
}
const platforms = (games = shown()) => sortedPlatforms(new Set(games.map((g) => g.platform)));
const sortedPlatforms = (names) =>
  [...names].sort(
    (a, b) =>
      Number(['Apps', 'Emulators'].includes(a)) - Number(['Apps', 'Emulators'].includes(b)) ||
      a.localeCompare(b)
  );
function systemTile(name, i, items, custom = '') {
  items = displayTools.group(items);
  const ic = custom
    ? 'folder'
    : name == 'Apps'
      ? 'layout-grid'
      : name == 'Emulators'
        ? 'cpu'
        : /Game Boy|PSP|DS/.test(name)
          ? 'smartphone'
          : name == 'GameCube'
            ? 'box'
            : name == 'PlayStation'
              ? 'disc-3'
              : name == 'Switch'
                ? 'columns-2'
                : name == 'PC'
                  ? 'monitor'
                  : 'gamepad-2';
  return `<button class="system" ${data(custom ? 'folder' : 'filter', custom || name)}><div class="symbol" style="--col:${colors[(i + 1) % colors.length]}">${icon(ic, 25)}</div><div class="grow"><b class="ell">${q(custom ? name : platformLabel(name))}</b><small>${items.length} ${items.length == 1 ? 'item' : 'items'}${items.length && items.every((g) => !g.online) ? ' · offline' : ''}</small></div></button>`;
}
const marks = {
  'Game Boy': 'gb',
  'Game Boy Color': 'gbc',
  'Game Boy Advance': 'gba',
  GameCube: 'gc',
  'Nintendo 64': 'n64',
  PlayStation: 'psx',
  Switch: 'switch',
  Wii: 'wii',
  'Wii U': 'wiiu',
  NES: 'nes',
  SNES: 'snes',
  'Nintendo DS': 'nds',
  'Nintendo 3DS': 'n3ds',
  'PlayStation 2': 'ps2',
  'PlayStation 3': 'ps3',
  'PlayStation 4': 'ps4',
  'PlayStation 5': 'ps5',
  'Xbox Series X|S': 'series',
  'Xbox One': 'xboxone',
  PSP: 'psp',
  Genesis: 'genesis',
  'Master System': 'mastersystem',
  'Game Gear': 'gamegear',
  Dreamcast: 'dreamcast',
  Saturn: 'saturn',
  Arcade: 'arcade',
  'Neo Geo': 'neogeo',
  Xbox: 'xbox',
  'Xbox 360': 'xbox360',
  'Atari 2600': 'atari2600',
  'Atari 7800': 'atari7800',
  'PC Engine': 'pcengine',
  'Virtual Boy': 'virtualboy',
  Amiga: 'amiga',
  DOS: 'dos',
  'PS Vita': 'psvita',
  '32X': 'sega32x',
  'Sega CD': 'segacd',
  'Neo Geo Pocket': 'ngp',
  WonderSwan: 'wonderswan',
  'Atari Jaguar': 'atarijaguar',
  'Atari Lynx': 'atarilynx',
  'Atari 5200': 'atari5200',
  ColecoVision: 'colecovision',
  Intellivision: 'intellivision',
  'Channel F': 'channelf',
  'Commodore 64': 'c64',
  'ZX Spectrum': 'zxspectrum',
  PC: 'pc',
  Steam: 'steam',
};
const consoleColors = {
  series: '#167e42',
  xboxone: '#126b31',
  ps4: '#155bb2',
  ps5: '#2358ab',
  gb: '#157b79',
  gc: '#6057bd',
  n64: '#3076a0',
  psx: '#3c59b5',
  switch: '#c03142',
  xbox: '#2e854d',
  xbox360: '#2e854d',
  ps2: '#2e53aa',
  ps3: '#3851a2',
  steam: '#2479b6',
  wii: '#48a7c4',
  psp: '#41509d',
  gba: '#5b59b1',
};
function platformTile(name, i, items) {
  items = displayTools.group(items);
  const key = marks[name],
    n = items.length,
    available = items.filter((g) => g.online).length;
  const caption =
    n +
    (n == 1 ? ' game' : ' games') +
    (available == 0 ? ' · Offline' : available == n ? '' : ' · ' + available + ' available');
  let art = key
    ? `<span class="machine"><img draggable="false" src="platforms/${key}.${['ps5', 'series', 'xboxone'].includes(key) ? 'art.svg' : 'webp'}" alt=""></span><img draggable="false" class="wordmark" src="platforms/${key}.svg" alt="${q(name)}">`
    : `<strong>${q(name)}</strong>`;
  let tint = consoleColors[key] || colors[(i + 2) % colors.length];
  return `<button class="platform" ${data('platform', name)} aria-label="${q(name)} · ${q(caption)}" style="--tonal:${tint}"><span class="face">${art}</span><small>${q(caption)}</small></button>`;
}

const menuStyles = ['VibeHub', 'PS3 · Crossbar', 'Xbox · Original', 'Xbox 360 · Blades'],
  modes = ['cross', 'orb', 'blades'];
const classicMode = () => modes[menuStyles.indexOf(P.menu) - 1];
let classicGroup = null,
  classicIndex = 0,
  classicCount = 1,
  classicGroupCount = 0;
const classicPositions = new Map();
function classicSelect(group) {
  classicPositions.set(classicGroup, classicIndex);
  classicGroup = group;
  classicIndex = classicPositions.get(group) ?? 0;
  render(true);
}
function classicMove(k) {
  if (k == 'left' || k == 'right')
    return classicSelect(
      (classicGroup + classicGroupCount + (k == 'right' ? 1 : -1)) % classicGroupCount
    );
  classicIndex = (classicIndex + (k == 'down' ? 1 : classicCount - 1)) % classicCount;
  render(true);
}
function classicHome(games, systems, grouped) {
  const mode = classicMode(),
    rows = resumeGames().map(resumeInfo);
  classicGroup ??= rows.length ? 0 : 1;
  let groups = [
    [
      'Continue playing',
      'history',
      '#3862a2',
      rows.length
        ? rows.map((info) => [
            'resume',
            info.g.id,
            nm(info.g),
            info.action + ' · ' + info.line,
            'play',
            info.g,
            info,
          ])
        : [['nav', 'Library', 'Open library', 'Your last four games will appear here', 'library']],
    ],
    [
      'Quick launch',
      'rocket',
      '#ee8421',
      [
        ...games.map((g) => [
          g.kind === 'media' ? 'media-open' : 'game',
          g.id,
          displayTools.label(g),
          displayTools.caption(g),
          'play',
          g,
        ]),
        [
          'quickMore',
          quickLaunch.endId,
          'Add & view all',
          'Add a service or launcher, or browse the library',
          'plus',
        ],
      ],
    ],
    [
      'Platforms',
      'gamepad-2',
      '#55971e',
      [
        ...systems.map((x) => [
          'platform',
          x,
          x,
          ((n) => n + (n == 1 ? ' title' : ' titles'))(
            displayTools.group(grouped.get(x)).length
          ),
          'gamepad-2',
        ]),
        ['addmenu', '', 'Add games', 'Find games on your PC', 'folder-plus'],
      ],
    ],
    [
      'Library',
      'layers',
      '#196bba',
      [
        ['nav', 'Library', 'All games', 'Browse your games and apps', 'library'],
        ['filter', 'Favorites', 'Favorites', 'Your starred games', 'star'],
        ['filter', 'Recent', 'Recently played', 'Jump back in', 'history'],
        ['nav', 'Collections', 'Collections', 'Your folders', 'layers'],
        ['search', '', 'Search', 'Find a title', 'search'],
      ],
    ],
    [
      'System',
      'settings-2',
      '#7452a1',
      [
        ['settings', 'Appearance', 'Appearance', 'Home menu and background', 'palette'],
        ['profiles', '', 'Switch player', P.name, 'users'],
        ['settings', 'Library', 'Game folders', 'Manage files and launchers', 'folder-search'],
        ['settings', 'Emulators', 'Emulators', 'Programs and cores', 'cpu'],
        ['settings', 'System', 'Startup & display', 'Full screen and sign-in', 'monitor'],
        ['pad', '', 'Vibe Pad', 'Controller settings', 'gamepad-2'],
        [
          'close',
          '',
          'Hide Hub in tray',
          'Keep Vibe Guide and picture in picture running',
          'minus',
        ],
      ],
    ],
  ];
  classicGroupCount = groups.length;
  const [label, ic, color, entries] = groups[classicGroup];
  classicCount = entries.length;
  classicIndex = Math.min(classicIndex, classicCount - 1);
  const tabs = groups.map(
    ([title, i, c], j) =>
      `<button ${data('classicGroup', j)} class="rail ${j == classicGroup ? 'here' : ''}" style="--tab:${c}">${icon(i, 40)}<span>${q(title)}</span></button>`
  );
  const list = entries
    .map(([a, v, t, sub, i, g, info], j) => {
      const image = info?.art
        ? `<img class="pmark" alt="" src="${info.art}">`
        : g
          ? cover(g)
          : a == 'platform' && marks[v]
            ? `<img class="pmark" src="platforms/${marks[v]}.svg">`
            : icon(i, 30);
      const caption = info
        ? `<span class="resume-action">${q(info.action)}</span> · <span class="resume-time">${q(info.line)}</span>`
        : q(sub);
      return `<button ${data(a, v)} class="pick ${info ? 'resume-card' : ''} ${j == classicIndex ? 'current' : ''}" data-index="${j}" ${info ? `aria-label="${q(info.title)}" title="${q(info.title)}"` : ''}>${image}<span><b class="ell">${q(t)}</b><small class="ell">${caption}</small></span></button>`;
    })
    .join('');
  const count = `<span class="counter">${String(classicIndex + 1).padStart(2, '0')} &nbsp; / &nbsp; ${String(classicCount).padStart(2, '0')}</span>`;
  const tray = `<div class="picklist">${list}</div>`;
  const beam = `<svg class="beam" viewBox="0 0 1600 600" preserveAspectRatio="none">${Array.from({ length: 28 }, (_, n) => `<path d="M-5 ${330 + n * 2} C460 ${40 + n},940 ${580 - n * 5},1610 ${105 + n * 6}" fill="none" stroke="white" opacity="${0.025 + n / 500}"/>`).join('')}</svg>`;
  let body =
    mode == 'cross'
      ? beam + `<div class="railrow">${tabs.join('')}</div>${tray}${count}`
      : mode == 'orb'
        ? `<div class="reactor"><div class="core">${icon(ic, 75)}</div></div><div class="railrow">${tabs.join('')}</div><section><h2>${q(label)} ${count}</h2>${tray}</section>`
        : `${tabs.slice(0, classicGroup).join('')}<section><h2>${icon(ic, 37)}${q(label)} ${count}</h2>${tray}<aside>${icon(ic, 134)}<b>${q(entries[classicIndex][2])}</b><span>${q(entries[classicIndex][3])}</span></aside></section>${tabs.slice(classicGroup + 1).join('')}`;
  return `<div class="classic ${mode}" style="--blade:${color}">${body}</div>`;
}

let checkpoints = {},
  resumeRequest = 0,
  resumeFocus = false;
const isLive = (g) => active[g.id]?.owner === P.id && !active[g.id].detached;
const played = (s) => s.last ?? (s.seconds > 0 ? s.begin : 0);
const touched = (s) => Math.max(s.returned || 0, played(s));
function resumeGames() {
  const rows = [],
    seen = new Set();
  for (const s of [...P.log].sort((a, b) => touched(b) - touched(a))) {
    const g = byID[s.id];
    const id = displayTools.family(g) || s.id;
    if (
      !g ||
      g.kind == 'app' ||
      !touched(s) ||
      seen.has(id) ||
      P.hidden.includes(s.id) ||
      displayTools.addon(g)
    )
      continue;
    seen.add(id);
    rows.push([g, s]);
    if (rows.length == 4) break;
  }
  return rows;
}
async function refreshResume() {
  const owner = P.id,
    ids = resumeGames().map(([g]) => g.id),
    seq = ++resumeRequest;
  if (!ids.length) {
    checkpoints = {};
    return;
  }
  const next = await api('resumeMeta', { owner, ids, capture: P.previews !== false });
  if (seq != resumeRequest || owner != P?.id || !next) return;
  checkpoints = next;
  if (tab == 'Home' && !modal) render();
}
function saveTime(ms) {
  const d = new Date(ms),
    now = new Date();
  const clock = d.toLocaleTimeString([], { hour: 'numeric', minute: '2-digit' });
  return d.toDateString() == now.toDateString()
    ? clock
    : d.toLocaleDateString([], { month: 'short', day: 'numeric' }) + ' · ' + clock;
}
function resumeInfo([g, s]) {
  const meta = checkpoints[g.id] || {},
    live = isLive(g),
    linked = meta.linked && !meta.save,
    other = active[g.id] && !live;
  const state =
    !P.hardcore &&
    !meta.damaged &&
    !meta.incompatible &&
    P.autoState !== false &&
    ['retro', 'dolphin', 'mgba'].includes(meta.mode);
  const action = active[g.id]?.manualReturn
    ? 'Return to game'
    : live
      ? 'Resume'
      : other
        ? active[g.id]?.needsCheck
          ? 'Check launcher'
          : 'Opening'
        : !g.online
          ? 'Offline'
          : state
            ? meta.shared
              ? 'Review state'
              : 'Load state'
            : g.kind === 'steam'
              ? 'Open launcher'
              : 'Reopen';
  const line = linked
    ? 'Save unavailable'
    : meta.save
      ? 'Saved ' + saveTime(meta.save)
      : (s.returned > played(s) ? 'Returned ' : 'Played ') + saveTime(touched(s));
  const art =
    img(meta.image) ||
    img(P.meta[g.id]?.shots?.at(-1)) ||
    img(g.shots?.at(-1)) ||
    img(P.meta[g.id]?.art) ||
    img(g.art);
  const title = [nm(g), g.platform, action, line, meta.file].filter(Boolean).join(' · ');
  return { g, meta, live, state, action, line, art, title };
}
function resumeCard(row) {
  const { g, meta, live, state, action, line, art, title } = resumeInfo(row);
  return `<button class="resume-card ${live ? 'live' : ''}" ${data('resume', g.id)} aria-label="${q(title)}" title="${q(title)}">
  <span class="resume-visual ${meta.capture ? 'captured' : ''}">${art ? `<img src="${art}" alt="" draggable="false">` : marks[g.platform] ? `<img class="resume-mark" src="platforms/${marks[g.platform]}.svg" alt="">` : icon('gamepad-2', 48)}</span>
  <span class="resume-copy"><span class="resume-action">${live ? '<i></i>' : icon(!g.online ? 'hard-drive' : state ? 'history' : 'play', 14)}${q(action)}</span><b>${q(nm(g))}</b><span class="resume-time">${q(line)}</span></span>
 </button>`;
}
function quickItems(all = shown()) {
  const excluded = new Set(P.quickHidden);
  const online = all.filter((g) => g.online && !excluded.has(g.id) && !displayTools.addon(g));
  const pins = P.dock
    .map((id) => byID[id] || media.find(id))
    .filter((g) => g && !P.hidden.includes(g.id));
  const launchers = online.filter((g) => g.platform === 'Launchers');
  return displayTools
    .group([
      ...new Set([...pins, ...launchers, ...online.filter((g) => g.kind === 'app'), ...online]),
    ])
    .slice(0, Math.max(12, displayTools.group([...new Set([...pins, ...launchers])]).length));
}
function results(visible = shown(), systems) {
  let pool = filter == 'Hidden' ? withIds(G, P.hidden) : visible,
    f = P.folders.find((t) => t.id == folder);
  if (f) pool = withIds(pool, f.ids);
  if (filter == 'Favorites') pool = withIds(pool, P.fav);
  else if (filter == 'Recent') pool = recent();
  else if (filter == 'Ready') pool = pool.filter((g) => extraTools.health(g) === 'Ready');
  else if (filter == 'Offline') pool = displayTools.group(pool).filter((g) => !g.online);
  else if (filter == 'Games') pool = pool.filter((g) => g.kind != 'app');
  else if (systems ? systems.includes(filter) : visible.some((g) => g.platform === filter))
    pool = pool.filter((x) => x.platform === filter);
  if (displayTools.smart.includes(filter)) pool = displayTools.match(filter, pool);
  if (query) {
    const text = query.toLowerCase();
    pool = pool.filter(g => libraryMatch(g, text));
  }
  if (P.sort === 'Default' && !displayTools.automatic(filter)) {
    const order = P.orders[P.layout + P.cols] || [];
    const map = new Map(order.map((k, i) => [k, i]));
    pool.sort(
      (a, b) =>
        (map.get(a.id) ?? 999999) - (map.get(b.id) ?? 999999) || Number(b.online) - Number(a.online)
    );
  }
  pool = displayTools.group(pool);
  if (P.sort === 'Title')
    pool.sort((a, b) => displayTools.label(a).localeCompare(displayTools.label(b)));
  else if (P.sort === 'Most played' || P.sort === 'Last played') {
    const dur = Object.create(null), last = Object.create(null);
    for (const entry of P.log) {
      dur[entry.id] = (dur[entry.id] || 0) + entry.seconds;
      last[entry.id] = Math.max(last[entry.id] || 0, entry.begin);
    }
    const score = new Map(
      pool.map((g) => [
        g.id,
        displayTools
          .discIds(g.id)
          .reduce(
            (total, id) =>
              P.sort === 'Most played' ? total + (dur[id] || 0) : Math.max(total, last[id] || 0),
            0
          ),
      ])
    );
    pool.sort((a, b) => score.get(b.id) - score.get(a.id));
  }
  return pool;
}
let romFolderView = '';
function consoleEmulators(focus = '') {
  const keys = [
    'PSP',
    'PlayStation',
    'PS Vita',
    'PlayStation 2',
    'PlayStation 3',
    'PlayStation 4',
    'PlayStation 5',
    'Xbox',
    'Xbox 360',
    'Xbox One',
  ];
  const games = byPlatform(shown().filter((g) => g.kind === 'rom' && g.online));
  const cards = keys.map((sys) => {
    const pick = emulatorPicks.summary(sys, games.get(sys) || []);
    return option('playerConfig', sys, pick.icon, lib.romFolders?.[sys]?.name || sys, pick.label);
  });
  show(
    'consoleEmulators',
    'PlayStation & Xbox',
    '<div class="stack"><div class="options">' +
      cards.join('') +
      '</div><small>Choose a system to check file support and emulator setup.</small></div>',
    () => romFolderMenu('games', 'consoles')
  );
  const target = [...dialog.querySelectorAll('[data-a=playerConfig]')].find(
    (b) => b.dataset.v === focus
  );
  if (target) focusItem(target);
}
function installMenuButton(fromSettings) {
  return btn(
    'romMenu',
    fromSettings ? 'installSettings' : 'installLibrary',
    'download',
    'Recommended installs'
  );
}
function recommendedInstalls(origin, focus = '') {
  const owned = new Set(
    shown()
      .filter((g) => g.kind === 'rom' && g.online)
      .map((g) => g.platform)
  );
  const options = Object.entries(lib.suggestions)
    .map(([system, choices]) => ({
      system,
      offer: choices.find((o) => o.install && o.recommended),
      name: lib.romFolders?.[system]?.name || system,
    }))
    .filter((item) => item.offer);
  options.sort(
    (a, b) =>
      Number(owned.has(b.system)) - Number(owned.has(a.system)) || a.name.localeCompare(b.name)
  );
  const cards = options.map(({ system, name, offer }) =>
    option(
      'playerConfig',
      system,
      'download',
      name,
      offer.title + (owned.has(system) ? ' · In library' : '')
    )
  );
  const back = () => {
    if (origin === 'installLibrary') return romFolderMenu('games', origin);
    settings('Emulators');
    const button = dialog.querySelector('[data-v=installSettings]');
    if (button) focusItem(button);
  };
  show(
    origin,
    'Recommended installs',
    '<div class="stack"><p>' +
      (lib.refreshing
        ? 'Checking installed emulators…'
        : cards.length
          ? 'Choose a system to review the download. Install &amp; use sets the default for ' +
            q(P.name) +
            '. Game overrides stay in place. BIOS and firmware may require separate setup.'
          : 'No recommended downloads are pending.') +
      '</p><div class="options">' +
      cards.join('') +
      '</div></div>',
    back
  );
  const target = [...dialog.querySelectorAll('[data-a=playerConfig]')].find(
    (b) => b.dataset.v === focus
  );
  if (target) focusItem(target);
}
function romFolderMenu(section = 'games', focus = '') {
  if (section === 'installLibrary' || section === 'installSettings')
    return recommendedInstalls(section);
  if (section === 'consoles') return consoleEmulators(focus);
  const games = byPlatform(shown().filter((g) => g.kind === 'rom'));
  const groups = { games: [], empty: [], apps: [] };
  for (const [key, row] of Object.entries(lib.romFolders || {})) {
    const count = displayTools.group(games.get(key) || []).length;
    const group = count ? 'games' : row.formats.length ? 'empty' : 'apps';
    const sub = count
      ? count +
        (count === 1 ? ' title · ' : ' titles · ') +
        emulatorPicks.summary(key, games.get(key)).label
      : row.folders.join(' · ');
    groups[group].push(option(count ? 'romOpen' : 'romInfo', key, 'folder', row.name, sub));
  }
  const main = section === 'games';
  const more = (key, label) =>
    btn('romMenu', key, 'folders', label + ' (' + groups[key].length + ')');
  const heading = { games: 'ROM folders', empty: 'More systems', apps: 'Apps and launchers' }[
    section
  ];
  const tools = main
    ? '<div class="options">' +
      more('empty', 'More systems') +
      more('apps', 'Apps and launchers') +
      '</div>' +
      '<div class="options">' +
      btn('romMenu', 'consoles', 'gamepad-2', 'PlayStation & Xbox') +
      installMenuButton(false) +
      '</div>'
    : '';
  const body = groups[section].join('') || '<p>No matching files yet.</p>';
  show(
    'romMenu',
    heading,
    '<div class="stack"><div class="options">' + body + '</div>' + tools + '</div>',
    main ? null : () => romFolderMenu('games', section)
  );
  const target = [...dialog.querySelectorAll('button')].find(
    (el) => focus && el.dataset.v === focus
  );
  if (target) focusItem(target);
}
function romFolderInfo(key) {
  const row = lib.romFolders[key];
  const apps = !row.formats.length;
  const pick = apps ? null : emulatorPicks.summary(key, []);
  const text = apps
    ? 'Use Add launcher to choose a program. Executables stay out of automatic ROM scans.'
    : 'Recognized formats · ' + row.formats.map((ext) => '.' + ext).join('  ');
  const aliases =
    row.folders.length > 1
      ? '<p>Also recognized · ' + q(row.folders.slice(1).join(' · ')) + '</p>'
      : '';
  show(
    'romInfo',
    row.name,
    '<div class="stack"><h3>Default folder · ' +
      q(row.folders[0]) +
      '</h3>' +
      aliases +
      '<p>' +
      q(text) +
      '</p>' +
      (row.guide ? '<p>' + q(row.guide) + '</p>' : '') +
      (pick ? option('playerConfig', key, pick.icon, 'Emulator options', pick.label) : '') +
      (apps
        ? btn('addLauncher', '', 'rocket', 'Add launcher')
        : btn('scan', '', 'refresh-cw', 'Rescan saved folders')) +
      '</div>',
    () => romFolderMenu(apps ? 'apps' : 'empty', key)
  );
}
function backToRomFolders() {
  const key = romFolderView;
  go('Library');
  const opener = $main.querySelector('[data-a="romMenu"]');
  if (opener) focusItem(opener);
  romFolderMenu('games', key);
}

function library() {
  const visible = shown(), systems = platforms(visible);
  let f = P.folders.find((a) => a.id == folder),
    pool = results(visible, systems),
    opts = [
      'All',
      'Ready',
      'Games',
      'Favorites',
      'Recent',
      'Offline',
      'Hidden',
      ...displayTools.smart,
      ...systems,
    ],
    pg = '',
    title =
      f?.name || lib.romFolders?.[romFolderView]?.name || (query ? 'Search results' : 'Library'),
    count = pool.length;
  if (P.layout == 'Pages') {
    let n = displayTools.columns() * P.rows,
      pages = Math.max(1, Math.ceil(pool.length / n));
    page = Math.min(page, pages - 1);
    pool = pool.slice(n * page, n * (page + 1));
    pg = `<div class="row">${btn('page', -1, 'chevron-left', '', '', 'Previous')}${page + 1} / ${pages}${btn('page', 1, 'chevron-right', '', '', 'Next')}</div>`;
  }
  return `<div class="row title wrap"><h1 class="grow ell">${q(title)} <small>${count}</small></h1>${media.parked() ? btn('media-resumePair', '', 'play', 'Resume both', 'primary') : ''}${media.watching() ? btn('media-command', 'resume', 'monitor-play', 'Return to video') : ''}${pg}${f ? btn('editFolder', f.id, 'pencil', 'Edit') : ''}${displayTools.editButton(count)}${btn('bulk', '', 'list-checks', bulk ? 'Done' : 'Select') + btn('random', '', 'shuffle', 'Random') + btn('addmenu', '', 'plus', 'Add games', 'primary')}</div>
 <div class="row filters wrap">${f || query ? btn('filter', 'All', 'x', query || 'Leave collection') : select('filter', opts, filter)}${!f && !query ? btn('filter', 'Favorites', 'star', 'Favorites', filter == 'Favorites' ? 'active' : '') : ''}${lib.romFolders ? btn('romMenu', '', 'folders', 'ROM folders', romFolderView ? 'active' : '') : ''}${select('sort', ['Default', 'Title', 'Most played', 'Last played'], P.sort)}<div class="grow"></div>${select('layout', ['Grid', 'Posters', 'Pages', 'Row', 'Cover flow'], P.layout)}${btn('zoom', 1, 'zoom-out', '', '', 'Smaller tiles') + btn('zoom', -1, 'zoom-in', '', '', 'Larger tiles')}</div>
 ${bulk ? `<div class="row filters wrap"><b>${selected.size} selected</b>${btn('selectAll', '', 'check-check', 'All results') + btn('addTo', '', 'folder-plus', 'Collect') + btn('batchFav', '', 'star', 'Favorite') + btn('batchHide', '', 'eye-off', filter == 'Hidden' ? 'Unhide' : 'Hide') + (f ? btn('batchOut', f.id, 'folder-minus', 'Remove from collection') : '')}</div>` : ''}
 ${pool.length ? `<div class="grid ${P.layout == 'Row' ? 'strip' : P.layout == 'Cover flow' ? 'flow' : P.layout == 'Posters' ? 'posters' : ''}">${pool.map((g) => tile(g)).join('')}</div>` : empty('library', 'No titles here', f ? 'Open a game’s details to add it to this collection.' : 'Try another filter or add games to your library.', btn('filter', 'All', 'layout-grid', 'View all'))}`;
}
function collections() {
  const all = shown(), groups = byPlatform(all);
  const names = ['Favorites', 'Recent', 'Ready', 'Offline', ...displayTools.smart, ...sortedPlatforms(groups.keys())];
  function items(name) {
    if (name === 'Favorites') return withIds(all, P.fav);
    if (name === 'Recent') return recent();
    if (name === 'Ready') return all.filter((g) => extraTools.health(g) === 'Ready');
    if (name === 'Offline') return all.filter((g) => !g.online);
    return displayTools.smart.includes(name) ? displayTools.match(name, all) : groups.get(name);
  }
  return `<div class="title row between"><h1>Collections</h1>${btn('newFolder', '', 'folder-plus', 'New collection', 'primary')}</div>${sect('My collections')}<div class="systems">${P.folders
    .map((f, i) =>
      systemTile(
        f.name,
        i,
        withIds(all, f.ids),
        f.id
      )
    )
    .join(
      ''
    )}${btn('newFolder', '', 'plus', 'Create collection')}</div>${sect('Smart folders')}<div class="systems">${names.map((n, i) => systemTile(n, i, items(n))).join('')}</div>`;
}
function stats(log) {
  return `<div class="stats">${[
    [time(sum(log)), 'Time played'],
    [log.length, 'Sessions'],
    [new Set(log.map((x) => displayTools.family(byID[x.id]) || x.id)).size, 'Titles opened'],
  ]
    .map(([v, t]) => `<div class="panel"><small>${t}</small><b>${v}</b></div>`)
    .join('')}</div>`;
}
function chart(log) {
  let days = Array.from({ length: 7 }, (_, i) => {
    let d = new Date();
    d.setDate(d.getDate() - 6 + i);
    return [
      d.toLocaleDateString(undefined, { weekday: 'short' }),
      sum(log.filter((l) => new Date(l.begin).toDateString() == d.toDateString())),
    ];
  });
  let max = Math.max(...days.map((x) => x[1]), 1);
  return `<div class="chart inset">${days.map(([d, t]) => `<div class="bar"><small>${time(t)}</small><i style="height:${(t / max) * 60}%"></i>${d}</div>`).join('')}</div>`;
}
function activity(id = '') {
  const ids = new Set(displayTools.discIds(id));
  let log = sortedLog().filter((s) => !id || ids.has(s.id));
  return (
    (id
      ? ''
      : `<div class="title row between"><h1>Activity</h1>${btn('gallery', '', 'images', 'Screenshot gallery')}</div>`) +
    stats(log) +
    sect('Last seven days') +
    chart(log) +
    sect('Session history') +
    `<div class="stack">${
      log
        .slice(0, 80)
        .map(
          (s) =>
            `<button ${data('details', s.id)} class="row between">${icon('gamepad-2')}<span class="grow ell" style="text-align:left">${q(byID[s.id] ? nm(byID[s.id]) : s.name)}</span><small>${date(s.begin)} · ${new Date(s.begin).toLocaleTimeString([], { hour: 'numeric', minute: '2-digit' })}</small>${time(s.seconds)}</button>`
        )
        .join('') || '<p>Play a title from Vibe to start your history.</p>'
    }</div>`
  );
}
function render(reset = false) {
  startupRedraw = false;
  if (modal === 'launchMenu') close();
  const previousRow =
    !reset && lastPad && !modal && tab === 'Home' && homeRow(document.activeElement);
  const offsets = new Map();
  if (!reset)
    for (const row of $$('.landing .track')) offsets.set(row.dataset.track, row.scrollLeft);
  const restore = !reset && rememberControl(modal ? prev : document.activeElement);
  document.body.classList.toggle('apps-page', launchPage.active());
  if (launchPage.active()) launchPage.remember(reset);
  document.body.classList.toggle('at-home', tab == 'Home');
  for (let mode of modes)
    document.body.classList.toggle('mode-' + mode, tab == 'Home' && classicMode() == mode);
  const customWall = img(P.wall);
  document.body.classList.toggle('lounge', tab == 'Home' && !classicMode() && !customWall);
  document.body.style.setProperty(
    '--wallpaper',
    'url("' + (customWall || 'lounge-room.png') + '")'
  );
  let pos = $main.scrollTop;
  chromeUI();
  $main.innerHTML = launchPage.active()
    ? launchPage.page()
    : tab == 'Home'
      ? homeLayout.page()
      : tab == 'Library'
        ? library()
        : tab == 'Collections'
          ? collections()
          : tab === 'Media'
            ? media.page()
            : activity();
  $main.scrollTo({ top: reset ? 0 : pos, behavior: 'instant' });
  if (launchPage.active()) return launchPage.restore();
  if (offsets.size) {
    for (const row of $$('.landing .track')) row.scrollLeft = offsets.get(row.dataset.track) || 0;
  }
  const replacement = restore && restore();
  if (modal && replacement) prev = replacement;
  if (!modal && (lastPad || replacement)) {
    let target = $main.querySelector('.classic .current') || replacement;
    if (!target && tab === 'Home') {
      if (resumeFocus) target = $$('.resume-card').find((t) => t.dataset.v === focusId);
      else if (lastPlatform) target = $$('.platform').find((t) => t.dataset.v === lastPlatform);
      else target = $$('.track .tile').find((t) => t.dataset.v === focusId);
      if (!target && previousRow)
        target = rowTarget(
          homeRows().find((r) => r.key === previousRow.key),
          homeFocus.get(previousRow.key)?.x
        );
    }
    target ||=
      $$('.tile').find((t) => t.dataset.v === focusId) ||
      $main.querySelector('.resume-card,.tile,.platform,.system') ||
      $main.querySelector('button');
    if (target && (target === replacement || target.closest('.landing'))) focusItem(target);
    else target?.focus({ preventScroll: !reset });
  }
  const pick = $main.querySelector('.pick.current');
  if (pick)
    pick.parentElement.scrollTop =
      pick.offsetTop - (pick.parentElement.clientHeight - pick.offsetHeight) * 0.38;
}
function setPage(to, f = 'All', dir = '', search = '') {
  romFolderView = '';
  close();
  if (to !== 'Home') lastPlatform = '';
  fromHome = false;
  resumeFocus = false;
  tab = to;
  filter = f;
  folder = dir;
  query = search;
  page = 0;
  focusId = '';
  bulk = false;
  selected.clear();
}
function go(...args) {
  setPage(...args);
  render(true);
}
function profiles() {
  return picker.ask();
}
function welcomeBack() {
  if (!P?.askOnReturn || modal || picker.locked()) return;
  const count = Object.values(active).filter(
    (s) => s.owner === P.id && byID[s.id]?.kind !== 'app'
  ).length;
  const text = count
    ? 'A game may still be running. Switching players will check your progress first.'
    : 'Your library and activity are still open.';
  show(
    'profileReturn',
    'Continue as ' + P.name + '?',
    `<div class="stack"><p>${text}</p>
  ${btn('back', '', 'play', 'Continue', 'primary') + btn('profiles', '', 'users', 'Switch player')}</div>`
  );
}
function swatches(c) {
  const names = [
    'Peach',
    'Mint',
    'Sky blue',
    'Lavender',
    'Rose',
    'Sunflower',
    'Leaf green',
    'Coral',
  ];
  return colors
    .map(
      (x, i) =>
        `<button class="swatch ${x == c ? 'active' : ''}" ${data('color', x)} style="--col:${x}" aria-label="${names[i]}" title="${names[i]}" aria-pressed="${x == c}"><i>${icon('check', 17)}</i></button>`
    )
    .join('');
}
function music(play) {
  let el = $('#audio');
  el.volume = 0.22;
  if (!play || !img(P.music)) el.pause();
  else {
    if (el.getAttribute('src') != img(P.music)) el.src = img(P.music);
    el.play().catch(() => toast('Unable to play that track'));
  }
}
function musicPanel() {
  return `<div class="row inset">${btn('music', '', 'music', 'Choose track')}${P.music ? btn('musicToggle', '', 'play', 'Play / pause') : ''}<div class="grow"></div><small>System media</small>${[
    ['prev', 'skip-back'],
    ['play', 'play'],
    ['next', 'skip-forward'],
  ]
    .map(([v, i]) => btn('transport', v, i, '', '', v))
    .join('')}</div>`;
}
function windowActions() {
  const first =
    P && window.chrome?.webview && typeof window.webkit === 'undefined'
      ? option(
          'vibeGuide',
          '',
          'gamepad-2',
          'Vibe Guide',
          'Picture in picture, sound and chat · Ctrl + Alt + G'
        )
      : option(
          'full',
          '',
          full ? 'minimize' : 'maximize',
          full ? 'Exit full screen' : 'Full screen'
        );
  return (
    '<div class="options window-actions">' +
    first +
    option('min', '', 'minus', 'Minimize Hub') +
    '</div>'
  );
}
function quick() {
  if (!P) return show('pickerQuick', 'Quick panel', windowActions());
  let running = Object.entries(active).filter(
    ([id, s]) => s.owner === P.id && (s.opening || (byID[id] && !s.detached))
  );
  show(
    'quick',
    'Quick panel',
    `<div class="stack">${windowActions()}${running.length ? running.map(([id, s]) => (s.opening ? option('launcher', id, 'square-arrow-out-up-right', s.name, 'Check Dolphin') : `<div class="row">${option('play', id, 'play', nm(byID[id]), time(s.seconds))}${btn('stop', id, 'square', 'Close window')}</div>`)).join('') : ''}
 <div class="options">${option('addmenu', '', 'folder-search', 'Find ROMs') + option('settings', 'System', 'settings-2', 'Startup & display') + option('profiles', '', 'users', 'Switch player') + option('pad', '', 'gamepad-2', 'Vibe Pad') + option('random', '', 'shuffle', 'Random title') + option('gallery', '', 'images', 'Screenshots')}</div>${tab === 'Home' && !classicMode() ? option('home-edit', 'rows', 'pencil', 'Customize Home', 'Rows, platforms and media apps') : ''}${displayTools.quick()}<div class="options">${extraTools.entry('addons', '', 'archive', 'Add-ons & recovery', 'Saves, thumbnails and achievements') + extraTools.entry('notes', '', 'library', 'What’s new', 'VibeHub ' + version)}</div>${musicPanel()}
 <div class="row">${btn('transport', 'down', 'volume-1', 'Quieter') + btn('transport', 'up', 'volume-2', 'Louder') + btn('transport', 'mute', 'volume-x', 'Mute')}</div>
 <div class="options">${[
   ['wifi', 'wifi', 'Wi-Fi'],
   ['bt', 'bluetooth', 'Bluetooth'],
   ['display', 'monitor', 'Display'],
   ['quiet', 'bell-off', 'Notifications'],
   ['audio', 'audio-lines', 'Sound'],
   ['power', 'battery', 'Power'],
   ['friends', 'messages-square', 'Steam friends'],
   ['discord', 'message-circle', 'Discord'],
 ]
   .map(([v, i, n]) => option('link', v, i, n))
   .join('')}</div></div>`
  );
}
function settings(which = settingsTab) {
  settingsTab = which;
  let cfg = lib.cfg;
  let body = `<div class="row filters wrap">${['Appearance', 'Library', 'Emulators', 'Media', 'Integrations', 'System', 'About'].map((x) => btn('settings', x, '', x, x == which ? 'active' : '')).join('')}</div>`;
  const setting = (t, desc, action) =>
    `<div class="row setting"><div class="grow"><b>${q(t)}</b><p>${q(desc)}</p></div>${action}</div>`;
  const toggle = (k, on, label = k) =>
    `<button class="switch ${on ? 'on' : ''}" role="switch" aria-checked="${!!on}" aria-label="${q(label)}" ${data('toggle', k)}></button>`;
  if (which == 'Appearance') {
    body +=
      setting(
        'Home menu',
        'Saved for this player. Use ' + padGuide.label('A') + ' to cycle styles.',
        select('menu', menuStyles, P.menu)
      ) +
      (classicMode()
        ? ''
        : setting(
            'Customize Home',
            'Choose and arrange rows, platforms and apps for this player.',
            btn('home-edit', 'rows', 'pencil', 'Edit')
          )) +
      displayTools.appearance(setting) +
      setting(
        'Accent color',
        'Also used on your player icon.',
        `<div class="row">${swatches(P.color)}</div>`
      ) +
      setting(
        'Home wallpaper',
        img(P.wall)
          ? 'Custom wallpaper · Reset to return to Purple Lounge.'
          : 'Purple Lounge · Default background',
        btn('wall', '', 'image', 'Browse') +
          (P.wall ? btn('resetWall', '', 'rotate-ccw', '', '', 'Reset') : '')
      ) +
      setting(
        'Library layout',
        'Drag tiles to reorder. Each size keeps its own order.',
        select('view', ['Grid', 'Posters', 'Pages', 'Row', 'Cover flow'], P.layout)
      ) +
      setting(
        'Columns and page rows',
        'The grid adapts to smaller displays.',
        select('columns', [3, 4, 5, 6, 7, 8, 9, 10], P.cols) +
          select('rows', [1, 2, 3, 4, 5], P.rows)
      ) +
      setting('Navigation sounds', 'Play a soft tone on selection.', toggle('sfx', P.sfx));
  }
  if (which == 'Library') {
    body +=
      setting(
        'Library setup',
        'Link or move game folders, find apps and choose emulators.',
        btn('setup-start', '', 'sliders-horizontal', 'Setup', 'primary') +
          (cfg.sources.length ? btn('exportFolders', '', 'download', 'Export map') : '')
      ) +
      setting(
        'ROM organiser',
        'Sort ROMs by file type and clean up game names. Review each change first.',
        btn('rom-start', '', 'folders', 'Organise ROMs')
      ) +
      setting(
        'Firmware, BIOS & keys',
        'Check the system files for your emulators.',
        btn('fw-start', 'Library', 'folders', 'Firmware')
      ) +
      `<div class="row wrap">${btn('scan', '', 'refresh-cw', 'Rescan', 'primary') + btn('addmenu', '', 'plus', 'Add games') + btn('filter', 'Hidden', 'eye-off', 'Hidden titles')}</div>` +
      setting(
        'ES-DE game lists',
        lib.esPath || 'Use local ES-DE settings and artwork.',
        toggle('esde', cfg.esde)
      ) +
      setting('Steam', 'Scan installed games and local artwork.', toggle('steam', cfg.steam)) +
      sect('Game folders', btn('addmenu', '', 'folder-plus', 'Browse…')) +
      cfg.sources
        .map((s) =>
          setting(
            s.path,
            (s.platform || 'Auto-detect') +
              (s.deep ? ' · Include subfolders' : '') +
              ' · ' +
              (lib.counts[s.path] ?? '—') +
              ' matched',
            btn('unlink', s.path, 'folder-minus', 'Unlink')
          )
        )
        .join('') +
      ((cfg.launchers || []).length
        ? sect('Launchers', btn('addLauncher', '', 'plus', 'Add launcher')) +
          cfg.launchers
            .map((p) => setting(p, 'Quick launch', btn('unlink', p, 'minus', 'Unlink')))
            .join('')
        : '') +
      (cfg.manual.length
        ? sect('Added files') +
          cfg.manual.map((p) => setting(p, '', btn('unlink', p, 'minus', 'Unlink'))).join('')
        : '') +
      `<p style="margin-top:1rem">Unlinking affects every player and keeps your files on disk.</p>${lib.warnings.map((w) => `<div class="tag" style="margin-top:.6rem">${q(w)}</div>`).join('')}`;
  }
  if (which == 'Emulators') {
    body += setting(
      'Set up missing emulators',
      'Check recommended downloads for your available games. Keep your current choices.',
      btn('setup-careAll', '', 'cpu', 'Review setup', 'primary')
    );
    body += setting(
      'Firmware, BIOS & keys',
      'Check the system files for your emulators.',
      btn('fw-start', 'Emulators', 'folders', 'Firmware')
    );
    let systems = [
      ...new Set([
        ...platforms().filter((x) => lib.systems.includes(x)),
        ...Object.keys(cfg.players),
        ...lib.systems,
      ]),
    ];
    body +=
      setting(
        'Emulator upscaling',
        'Fit RetroArch, Dolphin and mGBA games to your screen by default. Choose an Upscaler preset in Title details for one game.',
        toggle('emulatorUpscaling', P.emulatorUpscaling !== false, 'Emulator upscaling')
      ) +
      setting(
        'Find emulators',
        'Game folders are checked automatically. Add separate folders for other programs.',
        btn('setup-find', '', 'folder-search', 'Find emulators')
      ) +
      setupFlow.discoveries(lib.apps) +
      `<p>Choose a system to see recommended emulators. Use an installed copy or download a missing app or core for your player.</p><div class="row" style="margin:1rem 0">${select('system', systems, systems[0])}${btn('playerConfig', '', 'settings-2', 'Configure', 'primary')}</div>` +
      installMenuButton(true) +
      suggestedSystems(true);
  }
  if (which === 'Media') body += media.settingsPage(setting);
  if (which == 'Integrations') body += integrations.panel();
  if (which == 'System') {
    body +=
      setting(
        'VibeHub & Vibe Pad',
        'Version ' + version,
        extraTools.button('notes', '', 'library', 'What’s new') +
          btn('checkUpdate', '', 'download', 'Update', 'primary')
      ) +
      buttonPrefs.rows(setting) +
      setting(
        'Add-ons & recovery',
        'Ludusavi, thumbnails, achievements and save files',
        extraTools.button('addons', '', 'archive', 'Manage')
      ) +
      setting(
        'Start Hub with Windows',
        'Show the player picker when you sign in.',
        toggle('start', appStart)
      ) +
      setting(
        'Start Pad with Windows',
        'Run desktop controls quietly in the system tray.',
        toggle('padStart', padStart)
      ) +
      setting(
        'Open Hub full screen',
        'Apply every time Hub starts.',
        toggle('launchFull', launchFull)
      ) +
      setting('Full screen now', 'Switch this window or press F11.', toggle('full', full)) +
      setting(
        'Ask on return',
        'Confirm your player when this Hub window reopens. Running games stay open until you choose to switch.',
        toggle('askOnReturn', !!P.askOnReturn)
      ) +
      setting(
        'Start RetroArch full screen',
        'Applies when you launch a game. Turn off to use RetroArch’s display setting.',
        toggle('retroFullscreen', P.retroFullscreen !== false)
      ) +
      setting(
        'Game previews',
        'Keep one local image per recent game. Windows may outline the captured window.',
        toggle('previews', P.previews !== false)
      ) +
      setting(
        'Emulator checkpoints',
        window.nativeStates
          ? 'Save & switch supports RetroArch, Dolphin and mGBA. Quit emulator games before changing this setting.'
          : 'Compatible RetroArch games can be saved before switching.',
        toggle('autoState', P.autoState !== false)
      ) +
      setting(
        'Player saves',
        window.nativeStates
          ? 'RetroArch, Dolphin and mGBA use player folders. Steam Cloud follows your Steam account. Save and quit Steam games yourself.'
          : 'RetroArch and Dolphin use separate player folders. Other games may share saves.',
        ''
      ) +
      setting(
        'Controller and keyboard',
        (lastStatus.connected ? padGuide.title() + ' connected. ' : '') +
          ({
            off: 'Open Vibe Pad to enable desktop controls.',
            paused: 'Desktop controls are paused. Resume in Vibe Pad.',
            permission: 'Choose Connect desktop in Vibe Pad to allow pointer and keyboard access.',
          }[lastStatus.desktopState] || 'Manage controller labels, pointer speed and QWERTY.'),
        btn('pad', '', 'gamepad-2', 'Vibe Pad')
      ) +
      setting(
        'Player backup',
        P.name +
          ' · Activity, preferences, artwork and music. Excludes saves, links, emulator settings and PIN.',
        btn('backup', '', 'archive', 'Export') + btn('restore', '', 'archive-restore', 'Restore')
      ) +
      setting(
        'Local data',
        'Open this player’s settings folder.',
        btn('link', 'data', 'folder', 'Open folder')
      ) +
      sect('Controller shortcuts') +
      padGuide.label(
        '<p>Left stick or D-pad moves. A selects. B goes back. X toggles a favorite. Y opens details. Use the bumpers to change tabs, Menu for quick controls, and View for search. Open Vibe Guide to return or quit a game. Right-click a tile for details.</p>'
      );
  }
  if (which === 'About') body += credits.about();
  show('settings', 'Settings  ·  v' + version, body);
  if (which === 'Integrations') integrations.updatePanel();
  if (which === 'Media') media.checkVersion();
  if (which === 'System') {
    buttonPrefs.paint();
    buttonPrefs.sync();
  }
}
let configSystem = '',
  sourcePage = 0;
let scannedSystems = new Set(),
  emulatorOrigin = null;
function suggestedSystems(all = false) {
  const games = displayTools.group(
    shown().filter((g) => g.kind === 'rom' && (all || g.online)),
    true
  );
  const grouped = byPlatform(games);
  const keys = [
    ...new Set([...grouped.keys(), ...(all ? Object.keys(lib.cfg.players) : [])]),
  ];
  const recent = (sys) => !all && scannedSystems.has(sys);
  keys.sort((a, b) => Number(recent(b)) - Number(recent(a)) || a.localeCompare(b));
  const cards = keys.map((sys) => {
    const found = grouped.get(sys) || [];
    const pick = emulatorPicks.summary(sys, found);
    const title = lib.romFolders?.[sys]?.name || sys;
    const caption =
      title + (found.length ? ' · ' + found.length : '') + (recent(sys) ? ' · New' : '');
    return option(
      'playerConfig',
      sys,
      pick.icon,
      caption,
      lib.refreshing ? 'Checking installed emulators…' : pick.label
    );
  });
  return '<div class="options">' + cards.join('') + '</div>';
}
function openEmulator(sys) {
  emulatorOrigin = { from: modal, id: context, player: P.id, system: sys };
  config(sys);
}
function emulatorBack(sys) {
  const origin = emulatorOrigin;
  emulatorOrigin = null;
  if (origin?.player !== P.id || origin.system !== sys) return settings('Emulators');
  if (origin.from === 'installLibrary' || origin.from === 'installSettings')
    return recommendedInstalls(origin.from, sys);
  if (origin.from === 'consoleEmulators') return consoleEmulators(sys);
  if (origin.from === 'matches') scanResults();
  else if (origin.from === 'romInfo') romFolderInfo(sys);
  else if (origin.from === 'details' && byID[origin.id]) details(origin.id);
  else return settings('Emulators');
  const target = [...dialog.querySelectorAll('[data-a=playerConfig]')].find(
    (b) => b.dataset.v === sys
  );
  if (target) focusItem(target);
}

function config(sys) {
  configSystem = sys;
  let p = lib.cfg.players[sys],
    choices = emulatorPicks.ordered(
      sys,
      shown().filter((g) => g.platform === sys)
    );
  let cards = lib.refreshing
    ? '<p role="status">Checking installed emulators…</p>'
    : choices.map((c) => setupFlow.card(c, c.current)).join('');
  let retro = G.find((g) => g.name == 'RetroArch' && g.kind == 'app');
  show(
    'config',
    sys,
    `<div class="stack">${lib.romFolders?.[sys]?.guide ? '<p>' + q(lib.romFolders[sys].guide) + '</p>' : ''}${choices.some((c) => c.recommended) ? '<p>Choose a default for ' + q(P.name) + '. Game overrides stay in place. Switching cores can affect which checkpoints open.</p>' : ''}${!lib.refreshing && p ? option('setup-careSystem', sys, 'settings-2', 'Manage emulator', 'Updates, repair, launch settings and controller presets') : ''}${cards || '<p>No verified emulator for this system. You can choose a compatible program manually.</p>'}
 ${choices.some((c) => c.title.startsWith('RetroArch')) ? `<div class="row wrap">${retro ? btn('play', retro.id, 'gamepad-2', 'Open RetroArch') : ''}${btn('link', 'cores', 'book-open', 'Core installation guide')}</div>` : ''}
 <h3>Custom setup</h3><small style="overflow-wrap:anywhere">${q(p?.exe || 'Choose an emulator or launcher on your PC.')}</small><label>Launch arguments<input id="args" value="${q(p?.args ?? '"{rom}"')}"></label><small>Use "{rom}" for the file, "{folder}" for its directory or {none} for no arguments. Saved for this player.</small><div class="row wrap">${btn('exe', sys, 'folder-open', 'Choose program') + (p ? btn('args', sys, 'check', 'Save arguments', 'primary') : '')}</div></div>`,
    () => emulatorBack(sys)
  );
}
function scanResults() {
  let roms = displayTools.group(
      shown().filter((g) => g.kind == 'rom'),
      true
    ),
    online = roms.filter((g) => g.online),
    pending = Object.keys(lib.review).length;
  const consoles = ['Xbox Series X|S', 'PlayStation 5']
    .map((sys) => {
      const count = online.filter((g) => g.platform === sys && !P.hidden.includes(g.id)).length;
      return count
        ? btn('filter', sys, 'gamepad-2', sys + ' · ' + count)
        : '<small>' + sys + ' · 0</small>';
    })
    .join('');
  setTimeout(() => integrations.updatePanel(), 0);
  show(
    'matches',
    'ROM scan results',
    `<div class="stack">
 <div class="stats">${[
   [online.length, 'Found'],
   [roms.length - online.length, 'Offline'],
   [pending, 'Need review'],
 ]
   .map(([n, t]) => `<div class="inset"><small>${t}</small><b>${n}</b></div>`)
   .join('')}</div>
 <div class="row wrap">${btn('filter', 'Games', 'library', 'View games', 'primary') + (pending ? btn('review', '0', 'file-question', 'Review files') : '') + btn('addmenu', '', 'folder-plus', 'Add more folders')}</div>
 <h3>Suggested emulators and cores</h3>${online.length ? suggestedSystems() : option('settings', 'Emulators', 'cpu', 'Browse emulator settings')}
 <small>Choose a system to see options. A scan never selects or installs an emulator.</small>
 ${integrations.meter()}
 <div class="row wrap" role="group" aria-label="Console games in library"><small>In library</small>${consoles}</div>
 ${lib.warnings.map((w) => `<small>${q(w)}</small>`).join('')}
 ${setupFlow.discoveries(lib.apps, btn('setup-find', '', 'folder-plus', 'Emulator folders'))}
 <small>Some archives need to be extracted before play.</small></div>`,
    addmenu
  );
}
function reviewFiles(index) {
  let files = Object.entries(lib.review);
  if (!files.length) return scanResults();
  sourcePage = Math.max(0, Math.min(files.length - 1, index));
  let [id, path] = files[sourcePage];
  let hint = /\.pkg$/i.test(path)
    ? 'PlayStation 5'
    : /\.xvc$|MicrosoftGame\.config$/i.test(path)
      ? 'Xbox Series X|S'
      : lib.systems[0];
  show(
    'review',
    'Choose the platform',
    `<div class="stack"><small>File ${sourcePage + 1} of ${files.length}</small><div class="inset" style="overflow-wrap:anywhere">${q(path)}</div><p>Only add this file if you recognize it as a game.</p>
 ${select('classPlatform', lib.systems, hint)}<div class="row wrap">${btn('classify', id, 'check', 'Add to library', 'primary') + btn('review', sourcePage - 1, 'chevron-left', 'Previous') + btn('review', sourcePage + 1, 'chevron-right', 'Next')}</div></div>`,
    scanResults
  );
}
function addmenu() {
  show(
    'add',
    'Find games',
    `<div class="stack"><div class="inset stack"><h3>Scan game folders</h3><p>Choose one or more folders. Auto-detect finds Xbox Series X|S and PS5 games in mixed folders. Hub also looks for emulators.</p>
 ${btn('addFolder', '', 'folder-open', 'Choose folders…', 'primary')}
 <div class="row between">${select('platform', ['Auto-detect', ...lib.systems], 'Auto-detect')}<label style="flex-direction:row"><input type="checkbox" id="deep" checked>Include subfolders</label></div></div>
 <div class="options">${option('setup-find', '', 'cpu', 'Add emulator folders', 'Detect programs in other locations') + option('setup-start', '', 'sliders-horizontal', 'Library setup', 'Relink folders and choose emulators') + option('addLauncher', '', 'rocket', 'Add launcher', 'Windows app or shortcut') + option('add', '', 'file-plus-2', 'Choose individual files', 'Games, programs or shortcuts') + option('scan', '', 'refresh-cw', 'Rescan saved folders', lib.cfg.sources.length + ' selected locations') + option('matches', '', 'cpu', 'Emulators and cores', Object.keys(lib.review).length + ' files to review') + option('settings', 'Library', 'folders', 'Manage locations', 'View or unlink folders')}</div>
 ${lib.cfg.sources.map((s) => `<small class="ell">${q(s.path)} · ${q(s.platform || 'Auto-detect')}</small>`).join('')}</div>`
  );
}
function shots(g) {
  return [...(g.shots || []), ...(P.meta[g.id]?.shots || [])].filter(img);
}
function galleries(games) {
  let pics = games.flatMap((g) =>
    shots(g).map(
      (path) =>
        `<button class="shot" ${data('photo', path)} title="${q(nm(g))}"><img loading="lazy" src="${img(path)}"></button>`
    )
  );
  return pics.length
    ? `<div class="options">${pics.join('')}</div>`
    : '<p>Open a title’s Media tab to attach screenshots from your PC.</p>';
}
function inQuickLaunch(id) {
  const ids = displayTools.discIds(id);
  return P.dock.some((key) => ids.includes(key)) || quickItems().some((g) => ids.includes(g.id));
}
function details(id, t = 'Overview') {
  let g = byID[id];
  if (!g) return toast('This title is no longer in the library');
  if (displayTools.addon(g)) return displayTools.fileDetails(g);
  context = id;
  gameTab = t;
  let m = P.meta[id] || {},
    f = displayTools.favorite(g),
    inQuick = inQuickLaunch(id),
    h = P.hidden.includes(id);
  let ttl = nm(g);
  let body = `${integrations.banner(m)}<div class="detail">${cover(g)}<div class="stack"><small>${q(g.platform)} · ${q(extraTools.health(g))}</small><h2>${q(ttl)}</h2>${gameUpscaler.controls(g)}<div class="row wrap">${g.online ? btn('play', id, 'play', active[id]?.opening ? 'Check Dolphin' : active[id]?.owner === P.id ? 'Resume' : active[id] ? 'Switch player' : extraTools.needsSetup(g) ? 'Set up & launch' : 'Launch', 'primary') : btn('scan', '', 'refresh-cw', 'Rescan', 'primary')}${btn('fav', id, 'star', f ? 'Unfavorite' : 'Favorite') + btn('pin', id, inQuick ? 'pin-off' : 'pin', inQuick ? 'Remove from Quick launch' : 'Pin to Quick launch')}${displayTools.discButton(id)}</div></div></div>
 <div class="row filters wrap">${['Overview', 'Media', 'Activity', 'Achievements'].map((t) => btn('gameTab', t, '', t, t == gameTab ? 'active' : '')).join('')}</div>`;
  if (t == 'Overview')
    body += `<div class="stack">${!g.online ? '<p>Reconnect the game drive and rescan, or add the file from its current location.</p>' : ''}<p>${q(m.desc || g.summary)}</p>${m.notes ? `<div class="inset">${q(m.notes)}</div>` : ''}<small style="overflow-wrap:anywhere">${q(g.path)}</small><div class="options">${option('addTo', id, 'folder-plus', 'Collections') + option('edit', id, 'pencil', 'Edit details') + option('hide', id, h ? 'eye' : 'eye-off', h ? 'Restore to library' : 'Hide for this player') + (g.kind != 'app' ? option('link', 'time', 'clock', 'HowLongToBeat') + option('link', 'trailer', 'film', 'Find a trailer') : '') + (active[id]?.owner === P.id && !active[id]?.detached ? option('stop', id, 'square', 'Close window') : '')}</div></div>`;
  if (t == 'Overview' && g.kind != 'app') {
    let cp = checkpoints[id];
    body +=
      '<div class="options">' +
      (g.kind == 'rom'
        ? extraTools.entry(
            'health',
            id,
            'cpu',
            'Launch check',
            extraTools.health(g) + ' · Set a game override'
          )
        : '') +
      extraTools.entry(
        'backups',
        id,
        'archive',
        'Save & backup',
        m.automatic ? 'Automatic backups on' : 'Recovery and local backup'
      ) +
      '</div>';
    body += `<div class="inset row wrap" style="margin-top:1rem"><div class="grow"><b>Last save</b><p>${q(cp?.save ? cp.file + ' · ' + saveTime(cp.save) : 'Link a save if the game manages its own files.')}</p><small>${cp?.image ? (cp.capture ? 'Window preview' : 'Save image') : 'Game artwork'} · ${cp?.damaged ? 'Checkpoint damaged. Use Save & backup to recover a copy.' : cp?.incompatible ? 'Different core or version. Switch back or recover an earlier state.' : 'Use Continue in game for ordinary saves.'}</small></div>${btn('linkSave', id, 'folder-open', 'Link save') + btn('unlinkSave', id, 'rotate-ccw', 'Remove save link')}</div>`;
  }
  if (t == 'Media')
    body +=
      integrations.mediaPanel(g, m) +
      `<div class="stack"><div class="row wrap">${btn('art', id, 'image', 'Choose cover') + btn('findArt', id, 'search', 'Steam artwork') + btn('shots', id, 'images', 'Add screenshots') + (m.art ? btn('clearArt', id, 'rotate-ccw', 'Reset') : '')}</div>${galleries([g])}</div>`;
  if (t == 'Activity') body += activity(id);
  if (t == 'Achievements')
    body +=
      extraTools.achievements(g) +
      progressTools.panel(g) +
      `<p>Open your achievement service to view its progress. You can also keep a personal completion checklist here.</p><div class="row" style="margin:1rem 0">${btn('link', g.steam ? 'achievements' : 'steam', 'trophy', 'Steam') + btn('link', 'retro', 'medal', 'RetroAchievements')}</div><div class="stack">${(m.goals || []).map((o, i) => option('goal', i, o.done ? 'check-circle' : 'circle', o.text, '', o.done)).join('')}<div class="row"><input id="goal" maxlength="90" placeholder="New goal">${btn('addGoal', '', 'plus', 'Add')}</div></div>`;
  show('details', g.kind === 'app' ? 'App options' : 'Title details', body);
}
let toCollect = [];
function collect(ids) {
  if (!ids.length) return toast('Select at least one title');
  toCollect = ids;
  show(
    'collect',
    'Add to collections',
    `<div class="stack">${P.folders
      .map((f) =>
        option(
          'membership',
          f.id,
          'folder',
          f.name,
          ids.every((i) => f.ids.includes(i)) ? 'Selected · press to remove' : 'Add here',
          ids.every((i) => f.ids.includes(i))
        )
      )
      .join(
        ''
      )}${btn('newFolder', 'add', 'folder-plus', 'New collection') + btn('done', '', 'check', 'Done', 'primary')}</div>`
  );
}
function editFolder(id, add = false) {
  let f = P.folders.find((f) => f.id == id);
  editing = id;
  show(
    'folder',
    id ? 'Edit collection' : 'New collection',
    `<div class="stack"><label>Collection name<input id="name" maxlength="45" value="${q(f?.name)}" placeholder="Weekend games"></label>${btn('saveFolder', add ? 'add' : '', 'check', 'Save', 'primary') + (id ? btn('removeFolder', id, 'folder-minus', 'Remove collection') : '')}</div>`
  );
}
function search() {
  show(
    'search',
    'Search library',
    `<div class="stack"><input id="search" aria-label="Search library" autocomplete="off" value="${q(query)}" maxlength="80" placeholder="Game, platform or note">${btn('results', '', 'search', 'Search', 'primary')}</div>`
  );
  $('#search').focus();
  if (lastPad) api('keyboard');
}
function storageIssue(title, error, advice, restore) {
  const reason = error?.message || String(error || 'Windows could not complete the operation.');
  const next =
    /not enough space|disk full|insufficient.*space|low on disk|not enough.*disk|out of space/i.test(
      reason
    )
      ? 'Check the free space on the destination and on the Windows drive used for temporary files. Free space before trying again.'
      : /access.*denied|permission|being used by another process/i.test(reason)
        ? 'Close other programs using the file. Check that you have permission to read and write in this folder.'
        : advice;
  show(
    'storageIssue',
    title,
    `<div class="stack"><div role="alert" style="overflow-wrap:anywhere">${q(reason)}</div><p>${q(next)}</p>${btn('back', '', 'arrow-left', 'Back', 'primary')}</div>`,
    restore
  );
  focusItem(dialog.querySelector('.stack [data-a=back]'));
}
function returnToSources(path) {
  settings('Library');
  const previous = [...dialog.querySelectorAll('[data-a=unlink]')].find((b) => b.dataset.v === path);
  const item = previous || dialog.querySelector('[data-a=addmenu]');
  if (item) focusItem(item);
}
async function rescan(op = 'scan', params = {}) {
  let old = modal,
    owner = P?.id;
  if (op == 'scan') toast('Scanning game folders…');
  let fresh;
  try {
    fresh = await api(op, params);
  } catch (e) {
    if (owner !== P?.id || old !== modal) return;
    if (!['scan', 'add', 'addFolder', 'source'].includes(op)) throw e;
    return storageIssue(
      'Couldn’t refresh the game library',
      e,
      'Check that the game drive is connected and its folders open in File Explorer. Then rescan the library.',
      () => {
        settings('Library');
        focusItem(dialog.querySelector('[data-a=scan]'));
      }
    );
  }
  if (!fresh || owner !== P?.id) return;
  if (op === 'addLauncher' && launchPage.active()) {
    const added = fresh.games.filter((g) => g.platform === 'Launchers' && !byID[g.id]);
    setLib(fresh);
    refreshResume();
    if (added.length) launchPage.add(...added.map((g) => g.id));
    else render();
    return;
  }
  if (['scan', 'addFolder', 'add', 'classify'].includes(op)) {
    scannedSystems = new Set(
      fresh.games
        .filter(
          (g) =>
            g.kind === 'rom' &&
            g.online &&
            !P.hidden.includes(g.id) &&
            (!byID[g.id]?.online || byID[g.id].platform !== g.platform)
        )
        .map((g) => g.platform)
    );
  }
  setLib(fresh);
  refreshResume();
  close();
  render();
  if (['scan', 'addFolder', 'classify', 'add', 'source'].includes(op)) integrations.scan();
  const titles = displayTools.group(shown(), true);
  toast(titles.length + ' titles · ' + titles.filter((x) => x.online).length + ' available');
  if (op == 'addLauncher') {
    classicGroup = 1;
    classicIndex = 0;
    go('Home');
    toast('Launcher added to Quick launch');
    return;
  }
  if (op === 'addFolder' || op === 'scan' || (op === 'add' && scannedSystems.size)) scanResults();
  else if (op == 'classify') reviewFiles(sourcePage);
  else if (op == 'usePlayer') {
    config(params.system);
    toast('Emulator selected for ' + params.system);
  } else if (op == 'unlink') returnToSources();
  else if (old == 'settings') settings();
  else if (op == 'player') settings('Emulators');
  else if (op == 'add') go('Library');
}
function beep() {
  if (!P?.sfx) return;
  try {
    let c = (audioCtx ??= new AudioContext()),
      o = c.createOscillator(),
      g = c.createGain();
    o.connect(g);
    g.connect(c.destination);
    o.frequency.value = 620;
    g.gain.value = 0.025;
    g.gain.exponentialRampToValueAtTime(0.0001, c.currentTime + 0.08);
    o.start();
    o.stop(c.currentTime + 0.085);
  } catch {}
}
async function act(a, v = '') {
  if (!P) return picker.handle(a, v);
  if (picker.locked()) return;
  if (quickLaunch.handle(a, v) || progressTools.handle(a, v) || displayTools.handle(a, v)) return;
  if (a.startsWith('credit-')) return credits.run(a.slice(7), v);
  if (a.startsWith('connect-')) return integrations.run(a.slice(8), v);
  if (a.startsWith('home-')) return homeLayout.handle(a.slice(5), v);
  if (a.startsWith('media-')) return media.handle(a.slice(6), v);
  if (a.startsWith('extra-')) return extraTools.run(a.slice(6), v);
  if (a.startsWith('setup-')) return setupFlow.run(a.slice(6), v);
  if (a.startsWith('rom-')) return romOrganiser.run(a.slice(4), v);
  if (a.startsWith('fw-')) return firmwarePanel.run(a.slice(3), v);
  if (a === 'exportFolders') {
    if (await api(a)) toast('Game folder map exported');
    return;
  }
  let g = byID[v],
    m = () => (P.meta[context] ??= {}),
    fld = P.folders.find((x) => x.id == v),
    title = byID[context] ? nm(byID[context]) : '';
  switch (a) {
    case 'checkUpdate':
      return updates.check();
    case 'installUpdate':
      return updates.install();
    case 'openPackage':
      return api('openPackage');
    case 'classicGroup':
      return classicSelect(+v);
    case 'cancelNext':
      return close();
    case 'back':
      return back();
    case 'done':
      close();
      render();
      return;
    case 'close':
      if (modal === 'quick') close();
      return api(a);
    case 'min':
      if (modal === 'quick') close();
      return api(a);
    case 'pad':
      return api('companion');
    case 'transport':
      return api(a, { key: v });
    case 'link':
      return api('link', { key: v, title, game: byID[context]?.steam || '' });
    case 'full':
      if (modal === 'quick') close();
      full = await api('full');
      render();
      if (modal == 'settings') settings();
      return;
    case 'platform':
      go('Library', v);
      fromHome = true;
      return;
    case 'nav':
      return go(v);
    case 'romMenu':
      return romFolderMenu(v || 'games', romFolderView);
    case 'romInfo':
      return romFolderInfo(v);
    case 'romOpen':
      setPage('Library', v);
      romFolderView = v;
      return render(true);
    case 'filter':
      return go('Library', v);
    case 'folder':
      return go('Library', 'All', v);
    case 'settings':
      return settings(v || settingsTab);
    case 'quick':
      return quick();
    case 'vibeGuide':
      close();
      return api('guide');
    case 'profiles':
      return profiles();
    case 'search':
      return search();
    case 'results':
      return go('Library', 'All', '', $('#search').value.trim());
    case 'leaveProfile':
      return picker.leave();
    case 'steamLibrary':
      return api('steamLibrary');
    case 'reviewSteam':
      return picker.confirmSteam(v);
    case 'retryJobs':
      return picker.leave('retry');
    case 'skipJobs':
      return picker.leave('skip');
    case 'launcher':
      return picker.launcher(active[v]);
    case 'showDolphin':
    case 'cancelDolphin':
    case 'clearDolphin':
    case 'confirmClearDolphin': {
      const s = active[v];
      if (!s?.opening || s.key !== dialog.dataset.launchKey || s.owner !== P.id) {
        close();
        render();
        return;
      }
      if (a === 'clearDolphin')
        return show(
          'clearLaunch',
          'Clear failed launch?',
          `<div class="stack">
    <p>Only continue if no game started. VibeHub will stop tracking this launch. Dolphin will stay open and no checkpoint will be made.</p>
    ${btn('back', '', '', 'Go back') + btn('confirmClearDolphin', v, 'x', 'Clear failed launch')}</div>`,
          () => picker.launcher(s)
        );
      const startup = a === 'showDolphin' ? 'show' : a === 'cancelDolphin' ? 'cancel' : 'clear';
      await api('stop', {
        game: v,
        owner: P.id,
        session: s.key,
        startup,
        confirmed: startup === 'clear',
      });
      if (dialog.dataset.launchKey === s.key && ['dolphinLaunch', 'clearLaunch'].includes(modal))
        close();
      return;
    }
    case 'confirmExit':
      return picker.confirmExit(v);
    case 'color':
      P.color = v;
      save();
      render();
      settings();
      return;
    case 'bulk':
      bulk = !bulk;
      selected.clear();
      render();
      return;
    case 'selectAll':
      selected = new Set(results().map((g) => g.id));
      render();
      return;
    case 'batchHide':
    case 'batchFav':
    case 'batchOut':
      if (!selected.size) return toast('Select at least one title');
      for (let id of selected) {
        if (a == 'batchHide') {
          if (P.hidden.includes(id) != (filter != 'Hidden')) flip(P.hidden, id);
        }
        if (a == 'batchFav' && !P.fav.includes(id)) P.fav.push(id);
        if (a == 'batchOut') fld.ids = fld.ids.filter((x) => x != id);
      }
      bulk = false;
      selected.clear();
      break;
    case 'linkSave':
    case 'unlinkSave': {
      if (await api('linkSave', { game: v, owner: P.id, clear: a == 'unlinkSave' })) {
        const info = await api('resumeMeta', {
          owner: P.id,
          ids: [v],
          capture: P.previews !== false,
        });
        Object.assign(checkpoints, info);
        render();
        details(v);
        toast(
          a == 'linkSave'
            ? 'Save linked. The game’s save location is unchanged.'
            : 'Save link removed'
        );
      }
      return;
    }
    case 'resume':
      focusId = v;
      resumeFocus = true;
      if (!isLive(g) && (!g.online || (g.kind == 'rom' && !extraTools.handler(g))))
        return details(v);
      return act('continue', v);
    case 'game':
      focusId = v;
      if (bulk) {
        if (selected.has(v)) selected.delete(v);
        else selected.add(v);
        render();
        return;
      }
      if (!g.online) return details(v);
      return act('play', v);
    case 'continue':
    case 'play':
      return extraTools.launch(g, a === 'continue');
    case 'stop':
      return show(
        'confirm',
        'Close this window?',
        `<div class="stack"><p>Save your progress in the game first. Vibe will ask the app to close normally.</p>${btn('back', '', '', 'Cancel') + btn('confirmStop', v, 'square', 'Request close', 'primary')}</div>`
      );
    case 'confirmStop': {
      let response = await api('stop', { game: v, owner: P.id, session: active[v]?.key });
      close();
      if (response === 'manual') toast('Save and quit in the game.');
      return;
    }
    case 'random': {
      let choices = (tab == 'Library' ? results() : displayTools.group(shown())).filter(
          (g) => g.online && !displayTools.addon(g)
        ),
        games = choices.filter((g) => g.kind != 'app');
      if (games.length) choices = games;
      if (!choices.length) return toast('No available titles in this view');
      return details(choices[Math.floor(Math.random() * choices.length)].id);
    }
    case 'details':
      return details(v);
    case 'upscaler':
      return gameUpscaler.open(byID[v]);
    case 'setUpscale':
      return gameUpscaler.select(v);
    case 'gameTab':
      return details(context, v);
    case 'fav':
    case 'pin':
    case 'hide': {
      let target = a == 'fav' ? P.fav : a == 'pin' ? P.dock : P.hidden;
      let on;
      if (a === 'pin') {
        on = !inQuickLaunch(v);
        displayTools.setQuickPin(v, on);
      } else if (a === 'fav' && displayTools.favorite(g)) {
        const ids = displayTools.discIds(v);
        P.fav = P.fav.filter((id) => !ids.includes(id));
        on = false;
      } else if (a === 'hide' && displayTools.parts(g)) {
        P.hidden.push(...displayTools.discIds(v));
        on = true;
      } else {
        flip(target, v);
        on = target.includes(v);
      }
      save();
      render();
      if (a == 'hide') close();
      else if (modal == 'details') details(v, gameTab);
      toast(
        a == 'fav'
          ? on
            ? 'Added to favorites'
            : 'Removed from favorites'
          : a == 'pin'
            ? on
              ? 'Pinned to Quick launch'
              : 'Removed from Quick launch'
            : on
              ? 'Hidden for ' + P.name
              : 'Restored'
      );
      return;
    }
    case 'newFolder':
      return editFolder('', v == 'add');
    case 'editFolder':
      return editFolder(v);
    case 'addTo':
      return collect(v ? [v] : [...selected]);
    case 'membership':
      if (toCollect.every((i) => fld.ids.includes(i)))
        fld.ids = fld.ids.filter((i) => !toCollect.includes(i));
      else fld.ids = [...new Set([...fld.ids, ...toCollect])];
      save();
      render();
      collect(toCollect);
      return;
    case 'saveFolder': {
      let name = $('#name').value.trim();
      if (!name) return toast('Enter a collection name');
      let f = P.folders.find((x) => x.id == editing);
      if (f) f.name = name;
      else P.folders.push({ id: uid(), name, ids: v == 'add' ? [...toCollect] : [] });
      close();
      toast('Collection saved');
      break;
    }
    case 'removeFolder':
      return show(
        'confirm',
        'Remove this collection?',
        `<div class="stack"><p>All games stay in your library.</p>${btn('back', '', '', 'Cancel') + btn('confirmRemove', v, 'folder-minus', 'Remove collection')}</div>`
      );
    case 'confirmRemove':
      P.folders = P.folders.filter((x) => x.id != v);
      save();
      go('Collections');
      return;
    case 'zoom':
      P.cols = Math.min(10, Math.max(3, P.cols + +v));
      page = 0;
      break;
    case 'page':
      page = Math.max(0, page + +v);
      render(true);
      return;
    case 'xboxButton':
      return buttonPrefs.sync(v);
    case 'toggle':
      if (v == 'start') {
        await api('startup', { v: !appStart });
        appStart = !appStart;
      } else if (v == 'padStart') padStart = await api('padStart', { v: !padStart });
      else if (v == 'launchFull') launchFull = await api('launchFull', { v: !launchFull });
      else if (v == 'full') return act('full');
      else if (v == 'sfx' || v == 'askOnReturn') P[v] = !P[v];
      else if (v === 'retroFullscreen' || v === 'emulatorUpscaling') P[v] = P[v] === false;
      else if (v === 'autoState' && extraTools.liveSettings()) return;
      else if (v == 'previews' || v == 'autoState') {
        P[v] = P[v] === false;
        if (v == 'previews') await api('previewSetting', { owner: P.id, capture: P[v] });
        refreshResume();
        render();
      } else return rescan('source', { system: v, v: !lib.cfg[v] });
      save();
      settings();
      if (lastPad) dialog.querySelector('button[data-a="toggle"][data-v="' + v + '"]')?.focus();
      return;
    case 'wall':
    case 'resetWall':
    case 'music': {
      let file =
        a == 'resetWall'
          ? ['']
          : await api(a == 'music' ? 'music' : 'art', { wallpaper: a == 'wall' });
      if (!file?.length) return;
      if (a == 'music') {
        P.music = file[0];
        music(true);
      } else P.wall = file[0];
      save();
      render();
      if (modal == 'quick') quick();
      if (modal == 'settings') settings();
      return;
    }
    case 'musicToggle':
      music($('#audio').paused);
      return;
    case 'backup':
      return show(
        'exportPlayer',
        'Export ' + P.name + '’s profile?',
        `<div class="stack"><p>Includes activity, preferences, artwork and music. Game saves, links, emulator settings and your PIN stay on this device.</p>${btn('exportPlayer', '', 'archive', 'Choose destination', 'primary') + extraTools.button('addons', '', 'folder', 'Back up game saves separately')}</div>`,
        () => settings('System')
      );
    case 'exportPlayer':
      await save();
      await api('backup');
      return settings('System');
    case 'restore':
      return show(
        'confirmRestore',
        'Restore this player?',
        `<div class="stack"><p>Restore ${q(P.name)}’s profile and imported media. Game progress stays separate. Verify your archive in a spare profile before relying on it.</p>${btn('back', '', '', 'Cancel') + btn('chooseRestore', '', 'archive-restore', 'Choose backup')}</div>`,
        () => settings('System')
      );
    case 'chooseRestore': {
      let restored = await api('restore');
      if (restored) {
        useDb(restored);
        go('Home');
      }
      return;
    }
    case 'matches':
      return scanResults();
    case 'review':
      return reviewFiles(+v);
    case 'classify':
      return rescan('classify', { game: v, system: $('#classPlatform').value });
    case 'installPlayer':
      return setupFlow.install(configSystem, v);
    case 'usePlayer':
      return rescan('usePlayer', { system: configSystem, key: v });
    case 'scan':
    case 'addLauncher':
    case 'add':
      return rescan(a);
    case 'addFolder':
      return rescan(a, {
        system: $('#platform').selectedIndex ? $('#platform').value : '',
        deep: $('#deep').checked,
      });
    case 'unlink':
      return show(
        'unlink',
        'Unlink for all players?',
        `<div class="stack"><p>This removes the location from everyone’s library. Your files stay on disk.${lib.cfg.sources.some((s) => s.path === v) ? " Your profile keeps its history if a matching copy is found in another game folder." : ""}</p><small style="overflow-wrap:anywhere">${q(v)}</small>${btn('back', '', '', 'Cancel') + btn('unlinkAll', v, 'folder-minus', 'Unlink for everyone')}</div>`,
        () => returnToSources(v)
      );
    case 'unlinkAll':
      return rescan('unlink', { path: v });
    case 'addmenu':
      return addmenu();
    case 'playerConfig':
      return openEmulator(v || $('#system').value);
    case 'exe':
    case 'args':
      return rescan('player', { system: v, browse: a == 'exe', args: $('#args').value });
    case 'edit':
      return show(
        'edit',
        'Edit title',
        `<div class="stack"><label>Title<input id="name" value="${q(title)}" maxlength="140"></label><label>Description<textarea id="desc" rows="4">${q(m().desc || g.summary)}</textarea></label><label>Personal notes<textarea id="notes" rows="3">${q(m().notes)}</textarea></label>${btn('editSave', v, 'check', 'Save', 'primary')}</div>`,
        () => details(v)
      );
    case 'editSave':
      Object.assign(m(), {
        name: $('#name').value.trim(),
        desc: $('#desc').value.trim(),
        notes: $('#notes').value.trim(),
      });
      save();
      render();
      details(v);
      return;
    case 'goal':
    case 'addGoal': {
      let list = (m().goals ??= []);
      if (a == 'addGoal') {
        let t = $('#goal').value.trim();
        if (t) list.push({ text: t, done: false });
      } else list[v].done = !list[v].done;
      save();
      details(context, 'Achievements');
      return;
    }
    case 'gallery':
      context = '';
      return show('gallery', 'Screenshot gallery', galleries(shown()));
    case 'photo':
      return show(
        'photo',
        'Screenshot',
        `<img style="width:100%;max-height:70vh;object-fit:contain" src="${img(v)}">`,
        () => (context ? details(context, 'Media') : act('gallery'))
      );
    case 'art':
    case 'shots':
    case 'clearArt': {
      let files = a == 'clearArt' ? [''] : await api(a);
      if (!files) return;
      if (a == 'shots') m().shots = [...(m().shots || []), ...files];
      else {
        m().art = files[0];
        delete m().coverSource;
      }
      save();
      render();
      details(v, 'Media');
      return;
    }
    case 'findArt':
      return show(
        'lookup',
        'Search Steam artwork',
        `<div class="stack"><p>Search sends this title to the Steam store.</p><input id="artName" value="${q(title)}">${btn('artResults', '', 'search', 'Search Steam', 'primary')}<div id="artResults" class="options"></div></div>`,
        () => details(context, 'Media')
      );
    case 'artResults': {
      let box = $('#artResults');
      box.textContent = 'Searching…';
      try {
        let r = await api('searchArt', { title: $('#artName').value });
        box.innerHTML = r?.length
          ? r
              .map((x) => option('getArt', x.id, 'image', x.name, 'Import cover and description'))
              .join('')
          : 'No matches';
      } catch {
        box.textContent = 'The Steam store is unavailable.';
      }
      return;
    }
    case 'getArt': {
      let obj = m(),
        id = context;
      toast('Fetching artwork…');
      let result = await api('getArt', { game: v });
      Object.assign(obj, result);
      obj.coverSource = 'Steam';
      save();
      render();
      if (modal == 'lookup' && id == context) details(context, 'Media');
      return;
    }
  }
  save();
  render();
}
// Share one secondary action across shelves, library, classic menus and Media.
const tileInput = (() => {
  const selector =
    'main button[data-a="game"],main button[data-a="media-open"],main button[data-a="resume"]';
  const duration = 550;
  let held = null,
    blockClick = false;
  function item(target) {
    if (!P || modal || picker.locked()) return null;
    const tile = target?.closest?.(selector);
    if (!tile || tile.disabled || !tile.isConnected) return null;
    return (tile.dataset.a === 'media-open' ? media.find(tile.dataset.v) : byID[tile.dataset.v])
      ? tile
      : null;
  }
  function cancel() {
    if (!held) return;
    clearTimeout(held.timer);
    held.tile.classList.remove('holding-options');
    held = null;
  }
  function options(button, full = false) {
    const tile = item(button);
    if (!tile) return;
    cancel();
    if (!full && (quickLaunch.isItem(tile) || launchPage.isChoice(tile)))
      return quickLaunch.menu(tile);
    tile.focus({ preventScroll: true });
    const id = tile.dataset.v;
    if (tile.dataset.a === 'media-open') return media.handle('options', id);
    focusId = id;
    details(id);
  }
  function begin(tile, source, e) {
    cancel();
    if (!tile || bulk) return false;
    const h = (held = { tile, source, id: e?.pointerId, x: e?.clientX, y: e?.clientY, player: P });
    tile.classList.add('holding-options');
    h.timer = setTimeout(() => {
      if (held !== h) return;
      cancel();
      if (P !== h.player || document.hidden || item(tile) !== tile) return;
      if (source === 'pointer') blockClick = true;
      else if (document.activeElement !== tile) return;
      options(tile);
    }, duration);
    return true;
  }
  function release(source) {
    if (held?.source !== source) return;
    const { tile, player } = held;
    cancel();
    if (player === P && document.activeElement === tile && item(tile) === tile) tile.click();
  }
  function pad(phase) {
    if (phase === 'down') {
      lastPad = true;
      document.body.classList.add('padmode');
      if (!begin(item(document.activeElement), 'pad')) control('a');
    } else if (phase === 'up') release('pad');
    else if (held?.source === 'pad') cancel();
  }
  document.addEventListener(
    'pointerdown',
    (e) => {
      if (!e.isPrimary) {
        cancel();
        return;
      }
      blockClick = false;
      cancel();
      if (e.button === 0) begin(item(e.target), 'pointer', e);
    },
    true
  );
  document.addEventListener(
    'pointermove',
    (e) => {
      if (
        held?.source === 'pointer' &&
        e.pointerId === held.id &&
        Math.hypot(e.clientX - held.x, e.clientY - held.y) > 10
      ) {
        blockClick = true;
        cancel();
      }
    },
    true
  );
  function endPointer(e) {
    if (held?.source === 'pointer' && held.id === e.pointerId) cancel();
  }
  document.addEventListener('pointerup', endPointer, true);
  document.addEventListener('pointercancel', endPointer, true);
  document.addEventListener(
    'dragstart',
    (e) => {
      if (blockClick && !held && modal) {
        e.preventDefault();
        return;
      }
      if (held?.source === 'pointer') {
        blockClick = true;
        cancel();
      }
    },
    true
  );
  document.addEventListener(
    'scroll',
    () => {
      if (held?.source === 'pointer') {
        blockClick = true;
        cancel();
      }
    },
    true
  );
  // A long touch may synthesize a click on the newly opened dialog.
  document.addEventListener(
    'click',
    (e) => {
      if (blockClick && e.detail !== 0) {
        e.preventDefault();
        e.stopImmediatePropagation();
        blockClick = false;
      }
    },
    true
  );
  document.addEventListener('contextmenu', (e) => {
    e.preventDefault();
    const tile = item(e.target);
    if (!tile) return;
    blockClick = true;
    options(tile);
  });
  document.addEventListener(
    'keydown',
    (e) => {
      if (e.key !== 'Enter' && e.key !== ' ') {
        cancel();
        return;
      }
      if (e.altKey || e.ctrlKey || e.metaKey) return;
      if (e.repeat && keyHeld === e.key) {
        e.preventDefault();
        e.stopImmediatePropagation();
        return;
      }
      const tile = item(e.target);
      if (!tile || bulk || e.repeat) return;
      e.preventDefault();
      e.stopImmediatePropagation();
      keyHeld = e.key;
      begin(tile, 'keyboard');
    },
    true
  );
  let keyHeld = '';
  document.addEventListener(
    'keyup',
    (e) => {
      if (keyHeld !== e.key) return;
      e.preventDefault();
      e.stopImmediatePropagation();
      keyHeld = '';
      release('keyboard');
    },
    true
  );
  document.addEventListener(
    'focusin',
    (e) => {
      if (held && held.tile !== e.target) cancel();
    },
    true
  );
  window.addEventListener('blur', () => {
    keyHeld = '';
    cancel();
  });
  document.addEventListener('visibilitychange', cancel);
  return { pad, cancel, options, item };
})();

document.addEventListener('click', (e) => {
  if (picker.locked()) return;
  if (modal && e.target !== overlay && !dialog.contains(e.target)) return;
  if (e.target === overlay) return back();
  if (modal === 'setup' && !dialog.contains(e.target)) return;
  const b = e.target.closest('[data-a]');
  if (!b) return;
  beep();
  act(b.dataset.a, b.dataset.v);
});
document.addEventListener('change', (e) => {
  let el = e.target,
    v = el.value,
    id = el.id;
  if (id == 'filter') return go('Library', v);
  if (['menu', 'sort', 'layout', 'rows', 'columns', 'view'].includes(id)) {
    P[id == 'view' ? 'layout' : id == 'columns' ? 'cols' : id] = ['rows', 'columns'].includes(id)
      ? +v
      : v;
    page = 0;
    save();
    render();
    if (modal == 'settings') settings();
  }
});
document.addEventListener('dragstart', (e) => {
  let b = e.target.closest('.tile');
  if (
    b &&
    (launchPage.active() || tab === 'Media' || (tab === 'Home' && !quickLaunch.isItem(b)) || modal)
  ) {
    e.preventDefault();
    return;
  }
  if (b) {
    drag = b.dataset.v;
    e.dataTransfer.setData('text/plain', drag);
  }
});
document.addEventListener('dragover', (e) => {
  if (drag) e.preventDefault();
});
document.addEventListener('dragend', () => {
  drag = '';
  redrawStartup();
});
document.addEventListener('drop', (e) => {
  e.preventDefault();
  let t = e.target.closest('.tile');
  if (!t || !drag || t.dataset.v == drag || (tab === 'Home' && !quickLaunch.isItem(t))) return;
  let key = P.layout + P.cols,
    order =
      tab == 'Home'
        ? quickLaunch.tiles().map((x) => x.dataset.v)
        : [...new Set([...results().map((x) => x.id), ...G.map((g) => g.id)])];
  let dest = order.indexOf(t.dataset.v);
  if (dest < 0 || !order.includes(drag)) return;
  order.splice(order.indexOf(drag), 1);
  order.splice(dest, 0, drag);
  if (tab == 'Home') displayTools.setDockOrder(order);
  else {
    P.orders[key] = order;
    P.sort = 'Default';
  }
  drag = '';
  save();
  render();
});
function control(k) {
  tileInput.cancel();
  const el = document.activeElement,
    id = ['game', 'resume'].includes(el?.dataset?.a) ? el.dataset.v : '';
  lastPad = true;
  document.body.classList.add('padmode');
  if (!P) return picker.control(k);
  if (picker.locked()) return;
  if (
    launchPage.control(k) ||
    quickLaunch.control(k) ||
    progressTools.control(k) ||
    displayTools.control(k)
  )
    return;
  if (credits.navigate(k, el)) return;
  if (modal === 'mediaControls' && k === 'menu') return media.handle('command', 'resume');
  if (k == 'b') return back();
  if (
    !modal &&
    tab == 'Home' &&
    classicMode() &&
    ['left', 'right', 'up', 'down'].includes(k) &&
    !el.closest('header,footer')
  )
    return classicMove(k);
  if (['lt', 'rt'].includes(k) && el.matches('select')) {
    el.selectedIndex =
      (el.selectedIndex + (k == 'rt' ? 1 : -1) + el.options.length) % el.options.length;
    el.dispatchEvent(new Event('change', { bubbles: true }));
    document.getElementById(el.id)?.focus();
    return;
  }
  if (media.navigateChoices(k)) return;
  if (!modal && tab === 'Media') {
    const first = $main.querySelector('.stream-grid button');
    if (k === 'up' && el.closest('.stream-grid') && el.offsetTop === first?.offsetTop)
      return focusItem($main.querySelector('[data-a=media-choices]'));
    if (k === 'down' && first && el.closest('.media-bar')) return focusItem(first);
  }
  // Stay on the same row when a nearby diagonal button is closer than the next column.
  if (
    (k === 'left' || k === 'right') &&
    el.matches('.detail .options > button, [data-a=setUpscale]')
  ) {
    const next = k === 'left' ? el.previousElementSibling : el.nextElementSibling;
    if (next && next.offsetTop === el.offsetTop) return focusItem(next);
  }
  if (['right', 'left', 'up', 'down'].includes(k)) return move(k);
  if (k == 'a') {
    if (el.matches('input:not([type=checkbox]),textarea')) {
      api('keyboard');
      return;
    }
    if (el.matches('select')) {
      el.selectedIndex = (el.selectedIndex + 1) % el.options.length;
      el.dispatchEvent(new Event('change', { bubbles: true }));
      document.getElementById(el.id)?.focus();
      return;
    }
    if (el.matches('button,input') && (!modal || dialog.contains(el))) el.click();
    else move('down');
    return;
  }
  if (modal) {
    if (k == 'x' && modal == 'details') act('fav', context);
    if (k == 'lb' || k == 'rb') {
      let list = $$('.dialog .filters button'),
        i = list.findIndex((b) => b.classList.contains('active'));
      if (i >= 0) list[(i + (k == 'rb' ? 1 : -1) + list.length) % list.length].click();
    }
    return;
  }
  if (el?.dataset?.a === 'media-open' && ['x', 'y'].includes(k))
    return media.handle(k === 'x' ? 'pin' : 'options', el.dataset.v);
  if (k == 'x' && id) act('fav', id);
  if (k == 'y') {
    if (tileInput.item(el)) tileInput.options(el, true);
    else if (el.dataset.a === 'quickMore') el.click();
    else act('profiles');
  }
  if (k == 'lb' || k == 'rb')
    go(
      tabs[
        (tabs.findIndex((t) => t[0] == tab) + (k == 'rb' ? 1 : tabs.length - 1)) % tabs.length
      ][0]
    );
  if (k == 'view') search();
  if (k == 'menu') quick();
  if (k == 'lt' || k == 'rt') {
    let v = k == 'rt' ? 1 : -1;
    if (P.layout == 'Pages' && tab == 'Library') act('page', v);
    else $main.scrollBy({ top: v * $main.clientHeight * 0.72 });
  }
}
document.addEventListener('focusin', (e) => {
  if (modal || !P) return;
  if (launchPage.active()) return launchPage.focused(e.target);
  const service = e.target.dataset?.a === 'media-open';
  if (tab === 'Home') {
    const labels = $$('footer .legend');
    const more = e.target.dataset?.a === 'quickMore',
      onRow = quickLaunch.isItem(e.target);
    if (labels[2]) {
      labels[2].hidden = more;
      const key = labels[2].firstElementChild;
      key.dataset.padkey = onRow ? 'Hold A' : 'X';
      key.textContent = padGuide.label(key.dataset.padkey);
      labels[2].lastChild.textContent = onRow
        ? 'Menu'
        : service
          ? P.dock.includes(e.target.dataset.v)
            ? 'Unpin'
            : 'Pin'
          : 'Favorite';
    }
    if (labels[3]) labels[3].hidden = more;
    if (labels[3])
      labels[3].lastChild.textContent =
        service || byID[e.target.dataset?.v]?.kind === 'app' ? 'Options' : 'Details';
  }
  if (tab !== 'Home') return;
  const row = homeRow(e.target);
  if (row) homeFocus.set(row.key, { id: e.target.dataset.v, x: centerX(e.target) });
  resumeFocus = e.target.classList.contains('resume-card');
  if (resumeFocus) {
    focusId = e.target.dataset.v;
    lastPlatform = '';
  }
  if (e.target.classList.contains('platform')) lastPlatform = e.target.dataset.v;
  if (e.target.classList.contains('tile')) {
    focusId = e.target.dataset.v;
    lastPlatform = '';
  }
});
document.addEventListener('pointerdown', (e) => {
  let pick = e.target.closest('.pick');
  if (pick) classicIndex = +pick.dataset.index;
  lastPad = false;
  document.body.classList.remove('padmode');
});
bindBackNavigation(() => {
  tileInput.cancel();
  back();
});
document.addEventListener('keydown', (e) => {
  if (e.defaultPrevented) return;
  if (picker.locked()) {
    e.preventDefault();
    return;
  }
  if (!P && picker.pinKey(e)) return;
  if (modal && e.key === 'Tab') {
    e.preventDefault();
    cycleDialogFocus(e.shiftKey);
    return;
  }
  if (e.key == 'F11') {
    e.preventDefault();
    act('full');
    return;
  }
  if (e.target.matches('input,textarea,select')) {
    if (e.key == 'Enter' && e.target.matches('input')) {
      let a = {
        profile: 'savePlayer',
        search: 'results',
        lookup: 'artResults',
        catalogue: 'connect-lookup',
        details: 'addGoal',
        folder: 'saveFolder',
        edit: 'editSave',
      }[modal];
      if (a) {
        e.preventDefault();
        dialog.querySelector('[data-a="' + a + '"]')?.click();
      }
    }
    return;
  }
  if (!modal && e.target.matches('.landing .track > button') && ['Home', 'End'].includes(e.key)) {
    e.preventDefault();
    return focusItem(
      e.target.parentElement[e.key === 'Home' ? 'firstElementChild' : 'lastElementChild']
    );
  }
  if (e.key.startsWith('Arrow')) {
    e.preventDefault();
    control(e.key.slice(5).toLowerCase());
  }
  if (P && !modal && (e.key == '/' || (e.ctrlKey && e.key.toLowerCase() == 'f'))) {
    e.preventDefault();
    search();
  }
  if (['x', 'y'].includes(e.key.toLowerCase())) control(e.key.toLowerCase());
});
// Publish new data immediately. Keep menus, edits and controller focus intact.
let startupRedraw = false;
function redrawStartup() {
  if (!startupRedraw || modal || drag || !P) return;
  startupRedraw = false;
  if (tab === 'Media' || launchPage.active()) return;
  render();
  refreshResume();
}
function startupResult(d) {
  if (!P || d.owner !== P.id || !lib?.refreshing) return;
  const changed = d.startupLibrary && JSON.stringify(G) !== JSON.stringify(d.startupLibrary.games);
  if (d.startupLibrary) setLib(d.startupLibrary);
  else {
    lib.refreshing = false;
    lib.checkOnLaunch = true;
    toast(
      'Couldn’t refresh the library. Your saved games are still listed. Try Rescan in Settings.'
    );
  }
  // Refresh just the views that were waiting for emulator detection. Keep
  // typed arguments, the selected platform, scroll position and focused button.
  const el = document.activeElement,
    top = dialog.scrollTop;
  const args = $('#args'),
    system = $('#system');
  const selection = args && [args.value, args.selectionStart, args.selectionEnd];
  if (modal === 'details' && byID[context] && gameTab === 'Overview') details(context, gameTab);
  else if (modal === 'config') config(configSystem);
  else if (modal === 'launchSetup') extraTools.refreshLaunchSetup();
  else if (modal === 'installLibrary' || modal === 'installSettings') recommendedInstalls(modal);
  else if (modal === 'settings' && ['Library', 'Emulators'].includes(settingsTab)) settings();
  if (el && !el.isConnected) {
    if (selection && $('#args')) {
      $('#args').value = selection[0];
      $('#args').setSelectionRange(selection[1], selection[2]);
    }
    if (system && $('#system')) $('#system').value = system.value;
    const target = el.id
      ? document.getElementById(el.id)
      : [...dialog.querySelectorAll('[data-a]')].find(
          (b) => b.dataset.a === el.dataset.a && b.dataset.v === el.dataset.v
        );
    target?.focus({ preventScroll: true });
    dialog.scrollTop = top;
  }
  if (changed || filter === 'Ready' || tab === 'Collections') {
    startupRedraw = true;
    redrawStartup();
  }
}
window.receive = (d) => {
  if (d.startupLibrary || d.startupFailed) return startupResult(d);
  if (d.emulatorProgress) return setupFlow.progress(d.emulatorProgress);
  if (d.guideHome && d.guideHome === P?.id && !picker.locked()) {
    setPage('Home');
    lastPlatform = '';
    focusId = '';
    resumeFocus = true;
    lastPad = true;
    classicGroup = 0;
    classicIndex = 0;
    document.body.classList.add('padmode');
    render(true);
    refreshResume();
    return;
  }
  if (d.guideGames && P?.id === d.guideGames && !picker.locked()) return go('Library');
  if (d.guideLaunch && P && P.id === d.guideOwner)
    return media.fromGuide(d.guideLaunch).catch((e) => toast(e.message));
  if (d.reopened) return welcomeBack();
  if (d.launchFailed && P?.id === d.launchOwner && byID[d.launchFailed]) {
    const g = byID[d.launchFailed],
      error = new Error(
        'The emulator exited during startup (code ' +
          d.exitCode +
          '). Check the core and game file.'
      );
    return modal ? toast(nm(g) + ' · ' + error.message) : extraTools.launchError(g, error);
  }
  if (d.restartProgress && !P) {
    const h = $('.picker-screen.waiting h2');
    if (h) h.textContent = d.restartProgress + ' · ' + d.index + ' of ' + d.total;
    return;
  }
  if (d.mediaEvent && P) return media.event(d);
  if (d.switchStep) picker.step(d);
  if (d.openUpdates) return updates.request();
  if (d.updateProgress != null) updates.progress(d.updateProgress);
  if (d.backupGame && P && d.backupOwner === P.id) extraTools.recordBackup(d);
  if (d.notice && (!d.backupOwner || d.backupOwner === P?.id)) toast(d.notice);
  if (d.scanning) toast('Scanning folders for games and emulators…');
  if (d.refresh && P) {
    setLib(d.refresh);
    refreshResume();
    render();
    integrations.scan();
    if (modal == 'details' && byID[context]) details(context, gameTab);
    if (modal === 'discs' || modal === 'fileDetails') close();
    toast(
      'Drives updated · ' +
        displayTools.group(shown(), true).filter((g) => g.online).length +
        ' available'
    );
  }
  if (d.status) status(d);
  if (d.tilePress) tileInput.pad(d.tilePress);
  if (d.key && (P || document.body.classList.contains('picking'))) control(d.key);
  if (d.session && P && d.session.owner === P.id) {
    let s = d.session,
      owner = db.players.find((p) => p.id == s.owner);
    if (!owner) return;
    const previous = active[s.id];
    if (d.end && previous && previous.key !== s.key) return;
    let changed =
      d.end ||
      d.parked ||
      s.opening !== previous?.opening ||
      s.needsCheck !== previous?.needsCheck ||
      !previous ||
      (!previous.last && s.last);
    if (d.end) delete active[s.id];
    else active[s.id] = s;
    integrations.track(s, d.parked, d.end);
    let i = owner.log.findIndex((l) => l.key == s.key);
    if (!s.detached && touched(s)) {
      if (i >= 0) owner.log[i] = s;
      else owner.log.push(s);
    }
    save();
    if (d.parked && !picker.locked() && P.id == s.owner) {
      setPage('Home');
      lastPlatform = '';
      focusId = s.id;
      resumeFocus = true;
      lastPad = true;
      if (classicMode()) {
        const index = resumeGames().findIndex(([g]) => g.id === s.id);
        classicGroup = index < 0 ? 1 : 0;
        classicIndex = Math.max(0, index);
      }
      document.body.classList.add('padmode');
      render(true);
    } else if (changed) {
      if (['dolphinLaunch', 'clearLaunch'].includes(modal) && dialog.dataset.launchKey === s.key) {
        if (d.end || !s.opening) close();
        else if (modal === 'dolphinLaunch') picker.launcher(s);
      }
      if (!modal || d.end || previous?.opening || s.opening) {
        render();
        if (modal === 'quick') quick();
        if (modal === 'details' && context === s.id && byID[s.id]) details(context, gameTab);
      }
    }
    if (changed && !picker.locked() && s.owner == P.id && byID[s.id]?.kind != 'app')
      refreshResume();
  }
};
let resizeTimer;
window.addEventListener('resize', () => {
  clearTimeout(resizeTimer);
  resizeTimer = setTimeout(() => {
    if (P) render();
  }, 120);
});
window.addEventListener('focus', () => {
  if (P && !modal && (tab == 'Home' || tab == 'Activity')) {
    render();
    refreshResume();
  }
});
document.addEventListener('pointerup', (e) => {
  if (e.pointerType == 'touch' && e.target.closest('input:not([type=checkbox]),textarea'))
    e.target.focus();
});
let version = '';
api('init')
  .then(picker.open)
  .catch((e) => {
    $main.innerHTML =
      '<div class="picker-screen"><h2>Couldn’t open players</h2><p>' +
      q(e.message) +
      '</p>' +
      btn('close', '', 'x', 'Hide Hub in tray') +
      '</div>';
  });
