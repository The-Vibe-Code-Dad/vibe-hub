const streamSettings = (() => {
  const choices = ['Brave', 'Edge', 'Chrome', 'Chromium', 'Firefox', 'Vivaldi'];
  const list = [
    [
      'ads',
      'Ad and tracker filter',
      'Block requests to common advertising and analytics hosts. Embedded video ads may still play.',
      'shield-check',
    ],
    [
      'sponsor',
      'SponsorBlock for YouTube',
      'Skip sponsors and show more skip options. Check the community database every five minutes using a short video hash prefix.',
      'fast-forward',
    ],
    [
      'chapters',
      'Also skip intros, outros and self-promotion',
      'Uses SponsorBlock segments when SponsorBlock is on.',
      'skip-forward',
    ],
    [
      'bttv',
      'BetterTTV for Twitch',
      'Load the official BetterTTV script from its CDN on Twitch. Check for updates daily.',
      'twitch',
    ],
    [
      'skipIntro',
      'Skip visible intros and recaps',
      'Use supported skip buttons on Netflix, Prime Video and Disney+.',
      'clapperboard',
    ],
    [
      'clean',
      'Hide player overlays',
      'Reduce YouTube end cards and Twitch extension overlays.',
      'monitor-play',
    ],
    ['shorts', 'Hide YouTube Shorts', 'Hide Shorts shelves and navigation links.', 'video'],
    [
      'dim',
      'Focus mode',
      'Hide YouTube recommendations and comments or the Twitch chat sidebar.',
      'panels-top-left',
    ],
    [
      'autoNext',
      'Turn off YouTube autoplay',
      'Switch off the next video on YouTube when the player offers it.',
      'circle-pause',
    ],
  ];
  let installed = [],
    editing = null,
    returnTo = null,
    selection = null;
  const allowed = (host, root) => host === root || host.endsWith('.' + root);
  function flags(s) {
    const target = s?.enhancements || P.enhancements || {};
    return Object.fromEntries(list.map(([k]) => [k, target[k] === true]));
  }
  // Use the same site and dependency rules in the panel and at launch.
  function available(s, f) {
    const host = s ? new URL(s.url).hostname : '';
    const youtube = allowed(host, 'youtube.com'),
      twitch = allowed(host, 'twitch.tv');
    return list.filter(([key]) => {
      if (key === 'chapters' && !f.sponsor) return false;
      if (!s) return true;
      switch (key) {
        case 'sponsor':
        case 'chapters':
        case 'shorts':
        case 'autoNext':
          return youtube;
        case 'bttv':
          return twitch;
        case 'clean':
        case 'dim':
          return youtube || twitch;
        case 'skipIntro':
          return ['disneyplus.com', 'netflix.com', 'primevideo.com', 'amazon.com'].some((x) =>
            allowed(host, x)
          );
        default:
          return true;
      }
    });
  }
  function applicable(s) {
    const f = flags(s),
      keys = new Set(available(s, f).map(([key]) => key));
    return Object.fromEntries(list.map(([key]) => [key, keys.has(key) && f[key]]));
  }
  function toggle(key, name, desc, ic, on) {
    return `<button ${data('media-toggle', key)} class="opt stream-opt" role="switch" aria-checked="${!!on}">${icon(ic, 22)}<div class="grow">${q(name)}<small>${q(desc)}</small></div><span class="switch ${on ? 'on' : ''}"></span></button>`;
  }
  async function showPanel(s, restore = '', pos = 0) {
    const owner = P.id;
    if (!restore)
      returnTo =
        modal === 'mediaPick' ? () => restorePicker() : s ? () => media.handle('options', s.id) : null;
    if (!restore) installed = (await api('mediaBrowsers')).installed;
    if (P?.id !== owner) return;
    editing = s;
    const f = flags(s),
      inherit = s && !s.enhancements;
    const defaults = ['Ask every time', 'Built-in', ...installed];
    const current = s?.browser && s.browser !== 'Any' ? s.browser : P.mediaBrowser || 'Ask every time';
    const selected = defaults.includes(current) ? current : 'Ask every time';
    const rows = available(s, f),
      count = rows.filter(([key]) => f[key]).length;
    show(
      'mediaSettings',
      s ? s.name + ' · Enhancements' : 'Media settings',
      `<div class="stack stream-preferences">
    ${
      s
        ? toggle(
            'inherit',
            'Use player settings',
            inherit
              ? 'Change any switch below to customize just this app.'
              : 'Turn on to replace this app’s changes with your player settings.',
            'user',
            inherit
          )
        : `<label class="row between"><b>Preferred browser</b>${select('preferredBrowser', defaults, selected)}</label>
    <small>Applies to services using your default. Edit a service to choose a different browser.</small>`
    }
    <div class="inset row">${icon('shield', 25)}<div class="grow"><b>Brave Shields</b><small>${installed.includes('Brave') ? 'Choose Brave for built-in ad blocking. Use the lion icon in its toolbar to toggle Shields for each site.' : 'Install Brave to use its Shields controls.'}</small></div>
    ${s && installed.includes('Brave') ? btn('media-shields', s.id, 'external-link', 'Open in Brave') : ''}</div>
    <div class="row between"><h3>Extras · ${count} on</h3><small>Applies on the next launch</small></div>
    ${rows.map(([key, name, desc, ic]) => toggle(key, name, desc, ic, f[key])).join('')}
    <small>Extras work in the built-in player, Brave, Edge and compatible Chromium builds. Site changes may affect individual features.</small>
    ${btn('back', '', 'check', 'Done', 'primary')}</div>`,
      returnTo
    );
    const pref = $('#preferredBrowser');
    if (pref)
      pref.onchange = () => {
        P.mediaBrowser = pref.value;
        save();
      };
    if (restore) {
      dialog.querySelector('[data-v="' + restore + '"]')?.focus({ preventScroll: true });
      dialog.scrollTop = pos;
    }
  }
  async function toggleFlag(key) {
    const s = editing,
      pos = dialog.scrollTop;
    if (key === 'inherit' && s) {
      if (s.enhancements) delete s.enhancements;
      else s.enhancements = flags();
    } else {
      // flags() returns a fresh copy, so the first edit leaves player defaults intact.
      const f = flags(s);
      if (!available(s, f).some(([name]) => name === key)) return;
      f[key] = !f[key];
      if (!f.sponsor) f.chapters = false;
      (s || P).enhancements = f;
    }
    await save();
    if (modal === 'mediaSettings') showPanel(s, key, pos);
  }
  const supports = (name) => ['Built-in', 'Brave', 'Edge', 'Chromium'].includes(name);
  function resetPicker() {
    selection = null;
  }
  function restorePicker() {
    if (!selection || selection.owner !== P) return;

    const { s, available, force, chosen, remember, parent, once } = selection;
    browserPicker(s, available, force, parent, once);
    if (!once) $('#rememberBrowser').checked = remember;
    $$('#browser-actions button')
      .find((b) => b.dataset.v === chosen)
      ?.focus();
  }
  function browserPicker(s, available, force, parent, once = false) {
    selection = { owner: P, s, available, force, chosen: '', remember: false, parent, once };
    const extras = Object.values(applicable(s)).some(Boolean);
    const names = force && available.length ? available : ['Built-in', ...available];
    const rows = names
      .map((name) =>
        option(
          'media-use',
          name,
          name === 'Built-in' ? 'tv-minimal-play' : name === 'Brave' ? 'shield' : 'globe',
          name,
          extras && !supports(name)
            ? 'Open without VibeHub extras'
            : name === 'Brave'
              ? 'Dedicated profile with Brave Shields'
              : name === 'Built-in'
                ? 'Inside VibeHub'
                : 'Dedicated streaming profile'
        )
      )
      .join('');
    show(
      'mediaPick',
      'Open ' + s.name,
      `<div class="stack"><p>${force && !available.length ? 'No supported external browser found. You can choose the built-in player instead.' : 'Each browser keeps a separate sign-in for this player.'}</p>
   <div id="browser-actions" ${data('media-nothing', s.id)} class="options">${rows || '<p>Install a supported browser or choose Built-in.</p>'}</div>
   ${once ? '' : '<label class="row"><input type="checkbox" id="rememberBrowser">Remember for this service</label>'}
   ${btn('media-settings', '', 'settings-2', 'Player defaults')}</div>`,
      parent
    );
  }
  async function resolve(s, force, choice, ignore) {
    const owner = P,
      origin = modal,
      view = dialog.firstElementChild,
      originalTab = tab;
    const info = await api('mediaBrowsers', { url: s.url });
    if (owner !== P || origin !== modal || view !== dialog.firstElementChild || originalTab !== tab)
      return;
    const name =
      choice || (s.browser !== 'Any' && s.browser ? s.browser : P.mediaBrowser || 'Ask every time');
    if (!choice || !selection || selection.s !== s) {
      const parent =
        modal === 'mediaOptions' || modal === 'mediaSettings'
          ? () => media.handle('options', s.id)
          : null;
      selection = {
        owner: P,
        s,
        available: info.installed,
        force: force || s.mode === 'External',
        chosen: '',
        remember: false,
        parent,
      };
    }
    if (force && !choice) return browserPicker(s, info.installed, false, selection.parent, true);
    const preferEmbedded = !force && !choice && s.mode === 'Built-in';
    const engine = preferEmbedded ? 'Built-in' : name;
    if (
      (!choice && s.mode === 'External' && engine === 'Built-in') ||
      (engine !== 'Built-in' && !info.installed.includes(engine))
    ) {
      return browserPicker(s, info.installed, selection.force, selection.parent);
    }
    const extras = applicable(s);
    if (!supports(engine) && !ignore && Object.values(extras).some(Boolean)) {
      selection.chosen = engine;
      show(
        'mediaUnsupported',
        'Open without extras?',
        `<div class="stack"><p>${q(engine)} can open ${q(s.name)}, but VibeHub can’t load its extras there.</p>
    ${btn('media-plain', s.id, 'external-link', 'Continue in ' + engine) + btn('media-choose', s.id, 'globe', 'Choose another browser')}</div>`,
        restorePicker
      );
      dialog.dataset.engine = engine;
      return;
    }
    return {
      remember:
        !force &&
        !selection.once &&
        selection?.remember &&
        selection.s === s &&
        selection.chosen === engine,
      mode: engine === 'Built-in' ? 'Built-in' : 'External',
      browser: engine === 'Built-in' ? 'Any' : engine,
      extras: ignore ? {} : extras,
    };
  }
  function selectBrowser(choice) {
    if (!selection || selection.owner !== P || modal !== 'mediaPick') return;
    selection.chosen = choice;
    selection.remember = !selection.once && $('#rememberBrowser').checked;
    return selection.s;
  }
  return { resetPicker, choices, showPanel, toggleFlag, resolve, selectBrowser, restorePicker };
})();
