/* Shared by the Windows and Linux Hub. Each preset keeps the player's own grid. */
const displayTools = (() => {
  const presets = { Standard: 'monitor', TV: 'tv', Handheld: 'gamepad-2' };
  const preset = () => (Object.hasOwn(presets, P.screenPreset) ? P.screenPreset : 'Standard');
  const smart = ['Unplayed favorites', 'Recently added'];
  const automatic = (name) => name === 'Recent' || name === smart[1];

  function columns() {
    const size = preset();
    document.documentElement.dataset.screen = size;
    const width = size === 'TV' ? 210 : size === 'Handheld' ? 176 : 142;
    const limit = Math.max(size === 'Standard' ? 4 : 3, Math.floor(innerWidth / width));
    return Math.min(limit, P.cols);
  }
  function presetButtons() {
    const options = Object.entries(presets)
      .map(
        ([name, ic]) =>
          `<button ${data('display-preset', name)} aria-pressed="${name === preset()}">${icon(ic, 19)}${name}</button>`
      )
      .join('');
    return '<div class="dt-presets row" role="group" aria-label="Display preset">' + options + '</div>';
  }
  function appearance(setting) {
    const enabled = P.groupDiscs !== false,
      stack = P.groupSwitch !== false;
    return (
      setting(
        'Display preset',
        'Each preset remembers your library layout and tile size.',
        presetButtons()
      ) +
      setting(
        'Group multi-disc games',
        'Open a stack to choose a disc. Select mode shows individual files.',
        '<button class="switch ' +
          (enabled ? 'on' : '') +
          '" role="switch" aria-checked="' +
          enabled +
          '" aria-label="Group multi-disc games" ' +
          data('display-group') +
          '></button>'
      ) +
      setting(
        'Stack Switch games',
        'Show matching updates, DLC and extra copies under the base game.',
        '<button class="switch ' +
          (stack ? 'on' : '') +
          '" role="switch" aria-checked="' +
          stack +
          '" aria-label="Stack Switch games" ' +
          data('display-switch') +
          '></button>'
      )
    );
  }
  function changePreset(name) {
    if (!Object.hasOwn(presets, name) || name === preset()) return;
    const layouts = (P.displayLayouts ??= {});
    layouts[preset()] = { layout: P.layout, cols: P.cols, rows: P.rows };
    const next = layouts[name] || {
      layout: P.layout,
      cols: name === 'TV' ? 5 : name === 'Handheld' ? 4 : 6,
      rows: name === 'TV' ? 2 : 3,
    };
    P.screenPreset = name;
    P.layout = next.layout;
    P.cols = next.cols;
    P.rows = next.rows;
    refreshSettings('[data-a="display-preset"][data-v="' + name + '"]');
  }
  function refreshSettings(selector) {
    page = 0;
    save();
    render();
    if (modal === 'quick') quick();
    else settings('Appearance');
    dialog.querySelector(selector)?.focus();
  }

  // Keep the catalog intact. Filters and player preferences only change its presentation.
  let indexed, sets, roles;
  function index() {
    if (indexed === G) return;
    ({ sets, roles } = gameStacks(G));
    indexed = G;
  }
  function addon(g) {
    if (g?.platform !== 'Switch' || g.kind !== 'rom') return;
    index();
    return roles.get(g.id);
  }
  function family(g) {
    if (!g || g.kind !== 'rom' || (g.platform === 'Switch' ? P.groupSwitch : P.groupDiscs) === false)
      return;
    index();
    return sets.get(g.id);
  }
  const rawView = () => bulk || filter === 'Hidden';
  function parts(g) {
    if (rawView()) return;
    const set = family(g);
    if (!set || P.hidden.includes(g.id)) return;
    const visible = set.filter((d) => !P.hidden.includes(d.g.id));
    if (visible.length > 1) return visible;
  }
  function front(entries) {
    const games = entries.filter((d) => !addon(d.g));
    const candidates = games.length ? games : entries;
    return (candidates.find((d) => active[d.g.id]) || candidates.find((d) => d.g.online) || candidates[0])
      .g;
  }
  function group(items, force = false) {
    if (!force && rawView()) return items;
    const seen = new Set(),
      result = [];
    for (const g of items) {
      const set = family(g);
      if (!set || P.hidden.includes(g.id)) {
        result.push(g);
        continue;
      }
      if (seen.has(set)) continue;
      seen.add(set);
      result.push(front(set.filter((d) => !P.hidden.includes(d.g.id))));
    }
    return result;
  }
  const discIds = (id) => parts(byID[id])?.map((d) => d.g.id) || [id];
  const favorite = (g) => discIds(g.id).some((id) => P.fav.includes(id));
  const coverArt = (g) =>
    img(P.meta[g.id]?.art) ||
    img(g.art) ||
    parts(g)
      ?.map((d) => img(P.meta[d.g.id]?.art) || img(d.g.art))
      .find(Boolean) ||
    '';
  function label(g) {
    const entries = parts(g);
    if (!entries) return nm(g);
    const main = front(entries);
    return P.meta[main.id]?.name || entries.find((d) => d.g === main)?.title || nm(main);
  }
  function launcherLabel(g) {
    const label = window.launcherLabels?.[g.id];
    return g.platform === 'Launchers' && typeof label === 'string' ? label.trim().slice(0, 32) : '';
  }
  const typeName = (role) => (role === 'dlc' ? 'DLC' : 'Update');
  function summary(g) {
    const entries = parts(g);
    if (!entries) return addon(g) ? typeName(addon(g)) : '';
    return g.platform === 'Switch'
      ? entries.length + ' files'
      : entries.filter((d) => d.role === 'disc').length + ' discs';
  }
  function badge(g) {
    const local = launcherLabel(g);
    if (local)
      return (
        '<span class="dt-count launch-as">' +
        icon('user', 15) +
        '<span class="ell">' +
        q(local) +
        '</span></span>'
      );
    const text = summary(g);
    if (!text) return '';
    const glyph = g.platform === 'Switch' ? 'layers' : 'disc-3';
    return (
      '<span class="dt-count" aria-label="' +
      text +
      '">' +
      icon(glyph, 15) +
      '<span>' +
      text +
      '</span></span>'
    );
  }
  function caption(g) {
    const local = launcherLabel(g);
    if (local) return 'Launch as ' + local;
    const text = summary(g);
    return g.platform + (text ? ' · ' + text : '');
  }
  function discButton(id) {
    const g = byID[id];
    return parts(g)
      ? btn('display-discs', id, g.platform === 'Switch' ? 'layers' : 'disc-3', summary(g))
      : '';
  }
  const filename = (g) => g.path?.split(/[\\/]/).pop() || nm(g);
  function gameRow({ g, number, role, ext }, primary) {
    const action = active[g.id]?.opening
      ? 'Check Dolphin'
      : active[g.id]?.owner === P.id
        ? 'Resume'
        : active[g.id]
          ? 'Switch player'
          : !g.online
            ? 'Offline'
            : extraTools.needsSetup(g)
              ? 'Set up & launch'
              : 'Launch';
    const title =
      role === 'playlist'
        ? 'Playlist'
        : role === 'disc'
          ? 'Disc ' + number
          : 'Base game · ' + ext.toUpperCase();
    return (
      '<div class="row dt-play' +
      (primary ? ' dt-first' : '') +
      '">' +
      option(
        'display-start',
        g.id,
        role === 'disc' ? 'disc-3' : 'play',
        title + ' · ' + action,
        filename(g)
      ) +
      btn('display-info', g.id, 'info', '', '', 'Details for ' + title) +
      '</div>'
    );
  }
  function fileRow({ g, role, version, ext }, gameName) {
    const file = filename(g);
    let name = file.slice(0, -ext.length - 1);
    if (name.toLowerCase().startsWith(gameName.toLowerCase())) name = name.slice(gameName.length);
    name = name
      .replace(/01[a-f\d]{14}/gi, '')
      .replace(/\bv\d+(?:\.\d+)*\b/gi, '')
      .replace(/[\[\]()_]/g, ' ')
      .replace(/^[\s.-]*(?:updates?|upd|dlc|patch)\b/i, '')
      .replace(/\s+/g, ' ')
      .replace(/^[\s.-]+|[\s.-]+$/g, '');
    if (role === 'update' && version) name = 'Update ' + version;
    const title = ext.toUpperCase();
    return (
      '<button class="dt-file" ' +
      data('display-file', g.id) +
      ' aria-expanded="false">' +
      icon(role === 'dlc' ? 'package' : 'circle-arrow-up', 18) +
      '<span class="grow"><span>' +
      q(name || file) +
      '</span>' +
      '<small hidden>' +
      q(g.path) +
      '</small></span><small>' +
      q(g.online ? title : 'Offline') +
      '</small>' +
      icon('chevron-down', 16) +
      '</button>'
    );
  }
  function fileDetails(g) {
    const role = addon(g);
    show(
      'fileDetails',
      typeName(role) + ' file',
      '<div class="stack dt-discs"><p>Manage this file in your Switch emulator. Launch the base game to play.</p>' +
        '<div class="inset dt-path">' +
        q(g.path) +
        '</div>' +
        btn(
          'hide',
          g.id,
          'eye-off',
          P.hidden.includes(g.id) ? 'Restore to library' : 'Hide for this player'
        ) +
        '</div>'
    );
  }
  function chooseDisc(id, fromDetails = false) {
    const g = byID[id],
      entries = parts(g);
    if (!entries) return details(id);
    const games = entries.filter((d) => !addon(d.g)),
      main = front(entries);
    const onSwitch = g.platform === 'Switch';
    let body =
      '<div class="dt-summary">' +
      cover(main) +
      '<div><div class="eyebrow">' +
      q(caption(g)) +
      '</div>' +
      '<p>' +
      (onSwitch
        ? games.length > 1
          ? 'Choose a copy to play.'
          : games.length
            ? 'Launch the base game to play.'
            : 'No visible base game found.'
        : 'Choose a disc to play.') +
      '</p></div></div>';
    body += games.map((d) => gameRow(d, d.g === main)).join('');
    if (entries.length > games.length) {
      body +=
        '<p class="dt-note">Manage updates and DLC in your emulator. Select a file to see its location.</p>';
      for (const [role, name] of [
        ['update', 'Updates'],
        ['dlc', 'DLC'],
      ]) {
        const files = entries.filter((d) => d.role === role);
        if (files.length)
          body +=
            '<section><h3>' +
            name +
            ' <small>' +
            files.length +
            '</small></h3>' +
            files.map((d) => fileRow(d, label(g))).join('') +
            '</section>';
      }
    }
    show(
      'discs',
      label(g),
      '<div class="stack dt-discs">' + body + '</div>',
      fromDetails ? () => details(id) : null
    );
    dialog.querySelector('.dt-first .opt')?.focus({ preventScroll: true });
  }

  function match(name, items) {
    if (name === smart[0]) {
      const played = new Set(P.log.map((s) => s.id)),
        favorites = new Set(P.fav);
      return items.filter(
        (g) => favorites.has(g.id) && !played.has(g.id) && !family(g)?.some((d) => played.has(d.g.id))
      );
    }
    if (name === smart[1]) {
      const cutoff = Date.now() - 30 * 86400000;
      return items.filter((g) => g.added >= cutoff).sort((a, b) => b.added - a.added);
    }
    return items.filter((g) => g.platform === name);
  }

  // The editor owns a temporary array. A move touches the profile only on Place.
  let edit = null;
  const canEdit = () =>
    !bulk && (tab === 'Home' || tab === 'Media' || (tab === 'Library' && !automatic(filter)));
  const editButton = (count) =>
    count > 1 && canEdit()
      ? btn(
          'display-order',
          '',
          'move',
          tab === 'Home' ? '' : 'Edit order',
          tab === 'Home' ? 'ghost' : '',
          'Edit order'
        )
      : '';
  const currentItems = () =>
    tab === 'Library'
      ? results()
      : tab === 'Media'
        ? $$('main .stream-tile').map((b) => media.find(b.dataset.v))
        : quickLaunch
            .tiles()
            .map((el) => byID[el.dataset.v] || media.find(el.dataset.v))
            .filter(Boolean);
  function quickRow() {
    const action =
      canEdit() && currentItems().length > 1
        ? option(
            'display-order',
            '',
            'move',
            'Edit order',
            tab === 'Home' ? 'Quick launch' : tab === 'Media' ? 'Media' : 'Library'
          )
        : '<b>Display preset</b>';
    return '<div class="row wrap between dt-quick">' + action + presetButtons() + '</div>';
  }
  function startEdit() {
    if (!canEdit()) return;
    const items = currentItems();
    if (items.length < 2) return;
    const index = Math.max(
      0,
      items.findIndex((g) => g.id === focusId)
    );
    const tiles = items
      .map(
        (g) =>
          '<button class="dt-item" ' +
          data('display-move', g.id) +
          ' title="' +
          q(label(g)) +
          '">' +
          cover(g) +
          badge(g) +
          '<span class="ell">' +
          q(label(g)) +
          '</span></button>'
      )
      .join('');
    const help =
      '<div class="row dt-help wrap"><div class="grow ell" aria-live="polite"></div><div class="row dt-keys"></div></div>';
    const grid = '<div class="dt-grid">' + tiles + '</div>';
    edit = { items, index, origin: -1, owner: P.id, source: G };
    show(
      'arrange',
      tab === 'Home'
        ? 'Edit order · Quick launch'
        : tab === 'Media'
          ? 'Edit order · Media'
          : 'Edit order · Library',
      '<div class="dt-editor">' + help + grid + '</div>',
      cancelOrExit
    );
    edit.grid = dialog.querySelector('.dt-grid');
    edit.help = dialog.querySelector('.dt-help');
    highlight(index);
  }
  function highlight(index) {
    const moving = edit.origin >= 0;
    edit.index = index;
    const button = edit.grid.children[index];
    edit.grid.querySelector('.held')?.classList.remove('held');
    if (moving) button.classList.add('held');
    edit.help.firstElementChild.textContent =
      index + 1 + ' / ' + edit.items.length + '   ·   ' + label(edit.items[index]);
    edit.help.lastElementChild.innerHTML =
      ctrl('D-pad', moving ? 'Move' : 'Choose') +
      ctrl('A', moving ? 'Place' : 'Pick up') +
      ctrl('B', moving ? 'Cancel move' : 'Done');
    button.focus({ preventScroll: true });
    button.scrollIntoView({ block: 'nearest', inline: 'nearest', behavior: 'instant' });
  }
  function moveTo(index) {
    const { items, grid } = edit,
      from = edit.index;
    if (index === from) return;
    if (edit.origin >= 0) {
      items.splice(index, 0, items.splice(from, 1)[0]);
      const item = grid.children[from];
      grid.insertBefore(item, grid.children[index + (from < index ? 1 : 0)] || null);
    }
    highlight(index);
  }
  // The end tile is never persisted. Keep hidden and disconnected pins in place.
  function setDockOrder(ids) {
    const represented = new Set(ids.flatMap((id) => family(byID[id])?.map((d) => d.g.id) || [id]));
    P.dock = [...ids, ...P.dock.filter((id) => P.hidden.includes(id) || !represented.has(id))];
  }
  function setQuickPin(id, on) {
    const ids = new Set(discIds(id));
    P.dock = P.dock.filter((key) => !ids.has(key));
    P.quickHidden = P.quickHidden.filter((key) => !ids.has(key));
    if (on) P.dock.push(id);
    else if (!media.find(id)) P.quickHidden.push(...ids);
  }
  function commit() {
    const ids = edit.items.map((g) => g.id);
    if (tab === 'Media') {
      let i = 0;
      const chosen = new Set(ids);
      P.services = P.services.map((s) => (chosen.has(s.id) ? edit.items[i++] : s));
    } else if (tab === 'Home') {
      setDockOrder(ids);
    } else {
      // Reordering a filtered library replaces only the matching slots.
      const key = P.layout + P.cols;
      const ordered = edit.items.flatMap((g) => discIds(g.id));
      const matched = new Set(ordered);
      const old = [
        ...new Set([
          ...(P.orders[key] || []),
          ...G.filter((g) => g.online).map((g) => g.id),
          ...G.map((g) => g.id),
        ]),
      ];
      let n = 0;
      P.orders[key] = old.map((id) => (matched.has(id) ? ordered[n++] : id));
      P.sort = 'Default';
    }
    save();
  }
  function validEditor() {
    if (!edit || modal !== 'arrange') return false;
    if (edit.owner === P.id && edit.source === G) return true;
    edit = null;
    close();
    render();
    toast('Library updated. Open Edit order again.');
    return false;
  }
  function toggleMove(id) {
    if (!validEditor()) return;
    const index = edit.items.findIndex((g) => g.id === id);
    if (index < 0) return;
    if (edit.origin < 0) edit.origin = index;
    else {
      moveTo(index);
      if (index !== edit.origin) commit();
      edit.origin = -1;
    }
    highlight(index);
  }
  function cancelOrExit() {
    if (!validEditor()) return;
    if (edit.origin >= 0) {
      moveTo(edit.origin);
      edit.origin = -1;
      highlight(edit.index);
      return;
    }
    close();
    focusId = edit.items[edit.index].id;
    if (tab === 'Library' && P.layout === 'Pages') page = Math.floor(edit.index / (columns() * P.rows));
    if (tab === 'Home') {
      resumeFocus = false;
      lastPlatform = '';
      if (classicMode()) classicIndex = edit.index;
    }
    edit = null;
    render();
    if (lastPad)
      document.activeElement?.scrollIntoView({
        block: 'nearest',
        inline: 'nearest',
        behavior: 'instant',
      });
  }
  function control(k) {
    if (modal !== 'arrange') return false;
    if (!validEditor()) return true;
    if (k === 'b') cancelOrExit();
    else if (k === 'a') {
      const el = document.activeElement;
      if (el?.matches('button') && dialog.contains(el)) el.click();
      else toggleMove(edit.items[edit.index].id);
    } else if (['left', 'right', 'up', 'down'].includes(k)) {
      const cols = getComputedStyle(edit.grid).gridTemplateColumns.split(' ').length;
      const delta = { left: -1, right: 1, up: -cols, down: cols }[k];
      if ((k === 'left' && edit.index % cols === 0) || (k === 'right' && edit.index % cols === cols - 1))
        return true;
      const target = edit.index + delta;
      if (target >= 0 && target < edit.items.length) moveTo(target);
    }
    return true;
  }
  function handle(a, v) {
    switch (a) {
      case 'display-preset':
        changePreset(v);
        break;
      case 'display-group':
      case 'display-switch': {
        const key = a === 'display-group' ? 'groupDiscs' : 'groupSwitch';
        P[key] = P[key] === false;
        refreshSettings('[data-a="' + a + '"]');
        refreshResume();
        break;
      }
      case 'display-file': {
        const row = dialog.querySelector('[data-a=display-file][data-v="' + CSS.escape(v) + '"]');
        if (!row) break;
        const path = row.querySelector('.grow small');
        path.hidden = !path.hidden;
        row.setAttribute('aria-expanded', String(!path.hidden));
        row.scrollIntoView({ block: 'nearest' });
        break;
      }
      case 'display-order':
        startEdit();
        break;
      case 'display-move':
        toggleMove(v);
        break;
      case 'display-discs':
        chooseDisc(v, true);
        break;
      case 'display-info':
        details(v);
        stepBack = () => chooseDisc(v);
        break;
      case 'display-start': {
        const g = byID[v];
        if (!g || (!active[v] && !g.online)) details(v);
        else act('play', v);
        break;
      }
      case 'game':
        if (!parts(byID[v])) {
          if (bulk || !addon(byID[v])) return false;
          fileDetails(byID[v]);
          break;
        }
        focusId = v;
        chooseDisc(v);
        break;
      default:
        return false;
    }
    return true;
  }
  return {
    columns,
    appearance,
    addon,
    parts,
    family,
    coverArt,
    favorite,
    fileDetails,
    discIds,
    setQuickPin,
    setDockOrder,
    smart,
    automatic,
    match,
    group,
    label,
    badge,
    caption,
    discButton,
    quick: quickRow,
    editButton,
    handle,
    control,
  };
})();

