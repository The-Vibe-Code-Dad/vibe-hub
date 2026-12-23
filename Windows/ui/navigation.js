// Hub navigation is shared by the player picker, setup, library and media views.
// Keep the original control across nested dialogs and background refreshes.
const cancelFirst = new Set([
  'restartSwitch',
  'confirmLeave',
  'checkLauncher',
  'clearLaunch',
  'manualSave',
  'archiveSaves',
  'profileReturn',
  'confirmRestore',
  'confirm',
  'unlink',
  'unlinkSetup',
  'mediaRemove',
  'disconnect',
]);

function focusableControls(root) {
  const controls = root.querySelectorAll('button, input, select, textarea, [tabindex]');
  return Array.from(controls).filter(
    (el) =>
      el.tabIndex >= 0 &&
      !el.matches(':disabled') &&
      !el.closest('[hidden], [inert]') &&
      el.getClientRects().length &&
      getComputedStyle(el).visibility === 'visible'
  );
}

function cycleDialogFocus(reverse) {
  const items = focusableControls(dialog);
  if (!items.length) return dialog.focus();
  let index = items.indexOf(document.activeElement);
  if (index < 0) index = reverse ? 0 : -1;
  items[(index + (reverse ? -1 : 1) + items.length) % items.length].focus();
}

function beginDialog(which, title, back) {
  if (modal === 'launchMenu' && which !== modal) quickLaunch.clear();
  if (!modal) {
    prev = document.activeElement;
    for (const region of $$('body > header, body > main, body > footer')) region.inert = true;
  }
  modal = which;
  stepBack = back;
  overlay.dataset.view = which;
  overlay.hidden = false;
  dialog.setAttribute('aria-label', title);
}

function show(which, title, html, back = null) {
  beginDialog(which, title, back);
  const heading =
    which === 'launchMenu'
      ? `<h2 id="dialog-title" hidden>${q(title)}</h2>`
      : `<div class="row between"><h2 id="dialog-title" class="grow">${q(title)}</h2>${which === 'quick' ? btn('checkUpdate', '', 'download', 'Update') : ''}${btn('back', '', 'x', '', '', 'Back')}</div>`;
  dialog.innerHTML = heading + html;
  dialog.scrollTop = 0;

  const items = focusableControls(dialog);
  const cancel = cancelFirst.has(which) && items.find((b) => b.matches('.stack [data-a=back]'));
  const preferred = items.find((b) =>
    b.matches('.window-actions button, .filters button.active, .updates [data-a=back].primary')
  );
  const play =
    which === 'details' && gameTab === 'Overview' && items.find((b) => b.matches('.detail .primary'));
  const first =
    cancel || play || preferred || items.find((b) => b.dataset.a !== 'back') || items[0] || dialog;
  first.focus({ preventScroll: true });
  if (cancel) first.scrollIntoView({ block: 'nearest', behavior: 'instant' });
}

function close() {
  if (!modal) return;
  if (modal === 'launchMenu') quickLaunch.clear();
  overlay.hidden = true;
  dialog.replaceChildren();
  modal = '';
  stepBack = null;
  for (const region of $$('body > header, body > main, body > footer')) region.inert = false;
  const origin = prev;
  prev = null;
  if (origin?.isConnected && origin !== document.body && !origin.disabled) {
    focusItem(origin);
  } else if (lastPad) {
    const fallback =
      $main.querySelector('.player-card, .resume-card, .tile, .platform, .system') ||
      $main.querySelector('button:enabled');
    if (fallback) focusItem(fallback);
  }
  api('dismiss');
  if (startupRedraw) queueMicrotask(redrawStartup);
}

// Reuse the same action in the same region when a redraw replaces the DOM node.
// Matching values in code avoids interpolating user-provided names into selectors.
function rememberControl(el) {
  const region = el?.closest('header,main,footer');
  if (!region || !el.dataset.a) return null;
  const { a, v } = el.dataset;
  const track = el.closest('[data-track]')?.dataset.track;
  const matching = () =>
    Array.from(region.querySelectorAll('[data-a]')).filter((b) => b.dataset.a === a && b.dataset.v === v &&
      b.closest('[data-track]')?.dataset.track === track);
  const index = matching().indexOf(el);
  return () => matching()[index];
}

