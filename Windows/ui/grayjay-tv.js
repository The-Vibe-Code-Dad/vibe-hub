// Render within Grayjay's own desktop window. The VibeHub bridge is never loaded here.
(() => {
  'use strict';
  const first = document.currentScript.dataset.feed;
  const initial = JSON.parse(document.currentScript.dataset.sections || '{}'),
    saveUrl = document.currentScript.dataset.save;
  let prefs = JSON.parse(document.currentScript.dataset.options || '{}');
  if (!first || !['/web/', '/web', '/web/index.html'].includes(location.pathname)) return;
  const ids = {
    YouTube: '35ae969a-a7db-11ed-afa1-0242ac120002',
    Twitch: 'c0f315f9-0992-4508-a061-f2738724c331',
    Kick: '4a78c2ff-c20f-43ac-8f75-34515df1d320',
  };
  const windowID = crypto.randomUUID();
  // Vibe Pad translates controller input to keys and pointer events for this window.
  // Don't let the underlying Grayjay screen also act on those same gamepad presses.
  try {
    if (navigator.getGamepads)
      Object.defineProperty(navigator, 'getGamepads', { value: () => [], configurable: true });
  } catch {}
  async function api(path, body) {
    const r = await fetch(path, {
      method: body ? 'POST' : 'GET',
      headers: { WindowID: windowID, 'Content-Type': 'application/json' },
      body: body && JSON.stringify(body),
      signal: AbortSignal.timeout(23000),
    });
    if (!r.ok) throw Error('Grayjay could not load this selection.');
    return r.json();
  }
  const make = (tag, cls, text = '') => {
    const e = document.createElement(tag);
    e.className = cls;
    e.textContent = text;
    return e;
  };
  const svg = (path) =>
    '<svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true">' +
    path +
    '</svg>';
  const icon = {
    search: svg('<circle cx="10.5" cy="10.5" r="7.5"/><path d="M16 16l5 5"/>'),
    refresh: svg('<path d="M20 10a8.5 8.5 0 1 0-.8 6M20 4v6h-6"/>'),
    more: svg('<path d="M3 5h18M3 12h18M3 19h18"/>'),
  };
  const compact = new Intl.NumberFormat('en', { notation: 'compact', maximumFractionDigits: 1 });
  const time = (n) =>
    [Math.floor(n / 3600), Math.floor(n / 60) % 60, Math.floor(n) % 60]
      .slice(n < 3600 ? 1 : 0)
      .map((v, i) => (i ? String(v).padStart(2, '0') : v))
      .join(':');
  const ago = (n) => {
    if (!Number.isFinite(n) || n <= 0) return '';
    const age = Date.now() / 1000 - n;
    if (age < 0)
      return new Date(n * 1000).toLocaleDateString(undefined, { month: 'short', day: 'numeric' });
    for (const [seconds, label] of [
      [31536000, 'yr'],
      [2592000, 'mo'],
      [604800, 'wk'],
      [86400, 'd'],
      [3600, 'hr'],
      [60, 'min'],
    ])
      if (age >= seconds) return Math.floor(age / seconds) + ' ' + label + ' ago';
    return 'Just now';
  };
  const safe = (raw) => {
    try {
      const u = new URL(raw);
      if (u.protocol === 'https:' && !u.username && !u.password) return u.href;
    } catch {}
    return '';
  };
  const activePlayer = () => document.querySelector('#root img[alt="minimize"] + img[alt="close"]');
  const live = (v) => v.isLive && !(v.dateTime > Date.now() / 1000);
  const plugin = (id) => (id.startsWith('p_') ? id.slice(2) : ids[id]);
  const source = (v) => Object.keys(ids).find((k) => ids[k] === v.id?.pluginID);
  let tv,
    tools,
    grid,
    banner,
    back,
    find,
    more,
    sections,
    bar,
    filters,
    heading,
    refresh,
    filter = 'Any';
  let selected = first === 'All' ? initial.start || 'Following' : first,
    query = '',
    all = [],
    seen = new Set(),
    enabled = [],
    loading = false,
    hasMore = true;
  let lastIndex = 0,
    returnToGrid = false,
    started = 0,
    inPlayer = false,
    batch = 0,
    lastFetch = 0,
    searching = false,
    refreshPending = false;
  let feedSeq = 0,
    pendingFeed = '',
    checkingFeed = false;
  let playing = null,
    attempted = false,
    chat,
    playPrompt,
    loadingScreen;
  // Unlike feed refresh, playback must work while the game has focus. Keep
  // media identity in this page. Hub sees only a random token for this load.
  let currentVideo = null,
    currentSource = '',
    clip = '-',
    ack = '-',
    reporting = false,
    dirty = false,
    lastReport = '';
  let videoOnly = false,
    layoutRevision = 0;
  function selectedVideo() {
    const videos = [...document.querySelectorAll('#root video')].filter(
      (v) => !v.ended && !v.error && v.videoWidth > 0
    );
    return videos.find((v) => !v.paused) || videos.find((v) => v === currentVideo) || videos[0] || null;
  }
  function snapshot() {
    const active = tv.hidden ? selectedVideo() : null;
    if (active !== currentVideo || (active && currentSource !== active.currentSrc)) {
      currentVideo = active;
      currentSource = active?.currentSrc || '';
      clip = active ? crypto.randomUUID().replaceAll('-', '') : '-';
      ack = '-';
    }
    const state = !active
      ? 'idle'
      : active.paused
        ? 'paused'
        : active.readyState < 2
          ? 'waiting'
          : 'playing';
    return [clip, state, active && !active.muted && active.volume > 0 ? 1 : 0, ack].join('/');
  }
  function present() {
    const v = tv.hidden && selectedVideo();
    const watch = !!(inPlayer && v && !videoOnly && !dialog());
    loadingScreen.hidden = !!(v || !inPlayer || videoOnly || dialog() || Date.now() - started > 15000);
    document.documentElement.toggleAttribute('data-vt-watch', watch);
    chat.show(watch);
    showPicture(watch || (videoOnly && tv.hidden), v, true);
  }
  async function reportPlayback() {
    if (reporting) {
      dirty = true;
      return;
    }
    const path = snapshot();
    present();
    if (!currentVideo && !videoOnly && lastReport === path) return;
    const at = performance.now(),
      revision = layoutRevision;
    reporting = true;
    try {
      const r = await fetch('/web/vibe-playback/' + path, {
        cache: 'no-store',
        signal: AbortSignal.timeout(1400),
      });
      if (!r.ok) return;
      const cmd = await r.json();
      lastReport = path;
      if (revision === layoutRevision && typeof cmd?.pip === 'boolean' && cmd.pip !== videoOnly) {
        videoOnly = cmd.pip;
        present();
      }
      if (
        !cmd?.id ||
        !/^[a-f0-9]{32}$/.test(cmd.id) ||
        cmd.id === ack ||
        snapshot() !== path ||
        cmd.item !== clip ||
        !currentVideo ||
        !(performance.now() - at < cmd.ttl)
      )
        return;
      if (!['play', 'pause'].includes(cmd.action)) return;
      ack = cmd.id;
      dirty = true;
      if (cmd.action === 'pause') currentVideo.pause();
      else if (currentVideo.paused) startSelected(currentVideo);
    } catch {
      /* A missing report expires in Hub. Local controls keep working. */
    } finally {
      reporting = false;
      if (dirty) {
        dirty = false;
        queueMicrotask(reportPlayback);
      }
    }
  }
  function visible() {
    const filtered = all.filter((v) => {
      if ((plugin(selected) && v.id?.pluginID !== plugin(selected)) || (selected === 'Live' && !live(v)))
        return false;
      if ((filter === 'Streams' && !live(v)) || (filter === 'Videos' && v.isLive)) return false;
      if (
        prefs.shorts &&
        source(v) === 'YouTube' &&
        (v.isShort || v.isShortForm || /\/shorts\//i.test(v.url))
      )
        return false;
      return (
        selected === 'History' ||
        !prefs.hideWatched ||
        v.isLive ||
        !v.duration ||
        !(v.metadata?.position >= v.duration * 0.95)
      );
    });
    if (prefs.live && !query && !library())
      filtered.sort((a, b) => a.tvPage - b.tvPage || Number(!!live(b)) - Number(!!live(a)));
    return filtered;
  }
  function startSelected(v) {
    attempted = true;
    const item = playing;
    v.play().catch(() => {
      if (item === playing && inPlayer && v.paused && v.readyState >= 2) playPrompt.hidden = false;
    });
  }
  function fullscreenVideo() {
    const v = inPlayer && selectedVideo();
    present();
    if (!v || (returnToGrid && document.querySelector('#root .root-content')) || dialog()) return;
    if (!v.paused) playPrompt.hidden = true;
    if (!attempted && v.readyState >= 2) {
      attempted = true;
      if (prefs.start && v.paused && !v.ended) startSelected(v);
      else if (!prefs.start) {
        v.pause();
        playPrompt.hidden = false;
      }
    }
  }
  function applySettings(next) {
    if (!next || JSON.stringify(prefs) === JSON.stringify(next)) return;
    const redraw = ['shorts', 'hideWatched', 'live'].some((k) => prefs[k] !== next[k]);
    const old = visible()[lastIndex]?.url;
    if (next.chatOverlay !== prefs.chatOverlay) chat.prefer(!!next.chatOverlay);
    prefs = next;
    tv.classList.toggle('vt-large', !!prefs.large);
    fullscreenVideo();
    if (redraw) {
      showFeed(false);
      const index = visible().findIndex((v) => v.url === old);
      lastIndex = Math.max(0, index);
      if (
        !tv.hidden &&
        !searching &&
        !sections.editing() &&
        !tools.contains(document.activeElement) &&
        !bar.contains(document.activeElement)
      ) {
        focusCard(lastIndex);
        if (!grid.childElementCount && hasMore && !loading) fetchFeed(true);
      }
    }
  }
  function card(v) {
    const b = make('button', 'vt-card'),
      art = make('span', 'vt-art'),
      title = make('span', 'vt-title', v.name);
    b.type = 'button';
    b.title = v.name;
    const pic = v.thumbnails?.sources?.at(-1)?.url;
    if (safe(pic)) {
      const image = make('img', '');
      image.alt = '';
      image.loading = 'lazy';
      image.referrerPolicy = 'no-referrer';
      image.onerror = () => image.remove();
      image.src = safe(pic);
      art.append(image);
    }
    const label = source(v) || enabled.find((s) => s.id === v.id?.pluginID)?.name || 'Grayjay';
    const sourceLabel = make('span', 'vt-source', label);
    sourceLabel.dataset.platform = label;
    art.append(sourceLabel);
    if (v.isLive || v.duration > 0)
      art.append(
        make(
          'span',
          'vt-duration' + (live(v) ? ' vt-live' : ''),
          live(v) ? 'LIVE' : v.isLive ? 'UPCOMING' : time(v.duration)
        )
      );
    if (!v.isLive && v.metadata?.position > 0 && v.duration > 0) {
      const bar = make('span', 'vt-progress');
      bar.style.width = Math.min((v.metadata.position / v.duration) * 100, 100) + '%';
      art.append(bar);
    }
    const meta = make('span', 'vt-meta');
    const views = v.viewCount > 0 ? compact.format(v.viewCount) + (live(v) ? ' watching' : ' views') : '';
    meta.append(
      make('b', '', v.author?.name || label),
      make('span', '', [views, !live(v) && ago(v.dateTime)].filter(Boolean).join(' · '))
    );
    b.append(art, title, meta);
    b.onclick = () => play(v);
    b.onfocus = () => {
      grid.querySelector('[aria-current]')?.removeAttribute('aria-current');
      b.setAttribute('aria-current', 'true');
      lastIndex = Array.prototype.indexOf.call(grid.children, b);
      if (lastIndex >= grid.childElementCount - 6) loadMore();
    };
    b.onpointermove = (e) => {
      if (!searching && e.pointerType === 'mouse' && (e.movementX || e.movementY))
        b.focus({ preventScroll: true });
    };
    return b;
  }
  function tell(message) {
    banner.textContent = message;
    banner.hidden = !message;
  }
  function holdSelection() {
    // Closing a live chat may return focus to Grayjay after the grid has
    // already reopened. Restore the last tile unless the user moved on.
    if (
      !tv.hidden &&
      !searching &&
      !dialog() &&
      !sections.editing() &&
      !tv.contains(document.activeElement)
    ) {
      if (grid.children[lastIndex]) grid.children[lastIndex].focus({ preventScroll: true });
      else sections.focus();
    }
  }
  function focusCard(i) {
    const b = grid.children[Math.max(0, Math.min(i, grid.childElementCount - 1))];
    if (b) {
      b.focus({ preventScroll: true });
      b.scrollIntoView({ block: 'nearest', inline: 'nearest' });
    } else sections.focus();
  }
  function library() {
    return selected === 'History' || selected === 'Later';
  }
  function title() {
    sections.select(selected);
    heading.textContent = query ? 'Results for “' + query + '”' : sections.label(selected);
    filters.hidden = !!query || library() || selected === 'Live';
    for (const b of filters.children) b.setAttribute('aria-pressed', String(filter === b.dataset.filter));
    tv.classList.toggle('vt-single', !!plugin(selected));
    find.placeholder = plugin(selected)
      ? 'Search ' + sections.label(selected)
      : selected === 'History'
        ? 'Search history'
        : 'Search all enabled sources';
  }
  function empty() {
    if (query) return 'No matches. Try another search.';
    if (filter === 'Streams' || selected === 'Live') return 'No live streams here right now.';
    if (filter === 'Videos') return 'No videos here right now.';
    if (selected === 'Following')
      return 'No new videos. Follow channels in the Grayjay menu or choose All sources.';
    if (selected === 'History') return 'Videos you watch in Grayjay will appear here.';
    if (selected === 'Later') return 'Add videos to Watch later in Grayjay to see them here.';
    return 'No videos yet. Refresh or check Sources in the Grayjay menu.';
  }
  function showFeed(focus = true) {
    const list = visible();
    grid.replaceChildren(...list.map(card));
    title();
    if (focus) {
      grid.parentElement.scrollTop = 0;
      lastIndex = 0;
      focusCard(0);
    }
    if (!list.length && !loading) tell(empty());
    else tell('');
    more.hidden = !hasMore || loading;
  }
  async function request(next) {
    if (selected === 'History') {
      const page = await api(
        '/history/' +
          (next
            ? 'HistoryNextPage'
            : query
              ? 'HistoryLoadSearch?query=' + encodeURIComponent(query)
              : 'HistoryLoad')
      );
      return {
        ...page,
        results: (page.results || [])
          .filter((item) => item.video)
          .map((item) => ({ ...item.video, metadata: { position: item.position } })),
      };
    }
    if (selected === 'Later' && !query)
      return { results: await api('/watchlater/GetAll'), hasMore: false };
    if (query) {
      const excludePlugins = enabled
        .filter((x) => plugin(selected) && x.id !== plugin(selected))
        .map((x) => x.id);
      return next
        ? api('/search/SearchNextPage')
        : api('/search/SearchLoadLazy', { type: 1, query, excludePlugins });
    }
    if (selected === 'Following')
      return api('/subscriptions/' + (next ? 'SubscriptionsNextPage' : 'SubscriptionsLoad?updated=true'));
    return api('/home/' + (next ? 'HomeNextPage' : 'HomeLoad'));
  }
  async function fetchFeed(append = false, quiet = false) {
    const seq = ++batch,
      old = visible()[lastIndex]?.url,
      keep = all,
      oldSelection = document.activeElement,
      oldLength = grid.childElementCount;
    loading = true;
    more.hidden = true;
    tools.setAttribute('aria-busy', 'true');
    if (!append && !quiet) {
      all = [];
      seen = new Set();
      grid.replaceChildren();
      lastIndex = 0;
      grid.parentElement.scrollTop = 0;
      title();
      tell(query ? 'Searching…' : 'Loading videos…');
      heading.focus({ preventScroll: true });
    }
    try {
      if (!append) {
        const plugins = await api('/sources/SourcesEnabled');
        if (seq !== batch) return;
        enabled = plugins;
        sections.sources(enabled.filter((s) => !Object.values(ids).includes(s.id)));
        if (selected.startsWith('p_') && !enabled.some((s) => s.id === plugin(selected)))
          selected = sections.start();
        title();
        if (
          !library() &&
          (!enabled.length || (plugin(selected) && !enabled.some((s) => s.id === plugin(selected))))
        )
          throw Error(
            'Open the menu and choose Sources to enable ' +
              (plugin(selected) ? sections.label(selected) : 'a service') +
              '.'
          );
      }
      const target = (append ? visible().length : 0) + (append ? 12 : 16);
      for (let i = 0; i < 7; i++) {
        const page = await request(append || i > 0);
        if (seq !== batch) return;
        if (!append && !i) {
          all = [];
          seen = new Set();
        }
        const count = grid.childElementCount;
        const items = page.results || [];
        const pageStart = all.length;
        for (const v of items) {
          if (!v.name || !safe(v.url) || seen.has(v.url) || v.contentType !== 1) continue;
          seen.add(v.url);
          v.tvPage = pageStart;
          all.push(v);
        }
        hasMore = !!page.hasMore && all.length < 600;
        if (!quiet) {
          const newRows = visible().slice(count);
          grid.append(...newRows.map(card));
          if (newRows.length) {
            tell('');
            if (
              !count &&
              !searching &&
              !tv.hidden &&
              !sections.editing() &&
              (document.activeElement === heading || !tv.contains(document.activeElement))
            )
              focusCard(0);
          }
        }
        if (!hasMore || visible().length >= target) break;
      }
      lastFetch = Date.now();
      if (quiet) {
        if (tv.hidden || grid.parentElement.scrollTop > 15) {
          all = keep;
          seen = new Set(keep.map((v) => v.url));
          return;
        }
        if (all.length && visible().length) {
          const i = visible().findIndex((v) => v.url === old);
          const keepFocus = grid.contains(document.activeElement) && !sections.editing();
          showFeed(false);
          if (keepFocus) focusCard(i >= 0 ? i : lastIndex);
        } else {
          all = keep;
          seen = new Set(keep.map((v) => v.url));
        }
      }
      if (!quiet && !grid.childElementCount) tell(empty());
      if (append && oldSelection === more && !sections.editing() && grid.childElementCount > oldLength)
        focusCard(oldLength);
    } catch (e) {
      if (seq !== batch) return;
      if (quiet) {
        all = keep;
        seen = new Set(keep.map((v) => v.url));
      }
      if (!quiet)
        tell(
          e.message.startsWith('Open the menu')
            ? e.message
            : 'Couldn’t load these videos. Refresh or open the menu to check Grayjay.'
        );
      hasMore = false;
    } finally {
      if (seq === batch) {
        loading = false;
        more.hidden = !hasMore;
        tools.removeAttribute('aria-busy');
        if (!tv.hidden && !sections.editing() && !searching && document.activeElement === heading)
          focusCard(0);
      }
    }
  }
  function loadMore() {
    if (!loading && hasMore) fetchFeed(true);
  }
  function choose(name) {
    if (name === selected && !query && !searching && grid.childElementCount) {
      focusCard(lastIndex);
      return;
    }
    const reload =
      !!query ||
      library() ||
      ['History', 'Later', 'Following'].includes(name) ||
      selected === 'Following' ||
      loading ||
      !all.length;
    selected = name;
    query = '';
    find.value = '';
    find.hidden = true;
    searching = false;
    filter = 'Any';
    title();
    if (reload) {
      fetchFeed();
      return;
    }
    showFeed();
    if (!visible().length && hasMore) fetchFeed();
    else if (visible().length < 12 && hasMore) loadMore();
  }
  function desktop(player = false) {
    tv.hidden = true;
    back.hidden = player;
    inPlayer = player;
    started = Date.now();
    returnToGrid = false;
    if (document.activeElement instanceof HTMLElement) document.activeElement.blur();
  }
  function restore() {
    const fromMenu = tv.hidden && !inPlayer;
    chat.stop();
    inPlayer = false;
    back.hidden = true;
    tv.hidden = false;
    returnToGrid = false;
    reportPlayback();
    playing = null;
    playPrompt.hidden = true;
    fullscreenVideo();
    if (pendingFeed) {
      const name = pendingFeed;
      pendingFeed = '';
      choose(name);
      return;
    }
    if (fromMenu) {
      fetchFeed();
      return;
    }
    focusCard(lastIndex);
    for (const ms of [100, 350, 750, 1200, 1800]) setTimeout(holdSelection, ms);
    if (prefs.refresh && Date.now() - lastFetch > 300000 && !query && !loading) fetchFeed(false, true);
  }
  // Update preferences even when the user stays on the same feed.
  async function checkFeed() {
    if (checkingFeed || document.hidden || sections.editing()) return;
    checkingFeed = true;
    try {
      const r = await fetch('/web/vibe-source.json', {
        cache: 'no-store',
        signal: AbortSignal.timeout(2200),
      });
      if (!r.ok) return;
      const { seq, source, options } = await r.json();
      applySettings(options);
      if (
        !Number.isSafeInteger(seq) ||
        seq <= feedSeq ||
        (!['All', 'YouTube', 'Twitch', 'Kick'].includes(source) && !/^p_[a-f0-9-]{36}$/.test(source))
      )
        return;
      if (dialog() || sections.editing()) return;
      const target = source === 'All' ? sections.start() : source;
      if (selected === target && !pendingFeed && !query && !searching) {
        feedSeq = seq;
        if (tv.hidden && !inPlayer && !selectedVideo()) restore();
        return;
      }
      const close = inPlayer && activePlayer();
      if (inPlayer && !close) return;
      feedSeq = seq;
      pendingFeed = target;
      if (!inPlayer) {
        restore();
        return;
      }
      returnToGrid = true;
      close.click();
    } catch {
      /* The current feed is still usable if Hub is unavailable. */
    } finally {
      checkingFeed = false;
    }
  }
  function play(v) {
    // Hand off the same URL as a native Grayjay video drag. Grayjay decides
    // which plugin handles it and retains its own player, history and queue.
    const link = safe(v.url),
      root = document.getElementById('root');
    if (!link || !root || inPlayer) return;
    const data = new DataTransfer();
    data.setData('text/uri-list', link);
    root.dispatchEvent(
      new DragEvent('dragover', { bubbles: true, cancelable: true, dataTransfer: data })
    );
    const target = root.querySelector('.droparea');
    if (!target) {
      root.dispatchEvent(new DragEvent('dragleave', { bubbles: true }));
      tell('Open the menu to play in Grayjay.');
      return;
    }
    playing = v;
    attempted = false;
    chat.begin(v, !!prefs.chatOverlay);
    desktop(true);
    present();
    target.dispatchEvent(new DragEvent('drop', { bubbles: true, cancelable: true, dataTransfer: data }));
  }
  function search() {
    searching = !searching;
    find.hidden = !searching;
    if (searching) {
      find.value = query;
      find.focus();
      find.select();
    } else focusCard(lastIndex);
  }
  function clock() {
    const now = new Date();
    tv.querySelector('.vt-time').textContent = now.toLocaleTimeString(undefined, {
      hour: 'numeric',
      minute: '2-digit',
    });
    tv.querySelector('.vt-date').textContent = now.toLocaleDateString(undefined, {
      weekday: 'short',
      month: 'short',
      day: 'numeric',
    });
  }
  function navigation(e) {
    if (!tv || e.altKey || e.metaKey || e.ctrlKey) return;
    const key = e.key,
      el = document.activeElement;
    if (!tv.hidden) {
      if (dialog()) return;
      if (sections.editing()) {
        e.preventDefault();
        e.stopImmediatePropagation();
        sections.editorKey(e, key, el);
        return;
      }
      if (key === 'Tab') {
        const targets = [...tv.querySelectorAll('button,input')].filter((b) => b.getClientRects().length);
        const step = e.shiftKey ? -1 : 1;
        e.preventDefault();
        e.stopImmediatePropagation();
        targets[(targets.indexOf(el) + step + targets.length) % targets.length]?.focus();
        return;
      }
    }
    if (tv.hidden) {
      if (inPlayer && !videoOnly && !dialog() && chat.key(e)) {
        e.preventDefault();
        e.stopImmediatePropagation();
        return;
      }
      if (
        key === 'Escape' &&
        !inPlayer &&
        !el?.matches('input,textarea,[contenteditable=true]') &&
        document.querySelector('.root-content') &&
        !dialog()
      ) {
        e.preventDefault();
        e.stopImmediatePropagation();
        restore();
      } else if (key === 'Escape' && inPlayer && !dialog()) {
        returnToGrid = true;
        const close = activePlayer();
        if (close) {
          e.preventDefault();
          e.stopImmediatePropagation();
          close.click();
        }
      } else if (
        inPlayer &&
        !dialog() &&
        (key === 'Enter' || key === ' ') &&
        el?.matches('#vt-chat button,.vt-segment button,.vt-play') &&
        el.getClientRects().length
      ) {
        e.preventDefault();
        e.stopImmediatePropagation();
        if (!e.repeat) el.click();
      } else if (
        (key === 'Enter' || key === ' ' || key === 'k' || key === 'K') &&
        inPlayer &&
        !dialog() &&
        selectedVideo()
      ) {
        e.preventDefault();
        e.stopImmediatePropagation();
        if (e.repeat) return;
        const v = selectedVideo();
        attempted = true;
        if (v.paused) startSelected(v);
        else v.pause();
      } else if (
        !inPlayer &&
        key.startsWith('Arrow') &&
        !el?.matches('input,textarea,[contenteditable=true]')
      ) {
        const letter = { ArrowLeft: 'a', ArrowRight: 'd', ArrowUp: 'w', ArrowDown: 's' }[key];
        if (letter) {
          e.preventDefault();
          e.stopImmediatePropagation();
          window.dispatchEvent(new KeyboardEvent('keydown', { key: letter, bubbles: true }));
        }
      }
      return;
    }
    if (dialog()) return;
    if (el === find) {
      e.stopImmediatePropagation();
      if (key === 'Enter') {
        e.preventDefault();
        query = find.value.trim();
        filter = 'Any';
        searching = false;
        find.hidden = true;
        fetchFeed();
      } else if (key === 'Escape' || key === 'ArrowDown') {
        e.preventDefault();
        search();
      }
      return;
    }
    if (
      ![
        'ArrowLeft',
        'ArrowRight',
        'ArrowUp',
        'ArrowDown',
        'Enter',
        ' ',
        'Escape',
        '/',
        'Home',
        'End',
        'F8',
        'ContextMenu',
      ].includes(key)
    )
      return;
    e.preventDefault();
    e.stopImmediatePropagation();
    const dy = key === 'ArrowUp' ? -1 : key === 'ArrowDown' ? 1 : 0,
      dx = key === 'ArrowLeft' ? -1 : key === 'ArrowRight' ? 1 : 0;
    if (key === '/' || (key === 'Escape' && searching)) {
      search();
      return;
    }
    if (key === 'Escape') {
      if (e.repeat) return;
      if (query) {
        choose(selected);
        return;
      }
      if (!tools.contains(el)) {
        sections.focus();
        return;
      }
      if (selected !== sections.start()) {
        choose(sections.start());
        return;
      }
      window.close();
      return;
    }
    if (sections.navigate(e, key, el)) return;
    if (key === 'Enter' || key === ' ' || key === 'F8') {
      if (!e.repeat) (el?.matches('button') && tv.contains(el) ? el : grid.children[lastIndex])?.click();
      return;
    }
    const buttons = [...bar.querySelectorAll('button')].filter((b) => !b.closest('[hidden]'));
    if (bar.contains(el)) {
      const i = buttons.indexOf(el);
      if (dy > 0) {
        if (!grid.childElementCount && !more.hidden) more.focus();
        else focusCard(lastIndex);
      } else if (dx < 0 && i <= 0) sections.focus();
      else if (dx) buttons[Math.max(0, i + dx)]?.focus();
      return;
    }
    if (el === more) {
      if (dx < 0) sections.focus();
      if (dy < 0) focusCard(grid.childElementCount - 1);
      return;
    }
    const cols = getComputedStyle(grid).gridTemplateColumns.split(' ').length;
    if (dx < 0 && lastIndex % cols === 0) {
      sections.focus();
      return;
    }
    if (dx > 0 && (lastIndex % cols === cols - 1 || lastIndex + 1 === grid.childElementCount)) return;
    if (dy < 0 && lastIndex < cols) {
      (filters.hidden ? refresh : filters.querySelector('[aria-pressed=true]')).focus();
      return;
    }
    const next =
      key === 'Home' ? 0 : key === 'End' ? grid.childElementCount - 1 : lastIndex + dx + dy * cols;
    if (next >= grid.childElementCount && !more.hidden) more.focus();
    else focusCard(next);
  }
  const dialog = () =>
    !!document.querySelector(
      '#root [role="dialog"],#root [class*="dialogContainer"],#root [class*="overlayDialog"]'
    );
  window.addEventListener('keydown', navigation, true);
  document.addEventListener('DOMContentLoaded', () => {
    tv = make('section', 'vt-screen');
    tv.id = 'vibe-tv';
    tv.innerHTML =
      '<nav aria-label="TV sections"></nav><div class="vt-main"><div class="vt-bar"><h1 tabindex="-1"></h1><div class="vt-filters"></div><div class="vt-clock"><strong class="vt-time"></strong><span class="vt-date"></span></div></div><input type="search" aria-label="Search videos" maxlength="150" hidden><div class="vt-scroll"><div class="vt-grid"></div><div class="vt-note" role="status"></div></div></div><section class="vt-editor" role="dialog" aria-modal="true" aria-labelledby="vt-editor-title" hidden></section>';
    tools = tv.querySelector('nav');
    grid = tv.querySelector('.vt-grid');
    banner = tv.querySelector('.vt-note');
    find = tv.querySelector('input');
    bar = tv.querySelector('.vt-bar');
    heading = bar.querySelector('h1');
    filters = bar.querySelector('.vt-filters');
    refresh = make('button', 'vt-icon');
    refresh.innerHTML = icon.refresh;
    refresh.title = 'Refresh';
    refresh.setAttribute('aria-label', 'Refresh');
    refresh.onclick = () => {
      if (!loading) fetchFeed();
    };
    filters.after(refresh);
    for (const [id, name] of [
      ['Any', 'All'],
      ['Streams', 'Live now'],
      ['Videos', 'Videos'],
    ]) {
      const b = make('button', 'vt-filter', name);
      b.dataset.filter = id;
      b.onclick = () => {
        if (searching) search();
        filter = id;
        showFeed(false);
        grid.parentElement.scrollTop = 0;
        lastIndex = 0;
        if (!loading && hasMore && grid.childElementCount < 12) fetchFeed(true);
      };
      filters.append(b);
    }
    sections = setupTVSections({
      tv,
      make,
      svg,
      icon,
      initial,
      saveUrl,
      choose,
      search,
      desktop: () => desktop(),
      gridFocus: () =>
        grid.childElementCount
          ? focusCard(lastIndex)
          : (filters.hidden ? refresh : filters.querySelector('[aria-pressed=true]')).focus(),
      changed: title,
    });
    find.onblur = () => {
      if (searching) {
        searching = false;
        find.hidden = true;
      }
    };
    back = make('button', 'vt-back', 'TV guide');
    back.onclick = restore;
    back.hidden = true;
    playPrompt = make('button', 'vt-back vt-play', 'Press A to play');
    playPrompt.onclick = () => {
      const v = selectedVideo();
      if (v && inPlayer) startSelected(v);
    };
    playPrompt.hidden = true;
    document.body.append(playPrompt);
    more = make('button', 'vt-more', 'More videos');
    more.onclick = loadMore;
    more.hidden = true;
    grid.parentElement.append(more);
    document.body.append(tv, back);
    chat = setupTVChat();
    loadingScreen = make('div', 'vt-loading', 'Loading video…');
    loadingScreen.hidden = true;
    loadingScreen.setAttribute('role', 'status');
    document.body.append(loadingScreen);
    grid.parentElement.onscroll = () => {
      const s = grid.parentElement;
      if (s.scrollTop > 0 && s.scrollTop + s.clientHeight >= s.scrollHeight - 120) loadMore();
    };
    tv.classList.toggle('vt-large', !!prefs.large);
    if (typeof setupTVSegments === 'function')
      setupTVSegments({
        tv: () =>
          playing && prefs.sponsor && source(playing) === 'YouTube' && !playing.isLive ? playing.url : '',
        get chapters() {
          return !!prefs.chapters;
        },
      });
    document.addEventListener('loadeddata', fullscreenVideo, true);
    document.addEventListener(
      'ended',
      (e) => {
        if (!videoOnly && inPlayer && e.target === currentVideo && e.target.ended && !selectedVideo())
          activePlayer()?.click();
      },
      true
    );
    for (const event of [
      'loadstart',
      'playing',
      'pause',
      'volumechange',
      'ended',
      'waiting',
      'emptied',
      'error',
    ]) {
      document.addEventListener(
        event,
        (e) => {
          if (!(e.target instanceof HTMLVideoElement)) return;
          if (e.target === currentVideo && ['loadstart', 'emptied'].includes(event)) {
            currentVideo = null;
            clip = ack = '-';
          }
          reportPlayback();
        },
        true
      );
    }
    window.addEventListener('resize', () => {
      // Cover chat immediately on the first small frame. Hub confirms both
      // orientations, including video on the main display after a swap.
      layoutRevision++;
      if (tv.hidden && innerWidth < screen.width * 0.8 && innerHeight < screen.height * 0.8)
        videoOnly = true;
      lastReport = '';
      reportPlayback();
    });
    setInterval(reportPlayback, 650);
    reportPlayback();
    document.addEventListener(
      'playing',
      (e) => {
        if (!inPlayer || e.target !== selectedVideo()) return;
        if (!attempted && !prefs.start) {
          e.target.pause();
          playPrompt.hidden = false;
        } else playPrompt.hidden = true;
        attempted = true;
      },
      true
    );
    clock();
    setInterval(clock, 15000);
    fetchFeed();
    window.addEventListener('focus', () => {
      checkFeed();
      setTimeout(holdSelection, 50);
    });
    document.addEventListener('visibilitychange', checkFeed);
    checkFeed();
    setInterval(() => {
      if (document.hasFocus()) checkFeed();
    }, 2500);
    setInterval(() => {
      if (!tv.hidden && !tv.contains(document.activeElement) && !loading) holdSelection();
      if (inPlayer) {
        fullscreenVideo();
        const browsing = !!document.querySelector('#root .root-content');
        if (!browsing) returnToGrid = true;
        else if (returnToGrid && !dialog() && Date.now() - started > 500) {
          document.querySelectorAll('#root video').forEach((v) => v.pause());
          activePlayer()?.click();
          restore();
        } else if (Date.now() - started > 6000 && browsing) back.hidden = false;
      }
      if (
        prefs.refresh &&
        !tv.hidden &&
        !sections.editing() &&
        !loading &&
        !searching &&
        !query &&
        document.hasFocus() &&
        Date.now() - lastFetch > 300000 &&
        lastFetch > 0 &&
        !refreshPending &&
        grid.parentElement.scrollTop < 15
      ) {
        refreshPending = true;
        fetchFeed(false, true).finally(() => {
          lastFetch = Date.now();
          refreshPending = false;
        });
      }
    }, 450);
  });
})();
