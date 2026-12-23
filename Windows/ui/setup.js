// One shared library per Windows account. The host keeps the unsaved draft.
// Rank only native suggestions. No assignment or download happens during discovery.
const emulatorPicks = (() => {
  const types = (games) => [
    ...new Set(games.filter((g) => g.online).map((g) => g.path.split('.').pop().toUpperCase())),
  ];
  function caution(option, extensions) {
    const note = option.note || '';
    if (option.title === 'xemu' && extensions.some((ext) => ['XBE', 'ISO'].includes(ext)))
      return 'Check XISO';
    if (
      option.title === 'Vita3K' &&
      extensions.some((ext) => ['ZIP', 'VPK', 'PKG', 'VCI'].includes(ext))
    )
      return 'Install in Vita3K first';
    if (['RPCS3', 'shadPS4'].includes(option.title) && extensions.includes('PKG'))
      return 'Check package setup';
    const supported = note
      .match(/Supported formats · ([^\r\n]+)/)?.[1]
      .toUpperCase()
      .split('|');
    if (
      supported &&
      extensions.some((ext) => !['ZIP', '7Z', 'M3U'].includes(ext) && !supported.includes(ext))
    )
      return 'Check format';
    if (extensions.some((ext) => ['NSZ', 'XCZ', 'NCZ', 'NUP'].includes(ext))) return 'Check format';
    return /Check required firmware|Check the regional BIOS/.test(note) ? 'Check firmware' : '';
  }
  function ordered(system, games) {
    const extensions = types(games);
    function rank(o) {
      if (!o.installed || !o.player) return o.install ? 4 : 5;
      if (o.current) return 0;
      if (caution(o, extensions)) return 3;
      return o.recommended ? 1 : 2;
    }
    return [...(lib.suggestions[system] || [])].sort((a, b) => rank(a) - rank(b));
  }
  function summary(system, games) {
    const choice = ordered(system, games).find(
      (o) => !['catalog', 'custom'].includes(o.key) || o.installed
    );
    if (!choice || choice.title === 'Custom launcher')
      return { label: 'No verified emulator · Choose a program', icon: 'settings-2' };
    if (choice.key === 'example' && ['PlayStation 5', 'Xbox One'].includes(system))
      return { label: 'Catalog only · ' + choice.title, icon: 'info', catalog: true };
    const active = choice.current && choice.installed;
    const warning = choice.install ? '' : caution(choice, types(games));
    const status = active
      ? 'Selected'
      : choice.installed
        ? 'Installed'
        : choice.install
          ? 'Install available'
          : choice.key === 'example' || choice.note?.startsWith('Manual setup')
            ? 'Manual setup'
            : 'Not detected';
    return {
      label: [choice.title, status, warning].filter(Boolean).join(' · '),
      icon: active && !warning ? 'circle-check' : 'cpu',
      active,
    };
  }
  function gameButton(g) {
    if (g.kind !== 'rom' || !g.online) return '';
    const custom = lib.cfg.overrides?.[g.id];
    if (custom)
      return option(
        'extra-health',
        g.id,
        'cpu',
        'Game override',
        custom.exe.split(/[\\/]/).pop() + ' · ' + extraTools.health(g)
      );
    const pick = summary(g.platform, [g]);
    const title = pick.catalog
      ? 'Compatibility'
      : pick.active
        ? 'System emulator'
        : pick.icon === 'settings-2'
          ? 'Emulator setup'
          : 'Suggested emulator';
    return option('playerConfig', g.platform, pick.icon, title, pick.label);
  }
  return { ordered, summary, gameButton };
})();

