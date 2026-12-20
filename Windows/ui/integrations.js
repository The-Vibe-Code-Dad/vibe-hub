const integrations = (() => {
  const labels = {
    grid: 'SteamGridDB',
    screen: 'ScreenScraper',
    retro: 'RetroAchievements',
    discord: 'Discord Rich Presence',
  };
  const slots = { art: 'Cover', banner: 'Background', logo: 'Logo', desc: 'Description' };
  const prompts = {
    grid: ['API key'],
    screen: ['Developer ID', 'Developer password', 'Username (optional)', 'Account password (optional)'],
    retro: ['Username', 'Web API key'],
    discord: ['Application ID'],
  };
  const help = {
    grid: 'Sign in to SteamGridDB and create a personal API key to search for covers, backgrounds and logos.',
    screen:
      'ScreenScraper issues developer credentials separately from player accounts. Enter the approved developer pair first. You can also add both player login fields.',
    retro:
      'Use your RetroAchievements username and Web API key. Enter a game ID once in the game’s Achievements tab to sync progress.',
    discord:
      'Copy the public Application ID from your own Discord application. Use the Discord desktop app. Sharing stays off until you turn it on.',
  };
  const statusText = {
    grid: 'Portrait covers, backgrounds and logos',
    screen: 'Console artwork and game descriptions',
    retro: 'Sync this player’s achievements',
    discord: 'Show the current game on Discord',
  };
  const call = (cmd, data = {}) => api('integrate', { cmd, ...data });
  const action = (cmd, v, i, label, cl = '') => btn('connect-' + cmd, v, i, label, cl);
  const toggle = (cmd, label, on) =>
    `<button class="switch ${on ? 'on' : ''}" role="switch" aria-label="${q(label)}" aria-checked="${!!on}" ${data('connect-' + cmd)}></button>`;
  const parked = new Map();
  let account = { saved: [] },
    job = null,
    jobId = 0,
    session = 0,
    search = null,
    sequence = 0,
    lastActivity = '',
    presence = '',
    timer = 0,
    loading;
  const configured = (k) => account.saved.includes(k);
  const game = (g) =>
    g && g.online && ['rom', 'steam', 'pc'].includes(g.kind) && !P.hidden.includes(g.id);
  const missing = (g) => game(g) && !displayTools.addon(g) && !displayTools.coverArt(g);
  const missingCovers = () => displayTools.group(shown(), true).filter(missing);
  const alive = (player, epoch) => P === player && epoch === session && window.profileScope === player.id;
  function reset() {
    parked.clear();
    session++;
    jobId++;
    sequence++;
    job = null;
    search = null;
    account = { saved: [] };
    lastActivity = '';
    presence = '';
    clearInterval(timer);
  }
  function enter() {
    reset();
    const owner = P,
      epoch = session;
    loading = call('status')
      .then((data) => {
        if (alive(owner, epoch)) {
          account = data;
          updatePanel();
          activity();
        }
      })
      .catch(() => {});
    timer = setInterval(() => activity(true), 18000);
  }
  function track(s, returned, ended) {
    if (ended) parked.delete(s.id);
    else if (returned) parked.set(s.id, s.last || 0);
    else if (s.last > parked.get(s.id)) parked.delete(s.id);
    activity();
  }
  async function activity(force = false) {
    if (!P || !account.sharing) return;
    const owner = P,
      epoch = session;
    const item = Object.values(active)
      .filter(
        (s) => s.owner === P.id && !parked.has(s.id) && !s.detached && !s.needsCheck && game(byID[s.id])
      )
      .sort((a, b) => (b.last || b.begin) - (a.last || a.begin))[0];
    const g = item && byID[item.id],
      key = item?.key || item?.id || '';
    if (!force && lastActivity === key) return;
    if (!key && !lastActivity) return;
    lastActivity = key;
    const value = await call('presence', { title: g ? nm(g) : '', platform: g?.platform || '' }).catch(
      () => 'Check Discord desktop'
    );
    if (alive(owner, epoch) && lastActivity === key) {
      presence = key ? value : '';
      updatePanel();
    }
  }
  function panel() {
    const auto = P.autoCovers !== false;
    return `<section class="links-panel stack">
   <div class="inset stack"><div class="row wrap between"><div><h3>Game covers</h3><small>${q(P.name)} · Steam and Libretro work without a key</small></div>
   ${action('batch', '', 'download', 'Download all missing covers', 'primary')}</div>
   <div class="row setting"><div class="grow"><b>Get missing covers after a scan</b><p>Send game titles and platform information to artwork services. Keep chosen and local artwork.</p></div>${toggle('auto', 'Get missing covers after a scan', auto)}</div>
   ${meter()}</div>
   <h3>Connected services</h3>
   <div class="service-list">${Object.keys(labels)
     .map(
       (
         k
       ) => `<button class="opt" ${data('connect-account', k)}>${icon({ grid: 'images', screen: 'gamepad-2', retro: 'trophy', discord: 'headphones' }[k], 25)}
    <span class="grow"><b>${labels[k]}</b><small>${statusText[k]}</small></span><span class="account-state" data-account="${k}"></span>${icon('chevron-right', 20)}</button>`
     )
     .join('')}</div>
   <div class="row setting"><div class="grow"><b>Share current game on Discord</b><p data-presence></p></div>${toggle('discord', 'Share current game on Discord', account.sharing)}</div>
   <small data-storage></small></section>`;
  }
  function meter() {
    return `<div class="cover-meter" data-covers><div class="row wrap"><div class="grow"><b data-result role="status" aria-live="polite"></b><small data-unmatched></small></div>
   ${action('review', '', 'search', 'Review missing') + action('stop', '', 'x', 'Stop')}</div><progress aria-label="Cover search progress" max="1" value="0"></progress></div>`;
  }
  function updatePanel() {
    for (const n of $$('[data-account]')) {
      const k = n.dataset.account;
      n.textContent = configured(k) ? 'Saved' : 'Set up';
      n.classList.toggle('saved', configured(k));
    }
    const detail = $('[data-presence]');
    if (detail) {
      detail.textContent = account.sharing
        ? presence || 'Ready · Shares the game title and platform during play'
        : 'Off · Only share activity when you choose to';
      const sw = $('[data-a="connect-discord"]');
      sw?.classList.toggle('on', !!account.sharing);
      sw?.setAttribute('aria-checked', String(!!account.sharing));
      $('[data-storage]').textContent =
        (account.storage || 'Device only') +
        ' · Connections stay on this computer and are excluded from player exports.';
    }
    paint();
  }
  function paint() {
    const blocks = $$('[data-covers]');
    if (!blocks.length) return;
    const current = job;
    const total = current?.total || 0,
      left = current?.running ? total - current.done : missingCovers().length;
    for (const block of blocks) {
      let title = left
        ? left + ' missing cover' + (left === 1 ? '' : 's')
        : 'All available games have covers';
      if (current?.running)
        title =
          'Checking ' +
          Math.min(current.done + 1, total) +
          ' of ' +
          total +
          ' · ' +
          current.added +
          ' downloaded';
      else if (total)
        title =
          (current.stopped ? 'Stopped · ' : '') + current.added + ' downloaded · ' + left + ' missing';
      block.querySelector('[data-result]').textContent = title;
      const summary = current?.issues?.size
        ? [...current.issues].join(', ') + ' unavailable. Check access or retry later.'
        : current?.running
          ? 'Searching in the background. You can keep using VibeHub.'
          : left
            ? 'Choose artwork manually for uncertain matches.'
            : '';
      block.querySelector('[data-unmatched]').textContent = summary;
      block.querySelector('[data-a="connect-stop"]').hidden = !current?.running;
      block.querySelector('[data-a="connect-review"]').hidden = !!current?.running || !left;
      const bar = block.querySelector('progress');
      bar.hidden = !current?.running;
      bar.max = total || 1;
      bar.value = current?.done || 0;
    }
    const download = $('[data-a="connect-batch"]');
    if (download) download.disabled = !!current?.running;
  }
  function stop() {
    jobId++;
    if (job) {
      job.running = false;
      job.stopped = true;
    }
    paint();
  }
  const wait = (ms) => new Promise((done) => setTimeout(done, ms));
  function scan() {
    if (P && P.autoCovers !== false) start(false).catch((e) => toast(e.message));
  }
  async function start(manual) {
    if (manual && job?.running) return;
    const id = ++jobId,
      owner = P,
      epoch = session,
      tasks = missingCovers()
        .filter((g) => nm(g).trim())
        .map((g) => g.id);
    const state = (job = {
      total: tasks.length,
      done: 0,
      added: 0,
      running: !!tasks.length,
      issues: new Set(),
    });
    paint();
    if (!tasks.length) {
      if (manual) toast('No missing covers');
      return;
    }
    const valid = () => id === jobId && alive(owner, epoch);
    const problems = new Map();
    const request = (cmd, args) => {
      if (!valid()) throw Error('Stopped');
      return call(cmd, args);
    };
    await loading;
    try {
      for (const key of tasks) {
        if (!valid()) return;
        const g = byID[key];
        if (!missing(g)) {
          state.done++;
          continue;
        }
        const title = nm(g).trim();
        for (const source of catalogues.sources(g, account.saved)) {
          if (!valid() || !missing(byID[key]) || nm(byID[key]).trim() !== title) break;
          if ((problems.get(source) || 0) >= 2) continue;
          try {
            const [row] = await catalogues.matches(source, g, title, request, true);
            if (!row) continue;
            const options = await catalogues.choices(row, 'art', request);
            let picture;
            for (const item of options.slice(0, 3)) {
              try {
                picture = await request('picture', item);
              } catch (e) {
                if (item === options.slice(0, 3).at(-1)) throw e;
              }
              if (picture) break;
            }
            if (!picture || !valid() || !missing(byID[key])) continue;
            const path = await request('keep', { value: picture.key });
            if (!valid() || !missing(byID[key]) || nm(byID[key]).trim() !== title) break;
            const m = (P.meta[key] ??= {});
            m.art = path;
            m.coverSource = catalogues.sourceNames[source];
            state.added++;
            problems.set(source, 0);
            for (const node of $$('[data-cover-for]'))
              if (node.dataset.coverFor === key) {
                const coverImage = document.createElement('img');
                coverImage.className = 'art';
                coverImage.alt = '';
                coverImage.src = img(path);
                node.querySelector('.monogram,img.logo,img.art')?.replaceWith(coverImage);
              }
            if (state.added < 5 || state.added % 5 === 0) await save();
            break;
          } catch (e) {
            if (!valid()) return;
            state.issues.add(catalogues.sourceNames[source]);
            problems.set(source, (problems.get(source) || 0) + 1);
          }
        }
        state.done++;
        if (valid()) paint();
        await wait(460);
      }
    } finally {
      if (valid()) {
        state.running = false;
        paint();
        if (state.added) await save();
        if (manual || state.added || state.issues.size)
          toast(state.added + ' covers downloaded · ' + (state.total - state.added) + ' to review');
      }
    }
  }
  function focus(action, provider) {
    const n = Array.from(dialog.querySelectorAll('[data-a]')).find(
      (b) => b.dataset.a === 'connect-' + action && (!provider || b.dataset.v === provider)
    );
    if (n && !n.disabled) focusItem(n);
  }
  function settingsAgain(action, provider) {
    settings('Integrations');
    if (action) focus(action, provider);
  }
  function edit(k) {
    const saved = configured(k);
    show(
      'account',
      labels[k],
      `<div class="stack links-panel"><p>${help[k]}</p>
   ${prompts[k].map((label, i) => `<label>${label}<input id="connect-${i}" maxlength="512" type="${/password|key/i.test(label) ? 'password' : 'text'}" autocomplete="off" spellcheck="false" value="${q(k === 'retro' && !i ? account.retroUser || '' : '')}"></label>`).join('')}
   <small>${q(account.storage || 'Device only')} · Saved for ${q(P.name)} only. Use the service to verify the connection.</small>
   <div class="row wrap">${action('put', k, 'check', saved ? 'Replace connection' : 'Save connection', 'primary') + action('site', k, 'external-link', 'Open provider') + (saved ? action('forget', k, 'trash-2', 'Disconnect') : '')}</div>
   <p role="status" data-connect-error></p></div>`,
      () => settingsAgain('account', k)
    );
  }
  function review(n = 0, key = '') {
    search = null;
    const all = missingCovers(),
      index = all.findIndex((g) => g.id === key);
    if (!all.length) return settingsAgain();
    n = index >= 0 ? Math.floor(index / 12) : Math.min(n, Math.ceil(all.length / 12) - 1);
    show(
      'unmatched',
      'Missing covers',
      `<div class="stack"><small>${all.length} ${all.length === 1 ? 'game' : 'games'} · Choose where to start. Saving a cover opens the next game.</small><div class="options">${all
        .slice(n * 12, n * 12 + 12)
        .map((g) => option('connect-reviewgame', g.id, 'image', nm(g), g.platform))
        .join('')}</div>
   <div class="row">${n ? action('review', String(n - 1), 'chevron-left', 'Previous') : ''}${all.length > (n + 1) * 12 ? action('review', String(n + 1), 'chevron-right', 'Next') : ''}</div></div>`,
      () => settingsAgain()
    );
    if (index >= 0) focusItem(dialog.querySelectorAll('[data-a="connect-reviewgame"]')[index % 12]);
  }
  function startReview(key) {
    // Visit each missing title once, starting at the selection and wrapping at the end.
    const ids = missingCovers().map((g) => g.id),
      start = ids.indexOf(key);
    if (start < 0) return review();
    nextCover(ids.slice(start).concat(ids.slice(0, start)));
  }
  function nextCover(queue) {
    while (queue.length) {
      const key = queue.shift();
      if (missing(byID[key])) return chooser(key, 'art', '', '', queue);
    }
    // Skipped titles stay in the list for another pass.
    review();
  }
  function mediaPanel(g, m) {
    if (!['pc', 'rom', 'steam'].includes(g.kind)) return '';
    return `<section class="inset stack links-panel"><div class="row wrap between"><div><b>Online artwork</b><small>${q(m.coverSource || 'Search by game title')}</small></div>${action('choose', g.id, 'images', 'Find artwork', 'primary')}</div>
   ${['banner', 'logo']
     .filter((k) => img(m[k]))
     .map(
       (k) =>
         `<div class="row"><img class="art-sample" alt="${slots[k]}" src="${img(m[k])}">${action('remove', k, 'trash-2', 'Remove ' + slots[k].toLowerCase())}</div>`
     )
     .join('')}</section>`;
  }
  function banner(m) {
    if (!img(m.banner) && !img(m.logo)) return '';
    return `<div class="game-banner" style="${img(m.banner) ? 'background-image:linear-gradient(90deg,#0b101a9c,transparent),url(' + img(m.banner) + ')' : ''}">${img(m.logo) ? '<img alt="" src="' + img(m.logo) + '">' : ''}</div>`;
  }
  function chooser(key, slot = 'art', source = '', term = '', queue = null) {
    const g = byID[key],
      list = catalogues.sources(g, account.saved, slot);
    source = list.includes(source) ? source : list[0];
    const returnTo = queue ? () => review(0, key) : () => details(key, 'Media');
    search = { key, slot, source, term: term || nm(g), queue };
    sequence++;
    show(
      'catalogue',
      queue ? 'Missing covers · ' + (queue.length + 1) + ' left' : 'Find artwork',
      `<div class="stack links-panel">
  ${queue ? `<div class="row wrap"><b class="grow">${q(nm(g))} · ${q(g.platform)}</b>${action('skip', '', 'arrow-right', 'Skip')}</div>` : ''}
  <div class="row wrap filters">${Object.entries(slots)
    .map(([k, v]) => action('slot', k, '', v, slot === k ? 'active' : ''))
    .join('')}</div>
  <div class="row wrap">${list.map((k) => action('source', k, '', catalogues.sourceNames[k], source === k ? 'active' : '')).join('')}</div>
  ${
    source
      ? `<label>Game title<input maxlength="200" id="coverTitle" value="${q(search.term)}"></label>
  <div class="row wrap">${action('lookup', '', 'search', 'Search ' + catalogues.sourceNames[source], 'primary') + action('settings', '', 'settings-2', 'Integrations')}</div>
  <div data-candidates class="options" aria-live="polite"></div>`
      : '<p>Connect SteamGridDB or ScreenScraper to find logos.</p>' +
        action('settings', '', 'settings-2', 'Integrations')
  }
  </div>`,
      returnTo
    );
    if (source) focus('lookup');
  }
  async function lookup() {
    const model = search,
      seq = ++sequence,
      area = $('[data-candidates]');
    model.term = $('#coverTitle').value.trim();
    if (!model.term) return;
    area.textContent = 'Searching…';
    const current = () => search === model && seq === sequence && area.isConnected;
    let rows;
    try {
      rows = await catalogues.matches(model.source, byID[model.key], model.term, call);
    } catch (e) {
      if (current()) area.textContent = e.message;
      return;
    }
    if (!current()) return;
    model.rows = rows;
    area.innerHTML =
      rows
        .map((r, i) =>
          option(
            'connect-match',
            String(i),
            'image',
            r.name,
            [
              r.platform,
              r.release_date ? String(new Date(Number(r.release_date) * 1000).getFullYear()) : '',
              r.id ? 'ID ' + r.id : '',
            ]
              .filter(Boolean)
              .join(' · ')
          )
        )
        .join('') || '<p>No matches. Shorten the title or try another service.</p>';
    if (rows.length) focus('match');
  }
  async function preview(row, index = 0, direction = 1) {
    const model = search,
      seq = ++sequence,
      player = P,
      epoch = session;
    const { key, slot, source, term, queue } = model;
    const again = () => chooser(key, slot, source, term, queue);
    show(
      'artPreview',
      'Preview ' + slots[slot].toLowerCase(),
      '<p role="status">Loading artwork…</p>',
      again
    );
    const valid = () =>
      model === search && seq === sequence && modal === 'artPreview' && alive(player, epoch);
    try {
      if (row !== model.row) {
        model.options = await catalogues.choices(row, slot, call);
        model.row = row;
      }
      const list = model.options;
      let pic = null;
      while (valid() && index >= 0 && index < list.length) {
        if (slot === 'desc') break;
        try {
          pic = await call('picture', { ...list[index], preview: true });
        } catch (e) {
          if (index + direction < 0 || index + direction >= list.length) throw e;
        }
        if (pic) break;
        index += direction;
      }
      if (!valid()) return;
      if (!list[index]) throw Error('No more compatible results. Try another game or service.');
      model.index = index;
      model.pic = pic;
      const m = P.meta[key] || {},
        existing = img(m[slot]) || (slot === 'art' && img(byID[key].art));
      show(
        'artPreview',
        'Preview ' + slots[slot].toLowerCase(),
        `<div class="stack links-panel"><b>${q(row.name)} · ${catalogues.sourceNames[source]}</b>
    ${slot === 'desc' ? '<p>' + q(list[index].desc) + '</p>' : `<div class="art-compare">${existing ? '<figure><img alt="" src="' + existing + '"><figcaption>Current</figcaption></figure>' : ''}<figure><img alt="Preview" src="${q(pic.src)}"><figcaption>${index + 1} of ${list.length}</figcaption></figure></div>`}
    <div class="row wrap">${action('keep', '', 'check', (existing || m[slot] ? 'Replace ' : 'Use ') + slots[slot].toLowerCase(), 'primary') + (index ? action('prev', '', 'chevron-left', 'Previous') : '') + (index + 1 < list.length ? action('next', '', 'chevron-right', 'Next') : '') + action('again', '', 'search', 'Search again')}</div></div>`,
        again
      );
    } catch (e) {
      if (valid())
        show(
          'artPreview',
          'Artwork unavailable',
          '<div class="stack"><p>' +
            q(e.message) +
            '</p>' +
            action('again', '', 'search', 'Search again') +
            '</div>',
          again
        );
    }
  }

  async function run(cmd, v) {
    const owner = P,
      epoch = session,
      valid = () => alive(owner, epoch);
    const model = search;
    try {
      if (cmd === 'batch') return await start(true);
      if (cmd === 'stop') {
        stop();
        await save();
        return;
      }
      if (cmd === 'auto') {
        P.autoCovers = P.autoCovers === false;
        if (!P.autoCovers && job?.running) stop();
        await save();
        if (valid()) settingsAgain('auto');
        return;
      }
      if (cmd === 'review') return review(Number(v) || 0);
      if (cmd === 'reviewgame') return startReview(v);
      if (cmd === 'skip' && model?.queue) return nextCover(model.queue);
      if (cmd === 'choose') return chooser(v);
      if (cmd === 'settings') return settingsAgain();
      if (cmd === 'slot' || cmd === 'source' || cmd === 'again')
        return chooser(
          model.key,
          cmd === 'slot' ? v : model.slot,
          cmd === 'source' ? v : model.source,
          $('#coverTitle')?.value || model.term,
          model.queue
        );
      if (cmd === 'lookup') return await lookup();
      if (cmd === 'match') return await preview(model.rows[Number(v)]);
      if (cmd === 'prev' || cmd === 'next') {
        const delta = cmd === 'prev' ? -1 : 1;
        return await preview(model.row, model.index + delta, delta);
      }
      if (cmd === 'keep') {
        if (model.saving) return;
        const { key, slot, source, pic, queue } = model,
          seq = sequence;
        const current = () =>
          valid() && model === search && seq === sequence && modal === 'artPreview' && byID[key];
        model.saving = true;
        try {
          // The host consumes a preview token once. Retry a failed profile save with its saved path.
          const field =
            slot === 'desc'
              ? model.options[model.index].desc
              : (pic.path ??= await call('keep', { value: pic.key }));
          if (!current()) return;
          const prior = P.meta[key],
            updated = { ...prior, [slot]: field };
          if (slot === 'art') updated.coverSource = catalogues.sourceNames[source];
          P.meta[key] = updated;
          try {
            await save();
          } catch (e) {
            if (owner.meta[key] === updated) {
              if (prior) owner.meta[key] = prior;
              else delete owner.meta[key];
            }
            throw e;
          }
          if (!current()) return;
          render();
          toast(slots[slot] + ' saved for ' + (queue ? nm(byID[key]) : P.name));
          if (!queue) {
            search = null;
            return details(key, 'Media');
          }
          if (slot === 'art') return nextCover(queue);
          return chooser(key, 'art', '', '', queue);
        } finally {
          model.saving = false;
        }
      }
      if (cmd === 'remove') {
        if (['banner', 'logo'].includes(v)) {
          delete P.meta[context][v];
          await save();
          if (valid()) details(context, 'Media');
        }
        return;
      }
      if (cmd === 'ra') {
        const raId = $('#raid').value.trim();
        const { progress, user } = await call('sync', { value: raId });
        if (!valid()) return;
        P.raUser = user;
        (P.meta[v] ??= {}).ra = { ...progress, id: raId, user, time: Date.now() };
        await save();
        if (valid() && modal === 'sync') details(v, 'Achievements');
        return;
      }
      if (cmd === 'account') return edit(v);
      if (cmd === 'site') return await call('site', { provider: v });
      if (cmd === 'discord' && !configured('discord')) return edit('discord');
      if (cmd === 'forget') {
        return show(
          'disconnect',
          'Disconnect ' + labels[v] + '?',
          `<div class="stack"><p>Remove the saved connection for ${q(P.name)} on this computer? Downloaded art and synced progress stay in your library.</p><div class="row wrap">${btn('back', '', 'x', 'Cancel') + action('removeAccount', v, 'trash-2', 'Disconnect')}</div></div>`,
          () => edit(v)
        );
      }
      let result;
      if (cmd === 'discord') result = await call('share', { enabled: !account.sharing });
      else if (cmd === 'put' || cmd === 'removeAccount') {
        const fields =
          cmd === 'put'
            ? prompts[v].map((label, i) => {
                const entry = $('#connect-' + i),
                  val = entry.value;
                entry.value = '';
                return /password/i.test(label) ? val : val.trim();
              })
            : [];
        if (job?.running) {
          stop();
          await save();
          if (!valid()) return;
        }
        result = await call(cmd === 'put' ? 'put' : 'forget', { provider: v, fields });
      } else return;
      if (!valid()) return;
      account = result;
      lastActivity = '';
      presence = '';
      activity();
      if (['account', 'disconnect', 'settings'].includes(modal))
        settingsAgain(cmd === 'discord' ? 'discord' : 'account', cmd === 'discord' ? '' : v);
      if (cmd !== 'discord') toast(cmd === 'put' ? 'Connection saved on this computer' : 'Disconnected');
    } catch (e) {
      if (!valid() || (cmd === 'keep' && model !== search)) return;
      const target = $('[data-connect-error]') || $('[data-candidates]');
      if (target) target.textContent = e.message;
      else toast(e.message);
    }
  }
  function sync(id) {
    return configured('retro')
      ? `<div class="inset stack"><b>Use saved RetroAchievements account</b><label>Game ID<input id="raid" inputmode="numeric" maxlength="10" value="${q(P.meta[id]?.ra?.id)}"></label>${action('ra', id, 'refresh-cw', 'Sync progress', 'primary')}</div>`
      : '';
  }
  return {
    enter,
    reset,
    scan,
    panel,
    meter,
    updatePanel,
    run,
    activity,
    track,
    banner,
    mediaPanel,
    configured,
    sync,
  };
})();
