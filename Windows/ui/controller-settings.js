// Controller shortcuts shown in the Windows System tab.
const buttonPrefs = (() => {
  const names = { guideLogo: 'Xbox button opens Vibe Guide', gameBar: 'Xbox button opens Game Bar' };
  let busy = false,
    serial = 0;
  function rows(setting) {
    if (!window.xboxButtons) return '';
    const row = (key, help) =>
      setting(
        names[key],
        help,
        `<span class="tag" id="state-${key}"></span><button class="switch" role="switch" aria-label="${names[key]}" ${data('xboxButton', key)}></button>`
      );
    return (
      row(
        'guideLogo',
        'Also applies to PS and Home. Ctrl + Alt + G and the fallback shortcut work independently.'
      ) +
      row(
        'gameBar',
        'Turn off to keep the Microsoft menu closed. Applies to this Windows account. Win + G still works.'
      )
    );
  }
  function paint() {
    const prefs = window.xboxButtons;
    if (!prefs || modal !== 'settings' || settingsTab !== 'System') return;
    for (const key of Object.keys(names)) {
      const btn = dialog.querySelector(`[data-a="xboxButton"][data-v="${key}"]`);
      if (!btn) continue;
      const bar = key === 'gameBar',
        unknown = bar && prefs.gameBar === 'unknown';
      const enabled = bar ? ['on', 'default'].includes(prefs.gameBar) : prefs.guideLogo;
      btn.disabled = unknown;
      btn.setAttribute('aria-checked', String(enabled));
      btn.classList.toggle('on', enabled);
      $('#state-' + key).textContent = unknown
        ? 'Unavailable'
        : bar && prefs.gameBar === 'default'
          ? 'Default · On'
          : enabled
            ? 'On'
            : 'Off';
    }
  }
  async function sync(key) {
    if (!window.xboxButtons || busy || modal !== 'settings' || settingsTab !== 'System') return;
    const current = ++serial,
      bar = key === 'gameBar';
    if (key) busy = true;
    try {
      const enabled = bar ? window.xboxButtons.gameBar === 'off' : !window.xboxButtons.guideLogo;
      const result = key ? await api('xboxButton', { target: key, enabled }) : await api('buttons');
      if (current !== serial || !result) return;
      window.xboxButtons = result;
      paint();
      if (key) toast(names[key] + ' · ' + (enabled ? 'On' : 'Off'));
    } catch (e) {
      if (current === serial) toast(e.message);
    } finally {
      if (key) busy = false;
    }
  }
  window.addEventListener('focus', () => sync());
  return { rows, paint, sync };
})();
