// Settings → About. The host owns every external URL and local notice path.
const credits = (() => {
  const groups = { bundled: 'Bundled components', optional: 'Optional integrations' };
  let projects, group;

  function about() {
    return `<div class="credit-about stack">
      <div class="row between wrap">${brand('Hub')}<span class="tag">Version ${q(version)}</span></div>
      <p>VibeHub brings your games and media together. Vibe Pad lets you control your Windows desktop with a controller.</p>
      ${option('credit-open', '', 'book-heart', 'Licenses & Donations', 'Meet the projects behind both apps, read notices and support their work.')}
      <p role="status"></p>
    </div>`;
  }

  function returnToAbout() {
    settings('About');
    focusItem(dialog.querySelector('[data-a="credit-open"]'));
  }

  function list(which, restore) {
    group = which;
    const creator = projects.vibe;
    const tabs = Object.entries(groups).map(([id, title]) =>
      `<button ${data('credit-group', id)} class="${group === id ? 'active' : ''}"
        aria-pressed="${group === id}">${q(title)}</button>`).join('');
    const rows = Object.entries(projects).filter(([, item]) => item.group === group)
      .map(([id, item]) => `<button class="credit-project" ${data('credit-project', id)}>
        ${icon(item.icon, 22)}<span class="grow">${q(item.name)}</span>
        <small>${q(item.license)}</small>${icon('chevron-right', 18)}
      </button>`).join('');
    show('credits', 'Licenses & Donations', `
      <div class="credit-support row wrap">
        ${icon('heart-handshake', 32)}
        <div class="grow"><b>${q(creator.name)}</b><p>${q(new URL(creator.site).hostname)} · VibeHub &amp; Vibe Pad</p></div>
        ${btn('credit-site', 'vibe', 'external-link', 'Website', '', 'Website · ' + creator.name)}
        ${btn('credit-donate', 'vibe', 'heart', 'Donate', '', 'Donate · ' + creator.name)}
      </div>
      <div class="row filters wrap" role="group" aria-label="Project groups">${tabs}</div>
      <p class="credit-caption">${group === 'bundled' ? 'Included in the standard Windows build.' :
        'Separate apps, plugins and services. Availability depends on your setup.'}</p>
      <div class="credit-list">${rows}</div>`, returnToAbout);
    if (restore) focusItem(dialog.querySelector(`.credit-project[data-v="${restore}"]`));
  }

  function detail(id) {
    const item = projects[id];
    const link = (key, title) => item[key] ? option('credit-' + key, id,
      key === 'donate' ? 'heart' : 'external-link', title, new URL(item[key]).hostname) : '';
    show('creditDetail', item.name, `<div class="stack credit-detail">
      <div class="row">${icon(item.icon, 28)}<b>By ${q(item.by)}</b></div>
      <p>${q(item.use)}</p>
      <div class="credit-license"><div class="eyebrow">License</div>${q(item.license)}</div>
      ${item.notices ? option('credit-notices', id, 'book-open', 'Read notices', 'Available offline') : ''}
      <p>Links open in your browser.</p>
      ${link('site', 'Official website')}${link('terms', 'License and terms')}${link('donate', 'Donate')}
    </div>`, () => list(group, id));
  }

  async function run(action, id) {
    if (action === 'open') {
      const origin = dialog.querySelector('[data-a="credit-open"]');
      try {
        const result = await api('credits');
        if (!origin?.isConnected) return;
        projects = result;
        list('bundled');
      } catch {
        if (origin?.isConnected) dialog.querySelector('.credit-about [role=status]').textContent =
          'Couldn’t load project credits. Please try again.';
      }
      return;
    }
    if (action === 'group') return list(id);
    if (action === 'project') return detail(id);
    if (action === 'notices') {
      show('creditNotice', projects[id].name + ' · Notices', `
        <p>Use ↑ and ↓ to scroll.</p>
        <pre class="credit-text" tabindex="0" role="region" aria-label="Project notices">Loading…</pre>`,
        () => detail(id));
      const reader = dialog.querySelector('.credit-text');
      reader.focus({ preventScroll: true });
      try {
        reader.textContent = await api('creditNotices', { project: id });
      } catch {
        reader.textContent = 'Notices unavailable. Go back and try again or check your installation.';
      }
      return;
    }
    if (projects[id]?.[action]) {
      try {
        await api('creditLink', { project: id, action });
      } catch {
        toast('Couldn’t open the link. Check your default browser and try again.');
      }
    }
  }

  function navigate(key, el) {
    if (modal === 'creditNotice' && key === 'a' && el.matches('.credit-text')) return true;
    if (!['up', 'down', 'left', 'right'].includes(key)) return false;
    const up = key === 'up', down = key === 'down';
    const focus = target => {
      if (target) focusItem(target);
      return true;
    };
    if (modal === 'settings') {
      // Keep About reachable when the seventh tab wraps to a new line.
      if (el.dataset.a === 'settings' && !up && !down) {
        const next = key === 'right' ? el.nextElementSibling : el.previousElementSibling;
        if (next) return focus(next);
      }
      if (settingsTab === 'About') {
        if (down && el.dataset.a === 'settings') return focus(dialog.querySelector('[data-a=credit-open]'));
        if (up && el.dataset.a === 'credit-open') return focus(dialog.querySelector('.filters .active'));
      }
    }
    if (modal === 'creditNotice') {
      const reader = dialog.querySelector('.credit-text');
      if (el !== reader) return down ? focus(reader) : false;
      if (up && !reader.scrollTop) return focus(dialog.querySelector('[data-a=back]'));
      if (up || down) reader.scrollBy({ top: (up ? -1 : 1) * reader.clientHeight * .7, behavior: 'instant' });
      return true;
    }
    if (modal !== 'credits') return false;
    const tabs = dialog.querySelector('.filters');
    if (el.dataset.a === 'credit-group') {
      if (down) return focus(dialog.querySelector('.credit-project'));
      if (up) return focus(dialog.querySelector(el === tabs.firstElementChild ? '[data-a=credit-site]' : '[data-a=credit-donate]'));
      return focus(key === 'right' ? el.nextElementSibling : el.previousElementSibling);
    }
    if (el.closest('.credit-support')) {
      if (down) return focus(tabs.querySelector('.active'));
      if (up) return focus(dialog.querySelector('[data-a=back]'));
      return focus(dialog.querySelector(key === 'right' ? '[data-a=credit-donate]' : '[data-a=credit-site]'));
    }
    if (el.dataset.a === 'credit-project') {
      if (up) return focus(el.previousElementSibling || tabs.querySelector('.active'));
      if (down) return focus(el.nextElementSibling);
      return true;
    }
    return false;
  }

  return { about, run, navigate };
})();