const setupFlow = (() => {
  let page = 0,
    model,
    first = false,
    busy = false,
    detail = '',
    index = -1,
    usedPrevious = false;
  const button = (cmd, label, ic = '', cl = '', value = '') =>
    btn('setup-' + cmd, value, ic, label, cl);
  const sub = (title, caption, items, ic = '') =>
    `<div class="su-row">${ic ? icon(ic, 24) : ''}<div class="grow"><b>${q(title)}</b><small>${q(caption)}</small></div>${items}</div>`;
  const toggle = (cmd, on) =>
    button(cmd, on ? 'On' : 'Off', on ? 'circle-check' : 'circle', on ? 'chosen' : '');
  const pathEq = (a, b) => a.toLowerCase() === b.toLowerCase();
  function card(o, active, where = 'settings') {
    const draft = where === 'draft',
      game = where === 'game';
    const badge = [o.recommended ? 'Recommended' : '', o.status].filter(Boolean).join(' · ');
    const action = o.install
      ? btn(
          draft ? 'setup-install' : game ? 'extra-installChoice' : 'installPlayer',
          o.key,
          'download',
          'Install & use',
          'primary'
        )
      : active && o.installed
        ? '<span class="tag">In use</span>'
        : o.installed
          ? btn(
              draft ? 'setup-select' : 'usePlayer',
              o.key,
              'check',
              'Use this',
              o.recommended ? 'primary' : ''
            )
          : '';
    return (
      '<div class="emu-choice' +
      (o.recommended ? ' recommended' : '') +
      '"><div class="grow">' +
      (badge ? '<small class="emu-badge">' + q(badge) + '</small>' : '') +
      '<b>' +
      q(o.title) +
      '</b><small>' +
      q(o.note) +
      '</small></div>' +
      action +
      '</div>'
    );
  }
  let installing = false;
  async function install(system, key, game = null) {
    const offer = lib.suggestions[system]?.find((o) => o.install && o.key === key);
    if (installing || !offer || !P) return;
    const who = P.id,
      only = !!(game && lib.cfg.overrides?.[game.id]);
    installing = true;
    const cancel = () => api('setup', { cmd: 'stopScan' }).catch((e) => toast(e.message));
    const restore = () => (game ? details(game.id) : config(system));
    show(
      'emuInstall',
      offer.title,
      '<div class="stack"><b role="status" data-emu-progress>Preparing download…</b><progress></progress><p>Verifying files before use. Your current choice stays in place until setup succeeds.</p>' +
        btn('back', '', 'x', 'Cancel') +
        '</div>',
      cancel
    );
    dialog.querySelector('.stack button')?.focus();
    try {
      const data = await api('installPlayer', {
        system,
        key,
        ...(game ? { game: game.id, overrideOnly: only } : {}),
      });
      if (P?.id !== who) return;
      if (data) {
        setLib(data);
        refreshResume();
        render();
      }
      if (modal === 'emuInstall') restore();
      toast(
        data
          ? 'Selected ' + offer.title + ' for ' + (only ? 'this game' : system)
          : 'Setup cancelled. Your choice is unchanged.'
      );
    } catch (e) {
      if (P?.id === who && modal === 'emuInstall')
        show(
          'emuError',
          'Couldn’t set up ' + system,
          '<div class="stack"><p role="alert">' +
            q(e.message) +
            '</p>' +
            btn('back', '', 'arrow-left', 'Back to options') +
            '</div>',
          restore
        );
    } finally {
      installing = false;
    }
  }
  function progress(message) {
    const label = dialog.querySelector('[data-emu-progress]');
    if (!label) return;
    label.textContent = message;
    const bar = label.parentElement.querySelector('progress'),
      amount = message.match(/(\d+)%$/);
    if (amount) bar.value = Number(amount[1]) / 100;
    else bar.removeAttribute('value');
  }

  function folderOptions(source = {}) {
    return `<div class="row between wrap"><label>Platform ${select('suPlatform', ['Auto-detect', ...lib.systems], source.platform || 'Auto-detect')}</label>
   <label class="row"><input type="checkbox" id="suDeep" ${source.deep !== false ? 'checked' : ''}>Include subfolders</label></div>`;
  }
  function discoveries(apps, action = '') {
    if (!apps) return '';
    const emus = apps.filter((a) => a.emulator),
      names = [...new Set(emus.map((a) => a.title))];
    const label = emus.length
      ? emus.length + ' emulator' + (emus.length === 1 ? '' : 's') + ' detected'
      : 'No emulators detected';
    const note = names.length
      ? names.slice(0, 5).join(' · ') +
        (names.length > 5 ? ' and ' + (names.length - 5) + ' more' : '')
      : 'Add separate emulator folders if your programs are stored elsewhere.';
    return `<div class="su-detected" role="status">${sub(label, note, action, emus.length ? 'cpu' : 'folder-search')}</div>`;
  }
  function locations() {
    const { cfg: c, pending, previous, hasSteam, hasEs, steam, es, esRoms } = model;
    if (detail === 'folder') {
      const old = c.sources[index];
      return `<div class="su-copy"><h2>${old ? 'Folder options' : 'Choose game folders'}</h2><p>${q(old?.path || 'Select one or more game folders. Auto-detect includes Xbox Series X|S and PS5. Keep subfolders on for nested games.')}</p></div>
    ${folderOptions(old)}<div class="row">${button(old ? 'edit' : 'add', old ? 'Apply' : 'Browse folders…', old ? 'check' : 'folder-open', 'primary', index)}</div>`;
    }
    let rows = c.sources
      .map((s, i) =>
        sub(
          s.path,
          (s.platform || 'Auto-detect') + (s.deep ? ' · Includes subfolders' : ' · Top level only'),
          button('folder', 'Options', '', '', i) +
            button('relink', 'Relink', '', '', i) +
            btn('setup-remove', i, 'x', '', '', 'Unlink game folder')
        )
      )
      .join('');
    let imported = pending
      .map((s, i) =>
        sub(
          s.path,
          'From folder map · ' + (s.platform || 'Auto-detect'),
          button('mapRow', 'Link folder', 'folder-open', '', i) +
            button('ignore', 'Skip', '', '', i)
        )
      )
      .join('');
    return `<div class="su-copy"><h2>Where are your games?</h2>
   <p>Choose one or more folders. Hub looks for emulators there too. Add more folders to include another drive.</p></div>
   <div class="row wrap">${button('browse', c.sources.length ? 'Add more folders' : 'Choose folders', 'folder-plus', 'primary') + button('map', 'Import folder map', 'folder-input') + button('folder', 'Scan options', 'sliders-horizontal', '', '-1')}</div>
   ${c.sources.length ? discoveries(model.apps) : ''}
   ${previous && !usedPrevious ? sub('Previous library', 'Bring back the locations, apps and emulator choices from this PC.', button('previous', 'Use previous', 'history')) : ''}
   ${imported ? '<h3>Match each folder to this PC</h3>' + imported : ''}
   ${rows ? '<h3>Game folders · ' + c.sources.length + '</h3>' + rows : ''}
   <h3>Other libraries</h3>
   ${sub(
     'EmuDeck',
     model.deck || 'Link the Emulation or roms folder. EmuDeck settings and saves stay in place.',
     (model.deck ? button('deck', 'Link ROMs', 'folder-plus') : '') +
       button('deckBrowse', 'Browse', 'folder-open'),
     'gamepad-2'
   )}
   ${sub('Steam', hasSteam ? steam : 'Choose the folder containing steamapps.', button('steamHome', 'Browse') + toggle('steam', c.steam), 'gamepad-2')}
   ${sub('ES-DE', hasEs ? es : 'Choose the folder containing settings and gamelists.', button('esHome', 'Browse') + toggle('esde', c.esde), 'library')}
   ${c.esde && hasEs ? sub('ES-DE games', esRoms || 'Choose a game directory.', button('esRoms', 'Relink', 'folder-open')) : ''}`;
  }
  function programs() {
    const { cfg: c, apps = [], warnings = [] } = model;
    const pins = c.launchers
      .map((p, i) =>
        !apps.some((a) => pathEq(p, a.path))
          ? sub(p, 'Quick launch', button('unpin', 'Unlink', '', '', i))
          : ''
      )
      .join('');
    const list = apps
      .map((app, i) => {
        const on = c.launchers.some((p) => pathEq(p, app.path));
        return sub(
          app.title,
          app.path,
          button('pin', on ? 'Pinned' : 'Pin to Home', on ? 'check' : 'plus', on ? 'chosen' : '', i)
        );
      })
      .join('');
    return `<div class="su-copy"><h2>Emulators & apps</h2><p>Hub checks your game folders automatically. Choose each platform’s emulator and core in Review.</p></div>
   ${discoveries(apps, button('detect', 'Scan again', 'refresh-cw'))}
   <div class="row wrap">${button('programs', c.programFolders.length ? 'Add more folders' : 'Add emulator folders', 'folder-plus', 'primary') + button('launcher', 'Add launcher', 'rocket')}</div>
   ${sub('Check Windows shortcuts', 'Look for known apps on the desktop and in the Start menu.', toggle('shortcuts', c.shortcuts), 'monitor')}
   ${c.programFolders.length ? '<h3>Extra emulator folders · ' + c.programFolders.length + '</h3>' : ''}
   ${c.programFolders.map((p, i) => sub(p, 'Includes subfolders', button('removePrograms', 'Unlink', '', '', i))).join('')}
   ${warnings.map((w) => `<small class="su-warn">${q(w)}</small>`).join('')}
   ${pins || list ? '<h3>Detected programs & launchers</h3><p>Pin a shortcut to Quick launch if you want it on Home.</p>' + pins + list : '<p>You can continue without an emulator. You’ll still see suggestions for your games.</p>'}`;
  }
  function selected(c, p) {
    return !!p && !!c.player && pathEq(c.player.exe, p.exe) && c.player.args === p.args;
  }
  function review() {
    const { matches, cfg: c, review: unknown, warnings } = model;
    const target = matches.find((m) => m.system === detail);
    if (target) {
      const p = c.players[detail],
        choices = (target.choices || []).filter((o) => o.key !== 'custom' || p);
      return `<div class="su-copy"><h2>${q(detail)}</h2><p>Check the program path before choosing. Install &amp; use saves files on this PC now. Finish setup applies the choice to your player.</p></div>
    ${choices.map((o) => card(o, selected(o, p), 'draft')).join('')}
    ${choices.some((o) => o.title.startsWith('RetroArch')) ? button('guide', 'RetroArch core guide', 'book-open') : ''}
    <label>Custom launch arguments<input id="suArgs" value="${q(p?.args ?? '"{rom}"')}"></label>
    <div class="row wrap">${button('custom', 'Choose program', 'folder-open') + (p ? button('clear', 'Clear choice', 'minus') : '')}</div>`;
    }
    let count = matches.reduce((n, m) => n + m.count, 0),
      online = matches.reduce((n, m) => n + m.online, 0);
    return `<div class="su-copy"><h2>Review your library</h2><p>${count ? online + ' available · ' + (count - online) + ' offline · ' + unknown + ' to review' : 'No games matched yet. Go back to add a folder or finish with an empty library.'}</p></div>
   ${matches.some((m) => m.rom && m.online && !c.players[m.system]) ? sub('Set up missing emulators', 'Review recommended downloads and verified local copies.', button('careDraft', 'Review setup', 'cpu')) : ''}
   ${(warnings || []).map((w) => `<small class="su-warn">${q(w)}</small>`).join('')}
   ${unknown ? '<p>Uncertain files stay out of the library. Select Review files after setup to identify them.</p>' : ''}
   ${matches
     .map((m) => {
       const p = c.players[m.system],
         list = (m.choices || []).filter((o) => o.key !== 'custom' || p),
         found = list.find((o) => selected(o, p));
       const suggestion =
         found || list.find((o) => o.installed) || list.find((o) => o.recommended) || list[0];
       let note = !m.rom
         ? 'Uses the existing launcher'
         : found
           ? 'Selected · ' + found.title
           : p
             ? 'Check program · ' + p.exe
             : suggestion
               ? (suggestion.installed ? 'Detected · ' : 'Suggested · ') + suggestion.title
               : 'Choose a compatible launcher';
       if (!m.online) note = 'Offline · Reconnect or relink';
       else if (['PlayStation 5', 'Xbox One', 'Xbox Series X|S'].includes(m.system))
         note =
           'Catalog only · ' +
           (suggestion && suggestion.key !== 'catalog' ? suggestion.title : 'Check compatibility');
       else if (
         m.rom &&
         m.system === 'Switch 2' &&
         !found &&
         (!suggestion || suggestion.title === 'Custom launcher')
       )
         note = 'No verified emulator · Choose a program';
       else if (m.rom && !found) note = 'Needs setup · ' + note;
       else if (m.rom) note = 'Ready to test · ' + found.title;
       return sub(
         m.system + ' · ' + m.count,
         note,
         m.rom ? button('pick', p ? 'Change' : 'Options', 'chevron-right', '', m.system) : '',
         found ? 'circle-check' : 'gamepad-2'
       );
     })
     .join('')}
   <small>Only selected programs will be used. Some games need firmware or extra setup. Review downloads before starting setup.</small>`;
  }
  function paint(focus = '', val = '') {
    let body = [locations, programs, review][page]();
    let action = detail
      ? ''
      : page === 0
        ? button('apps', 'Continue', 'arrow-right', 'primary')
        : page === 1
          ? button('review', 'Scan & review', 'scan-line', 'primary')
          : button('finish', 'Finish setup', 'check', 'primary');
    const steps = ['Game folders', 'Emulators & apps', 'Review'];
    beginDialog('setup', 'Library setup', backOne);
    dialog.innerHTML = `<div class="su-wizard">
   <div class="su-banner">${brand('Hub')}<div id="dialog-title" class="su-step">Library setup &nbsp; · &nbsp; Step ${page + 1} of 3</div></div>
   <div class="su-progress">${steps.map((s, i) => `<div class="${i <= page ? 'lit' : ''}">${s}</div>`).join('')}</div>
   <div class="su-body">${body}</div>
   <div class="su-nav row between"><div class="row">${page || detail ? button('up', page === 2 && detail ? 'Back to review' : 'Back', 'arrow-left') : button(first ? 'skip' : 'cancel', first ? 'Skip setup' : 'Cancel')}<span class="su-help">${ctrl('A', 'Select') + ctrl('B', 'Back')}</span></div>${action}</div>
  </div>`;
    dialog.scrollTop = 0;
    const el =
      [...dialog.querySelectorAll('button')].find(
        (b) => b.dataset.a === 'setup-' + focus && b.dataset.v == String(val)
      ) ||
      dialog.querySelector('.su-body button,.su-body input,.su-body select,.su-nav .primary') ||
      dialog.querySelector('button');
    el?.focus({ preventScroll: true });
    el?.scrollIntoView({ block: 'nearest' });
  }
  function backOne() {
    if (busy) return run('stop');
    if (detail) {
      let old = detail;
      detail = '';
      return paint(page === 2 ? 'pick' : 'folder', page === 2 ? old : index);
    }
    if (page === 2) return run('apps');
    if (page === 1) {
      page = 0;
      return paint();
    }
    if (!first) return run('cancel');
    return dialog.querySelector('[data-a="setup-skip"]')?.focus();
  }

  // Reuse the same host plan in Settings and in the unsaved library wizard.
  let care = null;
  const careButton = (action, label, ic = 'settings-2', cl = '') =>
    btn('setup-careAction', action, ic, label, cl);
  function focusCare(action) {
    const item = [...dialog.querySelectorAll('button')].find(
      (b) => b.dataset.a === action || b.dataset.v === action
    );
    if (item) focusItem(item);
  }
  function leaveCare() {
    const { system, wizard } = care;
    care = null;
    if (wizard)
      return paint(
        model.matches.some((m) => m.rom && m.online && !model.cfg.players[m.system])
          ? 'careDraft'
          : 'finish'
      );
    if (system) {
      config(system);
      focusCare('setup-careSystem');
    } else {
      settings('Emulators');
      focusCare('setup-careAll');
    }
  }
  function careSummary() {
    const { plan: p, system, wizard } = care;
    const header = system ? system + ' · Emulator settings' : 'Set up missing emulators';
    const selected = p.items.filter((i) => !care.skip.has(i.system));
    const downloads = (items) =>
      new Map(items.filter((i) => !i.reuse).map((i) => [i.component, i.size || 0]));
    const costOf = (items) => [...downloads(items).values()].reduce((a, b) => a + b, 0);
    const shared = p.bytes - costOf(p.items);
    const mb = Math.ceil(
      (care.skip.size
        ? costOf(selected) + (selected.some((i) => i.core && !i.reuse) ? shared : 0)
        : p.bytes) / 1e6
    );
    const sources = [...new Set(selected.filter((i) => !i.reuse).map((i) => i.source))];
    const cost = mb ? 'Up to ' + mb + ' MB from ' + sources.join(', ') : 'No download needed';
    let html = '';
    if (!system) {
      const count = selected.length;
      html +=
        '<p>' +
        q(P.name) +
        ' · ' +
        (count
          ? count + ' system' + (count === 1 ? '' : 's') + ' ready for setup.'
          : p.items.length
            ? 'Select at least one system.'
            : 'No missing recommendations for available games.') +
        ' Existing selections and per-game overrides stay in place.</p>';
      if (p.items.length) {
        if (count)
          html +=
            '<div class="su-detected">' +
            sub(
              'Recommended setup',
              cost +
                '\n' +
                (wizard
                  ? 'Downloads start now. Finish setup saves your choices.'
                  : 'Downloads and selections apply to this player now.'),
              careButton(
                'setup',
                'Set up ' + count + ' system' + (count === 1 ? '' : 's'),
                'download',
                'primary'
              ),
              'cpu'
            ) +
            '</div>' +
            '<small>VibeHub verifies downloads and enables supported controller presets. Some games still need firmware or configuration. Cancelling keeps completed downloads on disk.</small>';
        const groups = new Map();
        for (const i of p.items) {
          const key = i.component + '|' + (i.reuse?.exe || '');
          if (!groups.has(key)) groups.set(key, { item: i, names: [] });
          groups.get(key).names.push(i.system);
        }
        for (const { item: i, names } of groups.values()) {
          const from = i.reuse ? 'Use verified copy · ' + i.reuse.exe : 'Install · ' + i.source;
          const on = !care.skip.has(i.system);
          const select = button(
            'careGroup',
            on ? 'Included' : 'Skipped',
            on ? 'circle-check' : 'circle',
            on ? 'chosen' : '',
            i.system
          );
          html += sub(
            i.title + ' · ' + i.version,
            names.join(', ') + '\n' + from + (i.note ? '\n' + i.note : ''),
            select,
            i.reuse ? 'circle-check' : 'download'
          );
        }
        if (count && groups.size > 4)
          html += careButton(
            'setup',
            'Set up ' + count + ' system' + (count === 1 ? '' : 's'),
            'download',
            'primary'
          );
      }
      if (p.manual.length)
        html += sub(
          'Manual setup',
          p.manual.join(', ') + '\nChoose an installed program in system options.',
          '',
          'info'
        );
      html += btn('back', '', 'arrow-left', wizard ? 'Back to review' : 'Back to emulators');
    } else {
      const i = p.items[0],
        name = p.current?.exe.split(/[\\/]/).pop();
      html += sub(
        name || 'No emulator selected',
        p.current
          ? (p.available ? 'Selected' : 'Program or core missing') + ' · ' + p.current.exe
          : 'Choose a program to get started.',
        '',
        'cpu'
      );
      if (p.supported) {
        const note = /dolphin/i.test(name)
          ? 'Create a missing XInput layout at launch. Dolphin keeps existing and edited layouts, even when turned off.'
          : /ppsspp/i.test(name)
            ? 'Use a separate PPSSPP controller profile for this player.'
            : 'Map a single XInput controller at launch. Custom driver and player bindings take priority.';
        html += sub(
          'Automatic controller preset',
          note,
          careButton(
            'controls',
            p.automatic ? 'On' : 'Off',
            p.automatic ? 'circle-check' : 'circle',
            p.automatic ? 'chosen' : ''
          ),
          'gamepad-2'
        );
      } else if (p.current)
        html += sub(
          'Controller setup',
          'Use this emulator’s own controller settings.',
          '',
          'gamepad-2'
        );
      if (i) {
        const label = !p.current
          ? 'Install'
          : !p.sameProgram
            ? 'Switch emulator'
            : i.rolling
              ? 'Update'
              : p.matches
                ? 'Catalog version verified'
                : 'Update to catalog version';
        const action =
          (!p.matches || i.rolling ? careButton('update', label, 'download') : '') +
          (p.sameProgram ? careButton('repair', 'Repair', 'refresh-cw') : '');
        html += sub(
          i.title + ' · ' + i.version,
          (p.matches && !i.rolling ? label + '\n' : '') + cost + (i.note ? '\n' + i.note : ''),
          action,
          'download'
        );
      }
      if (p.defaults)
        html += sub(
          'Reset launch settings',
          'Restore the recommended arguments and controller preference for this system.',
          careButton('reset', 'Reset'),
          'sliders-horizontal'
        );
      if (p.previous)
        html += sub(
          'Previous selection',
          p.previous.player.exe,
          careButton('undo', 'Restore', 'history'),
          'history'
        );
      html +=
        '<small>Updates use the VibeHub catalog. Your games, saves, original installation and per-game overrides stay in place.</small>';
    }
    show('care', header, '<div class="stack">' + html + '</div>', leaveCare);
    if (!dialog.contains(document.activeElement))
      dialog.querySelector('.stack button,button')?.focus();
  }
  function confirmCare(cmd) {
    const p = care.plan,
      i = p.items[0];
    const titles = {
      update: p.current ? 'Use the catalog build?' : 'Install emulator?',
      repair: 'Repair with a clean copy?',
      reset: 'Reset launch settings?',
      undo: 'Restore previous selection?',
    };
    const message =
      cmd === 'undo'
        ? 'Return to ' + p.previous.player.exe + '. This replaces the current selection.'
        : cmd === 'reset'
          ? 'Restore ' +
            p.defaults.args +
            ' and the default controller preference. This only changes VibeHub settings for ' +
            P.name +
            '.'
          : 'Install ' +
            i.title +
            ' ' +
            i.version +
            ' in a separate folder and ' +
            (cmd === 'update' && p.sameProgram
              ? 'keep launch arguments'
              : 'use default launch arguments') +
            ' for ' +
            P.name +
            '. Up to ' +
            Math.ceil(p.bytes / 1e6) +
            ' MB from ' +
            i.source +
            '. Original files stay in place. Portable saves may need relinking and checkpoints may require the old version.';
    const label = { update: 'Install & use', repair: 'Repair', reset: 'Reset', undo: 'Restore' }[
      cmd
    ];
    show(
      'careConfirm',
      titles[cmd],
      '<div class="stack"><p style="overflow-wrap:anywhere">' +
        q(message) +
        '</p>' +
        btn('back', '', '', 'Cancel') +
        btn('setup-careApply', cmd, 'check', label, 'primary') +
        '</div>',
      () => {
        careSummary();
        focusCare(cmd);
      }
    );
    dialog.querySelector('.stack [data-a=back]').focus();
  }
  async function requestCare(cmd) {
    if (!care || care.pending) return;
    const state = care;
    state.pending = true;
    const { system, wizard, key, owner } = state;
    const stop = () => api('setup', { cmd: 'stopScan' }).catch((e) => toast(e.message));
    show(
      'careBusy',
      cmd === 'review' ? 'Checking emulators' : 'Emulator setup',
      '<div class="stack"><b role="status" data-emu-progress>Checking files…</b><progress></progress>' +
        btn('back', '', 'x', 'Cancel') +
        '</div>',
      stop
    );
    dialog.querySelector('.stack button').focus();
    try {
      const data = await api('emulatorCare', { cmd, system, wizard, key, skip: [...state.skip] });
      if (care !== state || P?.id !== owner || modal !== 'careBusy') return;
      if (!data) {
        if (!state.plan) return leaveCare();
        careSummary();
        focusCare(cmd);
        return toast('Cancelled. Your selections are unchanged.');
      }
      if (cmd === 'review') {
        state.skip.clear();
        Object.assign(state, data);
        return careSummary();
      }
      if (wizard) {
        model.cfg = data.cfg;
        model.apps = data.apps;
        for (const m of model.matches) m.choices = data.suggestions[m.system] || m.choices;
      } else {
        setLib(data);
        refreshResume();
        render();
      }
      if (cmd === 'setup') {
        const count = state.plan.items.length;
        leaveCare();
        return toast(
          count +
            ' system' +
            (count === 1 ? '' : 's') +
            ' selected.' +
            (wizard ? ' Finish setup to save.' : '')
        );
      }
      state.pending = false;
      state.plan = null;
      await requestCare('review');
      if (modal === 'care') focusCare(cmd);
      toast(cmd === 'controls' ? 'Controller preference saved' : 'Emulator settings saved');
    } catch (e) {
      if (care !== state || P?.id !== owner || modal !== 'careBusy') return;
      show(
        'careError',
        'Couldn’t finish setup',
        '<div class="stack"><p role="alert">' +
          q(e.message) +
          '</p>' +
          btn('back', '', 'arrow-left', 'Back') +
          btn('setup-careApply', 'review', 'refresh-cw', 'Review again') +
          '</div>',
        leaveCare
      );
    } finally {
      state.pending = false;
    }
  }
  async function run(cmd, v = '') {
    if (['careAll', 'careSystem', 'careDraft'].includes(cmd)) {
      if (busy || care?.pending) return;
      care = {
        skip: new Set(),
        system: cmd === 'careSystem' ? v : '',
        wizard: cmd === 'careDraft',
        owner: P?.id,
      };
      return requestCare('review');
    }
    if (cmd === 'careGroup' && care && modal === 'care') {
      const items = care.plan.items,
        group = items.find((i) => i.system === v);
      const add = care.skip.has(v);
      for (const i of items)
        if (i.component === group.component && i.reuse?.exe === group.reuse?.exe)
          add ? care.skip.delete(i.system) : care.skip.add(i.system);
      careSummary();
      focusCare(v);
      return;
    }
    if (cmd === 'careAction' && care && modal === 'care')
      return ['controls', 'setup'].includes(v) ? requestCare(v) : confirmCare(v);
    if (cmd === 'careApply' && care && ['careError', 'careConfirm'].includes(modal))
      return requestCare(v);
    const ownerAtStart = P?.id,
      screenAtStart = modal;
    if (busy) {
      if (cmd === 'stop' && dialog.querySelector('.su-busy [data-a="setup-stop"]'))
        await api('setup', { cmd: 'stopScan' });
      return;
    }
    if (cmd === 'find') {
      await run('start');
      if (model && modal === 'setup') return run('apps');
      return;
    }
    if (['remove', 'unpin', 'removePrograms'].includes(cmd)) {
      const original = cmd;
      show(
        'unlinkSetup',
        'Unlink for all players?',
        '<div class="stack"><p>This change applies to everyone when you finish setup. Files stay on disk.</p>' +
          btn('back', '', '', 'Cancel') +
          btn('setup-confirm-' + cmd, v, 'folder-minus', 'Unlink for everyone') +
          '</div>',
        () => paint(original, v)
      );
      return;
    }
    if (cmd.startsWith('confirm-')) {
      cmd = cmd.slice(8);
      paint();
    }
    if (cmd === 'up' || cmd === 'stop') return backOne();
    if (cmd === 'guide') return api('link', { key: 'cores' });
    if (cmd === 'folder') {
      detail = 'folder';
      index = Number(v);
      paint();
      return;
    }
    if (cmd === 'pick') {
      detail = v;
      paint();
      return;
    }
    if (cmd === 'start') {
      first = !lib.cfg.setupVersion;
      usedPrevious = false;
      page = 0;
      detail = '';
    }
    if (cmd === 'apps' && model?.pending?.length)
      return toast('Link or skip each imported folder before continuing.');
    let args = { cmd, index: v };
    if (cmd === 'deck') args.expected = model.deck;
    if (cmd === 'browse') args.cmd = 'add';
    if (cmd === 'add' || cmd === 'edit')
      Object.assign(args, {
        system: $('#suPlatform').selectedIndex ? $('#suPlatform').value : '',
        deep: $('#suDeep').checked,
      });
    if (['custom', 'select', 'install', 'clear'].includes(cmd))
      Object.assign(args, { key: v, system: detail, args: $('#suArgs').value });
    busy = true;
    const area = dialog.querySelector('.su-wizard');
    const previousFocus = document.activeElement;
    let progress;
    if (
      area &&
      [
        'install',
        'review',
        'finish',
        'deck',
        'deckBrowse',
        'shortcuts',
        'apps',
        'programs',
        'removePrograms',
        'detect',
        'add',
        'browse',
        'edit',
        'remove',
        'relink',
        'mapRow',
        'previous',
      ].includes(cmd)
    ) {
      progress = document.createElement('div');
      progress.className = 'su-busy';
      progress.innerHTML =
        cmd === 'install'
          ? '<b role="status" data-emu-progress>Preparing download…</b><progress></progress>' +
            button('stop', 'Cancel', 'x')
          : '<b>' +
            (cmd === 'review'
              ? 'Scanning selected locations…'
              : cmd === 'finish'
                ? 'Saving library…'
                : 'Detecting emulators in your folders…') +
            '</b>' +
            (cmd === 'finish' ? '' : button('stop', 'Cancel scan', 'x'));
      for (const section of area.children) section.inert = true;
      area.append(progress);
      progress.tabIndex = -1;
      progress.setAttribute('role', 'status');
      (progress.querySelector('button') || progress).focus({ preventScroll: true });
    }
    try {
      const data = await api('setup', args);
      if (!data) return;
      if (['skip', 'cancel', 'finish'].includes(cmd)) {
        const pending = data.review && Object.keys(data.review).length;
        close();
        setLib(data);
        render(true);
        refreshResume();
        if (cmd === 'finish') integrations.scan();
        if (cmd === 'cancel') settings('Library');
        else if (cmd === 'finish' && pending) scanResults();
        else
          toast(cmd === 'skip' ? 'Open Setup from Settings → Library anytime.' : 'Library saved');
        model = null;
        return;
      }
      if (model && ['browse', 'add', 'programs', 'deck', 'deckBrowse'].includes(cmd)) {
        const key = cmd === 'programs' ? 'programFolders' : 'sources';
        if (data.cfg[key].length === model.cfg[key].length)
          toast('These folders are already linked.');
        else if (cmd === 'deck' || cmd === 'deckBrowse')
          toast('EmuDeck linked for review. Finish setup to save.');
      }
      if (cmd !== 'start') data.deck = model?.deck;
      model = data;
      if (cmd === 'previous') usedPrevious = true;
      if (cmd === 'apps') page = 1;
      if (cmd === 'review') page = 2;
      if (detail && ['select', 'install', 'custom', 'clear', 'edit', 'add'].includes(cmd)) {
        let last = detail;
        detail = '';
        paint(page === 2 ? 'pick' : 'folder', page === 2 ? last : index);
        return;
      }
      paint(cmd, v);
    } catch (e) {
      if (ownerAtStart !== P?.id || screenAtStart !== modal) return;
      storageIssue(
        cmd === 'install' ? 'Emulator installation failed' : 'Couldn’t finish this setup step',
        e,
        cmd === 'install'
          ? 'Check the connection and available disk space before trying this download again.'
          : 'Check that the selected folders are available. Review your settings before trying again.',
        () => (model ? paint() : settings('Library'))
      );
    } finally {
      busy = false;
      if (progress?.isConnected) {
        progress.remove();
        for (const section of area.children) section.inert = false;
        previousFocus?.focus({ preventScroll: true });
      }
    }
  }
  return { run, discoveries, card, install, progress };
})();
