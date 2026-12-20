// The catalog and Home read the same player data. Only the top strip is reorderable.
const launchPage = (() => {
  const active = () => tab === 'Quick launch';
  let topId = '',
    gridScroll = 0,
    stripScroll = 0;
  const isChoice = (el) => !!el?.matches('.catalog .tile:is([data-a=game],[data-a=media-open])');
  const nameOf = (g) => (g.kind === 'media' ? g.name : displayTools.label(g));
  function card(g) {
    if (g.kind === 'media') return media.tile(g);
    const name = nameOf(g);
    return `<button class="tile" ${data('game', g.id)} aria-label="${q(name)} · ${q(displayTools.caption(g))}" aria-haspopup="dialog" title="${q(name)} · ${q(g.platform)}">${cover(g, name)}${displayTools.badge(g)}</button>`;
  }
  function addTile(action, iconName, label) {
    return `<button class="tile catalog-add" ${data(action, '@' + action)}><span class="cover">${icon(iconName, 30)}<strong>${label}</strong></span></button>`;
  }
  function page() {
    const top = quickItems();
    const onTop = new Set(top.flatMap((g) => displayTools.discIds(g.id)));
    const other = [...P.services, ...displayTools.group(shown())].filter((g) => !onTop.has(g.id));
    const cards = other.map(card);
    cards.splice(
      4,
      0,
      addTile('media-addHome', 'tv-minimal-play', 'Add service'),
      addTile('addLauncher', 'plus', 'Add launcher')
    );
    const empty = `<div class="strip-empty">${icon('pin', 24)}<span>Hold a tile below to add it to Quick launch</span></div>`;
    return `<div class="launch-board">
   <section class="launch-band" aria-label="Quick launch">
    ${top.length ? `<div class="track stream-grid" data-track="Quick launch">${top.map(card).join('')}</div>` : empty}
   </section>
   <section class="catalog" aria-label="More apps and games"><div class="stream-grid">${cards.join('')}</div></section>
  </div>`;
  }
  function chrome() {
    $('header').innerHTML =
      btn('back', '', 'chevron-left', 'Back', 'ghost') + '<h1>Your Apps &amp; Games</h1>';
    $('footer').innerHTML = '<div class="row"></div>';
  }
  function focused(el) {
    if (!el.matches('header button,.launch-board .tile')) return;
    const top = quickLaunch.isItem(el),
      choice = isChoice(el);
    if (top) topId = el.dataset.v;
    if (top || choice || el.matches('.catalog-add')) focusId = el.dataset.v;
    const label = top || choice ? nameOf(byID[focusId] || media.find(focusId)) : '';
    const hints = top
      ? ctrl('Hold A', 'Move, remove & options')
      : choice
        ? ctrl('X', 'Add to Quick launch') + ctrl('Hold A', 'Options')
        : '';
    $('footer>.row').innerHTML =
      (label ? '<span class="selection-name ell">' + q(label) + '</span>' : '') +
      ctrl('A', top || choice ? 'Open' : 'Select') +
      hints +
      ctrl('B', 'Back');
  }
  function remember(reset) {
    if (reset) {
      gridScroll = stripScroll = 0;
      topId = '';
      return;
    }
    gridScroll = $('.catalog')?.scrollTop || 0;
    stripScroll = $('.launch-board .track')?.scrollLeft || 0;
  }
  function restore() {
    const grid = $('.catalog'),
      strip = $('.launch-board .track');
    grid.scrollTop = gridScroll;
    if (strip) strip.scrollLeft = stripScroll;
    const el = $$('.launch-board .tile').find((x) => x.dataset.v === focusId) || $('.launch-board .tile');
    if (modal) {
      prev = el;
      focused(el);
    } else focusItem(el);
  }
  function exit() {
    setPage('Home');
    focusId = quickLaunch.endId;
    if (classicMode()) {
      classicGroup = 1;
      classicIndex = quickItems().length;
    }
    render(true);
    const end = $('main [data-a=quickMore]');
    if (end) focusItem(end);
  }
  function add(...ids) {
    if (!ids.length) return;
    close();
    for (const id of ids) displayTools.setQuickPin(id, true);
    focusId = ids[0];
    save();
    render();
    toast('Added to Quick launch');
  }
  function control(k) {
    if (!active() || modal) return false;
    const el = document.activeElement;
    if (k === 'x') {
      if (isChoice(el)) add(el.dataset.v);
      return true;
    }
    if (k === 'y' && !tileInput.item(el)) return true;
    if (k === 'lb' || k === 'rb') {
      exit();
      return true;
    }
    if (!['left', 'right', 'up', 'down', 'lt', 'rt'].includes(k)) return false;
    const row = quickLaunch.tiles(),
      grid = $('.catalog .stream-grid');
    const cols = getComputedStyle(grid).gridTemplateColumns.split(' ').length;
    const first = row.find((x) => x.dataset.v === topId) || row[0];
    const dir = k === 'left' || k === 'up' || k === 'lt' ? -1 : 1;
    const horizontal = k === 'left' || k === 'right';
    const index = row.indexOf(el);
    let next;
    if (index >= 0) {
      if (horizontal) next = row[index + dir];
      else if (dir < 0) next = $('header [data-a=back]');
      else {
        const col = Math.max(
          0,
          Math.min(
            cols - 1,
            Math.floor(((centerX(el) - grid.getBoundingClientRect().left) / grid.clientWidth) * cols)
          )
        );
        next = grid.children[Math.min(col, grid.childElementCount - 1)];
      }
    } else if (el.parentElement === grid) {
      const i = Array.prototype.indexOf.call(grid.children, el),
        col = i % cols;
      if (horizontal) {
        if (col + dir >= 0 && col + dir < cols) next = grid.children[i + dir];
      } else if (dir < 0 && i < cols) {
        const x = centerX(el);
        next =
          row.reduce(
            (best, item) => (Math.abs(centerX(item) - x) < Math.abs(centerX(best) - x) ? item : best),
            first
          ) || $('header [data-a=back]');
      } else {
        const delta = cols * dir * (k === 'lt' || k === 'rt' ? 3 : 1);
        if (dir < 0 || i - col + cols < grid.childElementCount)
          next = grid.children[Math.min(grid.childElementCount - 1, Math.max(col, i + delta))];
      }
    } else next = first || grid.firstElementChild;
    if (next) focusItem(next);
    return true;
  }
  document.addEventListener('keydown', (e) => {
    if (!active() || modal || !['Home', 'End'].includes(e.key)) return;
    const row = e.target.closest('.launch-board .stream-grid');
    if (!row) return;
    e.preventDefault();
    focusItem(e.key === 'Home' ? row.firstElementChild : row.lastElementChild);
  });
  return { active, isChoice, page, chrome, focused, restore, remember, exit, add, control };
})();
