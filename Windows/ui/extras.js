// Per-title overrides live with the player's other game preferences. Only launch
// requests carry the resolved target, so changing it never changes a checkpoint ID.
const gameUpscaler = (() => {
  const targets = ['720', '1080', '1440', '2160'];
  const label = (v) => (v === '2160' ? '4K' : v + 'p');
  const current = (g) => {
    const value = P.meta[g.id]?.upscaleTarget;
    return value === 'off' || targets.includes(value) ? value : 'default';
  };
  function launch(g) {
    const value = g.kind === 'rom' ? current(g) : 'default';
    if (targets.includes(value) && !support(g).pending)
      return { emulatorUpscaling: true, upscaleTarget: value };
    return { emulatorUpscaling: value !== 'off' && P.emulatorUpscaling !== false };
  }

  function support(g) {
    const player = extraTools.handler(g);
    if (!player) return { pending: 'Choose an emulator to use this preset.' };
    const exe = player.exe
      .split(/[\\/]/)
      .pop()
      .toLowerCase()
      .replace(/\.exe$/, '');
    const args = player.args || '';
    const custom = { pending: 'Custom launch settings take priority over this preset.' };
    if (/^retroarch(?:[._-].*appimage)?$/.test(exe)) {
      if (/(?:^|\s)(?:-c|--config)(?:\s|=)/.test(args)) return custom;
      if (/mupen64plus_next_libretro\.(dll|so)/i.test(args))
        return {
          note: 'Mupen64Plus-Next uses the selected height with GLideN64. Core overrides take priority.',
          n64: true,
        };
      if (args.includes('--set-shader')) return custom;
      return {
        note: 'RetroArch uses installed shaders and keeps the game’s proportions. Custom shaders or missing shader files can prevent scaling.',
      };
    }
    if (/^dolphin(?:-emu(?:-qt)?|[._-].*appimage)?$/.test(exe))
      return /InternalResolution=/i.test(args)
        ? custom
        : {
            note: 'Dolphin adjusts its internal resolution in whole steps.',
            factors: [2, 3, 4, 6],
          };
    if (/^ppsspp(?:windows(?:64)?|sdl|qt|[._-].*appimage)?$/.test(exe))
      return args.includes('--resolution-scale')
        ? custom
        : {
            note: 'PPSSPP 2.0.1 uses the closest PSP resolution for each target.',
            factors: [3, 4, 5, 8],
          };
    if (/^mgba(?:-qt|[._-].*appimage)?$/.test(exe) && g.platform === 'Game Boy Advance')
      return /videoScale=|hwaccelVideo=0/.test(args)
        ? custom
        : {
            note: 'mGBA needs OpenGL hardware rendering for Game Boy Advance scaling.',
            factors: [5, 7, 9, 14],
          };
    return {
      pending:
        'This emulator controls its own resolution. Presets work with RetroArch, Dolphin, PPSSPP and mGBA for Game Boy Advance.',
    };
  }

  function controls(g) {
    const emulator = emulatorPicks.gameButton(g);
    if (g.kind !== 'rom') return emulator;
    const value = current(g);
    const text = value === 'default' ? 'Player default' : value === 'off' ? 'Off' : label(value);
    const status = targets.includes(value) && support(g).pending ? ' · Inactive' : '';
    return (
      '<div class="options">' +
      emulator +
      option('upscaler', g.id, 'scaling', 'Upscaler', text + status) +
      '</div>'
    );
  }

  function restore(g) {
    if (!byID[g.id]) return close();
    details(g.id, gameTab);
    const button = dialog.querySelector('[data-a=upscaler]');
    if (button) focusItem(button);
  }

  function open(g) {
    if (modal !== 'details' || g?.kind !== 'rom' || g.id !== context) return;
    const { note, factors, pending, n64 } = support(g);
    const selected = current(g);
    const choice = (v, title, sub) => {
      const on = selected === v;
      return `<button ${data('setUpscale', v)} class="opt ${on ? 'active' : ''}" aria-pressed="${on}">
        ${icon(on ? 'circle-check' : 'circle', 22)}<div class="grow">${q(title)}<small>${q(sub)}</small></div></button>`;
    };
    const when = pending
      ? 'You can save a preset for a compatible emulator.'
      : active[g.id]
        ? 'Save and close the game, then launch it again to apply changes.'
        : 'Applies on the next launch of this game.';
    const items =
      choice('default', 'Player default', P.emulatorUpscaling === false ? 'Off' : 'Auto') +
      choice('off', 'Off', 'Use emulator settings') +
      targets
        .map((v, i) => {
          const size = (n64 ? (v * 4) / 3 + ' × ' + v + ' or ' : '') + (v * 16) / 9 + ' × ' + v;
          return choice(v, label(v), factors ? factors[i] + '× native' : size);
        })
        .join('');
    show(
      'upscaler',
      'Upscaler',
      `<div class="stack">
      <div><b>${q(nm(g))}</b><p>${q(P.name)} · ${when}</p></div>
      <div class="options" role="group" aria-label="Resolution">${items}</div>
      <small>${q(pending ? 'Presets are inactive. ' + pending : note)}</small></div>`,
      () => {
        if (!dialog.querySelector('[role=group][aria-busy=true]')) restore(g);
      }
    );
    focusItem(dialog.querySelector('[aria-pressed=true]'));
  }

  async function select(value) {
    const g = byID[context],
      owner = P;
    if (
      modal !== 'upscaler' ||
      g?.kind !== 'rom' ||
      dialog.querySelector('[role=group][aria-busy=true]') ||
      !['default', 'off', ...targets].includes(value)
    )
      return;
    if (current(g) === value) return restore(g);
    const next = { ...owner.meta[g.id] };
    if (value === 'default') delete next.upscaleTarget;
    else next.upscaleTarget = value;
    const group = dialog.querySelector('[role=group]');
    group.setAttribute('aria-busy', 'true');
    try {
      await api('save', { v: { ...owner, meta: { ...owner.meta, [g.id]: next } } });
      if (P !== owner) return;
      owner.meta[g.id] = next;
      if (group.isConnected) restore(g);
    } catch (error) {
      if (group.isConnected) toast('Upscaler was not saved. ' + error.message);
    } finally {
      group.removeAttribute('aria-busy');
    }
  }
  return { controls, open, select, launch };
})();

