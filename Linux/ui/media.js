// Service IDs only enter the Home dock. Game catalogs and statistics stay separate.
const media = (() => {
  const catalog = [
    ['Netflix', 'www.netflix.com/browse', '#bd1024', 'film'],
    ['YouTube', 'www.youtube.com', '#ed3139', 'youtube', 'Video'],
    ['Disney+', 'www.disneyplus.com', '#15619c', 'sparkles'],
    ['Prime Video', 'www.primevideo.com', '#037fa9', 'play'],
    ['Spotify', 'open.spotify.com', '#148653', 'audio-lines', 'System'],
    ['Twitch', 'www.twitch.tv', '#8543db', 'twitch'],
    ['Plex', 'app.plex.tv', '#c68214', 'monitor-play'],
    ['BBC iPlayer', 'www.bbc.co.uk/iplayer', '#bd226e', 'tv'],
    ['Crunchyroll', 'www.crunchyroll.com', '#dc6329', 'popcorn'],
    ['Apple TV', 'tv.apple.com', '#465168', 'tv'],
    ['HBO Max', 'www.hbomax.com', '#4654ba', 'clapperboard'],
    ['Paramount+', 'www.paramountplus.com', '#1562d4', 'mountain'],
    ['SoundCloud', 'soundcloud.com', '#c85921', 'headphones'],
    ['YouTube Music', 'music.youtube.com', '#ae2239', 'music', 'System'],
    ['TIDAL', 'listen.tidal.com', '#215268', 'audio-lines', 'System'],
  ];
  const make = ([name = '', site = '', color = '#6554be', symbol = 'globe', keys = 'Standard'] = []) => ({
    name,
    url: site ? 'https://' + site : '',
    color,
    symbol,
    keys,
    id: 'media-' + uid(),
    kind: 'media',
    platform: 'Streaming',
    mode: 'Automatic',
    browser: 'Any',
    art: '',
  });
  const modes = ['Automatic', 'Built-in', 'External'],
    browsers = ['Player default', 'Ask every time', ...streamSettings.choices];
  const layouts = ['Standard', 'Video', 'System'];
  const find = (id) => P?.services?.find((s) => s.id === id);
  const pinned = (s) => P.dock.includes(s.id);
  const color = (s) => (/^#[a-f0-9]{6}$/i.test(s.color) ? s.color : '#6554be');
  const urlOf = (raw) => {
    try {
      if (!raw || typeof raw !== 'string' || /[\\\s]/.test(raw.trim())) return;
      const clean = raw.trim();
      let url = new URL(
        /^[a-z][a-z0-9+.-]*:/i.test(clean) && !/^([a-z0-9.-]+):[0-9]+(\/|$)/i.test(clean)
          ? clean
          : 'https://' + clean
      );
      if (
        ['https:', 'http:'].includes(url.protocol) &&
        url.hostname &&
        !url.username &&
        !url.password &&
        url.href.length <= 2048
      )
        return url;
    } catch {}
  };
  let draft,
    homePin = false,
    onlyStars = false,
    busy = false,
    nowPlaying;
  function init() {
    streamSettings.resetPicker();
    if (!Array.isArray(P.services)) P.services = featured.map(make);
    P.services = P.services
      .filter((s) => s && /^media-[a-z0-9-]+$/i.test(s.id) && typeof s.name === 'string' && urlOf(s.url))
      .map((s) => ({ ...s, kind: 'media', platform: 'Streaming' }));
    onlyStars = false;
    nowPlaying = null;
  }
  function cover(s) {
    const art = img(s.art),
      symbol = iconNames.has(s.symbol) ? s.symbol : 'globe';
    return `<div class="cover stream-art" style="--tone:${color(s)}">${
      art
        ? `<img class="art" src="${art}" alt="">`
        : `<span class="stream-logo">${icon(symbol, 32)}<strong>${q(s.name)}</strong></span>`
    }
   ${s.star ? `<span class="badge fav">${icon('star', 14)}</span>` : ''}</div>`;
  }
  const featured = catalog.slice(0, 6);
  // Honor artwork, renames, custom colors and custom websites.
  function appFace(s) {
    if (img(s.art)) return cover(s);
    const preset = featured.find(
      ([name, site, tone]) =>
        name === s.name && tone === s.color && urlOf('https://' + site).host === urlOf(s.url).host
    );
    const symbol = preset?.[3];
    if (!symbol || !iconNames.has(symbol)) return cover(s);
    return `<div class="cover stream-art app-${symbol}"><span class="app-name">${icon(symbol, 32)}${q(s.name)}</span></div>`;
  }
  function tile(s, compact = false) {
    const tip = q(
      s.name +
        ' · ' +
        urlOf(s.url)?.host +
        ' · Hold ' +
        padGuide.label('A') +
        ', press ' +
        padGuide.label('Y') +
        ' or right-click for options'
    );
    return `<button class="tile stream-tile" ${data('media-open', s.id)} title="${tip}" aria-label="Open ${q(s.name)}" aria-haspopup="dialog" draggable="${compact}">${compact ? cover(s) + `<b>${q(s.name)}</b>` : appFace(s)}</button>`;
  }
  const visibleApps = () => P.services.filter((s) => !onlyStars || s.star);
  function page() {
    const list = visibleApps();
    return `<div class="stream-page"><section class="stream-grid${list.length > 6 ? ' many' : list.length && list.length < 3 ? ' few' : ''}" aria-label="${onlyStars ? 'Favorite apps' : 'Media apps'}">
    ${
      list.length
        ? list.map((s) => tile(s)).join('')
        : btn(
            onlyStars ? 'media-stars' : 'media-add',
            '',
            onlyStars ? 'layout-grid' : 'plus',
            onlyStars ? 'Show all apps' : 'Add app',
            'stream-empty'
          )
    }
   </section></div>`;
  }
  function list() {
    let others = catalog
      .map((row, i) =>
        P.services.some((s) => urlOf(s.url)?.hostname === urlOf('https://' + row[1]).hostname)
          ? ''
          : option('media-preset', i, row[3], row[0], row[1])
      )
      .join('');
    let existing = homePin
      ? P.services
          .filter((s) => !pinned(s))
          .map((s) => option('media-pin', s.id, 'pin', s.name, 'Pin to Quick launch'))
          .join('')
      : '';
    show(
      'mediaAdd',
      homePin ? 'Add to Quick launch' : 'Add app',
      `<div class="stack">
   ${btn('media-custom', '', 'globe', 'Custom website') + (!P.services.length && !homePin ? btn('media-manage', '', 'settings-2', 'Media options') : '')}
   ${existing ? '<h3>My services</h3><div class="options">' + existing + '</div>' : ''}
   ${others ? '<h3>More services</h3><div class="options">' + others + '</div>' : ''}</div>`
    );
  }
  function options(s) {
    if (!s) return;
    const here = tab === 'Media';
    if (here) focusId = s.id;
    show(
      'mediaOptions',
      s.name,
      `<div class="stack stream-actions">
   <div class="options">
    ${option('media-pin', s.id, pinned(s) ? 'pin-off' : 'pin', pinned(s) ? 'Remove from Quick launch' : 'Pin to Quick launch')}
    ${option('media-star', s.id, 'star', s.star ? 'Remove from favorites' : 'Add to favorites')}
    ${option('media-edit', s.id, 'pencil', 'Edit app', 'Browser, artwork and controls')}
    ${option('media-enhance', s.id, 'sliders-horizontal', 'Enhancements', s.enhancements ? 'Custom for this app' : 'Player defaults')}
    ${option('media-once', s.id, 'external-link', 'Open in browser once')}
    ${option('media-remove', s.id, 'trash-2', 'Remove app')}
   </div>
   ${here ? `<div class="options">${option('media-add', '', 'plus', 'Add app') + option('media-manage', s.id, 'settings-2', 'Media options')}</div>` : ''}
   </div>`
    );
  }
  function manage(s) {
    const recent = P.services
      .filter((x) => x.opened)
      .sort((a, b) => b.opened - a.opened)
      .slice(0, 5);
    show(
      'mediaManage',
      'Media options',
      `<div class="stack stream-actions">
   <div class="options">
    ${option('media-settings', '', 'settings-2', 'Player settings', 'Browser and enhancements')}
    ${option('media-guide', '', 'gamepad-2', 'Vibe Pad controls')}
    ${P.services.length ? option('media-stars', '', 'star', onlyStars ? 'Show all apps' : 'Show favorites') : ''}
    ${visibleApps().length > 1 ? option('display-order', '', 'move', 'Edit order') : ''}
   </div>
   ${
     recent.length
       ? `<div class="row between"><h3>Recently opened</h3>${btn('media-clear', '', 'history', 'Clear', 'ghost')}</div>
    <div class="row wrap">${recent.map((x) => btn('media-open', x.id, 'play', x.name)).join('')}</div>`
       : ''
   }
   </div>`,
      s ? () => options(s) : null
    );
  }
  function editor() {
    const s = draft,
      added = !!find(s.id),
      on = added ? pinned(s) : homePin;
    show(
      'mediaEdit',
      added ? 'Edit app' : 'New app',
      `<div class="stack stream-form">
   <div class="row"><div id="stream-preview">${cover(s)}</div><div class="grow stack">
    <label>Name<input id="stream-name" maxlength="42" value="${q(s.name)}" placeholder="My service"></label>
    <label>Website<input id="stream-url" maxlength="2048" value="${q(s.url)}" type="url" placeholder="https://example.com" autocomplete="off" spellcheck="false"></label></div></div>
   <div class="row wrap">${[...new Set([color(s), '#bc1941', '#ce6624', '#148653', '#187bbd', '#6554be', '#8443cf', '#354459'])].map((c) => `<button class="stream-color" ${data('media-color', c)} style="background:${c}" aria-label="Tile color ${c}" aria-pressed="${c === color(s)}">${c === color(s) ? icon('check', 16) : ''}</button>`).join('')}
    ${btn('media-art', '', 'image', 'Artwork')}${s.art ? btn('media-resetArt', '', 'x', 'Reset') : ''}</div>
   <div class="row wrap"><label class="grow">Open with${select('launchMode', modes, s.mode)}</label>
    <label class="grow">Browser${select('streamBrowser', browsers, s.browser === 'Any' ? 'Player default' : s.browser)}</label>
    <label class="grow">Pad shortcuts${select('streamKeys', layouts, s.keys)}</label></div>
   <small>Automatic follows your browser preference. Each browser keeps a separate sign-in. Built-in always opens inside VibeHub.</small>
   <small id="key-help"></small>
   <div class="row between wrap"><label class="row"><input type="checkbox" id="stream-pin" ${on ? 'checked' : ''}>Pin to Quick launch</label>
    ${btn('media-save', '', 'check', added ? 'Save changes' : 'Add app', 'primary')}</div></div>`,
      added ? () => options(find(s.id)) : list
    );
    const help = () =>
      ($('#key-help').textContent = {
        Standard: 'Play with Space and seek with the arrow keys.',
        Video: 'Play with K and seek with J and L.',
        System: 'Use the system play, previous and next track keys.',
      }[$('#streamKeys').value]);
    $('#streamKeys').onchange = help;
    help();
    $('#stream-name').oninput = () => {
      s.name = $('#stream-name').value;
      preview();
    };
  }
  function preview() {
    $('#stream-preview').innerHTML = cover(draft);
  }
  function pinsFor(s, on) {
    if (!on) return P.dock.filter((id) => id !== s.id);
    return pinned(s) ? P.dock : [s.id, ...P.dock];
  }
  // Failed saves leave the open editor and the player's existing shortcuts intact.
  let saving = false;
  async function finish(id, msg, changes = {}, showAll = false) {
    if (saving) return;
    const owner = P,
      view = dialog.firstElementChild,
      originalTab = tab;
    saving = true;
    try {
      await api('save', { v: { ...owner, ...changes } });
      if (owner !== P) return;
      Object.assign(owner, changes);
      if (view !== dialog.firstElementChild || tab !== originalTab) return;
      if (showAll) onlyStars = false;
      close();
      focusId = id;
      lastPlatform = '';
      resumeFocus = false;
      classicIndex = 0;
      render();
      if (msg) toast(msg);
    } finally {
      saving = false;
    }
  }
  async function launch(s, once, choice = '', ignore = false, toolbar = false) {
    if (busy || !s) return;
    busy = true;
    try {
      const owner = P.id;
      const route = await streamSettings.resolve(s, once, choice, ignore);
      if (!route || P?.id !== owner) return;
      close();
      music(false);
      focusId = s.id;
      if (route.extras.bttv) toast('Checking BetterTTV…');
      const result = await api('openMedia', {
        url: s.url,
        ...route,
        toolbar,
        keys: s.keys,
        owner,
        serviceName: s.name,
      });
      if (P?.id !== owner) return;
      if (route.remember) {
        s.mode = route.mode;
        s.browser = route.browser;
      }
      nowPlaying = { ...s, engine: result.engine };
      s.opened = Date.now();
      await save();
      render();
      if (result.note) toast(result.note);
    } finally {
      busy = false;
    }
  }
  function event(d) {
    if (d.mediaEvent === 'closed') {
      if (modal === 'mediaControls') close();
      nowPlaying = null;
      if (d.note) toast(d.note);
      return;
    }
    if (!nowPlaying || d.mediaEvent !== 'menu') return;
    const action = (key, ic, title) => btn('media-command', key, ic, title);
    show(
      'mediaControls',
      nowPlaying.name,
      `<div class="stack"><p>${q(nowPlaying.engine)} · ${q(d.host || urlOf(nowPlaying.url)?.host)}</p>
   ${btn('media-command', 'resume', 'monitor-play', 'Return to player', 'primary')}${typeof window.webkit === 'undefined' ? btn('vibeGuide', '', 'gamepad-2', 'Vibe Guide · Play in corner') : ''}
   <div class="options">${action('play', 'play', 'Play / pause') + action('back', 'arrow-left', 'Go back') + action('prev', 'rewind', 'Rewind') + action('next', 'fast-forward', 'Forward') + action('down', 'volume-1', 'Quieter') + action('up', 'volume-2', 'Louder') + action('reload', 'refresh-cw', 'Reload') + action('stop', 'square', 'Close service')}</div>
   <p>Press both sticks to close the service and return to Hub.</p></div>`
    );
  }
  async function handle(a, v) {
    const s = find(v);
    switch (a) {
      case 'settings':
        return streamSettings.showPanel(null);
      case 'enhance':
        return streamSettings.showPanel(s);
      case 'toggle':
        return streamSettings.toggleFlag(v);
      case 'shields':
        return launch(s, true, 'Brave', true, true);
      case 'choose':
        return streamSettings.restorePicker();
      case 'plain':
        return launch(s, false, dialog.dataset.engine, true);
      case 'use': {
        const service = streamSettings.selectBrowser(v);
        return launch(service, false, v);
      }
      case 'open':
      case 'once':
        return launch(s, a === 'once');
      case 'command':
        await api('mediaCommand', { command: v });
        if (modal === 'mediaControls') close();
        return;
      case 'guide':
        return show(
          'mediaGuide',
          'Vibe Pad · Media',
          `<div class="stack"><div class="options">${[
            ['Left stick', 'Pointer'],
            ['Right stick', 'Scroll'],
            ['A', 'Click or drag'],
            ['B', 'Go back'],
            ['X', 'Keyboard'],
            ['Y', 'Play / pause'],
            ['LB / RB', 'Rewind / forward'],
            ['LT / RT', 'Volume'],
            ['Menu', 'Media controls'],
            ['L3 + R3', 'Close and return'],
          ]
            .map(([key, label]) => ctrl(key, label))
            .join(
              ''
            )}</div><p>Edit a service to choose its playback shortcuts. Some sites need a click on the video first.</p>${btn('pad', '', 'gamepad-2', 'Open Vibe Pad')}</div>`
        );
      case 'clear':
        return finish(focusId, 'Recently opened cleared', {
          services: P.services.map(({ opened, ...service }) => service),
        });
      case 'stars':
        onlyStars = !onlyStars;
        close();
        focusId = '';
        return render(true);
      case 'addHome':
      case 'add':
        homePin = a === 'addHome';
        return list();
      case 'custom':
      case 'preset':
        draft = make(catalog[v]);
        return editor();
      case 'options':
        return options(s);
      case 'manage':
        return manage(s);
      case 'edit':
        draft = { ...s };
        return editor();
      case 'pin': {
        const on = !pinned(s);
        return finish(s.id, s.name + (on ? ' pinned to Quick launch' : ' unpinned'), {
          dock: pinsFor(s, on),
        });
      }
      case 'star':
        return finish(s.id, '', {
          services: P.services.map((item) => (item === s ? { ...s, star: !s.star } : item)),
        });
      case 'remove':
        return show(
          'mediaRemove',
          'Remove ' + s.name + '?',
          `<div class="stack"><p>This removes the shortcut and its pin for this player. Sign out on the website to end your session.</p>${btn('back', '', 'arrow-left', 'Keep service') + btn('media-delete', v, 'trash-2', 'Remove')}</div>`,
          () => options(s)
        );
      case 'delete':
        return finish('', 'Service removed', {
          dock: pinsFor(s, false),
          services: P.services.filter((x) => x.id !== s.id),
        });
      case 'color':
        draft.color = v;
        for (const b of $$('.stream-color')) {
          b.setAttribute('aria-pressed', String(b.dataset.v === v));
          b.innerHTML = b.dataset.v === v ? icon('check', 16) : '';
        }
        return preview();
      case 'art':
      case 'resetArt': {
        const art = a === 'art' ? (await api('art'))?.[0] : '';
        if (art === undefined || modal !== 'mediaEdit') return;
        draft.art = art;
        preview();
        if (art && !$('[data-a="media-resetArt"]'))
          $('[data-a="media-art"]').insertAdjacentHTML(
            'afterend',
            btn('media-resetArt', '', 'x', 'Reset')
          );
        return;
      }
      case 'save': {
        const name = $('#stream-name').value.trim(),
          url = urlOf($('#stream-url').value);
        if (!name) return toast('Enter a name');
        if (!url) return toast('Use an http or https address without a username or password');
        const old = find(draft.id),
          on = $('#stream-pin').checked;
        Object.assign(draft, {
          name,
          url: url.href,
          mode: $('#launchMode').value,
          browser: $('#streamBrowser').value === 'Player default' ? 'Any' : $('#streamBrowser').value,
          keys: $('#streamKeys').value,
        });
        const changes = {
          dock: pinsFor(draft, on),
          services: old
            ? P.services.map((item) => (item === old ? { ...draft } : item))
            : [...P.services, { ...draft }],
        };
        return finish(draft.id, name + (on ? ' saved to Quick launch' : ' saved'), changes, true);
      }
    }
  }
  async function fromGuide(id) {
    let s = find(id);
    if (!s && id.startsWith('preset:')) {
      const def = catalog.find((x) => x[0] === id.slice(7));
      if (!def) return;
      s = P.services.find((x) => urlOf(x.url)?.host === def[1].split('/')[0]);
      if (!s) {
        s = make(def);
        P.services.push(s);
        await save();
        render();
      }
    }
    if (s) await launch(s, false);
  }
  const homeAction = () => btn('media-add', '', 'plus', 'Add app', 'ghost');
  return { init, find, cover, page, tile, handle, event, fromGuide, homeAction };
})();