// Back is navigation only. At a root it must never send a window or player command.
function back() {
  if (picker.locked()) return;
  if (modal === 'saving' && !dialog.querySelector('[data-a="cancelNext"]'))
    return toast('Wait for the save check to finish.');
  if (modal) {
    if (!stepBack) return close();
    api('dismiss');
  if (startupRedraw) queueMicrotask(redrawStartup);
    return stepBack();
  }
  if (!P) return picker.cancel();
  if (launchPage.active()) return launchPage.exit();
  if (bulk) {
    bulk = false;
    selected.clear();
    return render();
  }
  if (tab === 'Home') return;
  if (romFolderView && tab === 'Library') return backToRomFolders();
  if (fromHome && tab === 'Library') {
    lastPlatform = filter;
    return go('Home');
  }
  if (folder) return go('Collections');
  if (query || filter !== 'All') return go('Library');
  return go('Home');
}
// Every Home shelf stays on one line, even when the order changes.
const homeFocus = new Map();
function homeRows() {
  return $$('.landing .resume-grid,.landing .track').map((group) => ({
    key: group.closest('section').dataset.homeRow,
    items: [...group.children],
  }));
}
const homeRow = (el) => el.closest('.landing') && homeRows().find((row) => row.items.includes(el));
function centerX(el) {
  const r = el.getBoundingClientRect();
  return r.left + r.width / 2;
}
function rowTarget(row, x) {
  if (!row) return;
  const saved = homeFocus.get(row.key),
    match = row.items.find((b) => b.dataset.v === saved?.id);
  if (match) return match;
  const bounds = row.items[0].parentElement.getBoundingClientRect();
  const visible = row.items.filter((b) => {
    const r = b.getBoundingClientRect();
    return r.left >= bounds.left - 1 && r.right <= bounds.right + 1;
  });
  const distance = (b) => Math.abs(centerX(b) - (x ?? 0));
  return (visible.length ? visible : row.items).reduce((a, b) => (distance(b) < distance(a) ? b : a));
}
function focusItem(item) {
  item.focus({ preventScroll: true });
  item.scrollIntoView({ block: 'nearest', inline: 'nearest', behavior: 'instant' });
  if (item.closest('.landing section:first-child')) $main.scrollTo({ top: 0, behavior: 'instant' });
}
function move(dir) {
  let el = document.activeElement,
    root = modal ? dialog : document;
  if (modal === 'settings' && settingsTab === 'Library') {
    // The buttons in the first two rows are right-aligned. Nearest-distance
    // navigation from the tabs would skip straight to Add games.
    const rows = ['settings', 'setup-start', 'rom-start', 'fw-start', 'scan'];
    const from = el.dataset.a === 'exportFolders' ? 1 : rows.indexOf(el.dataset.a);
    if (from >= 0 && (dir === 'up' || dir === 'down')) {
      const next = rows[from + (dir === 'up' ? -1 : 1)];
      if (next)
        return focusItem(
          dialog.querySelector(next === 'settings' ? '.filters .active' : '[data-a="' + next + '"]')
        );
    }
  }
  if (!modal && el.closest('.landing')) {
    const rows = homeRows(),
      index = rows.findIndex((r) => r.items.includes(el));
    if (el.closest('.section')) {
      const group = el.closest('section');
      const actions = [...group.querySelectorAll('.section button')];
      const row = rows.find((r) => r.key === group.dataset.homeRow);
      if (dir === 'left' && el === actions[0] && row) return focusItem(row.items.at(-1));
      if (dir === 'down' && row) return focusItem(rowTarget(row, centerX(el)));
    }
    if (index >= 0) {
      if (dir === 'left' || dir === 'right') {
        const items = rows[index].items,
          neighbor = items[items.indexOf(el) + (dir === 'right' ? 1 : -1)];
        if (neighbor) return focusItem(neighbor);
        // The section's commands remain reachable just past its final item.
        if (dir === 'right' && !el.nextElementSibling) {
          const action = el.closest('section').querySelector('.section button');
          if (action) return focusItem(action);
        }
        return;
      }
      const target = rowTarget(rows[index + (dir === 'down' ? 1 : -1)], centerX(el));
      if (target) return focusItem(target);
    }
  }
  const buttons = focusableControls(root);
  if (!buttons.includes(el)) {
    const preferred = buttons.find((b) => b.matches('.player-card,.resume-card,.tile,.platform'));
    (preferred || buttons[0])?.focus();
    return;
  }
  let r = el.getBoundingClientRect(),
    best,
    score = 1e10,
    horiz = dir == 'left' || dir == 'right',
    sign = dir == 'left' || dir == 'up' ? -1 : 1;
  for (let b of buttons) {
    if (b == el) continue;
    let a = b.getBoundingClientRect(),
      x = a.left + a.width / 2 - r.left - r.width / 2,
      y = a.top + a.height / 2 - r.top - r.height / 2;
    let along = (horiz ? x : y) * sign,
      cross = Math.abs(horiz ? y : x);
    if (along < 3) continue;
    let overlap = horiz
      ? a.bottom > r.top + 3 && a.top < r.bottom - 3
      : a.right > r.left + 3 && a.left < r.right - 3;
    let dist = along + cross * (overlap ? 0.36 : 2.65);
    if (b.closest('header,footer') && el.closest('main') && horiz) continue;
    if (
      !horiz &&
      el.closest('main') &&
      b.closest('footer') &&
      $main.scrollHeight - $main.scrollTop > $main.clientHeight + 15
    )
      dist += 2000;
    if (!horiz && el.closest('main') && b.closest('header') && $main.scrollTop > 30) dist += 2000;
    if (dist < score) {
      best = b;
      score = dist;
    }
  }
  if (best) {
    focusItem(best);
    if (best.classList.contains('tile')) focusId = best.dataset.v;
  }
}
