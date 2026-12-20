// Quick launch keeps the selected shortcut in its row while its menu is open.
const quickLaunch = (() => {
  const endId = '@quick-more';
  const isItem = (el) =>
    (tab === 'Home' || launchPage.active()) &&
    !!el?.matches(
      '.track[data-track="Quick launch"] .tile:not(.quick-more),.classic .pick:is([data-a=game],[data-a=media-open])'
    );
  const tiles = () => $$('main .track .tile,main .classic .pick').filter(isItem);
  const endTile =
    () => `<button class="tile quick-more" ${data('quickMore', endId)} title="Your apps &amp; games">
   <span class="cover">${icon('plus', 36)}</span><b>Add &amp; view all</b></button>`;
  let source, origin, oldHints;

  function hints(moving) {
    const row = $('footer>.row');
    if (!oldHints) oldHints = [...row.children];
    row.innerHTML = moving
      ? ctrl('← →', 'Move') + ctrl('A', 'Place') + ctrl('B', 'Cancel')
      : ctrl('↑ ↓', 'Choose') + ctrl('A', 'Select') + ctrl('B', 'Back');
  }

  function position() {
    if (!source?.isConnected) return;
    const rect = source.getBoundingClientRect(),
      gap = launchPage.active() ? Math.ceil(rect.height * 0.07) + 9 : 8;
    dialog.style.setProperty('--anchor-width', rect.width + 'px');
    const w = dialog.offsetWidth,
      h = dialog.offsetHeight;
    const left = Math.max(gap, Math.min(innerWidth - w - gap, rect.left + (rect.width - w) / 2));
    const below = rect.bottom + gap,
      above = rect.top - h - gap;
    const top = below + h + gap <= innerHeight ? below : Math.max(gap, above);
    dialog.style.setProperty('--anchor-x', left + 'px');
    dialog.style.setProperty('--anchor-y', top + 'px');
  }
  function menu(button) {
    if (!button || modal || !button.isConnected) return;
    const choice = launchPage.isChoice(button);
    if (!choice && !isItem(button)) return;
    source = button;
    focusItem(source);
    source.classList.add('quick-source');
    const alone = !choice && tiles().length < 2;
    const actions = choice
      ? btn('quickAddItem', '', '', 'Add to Quick launch')
      : `<button ${data('quickMove')} ${alone ? 'disabled' : ''}>Move</button>` +
        btn('quickRemove', '', '', 'Remove');
    const title =
      source.querySelector('b')?.textContent || source.getAttribute('aria-label') || 'Shortcut';
    show('launchMenu', title, actions + btn('quickOptions', '', '', 'Options'));
    hints(false);
    if (alone) dialog.querySelector('[data-a=quickOptions]').focus({ preventScroll: true });
    position();
    document.addEventListener('scroll', position, true);
  }
  function clear() {
    document.removeEventListener('scroll', position, true);
    if (origin && source.isConnected) {
      // Previewing a move only changes the DOM. Back restores the original slot.
      source.parentElement.insertBefore(source, origin.next);
      source.scrollIntoView({ block: 'nearest', inline: 'nearest', behavior: 'instant' });
    }
    source?.classList.remove('quick-source');
    if (oldHints) $('footer>.row').replaceChildren(...oldHints);
    oldHints = origin = source = null;
  }
  function startMove() {
    origin = { next: source.nextElementSibling };
    show(
      'launchMenu',
      'Move shortcut',
      `<div class="quick-position">${btn('quickShift', '-1', 'chevron-left', '', '', 'Move earlier')}
    <output aria-live="polite"></output>${btn('quickShift', '1', 'chevron-right', '', '', 'Move later')}</div>` +
        btn('quickPlace', '', '', 'Place') +
        btn('back', '', '', 'Cancel')
    );
    hints(true);
    shift(0);
  }
  function shift(delta) {
    const items = tiles(),
      from = items.indexOf(source);
    const to = Math.min(items.length - 1, Math.max(0, from + delta));
    if (to < from) items[to].before(source);
    if (to > from) items[to].after(source);
    dialog.querySelector('output').textContent = to + 1 + ' / ' + items.length;
    dialog.querySelector('[data-v="-1"]').disabled = to === 0;
    dialog.querySelector('[data-v="1"]').disabled = to === items.length - 1;
    dialog.querySelector('[data-a=quickPlace]').focus({ preventScroll: true });
    source.scrollIntoView({ block: 'nearest', inline: 'nearest', behavior: 'instant' });
    position();
  }
  function place() {
    if (source.nextElementSibling === origin.next) return close();
    const items = tiles();
    if (tab === 'Home' && classicMode()) classicIndex = items.indexOf(source);
    displayTools.setDockOrder(items.map((b) => b.dataset.v));
    origin = null;
    close();
    save();
    if (tab === 'Home' && classicMode()) render();
  }
  function remove() {
    const id = source.dataset.v,
      index = tiles().indexOf(source);
    displayTools.setQuickPin(id, false);
    close();
    const items = quickItems();
    const target = Math.max(0, Math.min(index, items.length - 1));
    if (tab === 'Home' && classicMode()) classicIndex = target;
    focusId = items[target]?.id || endId;
    lastPlatform = '';
    resumeFocus = false;
    save();
    render();
    const next = tiles()[target] || $('main [data-a=quickMore]');
    if (next) focusItem(next);
    toast('Removed from Quick launch');
  }
  function handle(a, v) {
    if (a === 'quickMore') {
      go('Quick launch');
      return true;
    }
    if (modal !== 'launchMenu') return false;
    switch (a) {
      case 'quickAddItem':
        launchPage.add(source.dataset.v);
        break;
      case 'quickMove':
        startMove();
        break;
      case 'quickRemove':
        remove();
        break;
      case 'quickShift':
        shift(Number(v));
        break;
      case 'quickPlace':
        place();
        break;
      case 'quickOptions': {
        const tile = source;
        close();
        tileInput.options(tile, true);
        break;
      }
      case 'back':
        close();
        break;
      default:
        close();
        return false; // Use the existing add and library actions.
    }
    return true;
  }
  function control(k) {
    if (modal !== 'launchMenu') return false;
    if (origin && (k === 'left' || k === 'right')) {
      shift(k === 'left' ? -1 : 1);
      return true;
    }
    if (k === 'up' || k === 'down') {
      const list = [...dialog.querySelectorAll(':scope > button:not(:disabled)')];
      const index = list.indexOf(document.activeElement) + (k === 'down' ? 1 : -1);
      list[Math.min(list.length - 1, Math.max(index, 0))]?.focus({ preventScroll: true });
      return true;
    }
    return !['a', 'b'].includes(k);
  }
  // Mouse wheels can reach the last tile even without sideways scrolling.
  document.addEventListener(
    'wheel',
    (e) => {
      const track = e.target.closest('.landing .track,.launch-band .track');
      if (
        !track ||
        track.childElementCount < 2 ||
        modal ||
        e.ctrlKey ||
        e.shiftKey ||
        e.deltaX ||
        !e.deltaY
      )
        return;
      const dir = Math.sign(e.deltaY),
        max = track.scrollWidth - track.clientWidth;
      if (dir > 0 ? track.scrollLeft >= max - 1 : track.scrollLeft <= 1) return;
      e.preventDefault();
      const step = track.children[1].offsetLeft - track.children[0].offsetLeft;
      track.scrollBy({ left: dir * step, behavior: 'instant' });
    },
    { passive: false }
  );
  return { endTile, endId, isItem, tiles, menu, clear, handle, control };
})();
