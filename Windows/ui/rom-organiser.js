// Only a native folder choice can change the paths in this session.
const romOrganiser = (() => {
  const pageSize = 5;
  let folders,
    plan,
    result,
    selected,
    deep,
    rename,
    keepRegion,
    coverNames,
    page,
    issues,
    busy,
    owner;
  const call = (cmd, data = {}) => api('romOrganiser', { cmd, ...data });
  const action = (name, label, icon = '', value = '', style = '') =>
    btn('rom-' + name, value, icon, label, style);
  const count = (n) => n + (n === 1 ? ' file' : ' files');
  const renamed = (move) => move.source.split('\\').pop() !== move.target.split('\\').pop();
  const sameFolder = (move) =>
    move.source.slice(0, move.source.lastIndexOf('\\')) ===
    move.target.slice(0, move.target.lastIndexOf('\\'));
  function changeLabel() {
    const items = [...selected].map((i) => plan.moves[i]);
    const names = items.filter(renamed).length;
    return (
      (names ? (items.every(sameFolder) ? 'Rename ' : 'Update ') : 'Move ') + count(items.length)
    );
  }
  const checkbox = (on) => `<span class="rom-check" aria-hidden="true">${on ? '✓' : ''}</span>`;
  const relative = (path, root) => path.slice(root.replace(/\\$/, '').length + 1);
  const error = (text) => (text ? `<p class="rom-error" role="alert">${q(text)}</p>` : '');
  function focus(name) {
    const control = dialog.querySelector(`[data-a="rom-${name}"]`);
    if (control) focusItem(control);
  }
  function screen(title, content, previous, target) {
    show('romOrganiser', title, `<div class="stack rom-organiser">${content}</div>`, previous);
    if (target) focus(target);
  }
  function leave() {
    call('cancel');
    folders = plan = result = selected = null;
    settings('Library');
    focus('start');
  }
  function choose(target = 'preview', warning = '') {
    const { source, target: root } = folders;
    const drive = /^[A-Z]:\\$/i.test(source);
    screen(
      'ROM organiser',
      `
      <p>Choose your folders, then review the proposed changes.</p>
      <div class="rom-locations">
        ${option('rom-source', '', 'folder-search', 'Find ROMs in', source || 'Choose a folder')}
        ${option('rom-target', '', 'folders', 'Put system folders in', root || 'Choose a destination')}
        ${source && source !== root ? action('same', 'Use the same folder', 'folder') : ''}
      </div>
      <button class="opt" data-a="rom-deep" aria-pressed="${deep}">${checkbox(deep)}
        <div class="grow">${drive ? 'Include system and download folders' : 'Include subfolders'}
        <small>${
          !deep
            ? 'Check loose files at the top level only.'
            : drive
              ? 'Also check known systems, ROMs, Downloads, 1-downloads and Unsorted on this drive.'
              : 'Games in the right system folder stay in that folder.'
        }</small></div></button>
      <button class="opt" data-a="rom-rename" aria-pressed="${rename}">${checkbox(rename)}
        <div class="grow">Rename ROM files<small>Clean up game names. Keep editions, discs and revisions.</small></div></button>
      ${
        rename
          ? `<button class="opt" data-a="rom-covers" aria-pressed="${coverNames}">${checkbox(coverNames)}
        <div class="grow">Match cover filenames<small>Use known Libretro names with region and language tags. Keep the original name for cover searches.</small></div></button>`
          : ''
      }
      ${
        rename && !coverNames
          ? `<button class="opt" data-a="rom-region" aria-pressed="${keepRegion}">${checkbox(keepRegion)}
        <div class="grow">Keep region in filename<small>Example · The Legend of Zelda - Majora’s Mask${keepRegion ? ' (USA)' : ''}.z64</small></div></button>`
          : ''
      }
      ${error(warning)}
      <div class="row between wrap rom-actions"><small>Existing files won’t be overwritten.</small>
      ${source && root ? action('preview', rename ? 'Preview changes' : 'Preview moves', 'search', '', 'primary') : ''}</div>`,
      leave,
      target
    );
  }

  function pager(total) {
    if (total <= pageSize) return '';
    return `<div class="row between">${page ? action('page', 'Previous', 'chevron-left', -1) : '<span></span>'}
      <small>Page ${page + 1} of ${Math.ceil(total / pageSize)}</small>
      ${(page + 1) * pageSize < total ? action('page', 'Next', 'chevron-right', 1) : '<span></span>'}</div>`;
  }
  function issueList(rows) {
    return rows
      .slice(page * pageSize, (page + 1) * pageSize)
      .map(
        (row) => `
      <div class="rom-issue">${q(row.file)}<small>${q(row.reason)}</small></div>`
      )
      .join('');
  }
  function review(target) {
    const ready = plan.moves.length,
      left = plan.skipped.length;
    const list = issues ? plan.skipped : plan.moves;
    const start = page * pageSize;
    const rows = issues
      ? issueList(list)
      : list
          .slice(start, start + pageSize)
          .map((move, n) => {
            const i = start + n,
              checked = selected.has(i);
            return `<button class="opt" ${data('rom-toggle', i)} aria-pressed="${checked}">${checkbox(checked)}
        <div class="grow">${q(relative(move.source, folders.source))}
        <small>${renamed(move) ? (sameFolder(move) ? 'Rename to' : 'Move and rename to') : 'Move to'} <span class="rom-path">${q(relative(move.target, folders.target))}</span></small></div></button>`;
          })
          .join('');
    screen(
      'Review ROMs',
      `
      <p>${folders.source === folders.target ? 'Sorting within ' + q(folders.source) : q(folders.source) + ' → ' + q(folders.target)} &nbsp;·&nbsp; ${plan.sorted} already sorted${rename ? ' · ' + plan.moves.filter(renamed).length + ' proposed renames' : ''}</p>
      <div class="row wrap">
        ${ready ? action('ready', 'Ready (' + ready + ')', '', '', !issues ? 'active' : '') : ''}
        ${left ? action('skipped', 'Left in place (' + left + ')', '', '', issues ? 'active' : '') : ''}
        <div class="grow"></div>
        ${!issues && ready ? action('all', selected.size === ready ? 'Clear all' : 'Select all') : ''}
      </div>
      ${!ready ? '<p>No changes to apply. Check the source folder and file types.</p>' : ''}
      <div class="rom-list">${rows}</div>${pager(list.length)}
      <div class="row between wrap rom-actions">
        ${action('edit', 'Change options', 'folder')}
        ${!issues && selected.size ? action('confirm', changeLabel() + '…', 'arrow-right', '', 'primary') : ''}
      </div>`,
      () => choose(),
      target
    );
  }
  function confirmMoves() {
    const names = [...selected].filter((i) => renamed(plan.moves[i])).length;
    screen(
      changeLabel() + '?',
      `
      <p>Apply the selected changes under <b>${q(folders.target)}</b> for every player?</p>
      ${names ? `<p>${count(names)} will get new names. Emulators that match saves by filename and external playlists may need updates. Saves stay in place.</p>` : ''}
      <p>VibeHub will create missing folders and refresh the shared library. Other apps may need to rescan.</p>
      <div class="row wrap rom-actions">${action('return', 'Cancel')}${action('apply', changeLabel(), 'folders', '', 'primary')}</div>`,
      () => review('confirm'),
      'return'
    );
  }
  function finished(target) {
    screen(
      'ROM organiser',
      `
      <h3 role="status">${rename ? 'Updated' : 'Moved'} ${count(result.moved)}${result.failed.length ? ' · ' + result.failed.length + ' failed' : ''}</h3>
      <p>${q(folders.target)}${result.library ? ' · Library refreshed' : ''}</p>
      ${result.failed.length ? '<p>Check the reasons below. Open the folders in File Explorer and close any games using those files. Preview again before retrying.</p>' : ''}
      ${error(result.warning)}${issueList(result.failed)}${pager(result.failed.length)}
      <div class="row wrap rom-actions">${action('done', 'Done', 'check', '', 'primary')}${action('edit', 'Organise more', 'folders')}</div>`,
      leave,
      target
    );
  }

  async function run(cmd, value) {
    if (busy) return;
    switch (cmd) {
      case 'done':
        return leave();
      case 'edit':
        return choose();
      case 'deep':
        deep = !deep;
        return choose('deep');
      case 'rename':
        rename = !rename;
        return choose('rename');
      case 'covers':
        coverNames = !coverNames;
        return choose('covers');
      case 'region':
        keepRegion = !keepRegion;
        return choose('region');
      case 'ready':
      case 'skipped':
        issues = cmd === 'skipped';
        page = 0;
        return review(cmd);
      case 'page':
        page += Number(value);
        return result ? finished('page') : review('page');
      case 'toggle': {
        const i = Number(value);
        if (selected.has(i)) selected.delete(i);
        else selected.add(i);
        review();
        return focusItem(dialog.querySelector(`[data-a=rom-toggle][data-v="${i}"]`));
      }
      case 'all':
        selected = selected.size === plan.moves.length ? new Set() : new Set(plan.moves.keys());
        return review('all');
      case 'confirm':
        return confirmMoves();
      case 'return':
        return review('confirm');
    }
    busy = true;
    if (cmd === 'start') {
      owner = P.id;
      deep = true;
      rename = false;
      keepRegion = true;
      coverNames = true;
      folders = null;
    }
    try {
      if (cmd === 'preview' || cmd === 'apply') {
        const moving = cmd === 'apply';
        let cancelled = false;
        const cancel = () => {
          if (moving) return toast('Wait for your files to finish moving.');
          if (!cancelled) {
            cancelled = true;
            call('cancel');
          }
        };
        screen(
          'ROM organiser',
          `<p role="status">${moving ? 'Moving files and refreshing your library…' : 'Checking folders and file types…'}</p>
          ${moving ? '' : btn('back', '', '', 'Cancel')}`,
          cancel
        );
        dialog.querySelector('button[data-a=back]').focus();
        const data = await call(
          cmd,
          moving
            ? { token: plan.token, indexes: [...selected] }
            : { deep, rename, keepRegion, coverNames: rename && coverNames }
        );
        if (owner !== P?.id || modal !== 'romOrganiser') return;
        if (cancelled || !data) return leave();
        page = 0;
        if (!moving) {
          result = null;
          plan = data;
          selected = new Set(plan.moves.keys());
          issues = !plan.moves.length && !!plan.skipped.length;
          return review();
        }
        result = data;
        if (result.library) {
          setLib(result.library);
          refreshResume();
          render();
        }
        return finished();
      }
      const next = await call(cmd);
      if (owner !== P?.id || !['settings', 'romOrganiser'].includes(modal)) return;
      if (next) folders = next;
      if (folders) choose(cmd === 'start' ? 'preview' : cmd === 'same' ? 'target' : cmd);
    } catch (e) {
      if (owner !== P?.id) return;
      if (!['settings', 'romOrganiser'].includes(modal)) return;
      storageIssue(
        cmd === 'apply' ? 'Couldn’t finish organising ROMs' : 'Couldn’t check the ROM folders',
        e,
        'Check that both folders are available and close any games using those files. Preview the remaining changes before retrying.',
        () => (folders ? choose('preview') : leave())
      );
    } finally {
      busy = false;
    }
  }
  return { run };
})();