// Shared controller surfaces. Program paths are local, API credentials live only in the request.
const extraTools = (() => {
  const request = (cmd, args = {}) => api('extras', { cmd, ...args });
  const handler = (g) => lib.cfg.overrides?.[g.id] || lib.cfg.players[g.platform];
  const signature = (g) => {
    let k = 0;
    for (let c of JSON.stringify([handler(g)?.exe, handler(g)?.args, g.path.split('.').pop()]))
      k = (k * 31 + c.charCodeAt(0)) | 0;
    return String(k);
  };
  const modern = (g) => ['PlayStation 5', 'Xbox One', 'Xbox Series X|S'].includes(g.platform);
  const playerName = (id) => db.players.find((p) => p.id === id)?.name || 'Another player';
  function checkCore(g) {
    const p = handler(g);
    if (!p) return '';
    const note =
      (lib.suggestions[g.platform] || []).find(
        (o) => o.player?.exe === p.exe && o.player?.args === p.args
      )?.note || '';
    const ext = g.path.split('.').pop().toUpperCase(),
      types = note.match(/Supported formats · ([^\n]+)/)?.[1].split('|');
    if (note.includes('Check required firmware') || note.includes('Check the regional BIOS'))
      return 'Check firmware';
    if (types && !types.includes(ext) && !['ZIP', '7Z', 'M3U'].includes(ext)) return 'Check format';
    return '';
  }
  function health(g) {
    if (displayTools.addon(g)) return 'Switch add-on';
    if (!g.online) return 'Offline';
    if (g.kind !== 'rom') return 'Ready';
    const p = handler(g);
    if (!p) return modern(g) ? 'Catalog only' : 'Needs setup';
    if (
      !lib.refreshing &&
      !lib.checkOnLaunch &&
      !lib.checks?.[lib.cfg.overrides?.[g.id] ? g.id : g.platform]
    )
      return 'Program or core missing';
    if (/retroarch/i.test(p.exe) && !/(?:^|\s)(-L|--libretro)\s/.test(p.args))
      return 'Choose a core';
    if (lib.refreshing) return 'Checking emulator…';
    if (lib.checkOnLaunch) return 'Check on launch';
    return (
      checkCore(g) ||
      (modern(g) && P.meta[g.id]?.verified !== signature(g) ? 'Catalog only' : 'Ready')
    );
  }
  const entry = (cmd, v, ic, label, more = '', on = false) =>
    option('extra-' + cmd, v, ic, label, more, on);
  const button = (cmd, v, ic, label, cl = '') => btn('extra-' + cmd, v, ic, label, cl);
  const backToGame = () => details(context);
  const name = (path) => path?.split(/[\\/]/).pop() || 'Unassigned';
  const checkpointApp = (g) =>
    g.kind === 'rom' &&
    (/^retroarch(?:\.exe|[._-].*\.appimage|\.appimage)?$/i.test(name(handler(g)?.exe)) ||
      (window.nativeStates && /^(dolphin|mgba)(\.exe)?$/i.test(name(handler(g)?.exe))));
  const addonMenu = () =>
    show(
      'addons',
      'Add-ons & recovery',
      `<div class="stack extras">${btn('settings', 'Integrations', 'images', 'Online artwork & accounts')}
  ${entry('tool', '', 'archive', 'Ludusavi', lib.cfg.ludusavi || 'Choose the installed Ludusavi program')}
  <div class="row wrap">${btn('link', 'ludusavi', 'download', 'Get Ludusavi') + (lib.cfg.ludusavi ? button('openTool', '', 'square-arrow-out-up-right', 'Open Ludusavi') : '')}</div>
  <p>Open Ludusavi once to update its game list. In a game’s Save & backup menu, preview the files before enabling local backups on clean exit. Add custom entries in Ludusavi for missing games.</p>
  ${entry('thumbnail', '', 'images', 'RetroArch thumbnails', lib.cfg.thumbnails || 'Detect local artwork or choose the thumbnails folder')}
  ${lib.cfg.thumbnails ? button('resetThumbnail', '', 'rotate-ccw', 'Use detected folders') : ''}
  ${entry('raHelp', '', 'trophy', 'RetroAchievements', 'Open a game’s Achievements tab to sync this player')}
  ${sect('Save files') + entry('files', '', 'archive', 'Back up saves', 'Your Hub checkpoints plus the save files you select') + entry('recover', '', 'folder-open', 'Recover to a new folder', 'Keep original saves untouched') + entry('undo', '', 'rotate-ccw', 'Undo last profile restore', 'Bring back your previous profile')}
  </div>`,
      () => settings('System')
    );
  let notesOrigin = 'settings';
  function what() {
    // Returning from Update should preserve the panel that opened these notes.
    if (modal !== 'updates') notesOrigin = modal;
    const changes = [
      [
        'library',
        'Offline games',
        'Missing files no longer block sign-in. Reconnect the drive and rescan to play.',
      ],
      [
        'archive',
        'Player backups',
        'Your previous export stays in place until the new archive is complete.',
      ],
      [
        'tv-minimal-play',
        'Media shortcuts',
        'If a change fails to save, your pins and favorites stay as they were.',
      ],
      [
        'gamepad-2',
        'Vibe Guide',
        'Back moves up one menu at a time, even when several buttons open the same list.',
      ],
    ];
    const cards = changes.map(
      ([symbol, title, detail]) =>
        `<div class="inset"><b class="row">${icon(symbol, 20)}${title}</b><p>${detail}</p></div>`
    );
    show(
      'notes',
      'What’s new · ' + version,
      `<div class="stack extras updates">
        <div class="inset lead">
          <b>CONTROLS</b>
          <h2>Pick up where you left off</h2>
          <p>Back returns to the control you used. Remove and unlink prompts start on Keep service or Cancel.</p>
        </div>
        <div class="update-grid">${cards.join('')}</div>
        <div class="row wrap">
          ${btn('back', '', 'check', 'Done', 'primary')}
          ${btn('checkUpdate', '', 'download', 'Update')}
          ${btn('pad', '', 'gamepad-2', 'Vibe Pad')}
          ${button('addons', '', 'archive', 'Add-ons')}
          ${btn('settings', 'Integrations', 'images', 'Integrations')}
        </div>
      </div>`,
      () => {
        if (notesOrigin === 'quick') quick();
        else settings('System');
        const origin = dialog.querySelector('[data-a="extra-notes"]');
        if (origin) focusItem(origin);
      }
    );
  }
  function readiness(g) {
    let p = handler(g),
      custom = lib.cfg.overrides?.[g.id],
      ext = name(g.path).split('.').pop().toUpperCase();
    let choice = (lib.suggestions[g.platform] || []).filter((o) => o.installed && o.player);
    const core = p?.args?.match(/(?:^|\s)(?:-L|--libretro)\s+(?:"([^"]+)"|(\S+))/);
    show(
      'health',
      'Launch check',
      `<div class="stack extras">
   <div class="inset"><b>${q(health(g))} · ${q(g.platform)} · ${q(ext)}</b><p>${q(custom ? 'Game override' : 'Platform default')} · ${q(name(p?.exe))}${core ? ' · ' + q(name(core[1] || core[2])) : ''}</p>
   <small>${q(choice.find((o) => o.player?.exe === p?.exe && o.player?.args === p?.args)?.note || 'Check firmware and file format in the emulator. Availability does not guarantee compatibility.')}</small></div>
   <div class="row wrap">${g.online && needsSetup(g) ? button('test', g.id, 'play', 'Set up & launch', 'primary') : g.online && p ? button('test', g.id, 'play', 'Test launch', 'primary') : ''}${modern(g) && p && P.log.some((s) => s.id === g.id && s.last) ? button('verify', g.id, 'check', P.meta[g.id]?.verified === signature(g) ? 'Clear verification' : 'Confirm it worked') : ''}${btn('playerConfig', g.platform, 'cpu', 'Platform settings')}${custom ? button('override', '', 'rotate-ccw', 'Use default') : ''}</div>
   ${sect('Only for this game') + choice.map((o) => entry('override', o.key, 'cpu', o.title, o.note, p?.exe === o.player.exe && p?.args === o.player.args)).join('')}
   <label>Custom program arguments<input id="vargs" value="${q(p?.args || '"{rom}"')}" maxlength="1024"></label>
   ${button('override', 'browse', 'folder', 'Choose program')}</div>`,
      backToGame
    );
  }
  const jobs = new Map(),
    failed = new Set();
  function liveSettings() {
    if (
      !Object.values(active).some(
        (s) => s.owner === P.id && (s.managed || byID[s.id]?.kind === 'rom')
      )
    )
      return false;
    show(
      'liveSettings',
      'Save and quit first',
      '<div class="stack"><p>Running games use the checkpoint and Hardcore settings from launch. Save and quit your emulator games before changing these settings. Your choice has not changed.</p>' +
        btn('back', '', 'check', 'Got it') +
        '</div>'
    );
    return true;
  }
  function recordBackup(d) {
    let id = d.backupGame,
      owner = db?.players?.find((p) => p.id === d.backupOwner);
    if (!id) return;
    if (d.backupPending) {
      if (jobs.has(id)) return;
      let done;
      const wait = new Promise((resolve) => {
        done = resolve;
      });
      jobs.set(id, { wait, done });
      return;
    }
    if (typeof d.backupOK !== 'boolean') return;
    const job = jobs.get(id);
    jobs.delete(id);
    job?.done(d.backupOK);
    if (d.backupOK) failed.delete(id);
    else failed.add(id);
    if (owner) {
      (owner.meta[id] ??= {}).backupResult = {
        ok: d.backupOK,
        time: d.time || Date.now(),
        message: String(d.notice || '').slice(0, 200),
      };
      save();
      if (P.id === owner.id && modal === 'backups' && context === id) backup(byID[id]);
    }
  }
  function backup(g) {
    let m = P.meta[g.id] || {},
      result = m.backupResult;
    show(
      'backups',
      'Save & backup',
      `<div class="stack extras"><div class="inset"><b>${q(nm(g))}</b><p>${g.kind === 'steam' ? 'Save and quit the game yourself. Steam Cloud syncs supported saves for your Steam account. Check the Library before changing players.' : checkpointApp(g) || (g.kind === 'rom' && /^dolphin(\.exe)?$/i.test(name(handler(g)?.exe))) ? 'VibeHub uses a separate save folder for this player.' : 'This game manages its own saves. Choose your own account or save slot in the game.'}</p></div>
   ${checkpointApp(g) ? (checkpoints[g.id]?.damaged ? '<p>Checkpoint damaged. Recover a verified copy before loading.</p>' : '') + button('recovery', g.id, 'rotate-ccw', 'Recover last checkpoint') : ''}
   ${jobs.has(g.id) ? '<p>Backing up saves…</p>' : result ? '<div class="inset"><b>' + q(result.ok ? 'Last backup check' : 'Backup needs attention') + ' · ' + q(saveTime(result.time)) + '</b><p>' + q(result.message) + '</p></div>' : ''}
   ${
     !lib.cfg.ludusavi
       ? entry('addons', '', 'archive', 'Connect Ludusavi', 'Choose a trusted installation first')
       : `<label>Ludusavi game name<input id="backupName" value="${q(m.backupTitle || g.name)}" maxlength="300"></label><div class="row wrap">${button('preview', g.id, 'search', 'Preview files', 'primary') + button('openTool', '', 'archive', 'Open Ludusavi')}</div>
   ${m.automatic ? entry('autoOff', g.id, 'check', 'Automatic backup on', 'Select to disable for this game', true) : '<p>Preview files before enabling automatic backup.</p>'}`
   }
  </div>`,
      backToGame
    );
  }
  function achievements(g) {
    const m = P.meta[g.id] || {},
      r = m.ra;
    return `<div class="inset extras"><b>RetroAchievements · ${q(P.name)}</b>${r ? `<p>${q(r.title)} · ${q(r.normal)} / ${q(r.total)} earned · ${q(r.hard)} Hardcore · ${q(date(r.time))}</p><progress max="${Number(r.total) || 1}" value="${Number(r.normal) || 0}"></progress>` : '<p>Check your achievement progress for this game.</p>'}
  <div class="row wrap">${button('ra', g.id, 'trophy', 'Sync progress', 'primary') + button('hardcore', g.id, 'shield', 'Hardcore safety ' + (P.hardcore ? 'on' : 'off'))}</div><small>Hardcore safety disables Hub state shortcuts and automatic handoff for this player. Set Hardcore in your emulator separately.</small></div>`;
  }
  let pending = null,
    inFlight = false;
  function needsSetup(g) {
    return (
      g.online &&
      g.kind === 'rom' &&
      !active[g.id] &&
      (!handler(g) || ['Program or core missing', 'Choose a core'].includes(health(g)))
    );
  }
  const isRetro = (p) => /^retroarch(?:\.exe|[._-].*\.appimage|\.appimage)?$/i.test(name(p?.exe));
  const usable = (p) => p && (!isRetro(p) || /(?:^|\s)(-L|--libretro)\s+\S/.test(p.args));
  let setupIntent = null;
  function setupLaunch(g, resume = false, error = '') {
    context = g.id;
    const offer = (lib.suggestions[g.platform] || []).find((o) => o.install);
    const options = emulatorPicks
      .ordered(g.platform, [g])
      .filter((o) => o.installed && usable(o.player));
    const custom = !!lib.cfg.overrides?.[g.id];
    const scope = custom ? 'this game only' : g.platform + ' games';
    const reason = !handler(g)
      ? 'Choose an emulator you trust.'
      : health(g) === 'Choose a core'
        ? 'RetroArch needs a compatible core.'
        : 'The selected program or core could not be found.';
    setupIntent = { id: g.id, who: P.id, resume, custom, options, offer };
    const choices = options
      .map(
        (o, i) =>
          `<div class="launch-choice inset"><div><b>${q(o.title)}</b><small>${q([o.recommended ? 'Recommended' : '', o.status].filter(Boolean).join(' · '))}</small><small>${q(o.player.exe)}</small>${
            isRetro(o.player)
              ? '<small>' +
                q(
                  o.player.args
                    .split('{rom}')[0]
                    .replace(/^\s*(?:-L|--libretro)\s+/, '')
                    .replace(/["']/g, '')
                    .trim()
                ) +
                '</small>'
              : ''
          }</div>${button('chooseLaunch', String(i), 'play', 'Use & launch', i === 0 ? 'primary' : '')}</div>`
      )
      .join('');
    show(
      'launchSetup',
      'Set up ' + g.platform,
      `<div class="stack launch-setup">
   <b>${q(nm(g))}</b>${error ? '<p role="alert">' + q(error) + '</p>' : ''}
   <p>${lib.refreshing ? 'Checking installed emulators…' : q(reason) + ' ' + (options.length || offer ? 'Hub will use it for ' + q(scope) + ' in ' + q(P.name) + '’s profile.' : q(emulatorPicks.summary(g.platform, [g]).label) + '. Open Platform settings to choose a program.')}</p>
   ${choices}
   ${offer ? setupFlow.card(offer, false, 'game') : ''}
   <div class="row wrap">${btn('setup-find', '', 'folder-search', 'Find emulators', options.length ? '' : 'primary') + btn('playerConfig', g.platform, 'settings-2', 'Platform settings') + btn('back', '', 'x', 'Cancel')}</div>
  </div>`,
      () => details(g.id)
    );
  }
  function launchError(g, error) {
    show(
      'launchError',
      'Couldn’t open game',
      `<div class="stack launch-setup"><b>${q(nm(g))}</b><p role="alert">${q(error.message || 'Check the game file and try again.')}</p><div class="row wrap">${g.kind === 'rom' ? button('health', g.id, 'cpu', 'Check emulator', 'primary') : ''}${btn('scan', '', 'refresh-cw', 'Rescan') + btn('back', '', 'x', 'Back to details')}</div></div>`,
      () => details(g.id)
    );
  }
  async function chooseLaunch(index) {
    const intent = setupIntent,
      choice = intent?.options[index];
    if (
      inFlight ||
      modal !== 'launchSetup' ||
      !choice ||
      intent.who !== P.id ||
      context !== intent.id
    )
      return;
    const g = byID[intent.id],
      token = dialog.querySelector('.launch-setup');
    if (!g || !token) return;
    inFlight = true;
    token.setAttribute('aria-busy', 'true');
    try {
      const data = await api('usePlayer', {
        system: g.platform,
        game: g.id,
        key: choice.key,
        overrideOnly: intent.custom,
      });
      if (P?.id !== intent.who) return;
      if (!data?.games) throw Error('The emulator choice could not be saved.');
      setLib(data);
      if (!token.isConnected || modal !== 'launchSetup') return;
      if (!byID[g.id] || needsSetup(byID[g.id]))
        throw Error('This emulator needs attention. Check its program and core.');
      render();
    } catch (err) {
      if (token.isConnected && P?.id === intent.who) setupLaunch(g, intent.resume, err.message);
      return;
    } finally {
      inFlight = false;
      token.removeAttribute('aria-busy');
    }
    if (token.isConnected && P?.id === intent.who && modal === 'launchSetup') {
      setupIntent = null;
      return launch(byID[g.id], intent.resume);
    }
  }
  async function launch(
    g,
    resume = false,
    skip = false,
    approved = 0,
    choice = false,
    accountConfirmed = false
  ) {
    if (!g || inFlight) return;
    if (displayTools.addon(g)) return displayTools.fileDetails(g);
    if (active[g.id]?.opening || active[g.id]?.needsCheck) return picker.launcher(active[g.id]);
    const opening = Object.values(active).find((s) => s.owner === P.id && s.opening);
    if (opening && g.kind === 'rom' && ['Wii', 'GameCube'].includes(g.platform))
      return picker.launcher(opening);
    if (active[g.id]?.detached)
      return toast('Use the launcher to return. Waiting for a verified game window.');
    const who = P.id;
    if (!isLive(g) && !g.online) return details(g.id);
    if (needsSetup(g)) return setupLaunch(g, resume);
    if (jobs.has(g.id)) {
      const current = jobs.get(g.id);
      show(
        'saving',
        'Finishing backup',
        '<div class="stack extras"><p>Waiting for Ludusavi before reopening the same game.</p><progress></progress>' +
          btn('cancelNext', '', 'x', 'Cancel next launch') +
          '</div>'
      );
      const cancel = dialog.querySelector('[data-a="cancelNext"]');
      const ok = await current.wait;
      if (P?.id !== who || modal !== 'saving' || !cancel?.isConnected) return;
      if (!ok)
        return show(
          'problem',
          'Backup needs attention',
          '<p>Ludusavi did not confirm a backup. Check the save files before continuing.</p>' +
            btn('back', '', 'check', 'Got it')
        );
      close();
    }
    let cp = checkpoints[g.id];
    if (
      !isLive(g) &&
      g.kind === 'rom' &&
      !choice &&
      !skip &&
      !P.hardcore &&
      P.autoState !== false &&
      checkpointApp(g)
    ) {
      const initial = modal;
      inFlight = true;
      try {
        const result = await api('resumeMeta', {
          ids: [g.id],
          owner: who,
          capture: P.previews !== false,
        });
        if (P.id !== who || modal !== initial) return;
        cp = result?.[g.id];
        if (cp) checkpoints[g.id] = cp;
      } catch (error) {
        if (P?.id === who && modal === initial) launchError(g, error);
        return;
      } finally {
        inFlight = false;
      }
      if (cp?.damaged) {
        context = g.id;
        return backup(g);
      }
      if (cp?.incompatible)
        return show(
          'problem',
          'Emulator or core changed',
          '<p>Use the original emulator, core or version to protect your checkpoint. You can also turn off managed checkpoints in Settings.</p>' +
            button('health', g.id, 'cpu', 'Check emulator')
        );
      if (!resume && ['retro', 'dolphin', 'mgba'].includes(cp?.mode) && !cp.shared) {
        return show(
          'continueChoice',
          'Continue playing?',
          `<div class="stack extras"><div class="inset"><b>${q(nm(g))}</b><p>${q(P.name)} · Saved ${q(saveTime(cp.save))}</p><small>Starting fresh keeps the existing checkpoint as the previous copy. The game may still load its own saves.</small></div>${button('loadMine', g.id, 'play', 'Load my checkpoint', 'primary') + button('startFresh', g.id, 'rotate-ccw', 'Start without checkpoint') + btn('back', '', 'x', 'Cancel')}</div>`
        );
      }
    }
    const other =
      active[g.id] ||
      Object.values(active)
        .filter((s) => byID[s.id]?.kind !== 'app' && !s.detached)
        .sort((a, b) => b.last - a.last)[0];
    if (!skip && g.kind != 'app' && other && (other.id !== g.id || other.owner !== P.id)) {
      const old = byID[other.id],
        same = g.id === other.id;
      const sharedDolphin =
        g.kind === 'rom' &&
        /^dolphin(?:[.]exe)?$/i.test(name(handler(g)?.exe)) &&
        Object.values(active).some(
          (session) => session.owner === P.id && session.engine === 'dolphin'
        );
      pending = { target: g.id, resume, who: P.id, session: other.key, game: other.id };
      return show(
        'handoff',
        'A game is open',
        `<div class="stack extras"><div class="inset"><b>${q(playerName(other.owner))} · ${q(old ? nm(old) : other.name)}</b><p>${other.managed ? 'Save a private checkpoint, then close normally to free resources. If the save fails, Hub will leave the game running.' : 'This game needs a manual save. Hub will leave it running.'}</p><small>Switching players requires all games to be closed.</small></div>
    ${other.managed ? button('handoff', '', 'archive', 'Save & switch', 'primary') : ''}${other.owner === P.id ? button('return', other.id, 'play', 'Return to save and quit') : ''}
    ${sharedDolphin ? '<small>Save and close Dolphin before opening another game for this player.</small>' : ''}
    ${!same && !sharedDolphin ? button('parallel', '', 'play', 'Keep running & launch') : ''}${btn('back', '', 'x', 'Cancel')}</div>`
      );
    }
    const m = P.meta[g.id] || {};
    if (!active[g.id] && resume && cp?.incompatible && !P.hardcore && P.autoState !== false)
      return toast('Checkpoint needs the original emulator or core version.');
    if (
      !active[g.id] &&
      resume &&
      cp?.shared &&
      !approved &&
      !P.hardcore &&
      (cp.mode === 'dolphin' || P.autoState !== false)
    ) {
      return show(
        'shared',
        'Import a shared checkpoint?',
        `<div class="stack extras"><div class="inset"><b>${q(P.name)} · ${q(nm(g))}</b><p>${q(cp.file)} · ${q(saveTime(cp.save))}</p><small>${q(name(handler(g)?.exe))} · ${q(handler(g)?.args)}<br>Confirm this belongs to you and uses the same core. The source file will remain unchanged.</small></div>
    ${button('approved', g.id, 'check', 'Use this state', 'primary') + button('fresh', g.id, 'play', 'Open without state') + btn('back', '', 'x', 'Cancel')}</div>`
      );
    }
    if (g.kind === 'steam' && !active[g.id] && picker.steamChecks() && !accountConfirmed) {
      show(
        'steamAccount',
        'Check your Steam account',
        `<div class="stack">
    <p>${q(P.name)}, make sure Steam is signed in to your account before opening <b>${q(nm(g))}</b>.</p>
    <p>Changing VibeHub players leaves Steam signed in. Steam Cloud uses the active Steam account. Check that your saves are up to date before playing.</p>
    ${btn('back', '', '', 'Cancel') + btn('steamLibrary', '', 'square-arrow-out-up-right', 'Open Steam Library') + button('steamReady', g.id, 'play', 'My account is ready', 'primary')}
   </div>`
      );
      dialog.querySelector('.stack [data-a=back]').focus();
      return;
    }
    inFlight = true;
    try {
      music(false);
      close();
      toast((isLive(g) ? 'Resuming ' : 'Opening ') + nm(g));
      await api('play', {
        game: g.id,
        owner: who,
        ...gameUpscaler.launch(g),
        retroFullscreen: P.retroFullscreen !== false,
        resume: resume && !P.hardcore,
        capture: P.previews !== false,
        autoState: P.autoState !== false && !P.hardcore,
        hardcore: !!P.hardcore,
        approved,
        automatic: !!m.automatic,
        backupTitle: m.backupTitle || g.name,
      });
    } catch (error) {
      if (P?.id === who && !modal) {
        music(true);
        launchError(g, error);
      }
    } finally {
      inFlight = false;
    }
  }
  return {
    handler,
    health,
    needsSetup,
    launch,
    launchError,
    achievements,
    entry,
    button,
    recordBackup,
    liveSettings,
    acknowledge: () => failed.clear(),
    refreshLaunchSetup() {
      if (setupIntent?.who === P.id && setupIntent.id === context && !inFlight) {
        const g = byID[context];
        if (g) setupLaunch(g, setupIntent.resume);
        else {
          close();
          toast('This game is no longer in the library.');
        }
      }
    },
    async finishBackups() {
      await Promise.all([...jobs.values()].map((j) => j.wait));
      if (failed.size) throw Error('A backup failed. Check Save & backup before continuing.');
    },
    async run(cmd, v) {
      let g = byID[context],
        who = P.id;
      if (
        cmd === 'installChoice' &&
        modal === 'launchSetup' &&
        setupIntent?.offer?.key === v &&
        setupIntent.who === P.id &&
        context === setupIntent.id &&
        !inFlight
      ) {
        const game = byID[context];
        if (game) return setupFlow.install(game.platform, v, game);
      }
      if (cmd === 'chooseLaunch') return chooseLaunch(v);
      if (cmd === 'addons') return addonMenu();
      if (cmd === 'notes') return what();
      if (cmd === 'health') {
        context = v;
        return readiness(byID[v]);
      }
      if (cmd === 'backups') {
        context = v;
        return backup(byID[v]);
      }
      if (cmd === 'verify') {
        let m = (P.meta[v] ??= {});
        m.verified = m.verified === signature(g) ? '' : signature(g);
        save();
        return readiness(g);
      }
      if (cmd === 'test') return launch(byID[v]);
      if (cmd === 'steamReady' && modal === 'steamAccount' && byID[v]?.kind === 'steam')
        return launch(byID[v], false, true, 0, false, true);
      if (cmd === 'loadMine' || cmd === 'startFresh')
        return launch(byID[v], cmd === 'loadMine', false, 0, true);
      if (cmd === 'fresh' || cmd === 'approved' || cmd === 'return')
        return launch(
          byID[v],
          cmd == 'approved',
          true,
          cmd === 'approved' ? checkpoints[v]?.save : 0
        );
      if (cmd === 'parallel' || cmd === 'handoff') {
        let hand = pending;
        if (!hand || P.id !== hand.who || inFlight) return;
        if (cmd === 'handoff') {
          inFlight = true;
          try {
            show(
              'saving',
              'Protecting progress',
              `<div class="stack extras"><p>Waiting for a fresh checkpoint. The game stays open if a valid save cannot be verified.</p><progress></progress></div>`
            );
            if (!(await api('handoff', { game: hand.game, owner: who, session: hand.session })))
              throw Error('The handoff was interrupted. Check the open game.');
            if (active[hand.game]?.key === hand.session) delete active[hand.game];
            if (P.id !== who || modal !== 'saving') return;
            await refreshResume();
          } catch (err) {
            close();
            show(
              'problem',
              'Switch paused',
              `<div class="stack"><p>${q(err.message)}</p>${btn('back', '', 'check', 'Got it')}</div>`
            );
            return;
          } finally {
            inFlight = false;
          }
        }
        if (P.id === who) return launch(byID[hand.target], hand.resume, true);
      }
      if (cmd === 'override') {
        let data = await request(cmd, { game: context, key: v, args: $('#vargs')?.value || '' });
        if (!data) return;
        setLib(data);
        render();
        return readiness(byID[context]);
      }
      if (cmd === 'hardcore') {
        if (liveSettings()) return;
        P.hardcore = !P.hardcore;
        save();
        render();
        return details(v, 'Achievements');
      }
      if (cmd === 'raHelp')
        return show(
          'help',
          'RetroAchievements',
          '<p>Choose a game and press ' +
            padGuide.label('Y') +
            '. Open Achievements → Sync progress. Enter the numeric game ID from the game page, your username and Web API key.</p>' +
            btn('link', 'retro', 'medal', 'Visit RetroAchievements'),
          addonMenu
        );
      if (cmd === 'ra' && integrations.configured('retro'))
        return show('sync', 'RetroAchievements', integrations.sync(v), () =>
          details(v, 'Achievements')
        );
      if (cmd === 'ra')
        return show(
          'sync',
          'RetroAchievements',
          `<div class="stack extras"><label>Username<input id="rauser" maxlength="64" value="${q(P.meta[v]?.ra?.user || P.raUser)}"></label><label>Game ID<input id="raid" inputmode="numeric" maxlength="10" value="${q(P.meta[v]?.ra?.id)}"></label><label>Web API key<input type="password" autocomplete="off" id="token"></label><small>Sent only to RetroAchievements. The key is discarded after this request. Your profile stores progress and username.</small>${button('sync', v, 'refresh-cw', 'Sync progress', 'primary') + btn('settings', 'Integrations', 'settings-2', 'Remember an account')}</div>`,
          () => details(v, 'Achievements')
        );
      if (cmd === 'sync') {
        const user = $('#rauser').value.trim(),
          raId = $('#raid').value.trim(),
          token = $('#token').value.trim();
        $('#token').value = '';
        const progress = await request('ra', { user, raId, token });
        if (!progress || who !== P.id) return;
        P.raUser = user;
        (P.meta[v] ??= {}).ra = { ...progress, id: raId, user, time: Date.now() };
        save();
        return details(v, 'Achievements');
      }
      if (cmd === 'autoOff') {
        (P.meta[v] ??= {}).automatic = false;
        save();
        return backup(g);
      }
      if (cmd === 'preview') {
        const title = $('#backupName').value.trim() || g.name;
        toast('Checking local save files…');
        const result = await request(cmd, { game: v, backupTitle: title });
        if (!result || P.id !== who || context !== v) return;
        show(
          'previewBackup',
          'Ludusavi · ' + title,
          `<div class="stack extras"><pre>${q(result)}</pre><p>Review coverage first. Backups use your local Ludusavi path. Cloud sync is off for this action.</p><div class="row wrap">${button('saveNow', v, 'archive', 'Back up now', 'primary') + button('autoOn', v, 'check', 'Back up after clean exit')}</div></div>`,
          () => backup(g)
        );
        dialog.dataset.title = title;
        return;
      }
      if (cmd === 'autoOn') {
        Object.assign((P.meta[v] ??= {}), { automatic: true, backupTitle: dialog.dataset.title });
        save();
        return backup(g);
      }
      if (cmd === 'saveNow') {
        if (jobs.has(v)) return toast('A backup is already running.');
        const title = dialog.dataset.title;
        if (picker.nativeJobs()) {
          try {
            await request(cmd, { game: v, backupTitle: title });
          } catch (err) {
            toast(err.message);
          }
          if (modal === 'previewBackup' && context === v && P?.id === who) backup(g);
          return;
        }
        recordBackup({ backupGame: v, backupPending: true, backupOwner: who });
        try {
          const result = await request(cmd, { game: v, backupTitle: title });
          if (!result) throw Error('Ludusavi did not confirm a backup.');
          recordBackup({ backupGame: v, backupOK: true, backupOwner: who, notice: result });
          toast(result);
        } catch (error) {
          recordBackup({ backupGame: v, backupOK: false, backupOwner: who, notice: error.message });
          toast(error.message);
        }
        if (modal === 'previewBackup' && context === v && P.id === who) backup(g);
        return;
      }
      if (cmd === 'recovery') {
        return show(
          'recover',
          'Recover a checkpoint?',
          `<div class="stack extras"><p>Restore the last verified handoff or a previous checkpoint for this game. Hub will keep a copy of your current checkpoint.</p>${button('restoreState', v, 'rotate-ccw', 'Restore handoff') + button('restorePrev', v, 'archive', 'Restore previous') + btn('back', '', 'x', 'Cancel')}</div>`,
          () => backup(g)
        );
      }
      if (cmd === 'restoreState' || cmd === 'restorePrev') {
        if (await api('recoverState', { owner: who, game: v, previous: cmd === 'restorePrev' })) {
          await refreshResume();
          details(v);
          toast('Checkpoint restored');
        }
        return;
      }
      if (cmd === 'files')
        return show(
          'archiveSaves',
          'Back up saves for ' + P.name + '?',
          `<div class="stack"><p>Includes this player’s managed emulator checkpoints and the save files you choose.</p><div class="inset"><b>Back up separately</b><p>Player profiles, Dolphin user folders, external game data and cloud accounts are outside the automatic selection.</p></div><p>Use Recover to a new folder to check the archive without overwriting your originals.</p>${btn('back', '', '', 'Cancel') + button('exportFiles', '', 'archive', 'Select files')}</div>`,
          addonMenu
        );
      if (cmd === 'exportFiles') cmd = 'files';
      const result = await request(cmd);
      if (result == null || cmd === 'openTool') return;
      if (cmd === 'undo') {
        useDb(result);
        go('Home');
        toast('Your previous profile was restored');
        return;
      }
      if (cmd === 'files' || cmd === 'recover')
        return show(
          'report',
          'Save files',
          `<div class="stack extras"><p>${q(result)}</p>${button('addons', '', 'check', 'Done')}</div>`,
          addonMenu
        );
      setLib(result);
      render();
      addonMenu();
    },
  };
})();
