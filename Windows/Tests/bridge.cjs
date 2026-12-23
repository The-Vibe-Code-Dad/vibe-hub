// Synthetic players, games and native replies for browser tests. No host operations.
'use strict';
const owner = 'test-profile',
  id = 'fixture-01',
  platform = 'Game Boy';
const candidate = {
  key: 'gambatte-test',
  title: 'RetroArch · Gambatte',
  installed: true,
  note: 'Core found · Z:\\Demo Player\\gambatte_libretro.dll\nZ:\\Demo Player\\retroarch.exe\nSupported formats · GB|GBC|DMG',
  player: {
    exe: 'Z:\\Demo Player\\retroarch.exe',
    args: '-L "Z:\\Demo Player\\gambatte_libretro.dll" "{rom}"',
  },
};
function library(mode) {
  const cfg = { players: {}, overrides: {}, sources: [], launchers: [], labels: {}, setupVersion: 1 };
  const checks = {};
  const rom = {
    id,
    name: 'Sample Yellow (Test + Demo)',
    platform,
    kind: 'rom',
    online: mode !== 'offline',
    path: 'Z:\\Fixture Games\\Sample Yellow (Test + Demo).gb',
    art: '',
    logo: '',
    summary: '',
    shots: [],
    added: 1,
  };
  const listed = mode === 'empty' ? [] : [candidate];
  if (['ready', 'stale', 'coreless', 'override', 'checkpoint', 'hardcore', 'watch'].includes(mode)) {
    cfg.players[platform] = { ...candidate.player };
    checks[platform] = mode !== 'stale';
    if (mode === 'coreless') cfg.players[platform].args = '"{rom}"';
    if (mode === 'override') {
      cfg.overrides[id] = { exe: 'Z:\\Gone\\mgba.exe', args: '"{rom}"' };
      checks[id] = false;
    }
  }
  return {
    cfg,
    checks,
    games: [rom],
    suggestions: { [platform]: listed },
    systems: [platform],
    apps: [],
    warnings: [],
    counts: {},
    review: {},
  };
}
function guideState() {
  const sound = { available: true, muted: false, mixed: false, level: 60 };
  return {
    active: true,
    corner: 0,
    size: 1,
    picture: 'none',
    parked: false,
    checkpoint: true,
    game: 'game-window',
    video: 'video-window',
    tracked: true,
    managed: true,
    gameName: 'Sample Yellow',
    videoName: 'Test stream',
    mediaName: 'Test stream',
    target: 'Game',
    display: 'Screen 1',
    family: 'xbox',
    audio: { game: { ...sound }, media: { ...sound }, discord: { available: false, level: null } },
    music: { sessions: [] },
    warning: '',
  };
}
// This stub only supplies state and records intents. No native operation is passed through.
function installBridge({ init, entry, checkpoint }) {
  const log = (window.testCalls = []);
  const listeners = [];
  const send = (data) => listeners.forEach((f) => f({ data: structuredClone(data) }));
  window.sendFixture = send;
  window.fakePad = (key) => send({ key });
  window.chrome = window.chrome || {};
  window.chrome.webview = {
    addEventListener(type, fn) {
      if (type === 'message') listeners.push(fn);
    },
    postMessage(msg) {
      log.push(structuredClone(msg));
      if (window.deferOp === msg.op) {
        window.replyLater = (response) => send({ id: msg.id, response });
        return;
      }
      if (window.failOp === msg.op) {
        queueMicrotask(() => send({ id: msg.id, error: 'Simulated failure' }));
        return;
      }
      let response = null,
        error;
      switch (msg.op) {
        case 'init':
          response = init;
          break;
        case 'mediaBrowsers':
          response = { installed: [], external: false };
          break;
        case 'openMedia':
          response = { engine: 'Built-in' };
          break;
        case 'mediaCommand':
          response = true;
          break;
        case 'enterProfile':
          response = entry;
          break;
        case 'resumeMeta':
          response = checkpoint;
          break;
        case 'extras': {
          const lib = entry.library,
            game = lib.games.find((g) => g.id === msg.game);
          const option = lib.suggestions[game?.platform]?.find((o) => o.key === msg.key && o.installed);
          if (msg.cmd !== 'override' || msg.profile !== entry.players.current || !option?.player)
            error = 'Invalid choice or player';
          else {
            lib.cfg.overrides[game.id] = option.player;
            lib.checks[game.id] = true;
            response = lib;
          }
          break;
        }
        case 'addLauncher':
          if (window.withLauncher) {
            const next = structuredClone(entry.library);
            next.games.push({ ...next.games[1], id: 'extra-app', name: 'Extra App' });
            response = next;
          }
          break;
        case 'romOrganiser':
          if (msg.cmd === 'start') response = { source: 'D:\\', target: 'D:\\' };
          if (msg.cmd === 'preview') response = window.preview;
          if (msg.cmd === 'apply') {
            response = {
              library: entry.library,
              moved: msg.indexes.length - 1,
              failed: [{ file: 'Changed.gba', reason: 'File changed since preview.' }],
            };
          }
          break;
        case 'firmware':
          if (msg.cmd === 'copy') {
            window.copied = msg.choice;
            response = true;
            break;
          }
          if (msg.cmd === 'open') {
            if (window.deny) error = 'Access denied';
            else {
              window.opened = msg.folder;
              response = true;
            }
            break;
          }
          window.checks = (window.checks || 0) + 1;
          if (window.offline) {
            error = 'Reconnect the ROM drive';
            break;
          }
          if (msg.cmd === 'setup') window.firmwareData.complete = true;
          response = structuredClone(window.firmwareData);
          break;
        case 'integrate':
          response = { saved: [] };
          break;
        case 'openUpdates':
        case 'keyboard':
        case 'min':
        case 'save':
        case 'dismiss':
        case 'play':
        case 'guide':
        case 'stop':
          break;
        case 'guideAction':
          if (msg.action === 'windows' || msg.action === 'services') {
            response = [];
            break;
          }
          if (msg.action === 'layout') init.picture = msg.key;
          if (msg.action === 'corner' || msg.action === 'size') init[msg.action] = msg.value;
          if (msg.action === 'release') init.picture = 'none';
          response = init;
          break;
        default:
          error = 'Unexpected request ' + msg.op;
      }
      queueMicrotask(() => send({ id: msg.id, response, error }));
    },
  };
}
module.exports = { owner, id, platform, candidate, library, guideState, installBridge };
