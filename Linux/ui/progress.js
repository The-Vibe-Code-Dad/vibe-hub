// A local view of this player's latest sync. Opening it makes no API requests.
const progressTools = (() => {
  const filters = ['All', 'Unlocked', 'Locked', 'Hardcore'];
  const format = (n) => n.toLocaleString();
  const points = (n) => format(n) + (n === 1 ? ' point' : ' points');
  let view = null;

  function snapshot(g) {
    const ra = P.meta[g.id]?.ra;
    if (!ra) return null;
    const items = [];
    let earned = 0,
      hard = 0,
      locked = 0,
      known = true;
    if (Array.isArray(ra.items))
      for (const row of ra.items) {
        if (
          typeof row?.title !== 'string' ||
          !row.title.trim() ||
          (typeof row.earned !== 'boolean' && row.hard !== true)
        )
          continue;
        const hardcore = row.hard === true,
          unlocked = hardcore || row.earned;
        const value = Number.isSafeInteger(row.points) && row.points >= 0 ? row.points : null;
        if (value === null) known = false;
        else if (unlocked) {
          earned += value;
          if (hardcore) hard += value;
        } else locked += value;
        items.push({ title: row.title.trim(), value, unlocked, hardcore });
      }
    const account = (typeof ra.user === 'string' && ra.user.trim()) || P.raUser || '';
    const title = (typeof ra.title === 'string' && ra.title.trim()) || nm(g);
    const total = earned + locked;
    const complete =
      items.length === ra.items?.length && (ra.total == null || Number(ra.total) === items.length);
    const lists = [
      items,
      items.filter((x) => x.unlocked),
      items.filter((x) => !x.unlocked),
      items.filter((x) => x.hardcore),
    ];
    return {
      id: g.id,
      owner: P.id,
      title,
      account,
      lists,
      earned,
      hard,
      locked,
      total,
      complete,
      empty: ra.total === 0,
      known: known && Number.isSafeInteger(total),
    };
  }

  function panel(g) {
    const s = snapshot(g);
    if (!s) return '';
    if (!s.lists[0].length)
      return (
        '<p class="ra-hint">' +
        (s.empty
          ? 'The last sync found no achievements for this game.'
          : 'Sync again to load achievement names and points.') +
        '</p>'
      );
    const label =
      s.complete && s.known
        ? format(s.earned) + ' / ' + points(s.total)
        : format(s.lists[0].length) + ' achievements available';
    return `<button class="ra-open" ${data('progress-open', g.id)}>
   ${icon('medal', 24)}<span class="grow">View achievements<small>${q([s.account, label].filter(Boolean).join(' · '))}</small></span>${icon('chevron-right', 21)}
  </button>`;
  }

  function summary(s) {
    const line = [s.account, format(s.lists[1].length) + ' of ' + format(s.lists[0].length) + ' unlocked']
      .filter(Boolean)
      .join(' · ');
    return `<div class="ra-overview">
   <div class="row wrap"><div class="grow"><h3>${q(s.title)}</h3><small>${q(line)}</small></div>
   ${s.known ? '<strong>' + format(s.earned) + ' / ' + points(s.total) + '</strong>' : ''}</div>
   ${
     s.known
       ? `<div class="row wrap ra-breakdown">
    <span>${icon('shield-check', 17)} Hardcore <b>${format(s.hard)}</b></span>
    <span>${icon('circle-check', 17)} Other unlocks <b>${format(s.earned - s.hard)}</b></span>
    <span>${icon('lock-keyhole', 17)} Remaining <b>${format(s.locked)}</b></span>
   </div>`
       : ''
   }
   ${!s.complete || !s.known ? '<small class="ra-note">Only available results are shown. Sync again for complete progress.</small>' : ''}
  </div>`;
  }

  function goal(row) {
    const [kind, glyph, state] = row.hardcore
      ? ['hard', 'shield-check', 'Hardcore']
      : row.unlocked
        ? ['earned', 'circle-check', 'Unlocked']
        : ['locked', 'lock-keyhole', 'Locked'];
    return `<li class="ra-item ra-${kind}"><span class="ra-glyph">${icon(glyph, 21)}</span>
   <div class="grow"><b>${q(row.title)}</b><small>${state}${row.value === null ? '' : ' · ' + points(row.value)}</small></div></li>`;
  }

  function listing(s) {
    const rows = s.lists[s.filter],
      pages = Math.max(1, Math.ceil(rows.length / s.size));
    s.page = Math.max(0, Math.min(s.page, pages - 1));
    const start = s.page * s.size;
    const chips = filters
      .map(
        (name, i) =>
          `<button ${data('progress-filter', i)} aria-pressed="${s.filter === i}">${name} <span>${format(s.lists[i].length)}</span></button>`
      )
      .join('');
    const empty = [
      '',
      'No achievements unlocked yet.',
      'All available achievements are unlocked.',
      'No Hardcore unlocks yet.',
    ];
    return `<div class="ra-chips" role="group" aria-label="Filter achievements">${chips}</div>
   <div aria-live="polite" aria-atomic="true">
    ${
      rows.length
        ? `<ul class="ra-list">${rows
            .slice(start, start + s.size)
            .map(goal)
            .join('')}</ul>`
        : `<p class="ra-empty">${empty[s.filter]}</p>`
    }
    <div class="row wrap ra-nav">
     ${ctrl('LB  RB', 'Filter')}${pages > 1 ? ctrl('LT  RT', 'Page') : ''}${ctrl('B', 'Back')}<span class="grow"></span>
     ${
       pages > 1
         ? `<button ${data('progress-page', -1)} aria-label="Previous page" ${s.page === 0 ? 'disabled' : ''}>${icon('chevron-left')}</button>
      <span>Page ${s.page + 1} of ${pages}</span>
      <button ${data('progress-page', 1)} aria-label="Next page" ${s.page + 1 === pages ? 'disabled' : ''}>${icon('chevron-right')}</button>`
         : ''
     }
    </div>
   </div>`;
  }

  function open(id) {
    const game = byID[id],
      s = game && snapshot(game);
    if (!s?.lists[0].length) return;
    view = { ...s, filter: 0, page: 0, size: innerWidth < 700 ? 4 : innerHeight < 790 ? 6 : 8 };
    show(
      'ra-progress',
      'Achievements',
      `<section class="ra-screen">${summary(view)}<div class="ra-results">${listing(view)}</div></section>`,
      () => {
        view = null;
        if (P.id !== s.owner || !byID[id]) return close();
        details(id, 'Achievements');
        dialog.querySelector('[data-a="progress-open"]')?.focus();
      }
    );
    dialog.querySelector('[aria-pressed="true"]')?.focus({ preventScroll: true });
  }

  function handle(a, v) {
    if (a === 'progress-open') {
      open(v);
      return true;
    }
    if (a !== 'progress-filter' && a !== 'progress-page') return false;
    if (modal !== 'ra-progress' || !view || view.owner !== P.id) return true;
    const change = a === 'progress-filter';
    if (change && filters[+v]) {
      view.filter = +v;
      view.page = 0;
    }
    if (!change) view.page += Math.sign(+v) || 0;
    const section = dialog.querySelector('.ra-results');
    section.innerHTML = listing(view);
    const target =
      !change &&
      (section.querySelector('[data-a="progress-page"][data-v="' + Math.sign(+v) + '"]:enabled') ||
        section.querySelector('[data-a="progress-page"]:enabled'));
    (target || section.querySelector('[aria-pressed="true"]')).focus();
    return true;
  }

  function control(k) {
    if (modal !== 'ra-progress' || !view) return false;
    if (k === 'lb' || k === 'rb')
      return handle(
        'progress-filter',
        (view.filter + (k === 'lb' ? -1 : 1) + filters.length) % filters.length
      );
    if (k === 'lt' || k === 'rt') return handle('progress-page', k === 'lt' ? -1 : 1);
    return false;
  }
  return { panel, handle, control };
})();
