'use strict';
const body = $('main'),
  exitRow = $('#exit'),
  q = esc;
$('#brand').innerHTML = icon('gamepad-2', 28);
$('#dismiss').innerHTML = icon('x', 20);
let s = null,
  page = 'main',
  items = [],
  pending = false,
  confirmKey = '',
  returnFocus = '',
  queued = false,
  prevMarkup = '',
  typing = false;
const call = (action, key = '', value = 0, extra = {}) =>
  api('guideAction', { action, key: String(key), value, ...extra });
function button(a, label, ic = '', cl = '', on = null, disabled = false, sub = '') {
  return `<button data-action="${q(a)}" class="${cl}" aria-label="${q(label)}" ${on === null ? '' : 'aria-pressed="' + on + '"'} ${disabled ? 'disabled' : ''}>${ic ? icon(ic, 18) : ''}${sub ? '<div>' + q(label) + '<small>' + q(sub) + '</small></div>' : '<span class="cut">' + q(label) + '</span>'}</button>`;
}
const row = (a, l, ic, txt = '', cl = '') => button(a, l, ic, 'big ' + cl, null, false, txt);
const heading = (a, b = '') => `<h3>${q(a)}<span>${q(b)}</span></h3>`;
const text = (t) => `<p class="sub">${q(t)}</p>`;
const tip = (t) => `<div class="note">${q(t)}</div>`;
const group = (name, ...children) => `<div class="${name}">${children.join('')}</div>`;
function sound(k, label) {
  const t = s.audio[k];
  return `<div class="sound"><button class="round" data-action="mute:${k}" aria-pressed="${t.muted}" aria-label="${t.muted ? 'Unmute' : 'Mute'} ${q(label)}" ${t.available ? '' : 'disabled'}>${icon(t.muted || !t.available ? 'volume-x' : 'volume-2', 17)}</button><span class="name">${q(label)}</span>${
    t.level == null
      ? '<span class="dim">' +
        (t.available ? (t.muted ? 'Muted' : 'Mute available') : 'No separate audio') +
        '</span>'
      : `<input type="range" data-action="level:${k}" aria-label="${q(label)} level" min="0" max="100" step="1" value="${t.level}"><b>${t.mixed ? 'Mixed' : t.muted ? 'Muted' : t.level + '%'}</b>`
  }</div>`;
}
function home() {
  if (!s.active)
    return (
      text('Choose a player in VibeHub to see games, services and chat.') +
      row('home', 'Choose player', 'users', '', 'cta') +
      system()
    );
  const g = s.audio.game,
    m = s.audio.media,
    can = g.available && m.available,
    video = s.picture === 'video' || s.picture === 'game';
  const v = s.videoName || 'Media',
    name = s.mediaName === 'Video' ? 'Media' : s.mediaName;
  const preset =
    can && !g.mixed && !m.mixed ? (g.muted ? (m.muted ? '' : 'media') : m.muted ? 'game' : 'both') : '';
  const action = video && s.game && !s.parked ? 'swap' : s.video ? 'pinVideo' : 'services';
  let content = group(
    'trio',
    button(s.video ? 'videoOptions' : 'services', s.video ? v : 'Video', 'monitor-play', '', video),
    button('discordOptions', 'Discord', 'headphones', '', s.picture === 'chat' || s.picture === 'voice'),
    button('music', 'Music', 'music', '', s.picture === 'music')
  );
  content += group(
    'flex block',
    button(
      action,
      action === 'swap' ? 'Swap views' : action === 'pinVideo' ? 'Play in corner' : 'Add picture',
      action === 'swap' ? 'arrow-right-left' : 'picture-in-picture-2',
      'cta'
    ),
    button('size', ['Small', 'Medium', 'Large'][s.size], 'scaling'),
    button(
      'hide',
      s.picture === 'hidden' ? 'Show' : 'Hide',
      s.picture === 'hidden' ? 'eye' : 'eye-off',
      '',
      null,
      s.picture === 'none'
    )
  );
  content +=
    heading('Preferred corner', ['Small', 'Medium', 'Large'][s.size] + ' · ' + s.display) +
    group(
      'corners',
      ...[3, 0, 2, 1].map(
        (i) =>
          `<button data-action="corner:${i}" aria-pressed="${s.corner === i}"><i aria-hidden="true"></i>${['Top right', 'Bottom right', 'Bottom left', 'Top left'][i]}</button>`
      )
    );
  content +=
    heading('Listen to', g.muted && m.muted ? 'Both muted' : 'Chat stays separate') +
    group(
      'trio',
      ...['game', 'both', 'media'].map((k, i) =>
        button('preset:' + k, ['Game only', 'Both', name + ' only'][i], '', '', preset === k, !can)
      )
    );
  content += sound('game', 'Game') + sound('media', name) + sound('discord', 'Discord');
  if (!can)
    content += text(
      'Start playback to enable separate sound. Shared audio stays under the app’s own controls.'
    );
  content += group(
    'flex block',
    button(s.game ? 'game' : 'pickGame', s.game ? 'Control game' : 'Select game', 'gamepad-2'),
    button(s.video ? 'video' : 'services', s.video ? 'Control ' + v : 'Open media', 'monitor-play')
  );
  content += group(
    'flex block',
    button('outputs', 'Audio outputs', 'headphones'),
    button('more', 'More', 'settings-2'),
    button('home', 'VibeHub', 'house')
  );
  return (
    heading(
      'Picture in picture',
      s.parked
        ? 'Paused in Home'
        : s.picture === 'game'
          ? 'Game in corner'
          : s.picture === 'video'
            ? v + ' in corner'
            : ''
    ) + content.replace('class="trio"', 'class="trio block"')
  );
}
function system() {
  return (
    heading('System volume') +
    group(
      'trio block',
      button('system:down', 'Lower', 'volume-1'),
      button('system:up', 'Raise', 'volume-2'),
      button('system:mute', 'Mute', 'volume-x')
    ) +
    group(
      'flex block',
      button('mixer', 'Windows mixer', 'volume-2'),
      button('pad', 'Vibe Pad', 'gamepad-2')
    )
  );
}
function routes() {
  const devices = s.outputs.devices,
    def = devices.find((d) => d.primary);
  const section = (k, label) => {
    const t = s.outputs[k],
      a = s.audio[k],
      isOff = a.available && a.muted;
    const match = devices.find((d) => d.id.toLowerCase() === t.saved?.toLowerCase());
    const option = (id, name, sub, active, off = false) =>
      button(
        'output:' + k + ':' + id,
        name,
        id === 'none' ? 'volume-x' : id === 'default' ? 'monitor-play' : 'headphones',
        'big route',
        active,
        off,
        sub
      );
    let part = heading(label, isOff ? 'Muted' : t.ready ? '' : 'Start playback');
    if (!t.ready) {
      part += text(
        'Start audio in this app to choose a device. If the app shares audio, use its settings.'
      );
    } else {
      if (t.actual && !isOff) part += text('Playing on ' + t.actual);
      if (t.saved && !match) part += tip('Saved device disconnected. Choose an available output.');
      const expected = t.saved ? match : def;
      if (expected && t.actual && expected.name !== t.actual && !isOff)
        part += tip('Waiting for the app to switch. Resume playback or reopen the app if needed.');
      part += option('default', 'Windows default', def?.name || 'Follow Windows', !isOff && !t.saved);
      part += devices
        .map((d) => option(d.id, d.name, d.primary ? 'Current system output' : '', !isOff && match === d))
        .join('');
    }
    part += option('none', 'None', 'Mute this source', isOff, !a.available);
    if (isOff && !t.ready) part += row('mute:' + k, 'Unmute', 'volume-2');
    return part;
  };
  return (
    text(
      'Choose a device for each source. Windows remembers it for the whole app, including other windows. None mutes this session.'
    ) +
    section('game', 'Game') +
    section('media', s.mediaName || 'Media') +
    (s.chat || s.audio.discord.available || s.picture === 'voice' ? section('discord', 'Discord') : '') +
    heading('Troubleshooting') +
    row('mixer', 'Windows mixer', 'settings-2', 'For apps that manage their own output')
  );
}
function subPage() {
  const m = s.music,
    v = s.videoName;
  let title = '',
    content = '';
  switch (page) {
    case 'outputs':
      title = 'Audio outputs';
      content = routes();
      break;
    case 'more':
      title = 'Windows & sound';
      content =
        row(
          'pickGame',
          'Select game',
          'gamepad-2',
          s.game ? s.gameName : 'Choose a running game window'
        ) +
        (s.managed
          ? ''
          : row('pickVideo', 'Select video window', 'monitor-play', s.video ? v : 'Use an open player')) +
        row(
          'outputs',
          'Audio outputs',
          'headphones',
          'Choose speakers, a headset or silence for each app'
        ) +
        row('restore', 'Restore volume and mute', 'volume-2', 'Keep saved output devices') +
        row(
          'release',
          'End picture in picture',
          'square',
          'Restore window sizes and sound. Leave apps running.'
        ) +
        system() +
        text(
          'Some games still read input in the background. Pause in-game before navigating. Use windowed or borderless mode if the panel is hidden.'
        );
      break;
    case 'services':
      title = 'Add picture';
      content =
        text('Choose a service. Select what to watch, then open Guide again and choose Play in corner.') +
        row('pickVideo', 'Choose an open window', 'monitor-play') +
        items
          .map((a) =>
            row(
              'launch:' + a.id,
              a.name,
              'play',
              a.id.startsWith('preset:') ? 'Add to Media and open' : ''
            )
          )
          .join('');
      break;
    case 'videoOptions':
      title = v;
      content =
        row('pinVideo', 'Play in corner', 'picture-in-picture-2', 'Return control to the game', 'cta') +
        row('video', 'Control ' + v, 'monitor-play') +
        (s.game ? row('large', 'Make video large', 'maximize', 'Play the game in the corner') : '') +
        (s.managed
          ? row('serviceControls', 'Media controls', 'play', 'Play, seek and browser controls')
          : row('pickVideo', 'Choose another window', 'monitor-play')) +
        row('askVideo', 'Close ' + v, 'x', '', 'danger');
      break;
    case 'discordOptions':
      title = 'Discord';
      content =
        sound('discord', 'Discord') +
        text('The speaker controls what you hear. Use Discord for microphone mute and deafen.') +
        row('discord', 'Open Discord', 'headphones') +
        row(
          'pickDiscord',
          'Choose a Discord window',
          'monitor-play',
          'Select a call pop-out to place in the corner'
        ) +
        (s.chat
          ? row('pinChat', 'Show Discord in corner', 'picture-in-picture-2') +
            row('chat', 'Control Discord', 'headphones')
          : '') +
        row('voice', 'Compact audio panel', 'volume-2', 'Show Discord volume over the game');
      break;
    case 'music':
      title = 'Music';
      if (m.selected) {
        content =
          `<div class="track">${m.art ? '<img alt="" src="data:image/png;base64,' + q(m.art) + '">' : icon('music', 32)}<div><strong class="cut">${q(m.title || m.name)}</strong><small class="cut">${q(m.artist || m.name)}</small></div></div>` +
          group(
            'trio block',
            button('transport:prev', 'Previous', 'skip-back', '', null, !m.prev),
            button(
              'transport:toggle',
              m.playing ? 'Pause' : 'Play',
              m.playing ? 'pause' : 'play',
              '',
              null,
              !m.play
            ),
            button('transport:next', 'Next', 'skip-forward', '', null, !m.next)
          ) +
          group('flex block', button('mini', 'Show mini player', 'music', 'cta'));
      }
      content +=
        heading('Windows players') +
        (m.sessions.length
          ? m.sessions
              .map((t, i) =>
                row(
                  'session:' + t.key,
                  t.name +
                    (m.sessions.filter((x) => x.name === t.name).length > 1 ? ' · ' + (i + 1) : ''),
                  m.selected === t.key ? 'check' : 'music'
                )
              )
              .join('')
          : text(
              'Start a song in Spotify, TIDAL or another app that shares playback controls with Windows.'
            )) +
        (s.managed
          ? row('video', 'Open ' + v, 'monitor-play')
          : group(
              'flex block',
              button('launch:preset:Spotify', 'Spotify', 'music'),
              button('launch:preset:TIDAL', 'TIDAL', 'music')
            ));
      break;
    case 'pickDiscord':
    case 'pickGame':
    case 'pickVideo':
      title =
        page === 'pickGame' ? 'Game window' : page === 'pickVideo' ? 'Video window' : 'Discord window';
      content =
        text('Select the exact window to use. Its position and size may change.') +
        items.map((w) => row('window:' + w.key, w.name, 'monitor-play', w.title)).join('') +
        (items.length ? '' : tip('No eligible windows. Open the app and refresh.')) +
        row(page, 'Refresh list', 'refresh-cw');
      break;
    case 'askGame':
    case 'askVideo': {
      const game = page === 'askGame',
        snapshot = game && s.checkpoint,
        paired = s.video && s.picture !== 'none' && !s.parked;
      title = 'Close ' + (game ? s.gameName : v) + '?';
      content =
        tip(
          game
            ? snapshot
              ? 'VibeHub will verify a fresh checkpoint before asking the game to close.'
              : 'Save in the game before closing. This game does not support a verified automatic snapshot.'
            : 'This closes the selected media window. Other tabs in that window may also close.'
        ) +
        row('back', 'Cancel', 'arrow-left') +
        (snapshot
          ? row(
              'snapshot',
              paired ? 'Save snapshot & close' : 'Save & return to Hub',
              'archive',
              'Load state from Home to resume',
              'cta'
            )
          : '') +
        (game && s.tracked && !s.video
          ? row('park', 'Keep running & return', 'house', 'Resume later while the game stays open')
          : '') +
        (!snapshot
          ? row(
              game ? 'closeGame' : 'closeVideo',
              game ? 'I saved · Close game' : 'Close ' + v,
              'x',
              game
                ? paired
                  ? 'Keep the video open'
                  : 'Return to VibeHub'
                : s.game
                  ? 'Keep the game running'
                  : 'Return to VibeHub',
              'danger'
            )
          : '');
      break;
    }
  }
  return `<h2>${button('back', 'Back', 'arrow-left')}<span class="cut">${q(title)}</span></h2>` + content;
}
function paint(reset = false, focus = '') {
  if (!s || typing) return;
  padGuide.set(s.family);
  let html = (s.warning ? tip(s.warning) : '') + (page === 'main' ? home() : subPage());
  const close =
    page === 'main' && s.active
      ? (s.game
          ? button('askGame', s.checkpoint && !s.video ? 'Save & return to Hub' : 'Close game', 'square')
          : '') + (s.video ? button('askVideo', 'Close ' + s.videoName, 'x') : '')
      : '';
  const footer =
    ctrl('A', 'Select') + ctrl('B', 'Back') + '<span class="cut">Controls · ' + q(s.target) + '</span>';
  if (!reset && html + close + footer === prevMarkup) return;
  prevMarkup = html + close + footer;
  const old = document.activeElement,
    anchor = focus || (!reset && old.dataset?.action),
    y = reset ? 0 : body.scrollTop;
  body.innerHTML = html;
  exitRow.innerHTML = close;
  $('footer').innerHTML = footer;
  body.scrollTop = y;
  if (!reset && old.id === 'dismiss') return;
  const target =
    $$('[data-action]').find((b) => b.dataset.action === anchor && !b.disabled) ||
    $('main button.cta:not(:disabled):not(.danger)') ||
    $('main button:not(:disabled)');
  const first = page.startsWith('ask') && !anchor ? $('main button[data-action=back]') : target;
  first?.focus({ preventScroll: true });
  if (reset || focus) first?.scrollIntoView({ block: 'nearest' });
}
let hiddenMode = 'video';
async function act(a) {
  if (!s || pending) return;
  const sep = a.indexOf(':'),
    kind = sep < 0 ? a : a.slice(0, sep),
    k = sep < 0 ? '' : a.slice(sep + 1);
  let response;
  pending = true;
  try {
    if (a === 'back' && page !== 'main') {
      page = 'main';
      paint(true, returnFocus);
      return;
    }
    if (a === 'back' || a === 'dismiss') {
      await call('dismiss');
      return;
    }
    if (
      [
        'pickGame',
        'pickVideo',
        'pickDiscord',
        'more',
        'outputs',
        'services',
        'music',
        'discordOptions',
        'videoOptions',
        'askGame',
        'askVideo',
      ].includes(a)
    ) {
      if (page === 'main') returnFocus = a;
      if (a.startsWith('pick')) items = await call('windows', a.slice(4).toLowerCase());
      if (a === 'services') items = await call('services');
      if (a === 'askGame' || a === 'askVideo') confirmKey = a === 'askGame' ? s.game : s.video;
      page = a;
      paint(true);
      return;
    }
    let main = false;
    if (kind === 'window') {
      const role = page.slice(4).toLowerCase();
      response = await call('select', k, 0, { role });
      if (role === 'discord') response = await call('layout', 'chat');
      main = true;
    } else if (['swap', 'pinVideo', 'large', 'mini', 'voice', 'pinChat', 'hide'].includes(a)) {
      if (a === 'hide' && s.picture !== 'hidden') hiddenMode = s.picture;
      const mode = {
        swap: s.picture === 'game' ? 'video' : 'game',
        pinVideo: 'video',
        large: 'game',
        mini: 'music',
        voice: 'voice',
        pinChat: 'chat',
        hide: s.picture === 'hidden' ? hiddenMode : 'hidden',
      }[a];
      response = await call('layout', mode, 0, { play: a === 'pinVideo' });
      main = page !== 'main';
    } else if (kind === 'output') {
      const [role, device] = k.split(':');
      const source = role === 'game' ? s.game : role === 'media' ? s.mediaKey : s.chat;
      response = await call('route', role, 0, { device, source: source || '' });
    } else if (kind === 'preset' || kind === 'mute') response = await call('audio', k, 0, { mode: kind });
    else if (kind === 'corner' || kind === 'session') response = await call(kind, '', +k);
    else if (a === 'size') response = await call('size', '', (s.size + 1) % 3);
    else if (['game', 'video', 'chat'].includes(a)) response = await call('focus', a);
    else if (['closeGame', 'closeVideo', 'snapshot', 'park'].includes(a)) {
      if (a === 'snapshot') {
        body.innerHTML =
          '<h2>Saving snapshot…</h2>' + text('Waiting for a verified save and a clean exit.');
        prevMarkup = '';
      }
      response = await call(a, confirmKey);
    } else if (kind === 'level') return;
    else {
      response = await call(kind, k);
      main = kind === 'release';
    }
    if (response) s = response;
    if (main) page = 'main';
    paint(main);
  } catch (e) {
    toast(e.message);
    paint(true);
  } finally {
    pending = false;
    if (queued) {
      queued = false;
      paint();
    }
  }
}
function nav(k) {
  if (!s || pending) return;
  if (k === 'b') return act('back');
  const el = document.activeElement;
  if (k === 'a') return el === document.body ? paint(true) : el.click();
  if (!['left', 'right', 'down', 'up'].includes(k)) return;
  const horizontal = k === 'left' || k === 'right',
    sign = k === 'left' || k === 'up' ? -1 : 1;
  if (horizontal && el.type === 'range') {
    el.value = +el.value + sign * 5;
    el.dispatchEvent(new Event('input', { bubbles: true }));
    el.dispatchEvent(new Event('change', { bubbles: true }));
    return;
  }
  const coords = (e) => {
    const r = e.getBoundingClientRect();
    return [r.x + r.width / 2, r.y + r.height / 2];
  };
  const [x, y] = coords(el);
  let best,
    cost = Infinity;
  for (const b of $$('button:not(:disabled),input:not(:disabled)')) {
    if (b === el || !b.getClientRects().length) continue;
    const [a, t] = coords(b),
      dy = sign * (horizontal ? a - x : t - y),
      dx = Math.abs(horizontal ? t - y : a - x);
    if (dy < 8 || (horizontal && dx > 18)) continue;
    const dist = dy + dx * 0.46;
    if (dist < cost) {
      best = b;
      cost = dist;
    }
  }
  best?.focus({ preventScroll: true });
  best?.scrollIntoView({ block: 'nearest' });
}
$('#dismiss').onclick = () => act('dismiss');
document.addEventListener('click', (e) => {
  const a = e.target.closest('button[data-action]');
  if (a) act(a.dataset.action);
});
document.addEventListener('keydown', (e) => {
  if (e.key === 'Escape') {
    e.preventDefault();
    act('back');
  }
  if (e.key.startsWith('Arrow')) {
    e.preventDefault();
    nav(e.key.slice(5).toLowerCase());
  }
});
body.oninput = (e) => {
  if (e.target.type === 'range') {
    typing = true;
    e.target.nextElementSibling.textContent = e.target.value + '%';
  }
};
body.onchange = async (e) => {
  const t = e.target;
  if (t.type !== 'range') return;
  try {
    s = (await call('audio', t.dataset.action.split(':')[1], +t.value, { mode: 'level' })) || s;
  } catch (err) {
    toast(err.message);
  } finally {
    typing = false;
    prevMarkup = '';
    paint();
  }
};
window.receive = (d) => {
  if (d.key) return nav(d.key);
  if (d.state) {
    if (d.opened) {
      page = 'main';
      typing = false;
      returnFocus = '';
    }
    if (pending && !d.opened) {
      queued = true;
      return;
    }
    s = d.state;
    paint(!!d.opened);
  }
};
api('init').then((data) => {
  s = data;
  paint(true);
});
