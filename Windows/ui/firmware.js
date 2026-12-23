// The native bridge owns every path. The view sends a console name or a reviewed copy ID.
const firmwarePanel = (() => {
  let session;
  const title = 'Firmware, BIOS & keys';
  const found = (f) => f.status === 'Verified' || f.status === 'Detected';
  const live = (s) => session === s && s.owner === P?.id && modal === 'firmware';
  function backTo(s) {
    clearTimeout(s.timer);
    session = null;
    settings(s.tab);
    const target = dialog.querySelector('[data-a="fw-start"]');
    if (target) focusItem(target);
  }
  function consoleRow(row, targets) {
    const actions = (targets || [])
      .filter((t) => t.folder === row.folder)
      .map(
        (t) =>
          `<div class="fw-file"><span>${q(t.app)} · ${q(t.name)}</span>
        ${t.status === 'Copy' ? btn('fw-review', t.id, 'copy', 'Copy to ' + t.app, '', 'Copy ' + t.name + ' to ' + t.app) : q(t.status)}</div>`
      )
      .join('');
    const files = row.files
      .map(
        (f) => `<div class="fw-file">
      <span>${q(f.name)}${f.label ? ' · ' + q(f.label) : ''}</span>
      <span class="${found(f) ? 'fw-found' : ''}">${q(f.status)}${f.source ? ' · ' + q(f.source) : ''}</span>
      </div>`
      )
      .join('');
    return `<section class="fw-system">
      <div class="row between"><b>${q(row.folder)}</b>${btn('fw-open', row.folder, 'folders', 'Open folder', '', 'Open ' + row.folder + ' folder')}</div>
      <p>${q(row.note)}</p><div class="fw-files">${files}${actions}</div></section>`;
  }
  function render(s) {
    if (!live(s)) return;
    const data = s.data,
      files = data.rows.flatMap((r) => r.files);
    const count = (fn) => files.filter(fn).length;
    const rows = data.rows.filter(
      (r) =>
        s.mode === 'all' ||
        r.files.some((f) =>
          s.mode === 'found' ? found(f) : ['Missing', 'Check file'].includes(f.status)
        )
    );
    const modes = [
      ['all', 'All systems'],
      ['found', 'Found'],
      ['missing', 'Needs attention'],
    ];
    const active = document.activeElement,
      scroll = dialog.scrollTop;
    const keep = active?.dataset.a,
      value = active?.dataset.v;
    const summary =
      `${count(found)} found · ${count((f) => f.status === 'Missing')} missing · ${count((f) => f.status === 'Optional')} optional` +
      (count((f) => f.status === 'Check file')
        ? ' · ' + count((f) => f.status === 'Check file') + ' to check'
        : '');
    const body = `<div class="stack fw-panel">
      <div class="fw-summary"><span class="fw-path">${q(data.path)}</span>
      <div class="row wrap">${btn('fw-scan', '', 'refresh-cw', 'Refresh')}${data.complete ? btn('fw-open', '', 'folders', 'Open folder', 'primary') : btn('fw-setup', '', 'folder-plus', 'Create folders', 'primary')}</div></div>
      <p>Place files in the matching system folder. This list refreshes every 10 seconds. Supported RetroArch cores use verified files when their own BIOS is missing. For other emulators, use the copy options below or select the file in the emulator.</p>
      <div class="row wrap">${modes.map(([mode, label]) => btn('fw-filter', mode, '', label, s.mode === mode ? 'active' : '')).join('')}</div>
      <b role="status">${summary}</b><div class="fw-error" role="alert"></div>
      <div>${rows.map((row) => consoleRow(row, data.targets)).join('') || '<p>No systems match this filter.</p>'}</div></div>`;
    show('firmware', title, body, () => backTo(s));
    const target = [...dialog.querySelectorAll('.fw-panel button')].find(
      (b) => b.dataset.a === keep && b.dataset.v === value
    );
    if (target) {
      target.focus({ preventScroll: true });
      dialog.scrollTop = scroll;
    } else focusItem(dialog.querySelector('[data-a="fw-scan"]'));
  }
  async function refresh(s, cmd = 'scan', silent = false) {
    if (!live(s) || s.busy) return;
    clearTimeout(s.timer);
    s.busy = true;
    try {
      const data = await api('firmware', { cmd });
      if (!live(s)) return;
      if (!silent || JSON.stringify(data) !== JSON.stringify(s.data)) {
        s.data = data;
        render(s);
      } else dialog.querySelector('.fw-error').textContent = '';
      if (!silent && cmd === 'setup') toast('Firmware folders ready');
    } catch (e) {
      if (live(s)) {
        s.data = null;
        if (silent && dialog.querySelector('.fw-error:not(:empty)')) return;
        const advice =
          cmd === 'setup'
            ? 'Check free space and write permissions on the ROM drive. Existing folders will be kept when you try again.'
            : 'Check that the ROM drive is connected and the folder opens in File Explorer. VibeHub will check again automatically.';
        show(
          'firmware',
          cmd === 'setup' ? 'Couldn’t create the firmware folders' : 'Couldn’t check firmware',
          `<div class="stack fw-panel"><p class="fw-error" role="alert">${q(e.message)}</p><p>${advice}</p>${btn('fw-scan', '', 'refresh-cw', 'Try again')}</div>`,
          () => backTo(s)
        );
      }
    } finally {
      s.busy = false;
      if (live(s)) s.timer = setTimeout(() => refresh(s, 'scan', true), 10000);
    }
  }
  async function run(cmd, value) {
    if (cmd === 'start') {
      clearTimeout(session?.timer);
      const s = (session = { owner: P.id, tab: value, mode: 'all' });
      show('firmware', title, '<p role="status">Checking system files…</p>', () => backTo(s));
      return refresh(s);
    }
    const s = session;
    if (!s || !live(s)) return;
    if (cmd === 'review' && !s.busy) {
      const t = s.data?.targets?.find((x) => x.id === value && x.status === 'Copy');
      if (!t) return;
      clearTimeout(s.timer);
      const scroll = dialog.scrollTop;
      const restore = () => {
        if (!live(s) || s.busy) return;
        s.review = null;
        render(s);
        const target = [...dialog.querySelectorAll('[data-a=fw-review]')].find(
          (b) => b.dataset.v === value
        );
        target?.focus({ preventScroll: true });
        dialog.scrollTop = scroll;
        s.timer = setTimeout(() => refresh(s, 'scan', true), 10000);
      };
      s.review = t;
      show(
        'firmware',
        'Copy to ' + t.app + '?',
        `<div class="stack fw-panel"><b>${q(t.folder)} · ${q(t.name)}</b>
        <p class="fw-path">${q(t.directory)}</p><p>Close the emulator first. This adds a copy to its shared folder. Existing files and settings stay in place. You may still need to select the file in the emulator.</p>
        <div class="row wrap">${btn('back', '', '', 'Cancel')}${btn('fw-copy', value, 'copy', 'Copy file', 'primary')}</div></div>`,
        restore
      );
      focusItem(dialog.querySelector('.stack [data-a=back]'));
      return;
    }
    if (cmd === 'copy' && s.review?.id === value && !s.busy) {
      s.busy = true;
      try {
        await api('firmware', { cmd, choice: value });
        if (live(s)) toast('Copied to ' + s.review.app);
      } catch (e) {
        if (live(s)) toast(e.message);
      } finally {
        s.busy = false;
        s.review = null;
        if (live(s)) {
          render(s);
          await refresh(s);
        }
      }
      return;
    }
    if (cmd === 'filter' && s.data) {
      s.mode = value;
      render(s);
      return;
    }
    if (cmd === 'open') {
      try {
        await api('firmware', { cmd, folder: value });
      } catch (e) {
        if (live(s)) {
          clearTimeout(s.timer);
          storageIssue(
            'Couldn’t open the firmware folder',
            e,
            'Reconnect the ROM drive or use Create folders to restore any missing folders.',
            () => run('start', s.tab)
          );
        }
      }
      return;
    }
    if (cmd === 'scan' || cmd === 'setup') return refresh(s, cmd);
  }
  return { run };
})();