// Reserve the usual front-cover shape while artwork is loading or missing.
// The actual image takes precedence, including regional and custom covers.
function libraryCoverRatio(g) {
  if (g.kind === 'app' || g.kind === 'media' || displayTools.addon(g)) return;
  const key = marks[g.platform];
  if (['n64', 'snes'].includes(key)) return 1.43;
  if (['gb', 'gbc', 'gba', 'virtualboy', 'nds', 'n3ds'].includes(key)) return 1;
  if (['psx', 'dreamcast', 'pcengine'].includes(key)) return 1.14;
  if (key === 'switch') return 0.62;
  if (key === 'psp') return 0.59;
  if (['ps3', 'ps4', 'ps5', 'psvita', 'xboxone', 'series'].includes(key)) return 0.79;
  if (['pc', 'steam'].includes(key)) return 2 / 3;
  return key && key !== 'arcade' ? 0.72 : 1.36;
}

// Capture also covers lazy images and replacements made by the artwork importer.
document.addEventListener('load', (event) => {
  const image = event.target;
  if (!image.matches?.('[data-library-cover] > .cover > img.art') || !image.naturalHeight) return;
  image.parentElement.style.setProperty('--ratio', image.naturalWidth / image.naturalHeight);
}, true);

document.addEventListener('error', (event) => {
  const image = event.target;
  if (!image.matches?.('[data-library-cover] > .cover > img:is(.art, .logo)')) return;
  const title = image.closest('.tile').querySelector('b').textContent;
  const fallback = document.createElement('div');
  fallback.className = 'monogram';
  fallback.setAttribute('aria-hidden', 'true');
  fallback.textContent = title.split(/\s+/).slice(0, 2).map(word => word[0]).join('').toUpperCase();
  image.parentElement.style.removeProperty('--ratio');
  image.replaceWith(fallback);
}, true);
