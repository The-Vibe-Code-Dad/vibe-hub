// A player's Home layout is independent of the library, service list and Quick launch pins.
const homeLayout = (() => {
  const labels = {
    resume: 'Resume game',
    quick: 'Quick launch',
    platforms: 'Platforms',
    media: 'Media',
  };
  const groups = { rows: 'Rows', platforms: 'Platforms', media: 'Media' };
  function systems(grouped) {
    const names = grouped ? sortedPlatforms(grouped.keys()) : platforms();
    return names.filter((name) => !['Apps', 'Emulators', 'Launchers'].includes(name));
  }
  const ids = (group) => {
    if (group === 'rows') return Object.keys(labels);
    if (group === 'platforms') return systems();
    return P.services.map((s) => s.id);
  };
  const list = (value) => (Array.isArray(value) ? value.filter((id) => typeof id === 'string') : []);
  function ordered(group, prefs, includeHidden = false, entries = ids(group)) {
    const available = new Set(entries);
    const hidden = list(prefs?.hidden);
    return [...new Set([...list(prefs?.order), ...available])].filter(
      (id) => available.has(id) && (includeHidden || !hidden.includes(id))
    );
  }

  function page() {
    let visible;
    const visibleGames = () => (visible ??= shown());
    if (classicMode()) {
      const grouped = byPlatform(visibleGames());
      return classicHome(quickItems(visibleGames()), systems(grouped), grouped);
    }
    const rows = ordered('rows', P.homeLayout?.rows);
    if (!rows.length) rows.push(...ids('rows'));
    const renderRow = (key, i) => {
      const actions = [];
      if (i === 0) actions.push(btn('home-edit', 'rows', 'pencil', 'Customize Home', 'ghost'));
      let content;
      if (key === 'resume') {
        const games = resumeGames();
        if (games.length) actions.push(btn('nav', 'Activity', 'history', 'History', 'ghost'));
        content = games.length
          ? '<div class="resume-grid">' + games.map(resumeCard).join('') + '</div>'
          : '<div class="resume-empty">' +
            icon('gamepad-2', 29) +
            '<span>Your last four games will appear here. Open Vibe Guide during a game to return to VibeHub.</span></div>';
      } else if (key === 'quick') {
        const tiles = quickItems(visibleGames()).map((g) =>
          g.kind === 'media' ? media.tile(g, true) : tile(g, true)
        );
        content =
          '<div class="track" data-track="Quick launch">' +
          tiles.join('') +
          quickLaunch.endTile() +
          '</div>';
      } else {
        const platformsRow = key === 'platforms';
        const grouped = platformsRow ? byPlatform(visibleGames()) : null;
        const available = platformsRow ? systems(grouped) : ids(key);
        const entries = ordered(key, P.homeLayout?.[key], false, available);
        const cards = entries.map((id, index) =>
          platformsRow
            ? platformTile(id, index, grouped.get(id))
            : media.tile(media.find(id))
        );
        const action = platformsRow
          ? btn('addmenu', '', 'plus', 'Add games', 'ghost')
          : media.homeAction();
        if (available.length) actions.push(action);
        const empty = available.length ? btn('home-edit', key, 'pencil', 'Show hidden tiles') : action;
        content =
          '<div class="track ' +
          (platformsRow ? 'console-grid' : 'stream-grid') +
          '" data-track="' +
          labels[key] +
          '">' +
          (cards.join('') || empty) +
          '</div>';
      }
      const tools = actions.length ? '<div class="row">' + actions.join('') + '</div>' : '';
      return (
        '<section class="' +
        key +
        '" data-home-row="' +
        key +
        '" aria-label="' +
        labels[key] +
        '">' +
        sect(labels[key], tools) +
        content +
        '</section>'
      );
    };
    return (
      '<div class="landing" data-rows="' + rows.length + '">' + rows.map(renderRow).join('') + '</div>'
    );
  }

  let edit;
  function start(group) {
    const parent =
      modal === 'settings' ? () => settings('Appearance') : modal === 'quick' ? quick : null;
    const draft = {};
    for (const key of Object.keys(groups)) {
      const prefs = P.homeLayout?.[key];
      draft[key] = { order: list(prefs?.order), hidden: list(prefs?.hidden) };
    }
    edit = { owner: P, parent, draft, group, saving: false };
    draw();
  }
  function draw(action, id) {
    const { group, draft, parent } = edit;
    const prefs = draft[group];
    const items = ordered(group, prefs, true);
    const tabs = Object.entries(groups)
      .map(([key, name]) => btn('home-group', key, '', name, key === group ? 'active' : ''))
      .join('');
    const cards = items.map((key, index) => {
      const name = group === 'rows' ? labels[key] : group === 'media' ? media.find(key).name : key;
      const on = !prefs.hidden.includes(key);
      const arrow = (dir, disabled) =>
        '<button class="square" ' +
        data('home-' + dir, key) +
        ' aria-label="Move ' +
        q(name) +
        ' ' +
        dir +
        '" ' +
        (disabled ? 'disabled' : '') +
        '>' +
        icon('chevron-' + dir) +
        '</button>';
      return (
        '<div class="row home-item" draggable="true">' +
        icon('grip-vertical') +
        '<button class="grow" ' +
        data('home-toggle', key) +
        ' role="checkbox" aria-checked="' +
        on +
        '"><span class="ell">' +
        q(name) +
        '</span>' +
        icon(on ? 'check' : 'eye-off') +
        '</button>' +
        arrow('up', index === 0) +
        arrow('down', index === items.length - 1) +
        '</div>'
      );
    });
    show(
      'homeEditor',
      'Customize Home',
      '<div class="row filters">' +
        tabs +
        '</div>' +
        '<p>Choose what appears on Home. Drag or use the arrows to change the order.</p>' +
        '<div class="home-list">' +
        (cards.join('') ||
          '<p>No tiles yet. Add ' +
            (group === 'media' ? 'apps in Media' : 'games in Library') +
            ' to get started.</p>') +
        '</div>' +
        '<div class="row home-buttons">' +
        btn('home-reset', '', 'rotate-ccw', 'Reset', 'ghost') +
        btn('back', '', '', 'Cancel', 'ghost') +
        btn('home-save', '', 'check', 'Save', 'primary') +
        '</div>',
      () => {
        if (!edit.saving) parent ? parent() : close();
      }
    );
    const sameItem = [...dialog.querySelectorAll('.home-item button:enabled')].filter(
      (b) => b.dataset.v === id
    );
    const target = sameItem.find((b) => b.dataset.a === action) || sameItem[0];
    if (target) focusItem(target);
  }
  function reorder(id, to, action) {
    const { draft, group } = edit;
    const prefs = draft[group];
    const items = ordered(group, prefs, true);
    const from = items.indexOf(id);
    if (from < 0 || to < 0 || to >= items.length || to === from) return;
    items.splice(to, 0, items.splice(from, 1)[0]);
    prefs.order = [...items, ...prefs.order.filter((key) => !items.includes(key))];
    draw(action, id);
  }
  async function handle(action, id) {
    if (action === 'edit') return start(id);
    if (modal !== 'homeEditor' || edit.owner !== P || edit.saving) return;
    const { draft, group, owner } = edit;
    const prefs = draft[group];
    switch (action) {
      case 'group':
        edit.group = id;
        return draw();
      case 'reset':
        draft[group] = { order: [], hidden: [] };
        return draw();
      case 'toggle':
        if (group === 'rows' && !prefs.hidden.includes(id) && ordered(group, prefs).length <= 1)
          return toast('Keep at least one row on Home.');
        flip(prefs.hidden, id);
        return draw('home-toggle', id);
      case 'up':
      case 'down':
        return reorder(
          id,
          ordered(group, prefs, true).indexOf(id) + (action === 'up' ? -1 : 1),
          'home-' + action
        );
      case 'save': {
        const current = edit;
        current.saving = true;
        try {
          await api('save', { v: { ...owner, homeLayout: draft } });
          if (P !== owner) return;
          owner.homeLayout = draft;
          if (modal !== 'homeEditor' || current !== edit) return;
          close();
          render();
          toast('Home saved');
        } catch (error) {
          if (P === owner && current === edit) toast(error.message);
        } finally {
          current.saving = false;
        }
      }
    }
  }

  document.addEventListener('dragstart', (event) => {
    const item = event.target.closest('.home-item');
    if (!item || modal !== 'homeEditor' || edit.saving) return;
    edit.drag = item.querySelector('button').dataset.v;
    event.dataTransfer.setData('text/plain', edit.drag);
  });
  document.addEventListener('dragover', (event) => {
    if (modal === 'homeEditor' && edit.drag && event.target.closest('.home-item'))
      event.preventDefault();
  });
  document.addEventListener('dragend', () => {
    if (edit) delete edit.drag;
  });
  document.addEventListener('drop', (event) => {
    const item = event.target.closest('.home-item');
    if (!item || modal !== 'homeEditor' || !edit.drag || edit.owner !== P || edit.saving) return;
    event.preventDefault();
    reorder(edit.drag, [...item.parentElement.children].indexOf(item), 'home-toggle');
    delete edit.drag;
  });
  // Leave game/app holds and swipe scrolling to the existing tile handlers.
  const blank = (el) =>
    P && !modal && !picker.locked() && el.closest('.landing') && !el.closest('button');
  let hold;
  function cancelHold() {
    clearTimeout(hold?.timer);
    hold = null;
  }
  document.addEventListener('contextmenu', (event) => {
    if (!blank(event.target)) return;
    cancelHold();
    event.preventDefault();
    start('rows');
  });
  document.addEventListener('pointerdown', (event) => {
    cancelHold();
    if (event.button !== 0 || !event.isPrimary || !blank(event.target)) return;
    const { target, clientX, clientY } = event;
    const timer = setTimeout(() => {
      cancelHold();
      if (target.isConnected && blank(target)) start('rows');
    }, 550);
    hold = { timer, clientX, clientY };
  });
  document.addEventListener('pointermove', (e) => {
    if (hold && Math.hypot(hold.clientX - e.clientX, hold.clientY - e.clientY) > 8) cancelHold();
  });
  for (const type of ['pointerup', 'pointercancel', 'blur']) window.addEventListener(type, cancelHold);

  return { page, handle };
})();
