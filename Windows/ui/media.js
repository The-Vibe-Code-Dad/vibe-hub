// Service IDs only enter the Home dock. Game catalogs and statistics stay separate.
const media = (() => {
  const groups = [
    [
      'Popular',
      [
        ['YouTube', 'www.youtube.com', '#ed3139', 'youtube', 'Video'],
        ['Spotify', 'open.spotify.com', '#148653', 'audio-lines', 'System'],
        ['Plex', 'app.plex.tv', '#c68214', 'monitor-play'],
        ['Twitch', 'www.twitch.tv', '#8543db', 'twitch'],
        ['Grayjay', 'grayjay.app', '#17648a', 'tv-minimal-play', 'Video'],
        ['Jellyfin', '', '#623ca9', 'tv'],
        ['Hulu', 'www.hulu.com', '#109466', 'tv'],
        ['Peacock', 'www.peacocktv.com', '#354964', 'film'],
        ['Paramount+', 'www.paramountplus.com', '#1562d4', 'mountain'],
        ['Netflix', 'www.netflix.com/browse', '#bd1024', 'film'],
        ['Disney+', 'www.disneyplus.com', '#15619c', 'sparkles'],
        ['Prime Video', 'www.primevideo.com', '#037fa9', 'play'],
        ['Apple TV', 'tv.apple.com', '#465168', 'tv'],
        ['HBO Max', 'www.hbomax.com', '#4654ba', 'clapperboard'],
        ['Kick', 'kick.com', '#1e5820', 'radio', 'Video'],
      ],
    ],
    [
      'TV & movies',
      [
        ['HIDIVE', 'www.hidive.com', '#037ea7', 'play', 'Video'],
        ['Tubi', 'tubitv.com', '#6243aa', 'tv'],
        ['Pluto TV', 'pluto.tv', '#5542af', 'tv'],
        ['The Roku Channel', 'therokuchannel.roku.com', '#743aaf', 'tv'],
        ['Sling TV', 'www.sling.com', '#0282b8', 'tv'],
        ['YouTube TV', 'tv.youtube.com', '#bc2442', 'youtube'],
        ['Fubo', 'www.fubo.tv', '#cc4c19', 'tv'],
        ['Philo', 'www.philo.com', '#017399', 'tv'],
        ['Discovery+', 'www.discoveryplus.com', '#077a99', 'globe'],
        ['AMC+', 'www.amcplus.com', '#087975', 'clapperboard'],
        ['STARZ', 'www.starz.com', '#4c4d60', 'star'],
        ['BritBox', 'www.britbox.com', '#097785', 'tv'],
        ['BBC iPlayer', 'www.bbc.co.uk/iplayer', '#bd226e', 'tv'],
        ['Shudder', 'www.shudder.com', '#a21933', 'film'],
        ['The Criterion Channel', 'www.criterionchannel.com', '#485375', 'film'],
        ['MUBI', 'mubi.com', '#265aaa', 'film'],
        ['PBS', 'www.pbs.org/video/', '#2953c5', 'tv'],
        ['Kanopy', 'www.kanopy.com', '#c54f34', 'film'],
        ['Viki', 'www.viki.com', '#187ab1', 'tv'],
      ],
    ],
    [
      'Sports',
      [
        ['ESPN', 'www.espn.com/watch/', '#b52c3d', 'play'],
        ['FOX Sports', 'www.foxsports.com/live', '#1761af', 'tv'],
        ['DAZN', 'www.dazn.com', '#51641c', 'play'],
        ['NFL+', 'www.nfl.com/plus/', '#18619b', 'play'],
        ['NBA League Pass', 'www.nba.com/watch/league-pass-stream', '#3b56a5', 'play'],
        ['MLB.TV', 'www.mlb.com/tv', '#245a91', 'tv'],
        ['FloSports', 'www.flosports.tv', '#9e253e', 'play'],
        ['F1 TV', 'f1tv.formula1.com', '#d1433e', 'tv'],
      ],
    ],
    [
      'Music',
      [
        ['YouTube Music', 'music.youtube.com', '#ae2239', 'music', 'System'],
        ['Apple Music', 'music.apple.com', '#c13559', 'music', 'System'],
        ['Amazon Music', 'music.amazon.com', '#007282', 'music', 'System'],
        ['TIDAL', 'listen.tidal.com', '#215268', 'audio-lines', 'System'],
        ['Pandora', 'www.pandora.com', '#3069bb', 'headphones', 'System'],
        ['Deezer', 'www.deezer.com', '#6e3dca', 'headphones', 'System'],
        ['iHeartRadio', 'www.iheart.com', '#ac2334', 'radio', 'System'],
        ['TuneIn', 'tunein.com', '#227687', 'radio', 'System'],
        ['SiriusXM', 'www.siriusxm.com/player', '#1665b5', 'radio', 'System'],
      ],
    ],
    [
      'Grayjay',
      [
        ['Apple Podcasts', 'podcasts.apple.com', '#425598', 'headphones', 'System'],
        ['Bilibili', 'www.bilibili.com', '#397873', 'monitor-play', 'Video'],
        ['BitChute', 'www.bitchute.com', '#773c91', 'monitor-play', 'Video'],
        ['Crunchyroll', 'www.crunchyroll.com', '#dc6329', 'monitor-play', 'Video'],
        ['Curiosity Stream', 'curiositystream.com', '#874060', 'monitor-play', 'Video'],
        ['Dailymotion', 'www.dailymotion.com', '#425598', 'monitor-play', 'Video'],
        ['FOSDEM', 'video.fosdem.org', '#397873', 'monitor-play', 'Video'],
        ['Internet Archive', 'archive.org/details/movies', '#773c91', 'monitor-play', 'Video'],
        ['Mixcloud', 'www.mixcloud.com', '#346889', 'headphones', 'System'],
        ['NASA+', 'plus.nasa.gov', '#195ab8', 'monitor-play', 'Video'],
        ['Nebula', 'nebula.tv', '#425598', 'monitor-play', 'Video'],
        ['Niconico', 'www.nicovideo.jp', '#397873', 'monitor-play', 'Video'],
        ['Odysee', 'odysee.com', '#773c91', 'monitor-play', 'Video'],
        ['Patreon', 'www.patreon.com', '#c5573a', 'monitor-play', 'Video'],
        ['PeerTube', 'sepiasearch.org', '#874060', 'monitor-play', 'Video'],
        ['Radio Browser', 'www.radio-browser.info', '#425598', 'headphones', 'System'],
        ['Red Bull TV', 'www.redbull.com/int-en/tv', '#397873', 'monitor-play', 'Video'],
        ['Rumble', 'rumble.com', '#41822b', 'monitor-play', 'Video'],
        ['SoundCloud', 'soundcloud.com', '#c85921', 'headphones', 'System'],
        ['TED Talks', 'www.ted.com/talks', '#b12933', 'monitor-play', 'Video'],
      ],
    ],
  ];
  const catalog = groups.flatMap(([, rows]) => rows);
  const starter = ['YouTube', 'Spotify', 'Plex', 'Twitch'];
  const preset = (name) => catalog.find((c) => c[0] === name);
  const pluginSites = new Map(
    groups.at(-1)[1].map(([name, site]) => [new URL('https://' + site).href, name])
  );
  const make = ([
    name = '',
    site = '',
    color = '#6554be',
    symbol = 'globe',
    keys = 'Standard',
  ] = []) => ({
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
  const isPlayer = (s) => s?.player === 'jellyfin' && s.url === '';
  const playerTile = () => ({
    ...make(['Jellyfin', '', '#162139', 'tv']),
    player: 'jellyfin',
    mode: 'Jellyfin',
  });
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
    nowPlaying,
    pairedId = '',
    inputs = [],
    soundCard = true;
  const linked = () => !!P?.id && window.grayjayPlayer === P.id;
  let enabledSites = new Set();
  async function readSources() {
    if (!linked()) return;
    const owner = P;
    try {
      const sites = await api('grayjaySources');
      if (owner === P && linked()) enabledSites = new Set(Array.isArray(sites) ? sites : []);
    } catch {
      if (owner === P) enabledSites.clear();
    }
  }
  function tvSource(s) {
    const url = urlOf(s?.url);
    if (linked() && url && enabledSites.has(url.href) && pluginSites.has(url.href))
      return pluginSites.get(url.href);
    if (
      !linked() ||
      !url ||
      url.protocol !== 'https:' ||
      url.port ||
      url.pathname !== '/' ||
      url.search ||
      url.hash
    )
      return '';
    return (
      {
        'youtube.com': 'YouTube',
        'twitch.tv': 'Twitch',
        'kick.com': 'Kick',
        'grayjay.app': 'Grayjay',
      }[url.hostname.replace(/^www[.]/, '')] || ''
    );
  }
  const opensTV = (s) =>
    tvSource(s) &&
    (s.mode === 'Grayjay' ||
      (s.mode === 'Automatic' &&
        (!s.browser || s.browser === 'Any') &&
        (tvSource(s) === 'Grayjay' || P.grayjayOptions?.automatic !== false)));
  function settingsPage(setting) {
    const tv = linked()
      ? setting(
          'Grayjay enhancements',
          'Full-screen TV, video playback, feed filters and SponsorBlock.',
          btn('media-tvSettings', '', 'tv-minimal-play', 'Grayjay', 'primary')
        ) +
        setting(
          'Grayjay TV',
          'Opens on Following by default. Choose Edit sections in the TV menu to change the order or start screen.',
          btn('media-tvOpen', '', 'play', 'Open Grayjay')
        ) +
        '<div class="row setting"><div class="grow"><b id="grayjay-version">Grayjay updates</b><p id="grayjay-status">Checking the installed player…</p></div>' +
        btn('media-tvUpdate', '', 'refresh-cw', 'Check now') +
        '</div>'
      : '';
    return (
      setting(
        'Media apps',
        'Choose which services appear on the Media tab. Each player has their own selection.',
        btn('media-choices', '', 'layout-grid', 'Choose apps', 'primary')
      ) +
      tv +
      setting(
        'Website enhancements',
        'Browser choice, ad filtering, SponsorBlock, BetterTTV and playback controls for websites.',
        btn('media-webSettings', '', 'globe', 'Websites')
      ) +
      setting(
        'Individual apps',
        'Hold ' + padGuide.label('A') + ' on a tile to change its player and website settings.',
        btn('media-browse', '', 'layout-grid', 'Media apps')
      )
    );
  }
  async function checkVersion() {
    const line = $('#grayjay-status'),
      title = $('#grayjay-version'),
      owner = P;
    if (!line || !linked()) return;
    line.textContent = 'Checking for updates…';
    try {
      const status = await api('grayjayVersion');
      if (!line.isConnected || owner !== P) return;
      const { installed, latest } = status || {};
      if (installed > 0) title.textContent = 'Grayjay · v' + installed;
      line.textContent = !installed
        ? 'Check the Grayjay installation.'
        : !latest
          ? 'Update service unavailable. Try again later.'
          : latest > installed
            ? 'Version ' +
              latest +
              ' is available. Reopen Grayjay and choose Install when prompted.'
            : 'Up to date. Grayjay checks for updates at startup. Sources manage their own updates.';
    } catch {
      if (line.isConnected) line.textContent = 'Couldn’t check for updates. Try again later.';
    }
  }
  function init() {
    streamSettings.resetPicker();
    enabledSites.clear();
    if (!Array.isArray(P.services)) P.services = starter.map((name) => make(preset(name)));
    if (linked()) streamSettings.initTV();
    const valid = (items) =>
      items
        .filter(
          (s) =>
            s &&
            /^media-[a-z0-9-]+$/i.test(s.id) &&
            typeof s.name === 'string' &&
            (urlOf(s.url) || isPlayer(s))
        )
        .map((s) => ({ ...s, kind: 'media', platform: 'Streaming' }));
    P.services = valid(P.services);
    const seen = new Set(P.services.map((s) => s.id));
    P.inactiveServices = valid(Array.isArray(P.inactiveServices) ? P.inactiveServices : []).filter(
      (s) => !seen.has(s.id) && seen.add(s.id)
    );
    // Migrate the original preset grid once. Keep user-created tiles, different
    // player setups, pins, site choices and artwork intact.
    if (!P.mediaSelection) {
      const former = ['Netflix', 'Disney+', 'Prime Video', 'Kick', 'Grayjay'];
      const stock = ['Netflix', 'YouTube', 'Disney+', 'Prime Video', 'Spotify', 'Twitch'].every(
        (n) => P.services.some((s) => matches(s, preset(n)))
      );
      if (stock && (linked() || P.services.length === 6)) {
        const old = P.services.filter(
          (s) =>
            former.includes(s.name) &&
            matches(s, preset(s.name)) &&
            !s.star &&
            (!pinned(s) || linked()) &&
            !s.art
        );
        P.inactiveServices.push(...old);
        const rest = P.services.filter((s) => !old.includes(s));
        const top = starter.map((n) => rest.find((s) => matches(s, preset(n))) || make(preset(n)));
        P.services = [...top, ...rest.filter((s) => !top.includes(s))];
      }
      P.mediaSelection = 1;
    }
    // Replace the old TV shortcut once. Keep the existing tile's ID, pins and artwork.
    if (linked() && !P.grayjayTileAdded) {
      const isGrayjay = (s) => matches(s, preset('Grayjay'));
      if (!P.services.some(isGrayjay)) {
        const saved = P.inactiveServices.find(isGrayjay);
        if (saved) P.inactiveServices.splice(P.inactiveServices.indexOf(saved), 1);
        P.services.push(saved || make(preset('Grayjay')));
      }
      P.grayjayTileAdded = true;
    }
    if (linked()) readSources();
    onlyStars = false;
    nowPlaying = null;
    pairedId = '';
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
  const featured = ['Netflix', 'Disney+', 'Prime Video', 'YouTube', 'Spotify', 'Twitch'].map(
    preset
  );
  // Honor artwork, renames, custom colors and custom websites.
  function appFace(s) {
    if (img(s.art)) return cover(s);
    if (opensTV(s) && s.name === 'Grayjay')
      return (
        '<div class="cover stream-art app-grayjay"><span class="app-name">' +
        icon('tv-minimal-play', 32) +
        'Grayjay</span><small>YouTube · Twitch · Kick</small></div>'
      );
    if (opensTV(s) && s.name === 'Kick')
      return '<div class="cover stream-art app-kick"><span class="app-name">KICK</span></div>';
    const special = {
      Hulu: 'hulu',
      Peacock: 'peacock',
      'Paramount+': 'paramount',
      Crunchyroll: 'crunchyroll',
      HIDIVE: 'hidive',
    };
    if (
      Object.hasOwn(special, s.name) &&
      matches(s, preset(s.name)) &&
      preset(s.name)[2] === s.color
    )
      return `<div class="cover stream-art app-${special[s.name]}"><span class="app-name">${q(s.name)}</span></div>`;
    const symbol = featured.find((d) => d[2] === s.color && d[0] === s.name && matches(s, d))?.[3];
    if (!symbol || !iconNames.has(symbol)) return cover(s);
    return `<div class="cover stream-art app-${symbol}"><span class="app-name">${icon(symbol, 32)}${q(s.name)}</span></div>`;
  }
  function tile(s, compact = false) {
    const tip = q(
      s.name +
        ' · ' +
        (isPlayer(s) ? 'Desktop player' : opensTV(s) ? 'Grayjay TV' : urlOf(s.url)?.host) +
        ' · Hold ' +
        padGuide.label('A') +
        ', press ' +
        padGuide.label('Y') +
        ' or right-click for options'
    );
    return `<button class="tile stream-tile" ${data('media-open', s.id)} title="${tip}" aria-label="Open ${q(s.name)}" aria-haspopup="dialog" draggable="${compact}">${compact ? cover(s) + `<b>${q(s.name)}</b>` : appFace(s)}</button>`;
  }
  function matches(s, def) {
    if (!def) return false;
    if (def[0] === 'Jellyfin') return isPlayer(s);
    const u = urlOf(s.url),
      expected = urlOf(def[1]);
    return (
      !!u &&
      !!expected &&
      u.protocol === expected.protocol &&
      u.port === expected.port &&
      u.hostname.replace(/^www\./, '') === expected.hostname.replace(/^www\./, '') &&
      u.pathname.replace(/\/$/, '') === expected.pathname.replace(/\/$/, '') &&
      !u.search &&
      !u.hash
    );
  }
  const visibleApps = () => P.services.filter((s) => !onlyStars || s.star);
  // All categories use the same draft. Only Save changes the active profile.
  let choices = null;
  const allowed = ([name]) =>
    name === 'Jellyfin' ? typeof window.webkit === 'undefined' : name !== 'Grayjay' || linked();
  function chooseApps() {
    const owner = P,
      all = [...P.services, ...P.inactiveServices],
      claimed = new Set();
    const rows = [];
    for (const def of catalog.filter(allowed)) {
      const item = all.find((s) => !claimed.has(s) && matches(s, def));
      if (item) claimed.add(item);
      rows.push({ def, item, on: !!item && P.services.includes(item) });
    }
    for (const item of all)
      if (!claimed.has(item) && !(item.name === 'Grayjay' && !linked())) {
        rows.push({ item, on: P.services.includes(item) });
      }
    const categories = groups.map(([name, items]) => ({
      name,
      rows: rows.filter((r) => items.includes(r.def)),
    }));
    const at = (name) => rows.find((r) => r.def?.[0] === name);
    categories[4].rows = [
      ...['Grayjay', 'YouTube', 'Twitch', 'Kick'].map(at).filter(Boolean),
      ...categories[4].rows,
    ];
    categories[1].rows.unshift(at('Crunchyroll'));
    categories[1].rows.push(at('Curiosity Stream'));
    categories[3].rows.push(
      ...['Apple Podcasts', 'Mixcloud', 'Radio Browser', 'SoundCloud'].map(at)
    );
    const custom = rows.filter((r) => !r.def);
    if (custom.length) categories.push({ name: 'Custom', rows: custom });
    const parent =
      modal === 'settings'
        ? () => settings('Media')
        : modal === 'mediaOptions'
          ? () => options(find(focusId))
          : null;
    const draftState = (choices = { owner, rows, categories, category: 0, parent, saving: false });
    show(
      'mediaChoices',
      'Choose apps',
      `<div class="choice-tabs filters">${categories.map(({ name }, i) => btn('media-category', i, '', name, i ? '' : 'active')).join('')}</div>
   <div class="choice-grid" role="group" aria-label="Available apps"></div>
   <div class="choice-footer row">
    <span class="choice-count" role="status"></span>
    ${btn('media-starter', '', 'refresh-cw', 'Starter set', 'ghost')}
    ${btn('back', '', '', 'Cancel', 'ghost')}${btn('media-apply', '', 'check', 'Save', 'primary')}
   </div>`,
      parent
    );
    showCategory(0);
    if (linked())
      readSources().then(() => {
        if (choices === draftState && P === owner && modal === 'mediaChoices') updateChoices();
      });
  }
  function choiceLabel(r) {
    const name = r.def?.[0];
    if (name === 'Jellyfin') return 'Desktop player';
    const s = r.item || { url: 'https://' + r.def[1], mode: 'Automatic' };
    if (opensTV(s)) return 'Grayjay TV';
    if (s.mode === 'Built-in') return 'Built-in browser';
    if (s.browser && s.browser !== 'Any' && s.browser !== 'Ask every time') return s.browser;
    return 'Website';
  }
  function updateChoices() {
    const { rows } = choices;
    for (const b of dialog.querySelectorAll('[data-a=media-choice]')) {
      const r = rows[+b.dataset.v];
      b.setAttribute('aria-checked', String(r.on));
      b.querySelector('small').textContent = choiceLabel(r);
    }
    dialog.querySelector('.choice-count').textContent =
      rows.filter((r) => r.on).length + ' selected';
  }
  function showCategory(i) {
    const group = choices.categories[i];
    if (!group) return;
    choices.category = i;
    dialog.querySelectorAll('.choice-tabs button').forEach((b, j) => {
      b.classList.toggle('active', i === j);
      b.setAttribute('aria-pressed', String(i === j));
    });
    const grid = dialog.querySelector('.choice-grid');
    grid.innerHTML = group.rows
      .map((r) => {
        const name = r.item?.name || r.def[0],
          symbol = r.item?.symbol || r.def?.[3],
          tone = r.item ? color(r.item) : r.def[2];
        const mark = icon(iconNames.has(symbol) ? symbol : 'globe', 21);
        return `<button ${data('media-choice', choices.rows.indexOf(r))} role="checkbox" aria-label="${q(name)}" class="media-choice">
    <span class="choice-icon" style="--tone:${tone}">${mark}</span>
    <span class="choice-label"><b>${q(name)}</b><small></small></span>
    <span class="choice-check">${icon('check', 15)}</span></button>`;
      })
      .join('');
    grid.scrollTop = 0;
    updateChoices();
    dialog.querySelector('.choice-tabs .active').focus({ preventScroll: true });
  }
  function navigateChoices(dir) {
    if (modal !== 'mediaChoices' || !['up', 'down', 'left', 'right'].includes(dir)) return false;
    const current = document.activeElement,
      grid = dialog.querySelector('.choice-grid'),
      apps = [...grid.children];
    const i = apps.indexOf(current),
      cols = getComputedStyle(grid).gridTemplateColumns.split(' ').length;
    if (i >= 0) {
      if (dir === 'up' && i < cols) dialog.querySelector('.choice-tabs .active').focus();
      else if (
        (dir === 'down' && Math.floor(i / cols) === Math.floor((apps.length - 1) / cols)) ||
        (dir === 'right' && i === apps.length - 1)
      )
        dialog.querySelector('[data-a=media-apply]').focus();
      else if ((dir === 'left' && i % cols === 0) || (dir === 'right' && i % cols === cols - 1))
        return true;
      else
        focusItem(
          apps[Math.min(apps.length - 1, i + { up: -cols, down: cols, left: -1, right: 1 }[dir])]
        );
      return true;
    }
    if (current.closest('.choice-tabs')) {
      if (dir === 'down') {
        showCategory(+current.dataset.v);
        focusItem(grid.firstElementChild);
        return true;
      }
      if (dir === 'left' || dir === 'right') {
        const index = +current.dataset.v + (dir === 'left' ? -1 : 1);
        if (choices.categories[index]) showCategory(index);
        return true;
      }
    }
    if (current.closest('.choice-footer') && dir === 'up') {
      focusItem(apps.at(-1));
      return true;
    }
    return false;
  }
  async function applyChoices() {
    const c = choices;
    if (c.saving || c.owner !== P || modal !== 'mediaChoices') return;
    const shown = c.rows.filter((r) => r.on);
    const selected = new Set(shown.map((r) => r.item).filter(Boolean));
    const before = P.services,
      hidden = P.inactiveServices;
    const active = c.reset ? [] : before.filter((s) => selected.has(s));
    for (const r of shown) {
      if (r.item && active.includes(r.item)) continue;
      active.push(r.item || (r.def[0] === 'Jellyfin' ? playerTile() : make(r.def)));
    }
    const inactive = [...before, ...hidden].filter((s) => !selected.has(s));
    c.saving = true;
    // Save the proposed list as one record. On failure keep the draft open.
    try {
      await api('save', { v: { ...P, services: active, inactiveServices: inactive } });
      if (P !== c.owner) return;
      P.services = active;
      P.inactiveServices = inactive;
      onlyStars = false;
      if (!find(focusId)) focusId = active[0]?.id || '';
      if (modal === 'mediaChoices' && choices === c) {
        if (c.parent && tab !== 'Media') c.parent();
        else close();
      }
      render(true);
      toast(active.length + ' apps selected');
    } finally {
      c.saving = false;
    }
  }
  function page() {
    const list = visibleApps();
    return `<div class="stream-page"><div class="media-board${list.length === 4 ? ' four' : ''}"><div class="row between media-bar"><h2>${onlyStars ? 'Favorites' : 'Media'}</h2><div class="row">${btn('media-choices', '', 'layout-grid', 'Choose apps') + btn('media-manage', '', 'settings-2', '', '', 'Media options')}</div></div><section class="stream-grid${list.length > 6 ? ' many' : list.length && list.length < 3 ? ' few' : ''}" aria-label="${onlyStars ? 'Favorite apps' : 'Media apps'}">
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
   </section></div></div>`;
  }
  function list() {
    const jellyfin =
      typeof window.webkit === 'undefined' && !P.services.some(isPlayer)
        ? option('media-addPlayer', '', 'tv-minimal-play', 'Jellyfin', 'Desktop player')
        : '';
    let others = catalog
      .map(([name, site, , symbol], i) => {
        if (
          name === 'Jellyfin' ||
          !allowed(catalog[i]) ||
          P.services.some((s) => matches(s, catalog[i]))
        )
          return '';
        return option('media-preset', i, symbol, name, site);
      })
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
   ${(!homePin ? btn('media-choices', '', 'layout-grid', 'Choose apps', 'primary') : '') + btn('media-custom', '', 'globe', 'Custom website') + (!P.services.length && !homePin ? btn('media-manage', '', 'settings-2', 'Media options') : '')}
   ${existing ? '<h3>My services</h3><div class="options">' + existing + '</div>' : ''}
   ${others || jellyfin ? '<h3>More services</h3><div class="options">' + jellyfin + others + '</div>' : ''}</div>`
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
    ${
      isPlayer(s)
        ? option(
            'media-player',
            s.id,
            'settings-2',
            'Jellyfin player',
            'Choose a Windows player or get the app'
          )
        : `
    ${option('media-edit', s.id, 'pencil', 'Edit app', opensTV(s) ? 'Opens in Grayjay · TV controls' : 'Browser, artwork and controls')}
    ${tvSource(s) ? option('media-tvSettings', s.id, 'tv-minimal-play', 'Grayjay enhancements', 'TV playback and feed settings') : ''}
    ${tvSource(s) === 'Grayjay' ? '' : option('media-enhance', s.id, 'sliders-horizontal', 'Website enhancements', s.enhancements ? 'Custom for this website' : 'Player defaults')}
    ${option('media-once', s.id, 'external-link', 'Open in browser once')}`
    }
    ${option('media-remove', s.id, 'trash-2', 'Remove app')}
   </div>
   ${here ? `<div class="options">${option('media-choices', '', 'layout-grid', 'Choose apps') + option('media-add', '', 'plus', 'Add app') + option('media-manage', s.id, 'settings-2', 'Media options')}</div>` : ''}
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
    ${option('media-choices', '', 'layout-grid', 'Choose apps', 'Show or hide services') + option('media-custom', '', 'globe', 'Custom website')}
    ${linked() ? option('media-tvOpen', '', 'play', 'Open Grayjay', 'Go to your TV start screen') + option('media-tvSettings', '', 'tv-minimal-play', 'Grayjay enhancements', 'TV playback and feed settings') : ''}
    ${option('media-settings', '', 'settings-2', 'Website enhancements', 'Browser and player defaults')}
    ${option('media-guide', '', 'gamepad-2', 'Vibe Pad controls')}
    ${P.services.length ? option('media-stars', '', 'star', onlyStars ? 'Show all apps' : 'Show favorites') : ''}
    ${visibleApps().length > 1 ? option('display-order', '', 'move', 'Edit order') : ''}
    ${typeof window.webkit === 'undefined' ? option('media-inputs', '', 'monitor-play', 'Shield HDMI') : ''}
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
   <div class="row wrap"><label class="grow">Open with${select('launchMode', tvSource(s) ? ['Grayjay', ...modes] : modes, opensTV(s) ? 'Grayjay' : s.mode)}</label>
    <label class="grow">Browser${select('streamBrowser', browsers, s.browser === 'Any' ? 'Player default' : s.browser)}</label>
    <label class="grow">Pad shortcuts${select('streamKeys', layouts, s.keys)}</label></div>
   <small>${tvSource(s) ? 'Grayjay opens the TV grid. Choose External or Built-in to use the website. Browser settings and enhancements apply only to websites.' : 'Automatic follows your browser preference. Each browser keeps a separate sign-in. Built-in always opens inside VibeHub.'}</small>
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
    const modeHelp = () => {
      const tv = $('#launchMode').value === 'Grayjay';
      $('#streamBrowser').disabled = $('#streamKeys').disabled = tv;
      if (tv)
        $('#key-help').textContent =
          'D-pad to move, A to watch, B to return and X for the keyboard.';
      else help();
    };
    $('#launchMode').onchange = modeHelp;
    $('#streamKeys').onchange = help;
    modeHelp();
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
  function playerPanel(s, missing = false) {
    show(
      'mediaPlayer',
      'Jellyfin',
      `<div class="stack stream-actions">
   <p>${missing ? 'VibeHub couldn’t find a Jellyfin player on this PC. Choose the installed app or download it, then try again.' : 'VibeHub opens Jellyfin Media Player or Jellyfin Desktop full screen. Jellyfin manages its own sign-in.'}</p>
   ${btn('media-findPlayer', s.id, 'folder-search', 'Choose installed player', 'primary')}
   ${btn('media-getPlayer', '', 'external-link', 'Get Jellyfin Media Player')}
   ${missing ? btn('media-open', s.id, 'refresh-cw', 'Try again') : ''}</div>`,
      missing ? null : () => options(s)
    );
  }
  async function launch(s, once, choice = '', ignore = false, toolbar = false) {
    if (busy || !s) return;
    busy = true;
    try {
      const owner = P.id;
      if (linked() && pluginSites.has(urlOf(s.url)?.href)) {
        await readSources();
        if (P?.id !== owner) return;
      }
      const player = isPlayer(s),
        native = opensTV(s) && !once && !choice;
      const route = player
        ? { mode: 'Jellyfin' }
        : native
          ? { mode: 'Grayjay', browser: 'Any', extras: {} }
          : await streamSettings.resolve(s, once, choice, ignore);
      if (!route || P?.id !== owner) return;
      close();
      music(false);
      focusId = s.id;
      if (route.extras?.bttv) toast('Checking BetterTTV…');
      const result = await api(
        'openMedia',
        player
          ? { mode: 'Jellyfin', owner }
          : {
              url: s.url,
              ...route,
              toolbar,
              keys: native ? 'Video' : s.keys,
              owner,
              serviceName: s.name,
            }
      );
      if (P?.id !== owner) return;
      if (player && result.missing) return playerPanel(s, true);
      if (route.remember && !(once && opensTV(s))) {
        s.mode = route.mode;
        s.browser = route.browser;
      }
      nowPlaying = { ...s, engine: result.engine };
      s.opened = Date.now();
      await save();
      // Rebuilding the focused tile after handoff can activate Hub over Grayjay.
      if (!native && !player) render();
      if (result.note) toast(result.note);
    } finally {
      busy = false;
    }
  }
  async function chooseInput() {
    if (nowPlaying) return toast('Close the current service before opening HDMI.');
    const who = P.id;
    inputs = await api('inputs');
    if (P?.id !== who) return;
    inputs = Array.isArray(inputs) ? inputs : [];
    inputPanel();
  }
  function inputPanel() {
    const items = inputs
      .map((x, i) =>
        option(
          'media-input',
          i,
          'monitor-play',
          x.name,
          x.preferred ? 'Open HDMI preview' : 'Video input · Select only your capture card'
        )
      )
      .join('');
    show(
      'mediaInputs',
      'Shield · HDMI input',
      `<div class="stack">
   <p>Connect Shield HDMI OUT to the card’s HDMI IN, then connect the card to a USB 3 port. Use HDMI OUT on the card for an optional TV.</p>
   ${items ? '<div class="options">' + items + '</div>' : '<div class="inset"><b>No capture input detected</b><p>Connect the card and check the manufacturer’s driver, then refresh.</p></div>'}
   <div class="row wrap">${btn('media-inputs', '', 'refresh-cw', 'Refresh inputs', 'primary')}${btn('media-soundCard', '', 'volume-2', soundCard ? 'HDMI audio on' : 'HDMI audio off')}</div>
   <small>Live preview only. Select your card to start. HDCP-protected shows may be blank. Use the Shield remote for playback. Open Vibe Guide to play a game.</small>
   </div>`
    );
  }
  async function openInput(i) {
    if (busy || nowPlaying || !inputs[i]) return;
    busy = true;
    try {
      const who = P.id,
        result = await api('openInput', { device: inputs[i].id, sound: soundCard, owner: who });
      if (P?.id !== who) return;
      close();
      music(false);
      nowPlaying = { id: 'hdmi-shield', name: 'Shield HDMI', engine: result.engine };
      render();
      if (result.note) toast(result.note);
    } finally {
      busy = false;
    }
  }
  function event(d) {
    if (d.mediaEvent === 'hideMenu') {
      if (modal === 'mediaControls') close();
      return;
    }
    if (d.mediaEvent === 'parked' && P?.id === d.player) {
      pairedId = d.game;
      go('Library');
      return;
    }
    if (d.mediaEvent === 'unpark') {
      pairedId = '';
      if (!modal && tab === 'Library') render();
      return;
    }
    if (d.mediaEvent === 'closed') {
      if (modal === 'mediaControls') close();
      pairedId = '';
      nowPlaying = null;
      if (!modal && tab === 'Library') render();
      if (d.note) toast(d.note);
      return;
    }
    if (!nowPlaying || d.mediaEvent !== 'menu') return;
    const action = (key, ic, title) => btn('media-command', key, ic, title);
    const host = !isPlayer(nowPlaying) && (d.host || urlOf(nowPlaying.url)?.host);
    show(
      'mediaControls',
      nowPlaying.name,
      `<div class="stack"><p>${q(nowPlaying.engine)}${host ? ' · ' + q(host) : ''}</p>
   ${btn('media-command', 'resume', 'monitor-play', 'Return to player', 'primary')}${typeof window.webkit === 'undefined' ? option('media-games', '', 'gamepad-2', 'Play a game', 'Playing video moves to the corner when the game opens.') + btn('vibeGuide', '', 'picture-in-picture-2', 'Vibe Guide') : ''}
   <div class="options">${nowPlaying.id === 'hdmi-shield' ? action('stop', 'square', 'Close input') : action('play', 'play', 'Play / pause') + action('back', 'arrow-left', 'Go back') + action('prev', 'rewind', 'Rewind') + action('next', 'fast-forward', 'Forward') + action('down', 'volume-1', 'Quieter') + action('up', 'volume-2', 'Louder') + (isPlayer(nowPlaying) ? '' : action('reload', 'refresh-cw', 'Reload')) + action('stop', 'square', 'Close service')}</div>
   <p>${nowPlaying.engine === 'Grayjay' ? 'View toggles chat in full screen. Press D-pad right with chat open to switch layouts. ' : ''}Press both sticks to close the service and return to Hub.</p></div>`
    );
  }
  async function handle(a, v) {
    const s = find(v);
    switch (a) {
      case 'choices':
        return chooseApps();
      case 'category':
        if (modal === 'mediaChoices' && !choices.saving) return showCategory(+v);
        return;
      case 'choice': {
        if (modal !== 'mediaChoices' || choices.saving) return;
        const r = choices.rows[+v];
        r.on = !r.on;
        return updateChoices();
      }
      case 'starter':
        if (modal !== 'mediaChoices' || choices.saving) return;
        choices.reset = true;
        choices.rows.forEach(
          (r) => (r.on = starter.includes(r.def?.[0]) || (linked() && r.def?.[0] === 'Grayjay'))
        );
        return showCategory(0);
      case 'apply':
        return applyChoices();
      case 'resumePair':
        if (pairedId && byID[pairedId] && active[pairedId])
          return extraTools.launch(byID[pairedId]);
        return toast('The game closed. Choose it again from your library.');
      case 'inputs':
        return chooseInput();
      case 'soundCard':
        soundCard = !soundCard;
        return inputPanel();
      case 'input':
        return openInput(Number(v));
      case 'games':
        go('Library');
        return;
      case 'settings':
        return streamSettings.showPanel(null);
      case 'browse':
        return go('Media');
      case 'tvOpen': {
        if (!linked()) return;
        const app = P.services.find((s) => tvSource(s) === 'Grayjay');
        return launch(
          app && opensTV(app)
            ? app
            : { ...make(catalog.find((c) => c[0] === 'Grayjay')), mode: 'Grayjay' },
          false
        );
      }
      case 'tvSettings':
        if (linked()) return streamSettings.showTV(s);
        return;
      case 'tvUpdate':
        return checkVersion();
      case 'tvToggle':
        if (linked()) return streamSettings.toggleTV(v);
        return;
      case 'webSettings':
        return streamSettings.showPanel(null, '', 0, () => settings('Media'));
      case 'webOnce':
        return launch(s, true, 'Built-in');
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
      case 'command': {
        const fromMenu = modal === 'mediaControls';
        if (fromMenu && nowPlaying?.engine === 'Grayjay') close();
        await api('mediaCommand', { command: v, fromMenu });
        if (modal === 'mediaControls') close();
        return;
      }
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
      case 'addPlayer': {
        if (typeof window.webkit !== 'undefined' || P.services.some(isPlayer)) return;
        const item = P.inactiveServices.find(isPlayer) || playerTile();
        P.inactiveServices = P.inactiveServices.filter((x) => x !== item);
        return finish(
          item.id,
          homePin ? 'Jellyfin added to Quick launch' : 'Jellyfin added to Media',
          {
            services: [...P.services, item],
            dock: pinsFor(item, homePin),
          },
          true
        );
      }
      case 'player':
        if (isPlayer(s)) return playerPanel(s);
        return;
      case 'findPlayer': {
        const start = modal;
        if (
          !isPlayer(s) ||
          !(await api('chooseJellyfin', { owner: P.id })) ||
          find(v) !== s ||
          modal !== start
        )
          return;
        return finish(s.id, 'Jellyfin player selected');
      }
      case 'getPlayer':
        return api('getJellyfin');
      case 'custom':
      case 'preset': {
        if (modal === 'mediaManage') homePin = false;
        const def = a === 'preset' ? catalog[v] : null;
        const existing = def && P.inactiveServices.find((x) => matches(x, def));
        draft = existing ? { ...existing } : make(def || []);
        return editor();
      }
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
          `<div class="stack"><p>${isPlayer(s) ? 'This removes the shortcut and pin for this profile. Jellyfin stays installed.' : 'This removes the shortcut and its pin for this player. Sign out on the website to end your session.'}</p>${btn('back', '', 'arrow-left', 'Keep service') + btn('media-delete', v, 'trash-2', 'Remove')}</div>`,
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
        if ($('#launchMode').value === 'Grayjay' && !tvSource({ url: url.href }))
          return toast('Choose a website player for this address');
        const old = find(draft.id),
          on = $('#stream-pin').checked;
        Object.assign(draft, {
          name,
          url: url.href,
          mode: $('#launchMode').value,
          browser:
            $('#streamBrowser').value === 'Player default' ? 'Any' : $('#streamBrowser').value,
          keys: $('#streamKeys').value,
        });
        const changes = {
          dock: pinsFor(draft, on),
          services: old
            ? P.services.map((item) => (item === old ? { ...draft } : item))
            : [...P.services, { ...draft }],
        };
        if (!old) changes.inactiveServices = P.inactiveServices.filter((s) => s.id !== draft.id);
        return finish(draft.id, name + (on ? ' saved to Quick launch' : ' saved'), changes, true);
      }
    }
  }
  async function fromGuide(id) {
    if (id === 'hdmi-shield') {
      go('Media');
      return chooseInput();
    }
    let s = find(id);
    if (!s && id.startsWith('preset:')) {
      const def = catalog.find((x) => x[0] === id.slice(7));
      if (!def) return;
      s = P.services.find((x) => urlOf(x.url)?.host === def[1].split('/')[0]);
      if (!s) s = make(def);
    }
    if (s) await launch(s, false);
  }
  return {
    navigateChoices,
    homeAction: () => btn('media-choices', '', 'layout-grid', 'Choose apps', 'ghost'),
    parked: () => pairedId,
    init,
    find,
    cover,
    page,
    tile,
    handle,
    event,
    fromGuide,
    settingsPage,
    checkVersion,
    watching: () => !!nowPlaying && typeof window.webkit === 'undefined',
  };
})();
