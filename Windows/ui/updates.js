const updates = (() => {
  let backTo,
    checking = false,
    installing = false,
    offer;
  function panel(ic, heading, message, actions = '', busy = false) {
    show(
      'updates',
      'Software update',
      `<div class="stack extras software-update">
   <div class="inset" role="status" aria-live="polite">
    <div class="row"><span class="update-icon">${icon(ic, 28)}</span><div class="grow">
     <small>VibeHub &amp; Vibe Pad · Installed ${q(version)}</small>
     <h2>${q(heading)}</h2></div></div>
    <p>${q(message)}</p>
    ${busy ? '<progress aria-label="Update progress" max="100"></progress>' : ''}
   </div>
   <div class="row wrap">${actions}${busy ? '' : btn('link', 'releases', 'square-arrow-out-up-right', 'GitHub releases')}</div>
  </div>`,
      () => (installing ? toast('Please wait for the update to finish.') : backTo())
    );
    if (installing) dialog.querySelector('[data-a="back"]').disabled = true;
  }
  const retry = () => btn('checkUpdate', '', 'refresh-cw', 'Check again');
  function error(e) {
    panel('circle-alert', 'Update unavailable', e.message || 'Try again later.', retry());
  }
  function request() {
    if (modal === 'updates') return;
    if (!window.profileScope || !P || (modal && !['quick', 'settings', 'notes'].includes(modal)))
      return toast('Finish this step, then choose Menu → Update.');
    return check();
  }
  async function check() {
    if (checking || installing) return;
    if (modal !== 'updates') {
      const from = modal;
      backTo = () => {
        if (!from) return close();
        if (from === 'quick') quick();
        else if (from === 'notes') extraTools.run('notes', '');
        else settings('System');
        dialog.querySelector('[data-a="checkUpdate"]')?.focus();
      };
    }
    checking = true;
    panel(
      'refresh-cw',
      'Checking GitHub…',
      'Looking for the latest stable release.',
      btn('back', '', '', 'Back'),
      true
    );
    const current = dialog.firstElementChild;
    try {
      offer = await api('checkUpdate');
      if (!current.isConnected) return;
      if (!offer.latest)
        return panel(
          'package',
          'No release published yet',
          'There’s no stable download on GitHub yet. Your installed version is unchanged.',
          retry()
        );
      if (!offer.available)
        return panel(
          'circle-check-big',
          'You’re up to date',
          version === offer.latest
            ? 'You have the latest stable version.'
            : 'Your version is newer than ' + offer.latest + ', the latest release on GitHub.',
          retry()
        );
      const size = (offer.size / 1048576).toFixed(1) + ' MB';
      const description = offer.debian
        ? 'Finish installation in your system package manager. Close Hub and Pad before installing.'
        : 'Hub and Pad will restart after verification. Your games, saves and settings stay in place.';
      panel(
        'download',
        'Version ' + offer.latest + ' is ready',
        offer.platform + ' · ' + size + ' · GitHub release. ' + description,
        btn(
          'installUpdate',
          '',
          'download',
          offer.debian ? 'Download update' : 'Install & restart',
          'primary'
        ) + btn('back', '', '', 'Later')
      );
      dialog.querySelector('.software-update [data-a="back"]').focus();
    } catch (e) {
      if (current.isConnected) error(e);
    } finally {
      checking = false;
    }
  }
  async function install() {
    if (checking || installing || !offer?.available || modal !== 'updates') return;
    installing = true;
    panel(
      'download',
      'Downloading ' + offer.latest + '…',
      'VibeHub will verify the download before installing.',
      '',
      true
    );
    try {
      await save();
      const result = await api('installUpdate', { version: offer.latest });
      if (result?.deb) {
        installing = false;
        panel(
          'package',
          'Package verified',
          result.deb + ' is ready. Open the installer, then quit Hub and Pad to finish the update.',
          btn('openPackage', '', 'package', 'Open installer & quit', 'primary') +
            btn('link', 'updateFolder', 'folder', 'Show folder')
        );
      }
    } catch (e) {
      installing = false;
      error(e);
    }
  }
  function progress(value) {
    if (!installing || modal !== 'updates') return;
    const bar = dialog.querySelector('progress');
    if (!bar) return;
    bar.value = value;
    dialog.querySelector('.update-icon + div h2').textContent =
      value === 100 ? 'Verifying package…' : 'Downloading ' + offer.latest + ' · ' + value + '%';
  }
  return { request, check, install, progress };
})();
