// The picker never mounts Home. A fresh page on sign-out clears in-flight dialogs,
// history filters, media elements, layout editors and controller focus together.
const picker = (() => {
  let roster = [],
    managing = false,
    busy = false,
    face = 0,
    editingId = '',
    accent = '';
  const labels = ['Pilot', 'Cat', 'Radio', 'Bunny', 'Bear', 'Scout', 'Frog', 'Fox'];
  const faces = [
    '<path d="M25 62V53a39 39 0 0 1 78 0v9"/><rect x="15" y="52" width="98" height="25" rx="10"/><rect x="28" y="25" width="72" height="68" rx="29"/><path d="M43 37q7-7 17-7" fill="none" stroke="white" stroke-width="5" stroke-linecap="round"/>',
    '<path d="M26 56L23 24Q23 18 29 21L54 36Q64 34 74 36L99 21Q105 18 105 25L102 56V76Q101 94 64 94T26 76Z"/><path d="M32 33l3 15 10-7m51-8-3 15-10-7" fill="var(--tint)"/>',
    '<path d="M64 35V19" stroke="currentColor" stroke-width="5"/><circle cx="64" cy="17" r="7"/><rect x="14" y="52" width="100" height="24" rx="7"/><rect x="23" y="31" width="82" height="63" rx="20"/><rect x="52" y="37" width="24" height="5" rx="2.5" fill="var(--tint)"/>',
    '<rect x="27" y="8" width="20" height="54" rx="10" transform="rotate(-12 37 35)"/><rect x="81" y="8" width="20" height="54" rx="10" transform="rotate(12 91 35)"/><rect x="25" y="37" width="78" height="57" rx="26"/>',
    '<circle cx="33" cy="36" r="16"/><circle cx="95" cy="36" r="16"/><circle cx="33" cy="36" r="9" fill="var(--tint)"/><circle cx="95" cy="36" r="9" fill="var(--tint)"/><rect x="25" y="27" width="78" height="66" rx="31"/>',
    '<path d="M26 72Q8 63 9 43Q25 44 35 57L45 35 57 39 64 17 71 39 83 35 93 57Q103 44 119 43Q120 63 102 72L84 93H44Z"/><rect x="25" y="38" width="78" height="55" rx="22"/>',
    '<rect x="22" y="42" width="84" height="51" rx="25"/><circle cx="41" cy="42" r="19"/><circle cx="87" cy="42" r="19"/><path d="M36 36l8-3m40 0 8 3" fill="none" stroke="var(--tint)" stroke-width="5" stroke-linecap="round"/>',
    '<path d="M24 60L17 18Q43 24 54 39L74 39Q85 24 111 18L104 60 115 74 98 88 64 97 30 88 13 74Z"/><path d="M27 31l7 22 10-13m57-9-7 22-10-13" fill="var(--tint)"/>',
  ];
  function mascot(n) {
    n = Number.isInteger(n) && faces[n] ? n : 0;
    const eyes =
      n % 3 === 1
        ? '<path d="M44 65q6-10 12 0m16 0q6-10 12 0" fill="none" stroke="var(--tint)" stroke-width="4.5" stroke-linecap="round"/>'
        : `<rect x="47" y="55" width="7" height="14" rx="3.5"/>${n === 5 ? '<path d="M74 62h9" stroke="var(--tint)" stroke-width="5" stroke-linecap="round"/>' : '<rect x="74" y="55" width="7" height="14" rx="3.5"/>'}`;
    return `<svg class="mascot" viewBox="0 0 128 128" fill="currentColor" aria-hidden="true">
   <path d="M14 132q7-38 50-38t50 38" fill="#1c1b3e"/><path d="M24 132q4-32 40-32t40 32"/><path d="M46 100h36l-8 29H54Z" fill="var(--tint)"/><path d="M51 106h26" stroke="#262143" stroke-width="5" stroke-linecap="round"/>
   <g class="helmet">${faces[n]}<rect x="32" y="45" width="64" height="38" rx="${n === 2 ? 12 : 19}" fill="#171931"/><path d="M38 60q3-11 15-11h27" fill="none" stroke="#383857" stroke-width="3" stroke-linecap="round"/>
    <g fill="var(--tint)">${eyes}<path d="M59 70q5 5 10 0" stroke="var(--tint)" stroke-width="2.7" fill="none" stroke-linecap="round"/></g>
    <path d="M40 70h6m36 0h6" stroke="#ff8ab3" stroke-width="3" stroke-linecap="round" opacity=".8"/>
   </g></svg>`;
  }
  const portrait = (n, c) => `<span class="portrait" style="--tint:${col(c)}">${mascot(n)}</span>`;
  const avatar = (p) => `<span class="userpic">${portrait(p.face, p.color)}</span>`;
  let steamReviews = false,
    cloudKey = '';
  let focusedPlayer = null,
    pins = false,
    checks = false,
    ticket = '',
    nextPin,
    typed = '',
    pinStep,
    confirmId = '',
    waiting = 0;
  let completed = [],
    completedKeys = [],
    reviewKeys = [],
    confirmedSessions = [],
    checklist = [],
    restartToken = '';
  const liveGames = () =>
    Object.values(active).filter((s) => s.owner === P.id && byID[s.id]?.kind !== 'app');
  const list = (items, label) =>
    '<div class="handoff-list">' +
    items
      .map((game) => '<div><b>' + q(game.name) + '</b><small>' + q(label(game)) + '</small></div>')
      .join('') +
    '</div>';
  const card = (id) => roster.find((p) => p.id === id);
  document.addEventListener('focusin', (e) => {
    const b = e.target.closest('.player-card');
    if (b) focusedPlayer = b.dataset.v;
  });
  function paint(focus = focusedPlayer) {
    close();
    ticket = '';
    nextPin = undefined;
    typed = '';
    pinStep = null;
    confirmId = '';
    document.body.classList.add('picking');
    document.documentElement.style.setProperty('--ac', '#c9afff');
    $('header').innerHTML =
      brand('Hub') +
      '<div class="row">' +
      btn('full', '', 'maximize', '', 'ghost', 'Full screen · F11') +
      btn('min', '', 'minus', '', 'ghost', 'Minimize') +
      btn('close', '', 'x', '', 'ghost', 'Close Hub') +
      '</div>';
    $('footer').innerHTML =
      '<div class="row">' +
      ctrl('A', 'Select') +
      ctrl('Y', managing ? 'Done' : 'Manage players') +
      (managing ? ctrl('B', 'Back') : ctrl('Menu', 'Quick panel')) +
      '</div><div class="row connection" id="status"></div>';
    status();
    $main.innerHTML = `<section class="picker-screen">
   <h1>${managing ? 'Manage players' : 'Who’s playing?'}</h1>
   <div class="player-list">${roster
     .map(
       (
         p
       ) => `<button class="player-card" ${data(managing ? 'rename' : 'switch', p.id)} aria-label="${managing ? 'Edit ' : ''}${q(p.name)}${p.locked ? ', PIN required' : ''}" style="--tint:${col(p.color)}">
    ${portrait(p.face, p.color)}${managing ? '<span class="edit-badge">' + icon('pencil', 20) + '</span>' : ''}${p.locked ? '<span class="lock-badge">' + icon('lock-keyhole', 17) + '</span>' : ''}<span class="player-name" title="${q(p.name)}">${q(p.name)}</span></button>`
     )
     .join('')}
    <button class="player-card player-add" ${data('rename')}><span class="portrait">${icon('plus', 48)}</span><span class="player-name">Add player</span></button>
   </div>
   ${btn('manage', '', managing ? 'check' : 'pencil', managing ? 'Done' : 'Manage players', 'manage-players')}
  </section>`;
    focusCard(focus);
  }
  function focusCard(id) {
    const card = $$('.player-card').find((b) => b.dataset.v === id) || $('.player-card');
    card.focus({ preventScroll: true });
    card.scrollIntoView({ block: 'nearest', behavior: 'instant' });
  }
  function open(data) {
    roster = data.roster;
    version = data.version;
    appStart = data.startup;
    padStart = data.padStart;
    window.xboxButtons = data.buttons;
    steamReviews = !!data.steamReviews;
    window.nativeStates = !!data.nativeStates;
    pins = !!data.profilePins;
    checks = !!data.backupChecks;
    launchFull = data.launchFull;
    full = data.full;
    lastPad = full;
    document.body.classList.toggle('padmode', !!full);
    paint();
  }
  function edit(id, draft = null) {
    const p = card(id);
    editingId = id;
    if (draft === null) {
      face = p?.face ?? roster.length % faces.length;
      accent = col(p?.color || colors[roster.length % colors.length]);
      nextPin = undefined;
    }
    const locked = nextPin === undefined ? p?.locked : !!nextPin;
    const lock =
      p && pins
        ? `<div class="pin-setting"><div><b>Profile PIN</b><small>${nextPin !== undefined ? 'Save changes to apply' : locked ? 'On for opening and editing' : 'Off · Optional on this device'}</small></div>
   ${btn('pinSet', '', 'shield', locked ? 'Change PIN' : 'Set PIN')}${locked ? btn('pinClear', '', '', 'Remove PIN') : ''}</div>`
        : '';
    show(
      'profile',
      p ? 'Edit player' : 'Add player',
      `<div class="stack profile-form"><label>Display name<input id="name" maxlength="26" autocomplete="off" value="${q(draft ?? p?.name)}" placeholder="Player ${roster.length + 1}"></label>
   <div class="stack" style="--tint:${accent}" id="face-picker"><small>Avatar</small><div class="face-grid">${faces.map((_, i) => `<button ${data('face', i)} aria-label="${labels[i]}" aria-pressed="${face === i}">${mascot(i)}</button>`).join('')}</div></div>
   <small>Player color</small><div class="row">${swatches(accent)}</div>
   ${lock}
   ${btn('savePlayer', '', 'check', p ? 'Save changes' : 'Create player', 'primary')}</div>`,
      () => paint(id)
    );
    if (draft === null) $('#name').focus();
    else $('[data-a=savePlayer]').focus();
  }
  function keypad(title, help, submit, cancel) {
    typed = '';
    pinStep = submit;
    show(
      'pin',
      title,
      `<div class="keypad stack"><p>${q(help)}</p>
   <div class="pin-dots" aria-label="PIN, 0 of 4 digits" role="status">○ ○ ○ ○</div>
   <div class="digits">${[1, 2, 3, 4, 5, 6, 7, 8, 9, 'erase', 0, 'ok'].map((n) => btn('digit', n, '', n === 'erase' ? 'Erase' : n === 'ok' ? 'OK' : String(n), n === 'ok' ? 'primary' : '')).join('')}</div>
   <small role="alert" id="pin-error"></small></div>`,
      () => {
        typed = '';
        pinStep = null;
        cancel();
      }
    );
    $('[data-a=digit]').focus();
  }
  async function digit(v) {
    if (modal !== 'pin' || busy) return;
    if (v === 'ok') {
      if (typed.length !== 4) {
        $('#pin-error').textContent = 'Enter all four digits.';
        return;
      }
      const code = typed;
      typed = '';
      busy = true;
      try {
        await pinStep(code);
      } catch (error) {
        if ($('#pin-error')) $('#pin-error').textContent = error.message;
        else toast(error.message);
      } finally {
        busy = false;
      }
    } else if (v === 'erase') typed = typed.slice(0, -1);
    else if (/^\d$/.test(v) && typed.length < 4) typed += v;
    const el = $('.pin-dots');
    if (!el) return;
    el.textContent = Array.from({ length: 4 }, (_, i) => (i < typed.length ? '●' : '○')).join(' ');
    el.setAttribute('aria-label', 'PIN, ' + typed.length + ' of 4 digits');
    if (typed.length === 4) $('[data-v=ok]').focus();
  }
  function requestAccess(id, intent) {
    const proceed = () => (intent === 'edit' ? edit(id) : enter(id));
    if (!card(id)?.locked) return proceed();
    keypad(
      'Unlock ' + card(id).name,
      'Enter your four-digit PIN.',
      async (pin) => {
        ticket = await api('unlockProfile', { player: id, intent, pin });
        pinStep = null;
        busy = false;
        return proceed();
      },
      () => paint(id)
    );
  }
  function setPin() {
    const name = $('#name').value;
    const resume = () => edit(editingId, name);
    keypad(
      'Choose a PIN',
      'Use four digits you’ll remember. This lock covers VibeHub on this PC. It does not protect Windows files or game accounts.',
      (first) => {
        keypad(
          'Confirm PIN',
          'Enter the same four digits again.',
          (second) => {
            if (first !== second) throw Error('PINs don’t match. Try again or go back.');
            pinStep = null;
            nextPin = second;
            resume();
          },
          resume
        );
      },
      resume
    );
  }
  function pinKey(e) {
    if (modal !== 'pin') return false;
    if (/^\d$/.test(e.key) || e.key === 'Backspace') {
      if (!e.repeat) digit(e.key === 'Backspace' ? 'erase' : e.key);
      e.preventDefault();
      return true;
    }
    return false;
  }
  async function enter(id, confirmed = false) {
    if (busy) return;
    busy = true;
    close();
    $main.innerHTML =
      '<section class="picker-screen waiting" role="status"><div class="orbit"></div><h2>' +
      (confirmed ? 'Saving and closing games…' : 'Opening your library…') +
      '</h2></section>';
    try {
      const result = await api('enterProfile', {
        player: id,
        ticket,
        confirmed,
        challenge: confirmed ? restartToken : '',
      });
      if (result.confirmSwitch) {
        confirmId = id;
        restartToken = result.challenge;
        const titles = result.games || [];
        show(
          'restartSwitch',
          'Save and switch players?',
          `<div class="stack"><p>Before opening ${q(card(id)?.name)}, Hub will save and verify a checkpoint for each running game and wait for it to close. Cancel leaves the games running.</p>
     ${list(titles, (s) => s.owner)}${btn('back', '', 'x', 'Cancel') + btn('confirmSwitch', '', 'archive', 'Save & switch', 'primary')}</div>`,
          () => paint(id)
        );
        return;
      }
      if (result.waiting) {
        show(
          'restartWait',
          'Finishing backups',
          `<div class="stack"><progress aria-label="Finishing backups"></progress><p>Return to the picker at any time. Backups will continue.</p>${btn('back', '', '', 'Back to players')}</div>`,
          () => {
            clearTimeout(waiting);
            paint(id);
          }
        );
        $('[data-a=back]').focus();
        waiting = setTimeout(() => {
          if (modal === 'restartWait') enter(id, false);
        }, 850);
        return;
      }
      ticket = '';
      confirmId = '';
      window.profileScope = id;
      window.grayjayPlayer = result.grayjay ? id : '';
      window.launcherLabels = result.launcherLabels ?? {};
      setLib(result.library);
      active = Object.fromEntries(result.running.filter((s) => s.owner === id).map((s) => [s.id, s]));
      document.body.classList.remove('picking');
      const row = result.players.players[0];
      row.face = card(id)?.face ?? 0;
      useDb(result.players);
      render(true);
      for (const item of result.backups || []) extraTools.recordBackup(item);
      if (!lib.cfg.setupVersion) setupFlow.run('start');
      else if (result.backups?.some((j) => !j.backupPending && !j.backupOK))
        toast('A backup needs attention. Choose Switch player to review it.');
      else if (result.running.some((s) => s.needsCheck))
        toast('Check the launcher before switching players.');
    } catch (err) {
      if (!P) paint(id);
      toast(err.message);
    } finally {
      busy = false;
    }
  }
  function launcher(s) {
    if (s?.opening) {
      show(
        'dolphinLaunch',
        'Check Dolphin',
        `<div class="stack"><b>${q(s.name)}</b>
    <p>VibeHub hasn’t detected a game window. Check Dolphin for a message or close the launch window.</p>
    ${btn('showDolphin', s.id, 'square-arrow-out-up-right', 'Show Dolphin', 'primary') + btn('cancelDolphin', s.id, 'square', 'Close window')}
    ${s.needsCheck ? btn('clearDolphin', s.id, 'x', 'Clear failed launch') : ''}</div>`
      );
      dialog.dataset.launchKey = s.key;
      return;
    }
    if (!s?.needsCheck) return toast('Check the game in its launcher. Waiting for a game window.');
    show(
      'checkLauncher',
      'Check the launcher',
      `<div class="stack"><b>${q(s.name)}</b>
   <p>Hub can’t confirm this game exited. Check its launcher, save and quit there, then confirm. No checkpoint or automatic backup can be verified.</p>
   ${btn('back', '', 'x', 'Cancel') + btn('confirmExit', s.id, 'check', 'I saved and quit')}</div>`
    );
    dialog.querySelector('.stack [data-a=back]').focus();
  }
  async function confirmExit(id) {
    const s = active[id];
    if (!s?.needsCheck) return ask();
    await api('confirmExited', { game: id, session: s.key, confirmed: true });
    close();
    render();
    return ask();
  }
  function cloudPrompt(items) {
    busy = false;
    cloudKey = items[0].key;
    show(
      'steamCloud',
      'Check Steam Cloud',
      `<div class="stack">
   <p>${q(P.name)}, check this game in your Steam Library before switching.</p>
   <div class="inset"><b>${q(items[0].name)}</b>${items.length > 1 ? ' · ' + items.length + ' games left' : ''}</div>
   <p>Wait for <b>Up to date</b>. If Steam is offline, still syncing, or reports a conflict, go back and resolve it in Steam. Hub can’t verify the upload.</p>
   <small>Steam Cloud follows your Steam account. Switching VibeHub players leaves that account signed in.</small>
   ${btn('back', '', '', 'Back to my profile') + btn('steamLibrary', '', 'square-arrow-out-up-right', 'Open Steam Library') + btn('reviewSteam', 'checked', 'check', 'Steam shows Up to date', 'primary') + btn('reviewSteam', 'local', '', 'Cloud is off or unsupported')}
  </div>`
    );
    dialog.querySelector('.stack [data-a=back]').focus();
  }
  async function confirmSteam(reason) {
    if (busy || modal !== 'steamCloud') return;
    busy = true;
    try {
      await api('reviewSteam', { key: cloudKey, reason });
    } finally {
      busy = false;
    }
    return ask();
  }
  function ask() {
    if (busy || modal === 'saving') return;
    const games = liveGames();
    const opening = games.find((s) => s.opening);
    if (opening) return launcher(opening);
    checklist = games.map((s) => ({ id: s.id, key: s.key, name: byID[s.id] ? nm(byID[s.id]) : s.name }));
    confirmedSessions = games.map((s) => s.key);
    if (!games.length) return leave();
    const manual = games.filter((s) => !s.managed || s.detached);
    if (manual.length) {
      return show(
        'manualSave',
        'Save and quit first',
        `<div class="stack"><p>Save inside each game and quit, then try again. For a launcher, verify the game closed before confirming.</p>
    ${manual.some((s) => s.engine === 'steam') ? '<p>Steam games need a manual save and quit. Wait for Steam Cloud to finish syncing after exit.</p>' + btn('steamLibrary', '', 'square-arrow-out-up-right', 'Open Steam Library') : ''}
    ${manual.map((s) => (s.needsCheck ? option('launcher', s.id, 'square-arrow-out-up-right', s.name, 'Check the launcher') : s.detached || !byID[s.id] ? '<b>' + q(s.name) + ' · Waiting for a game window</b>' : option('play', s.id, 'play', nm(byID[s.id]), 'Return to game'))).join('')}
    ${btn('profiles', '', 'refresh-cw', 'Try again') + btn('back', '', 'x', 'Cancel')}</div>`
      );
    }
    show(
      'confirmLeave',
      'Save and switch players?',
      `<div class="stack"><p>Hub will verify a checkpoint for ${q(P.name)} before closing each game. Cancel leaves all games running.</p>
   ${list(checklist, (s) => P.name + ' · ' + ({ dolphin: 'Dolphin', mgba: 'mGBA', retro: 'RetroArch' }[active[s.id]?.engine] || 'Ready to save'))}
   ${games.some((s) => ['dolphin', 'mgba'].includes(s.engine)) ? '<p>The emulator will briefly come forward to save. Leave the keyboard and controller idle until Hub returns.</p>' : ''}
   <p>When you return, choose Load state from ${classicMode() ? 'Continue playing' : 'Resume game'}.</p>
   ${btn('back', '', 'x', 'Cancel') + btn('leaveProfile', '', 'archive', 'Save & switch', 'primary')}</div>`
    );
  }
  function step(d) {
    if (!busy || modal !== 'saving') return;
    completed = d.finished || [];
    completedKeys = d.finishedKeys || [];
    const label = dialog.querySelector('[role=status]');
    if (!label) return;
    label.textContent =
      (d.switchStep === 'Saving' ? 'Saving game ' + d.index + ' of ' + d.total : d.switchStep) +
      ' · ' +
      d.title;
    const bar = dialog.querySelector('progress');
    bar.max = d.total;
    bar.value = completed.length;
    dialog.querySelector('.completed').innerHTML = list(checklist, (s) =>
      (d.finishedKeys ? d.finishedKeys.includes(s.key) : completed.includes(s.name))
        ? 'Saved and closed'
        : (d.session ? s.key === d.session : s.name === d.title)
          ? d.switchStep
          : 'Waiting'
    );
  }
  async function waitForBackups() {
    const start = Date.now();
    const text = dialog.querySelector('[role=status]'),
      bar = dialog.querySelector('progress');
    text.textContent = 'Finishing backups…';
    bar.removeAttribute('value');
    if (!checks) {
      try {
        await extraTools.finishBackups();
        return true;
      } catch (error) {
        busy = false;
        show(
          'backupFailure',
          'Backup needs attention',
          '<div class="stack"><p>' +
            q(error.message) +
            '</p>' +
            btn('back', '', '', 'Back to my profile') +
            btn('skipJobs', '', '', 'Continue without backup') +
            '</div>'
        );
        return false;
      }
    }
    let cancelled = false;
    while (!cancelled) {
      const status = await api('backupStatus');
      if (cancelled) return false;
      const pending = status.filter((j) => j.backupPending);
      if (!pending.length) {
        busy = true;
        const failed = status.filter((j) => !j.backupOK);
        if (!failed.length) return true;
        busy = false;
        reviewKeys = failed.map((j) => j.key);
        show(
          'backupFailure',
          'Backup needs attention',
          `<div class="stack">
     <p>${completed.length ? 'Checkpoint saved. Backup failed. Saved and closed ' + q(completed.join(', ')) + '.' : 'A backup failed. Your existing game saves are unchanged.'}</p>
     ${failed.map((j) => `<div class="inset"><b>${q(j.name)}</b><p>${q(j.notice)}</p></div>`).join('')}
     <p>Retry the failed backups or switch without them.</p>
     ${btn('retryJobs', '', 'refresh-cw', 'Retry backups', 'primary') + btn('back', '', '', 'Back to my profile') + btn('skipJobs', '', '', 'Continue without backup')}</div>`
        );
        return false;
      }
      text.textContent = 'Finishing backups · ' + pending.map((j) => j.name).join(', ');
      if (busy && Date.now() - start > 6000) {
        const stop = () => {
          cancelled = true;
          close();
          render();
          toast('Backup continues in the background.');
        };
        const node = dialog.querySelector('.escape-wait');
        node.innerHTML =
          '<p>This is taking longer than expected. You can return to your profile while the backup finishes.</p>' +
          btn('back', '', '', 'Back to my profile');
        modal = 'backupWait';
        stepBack = stop;
        busy = false;
        node.querySelector('button').focus();
      }
      await new Promise((resolve) => setTimeout(resolve, 400));
    }
    return false;
  }
  async function leave(review = '') {
    if (busy) return;
    busy = true;
    if (!review) {
      completed = [];
      completedKeys = [];
    }
    show(
      'saving',
      'Switching players',
      '<div class="stack"><p role="status">Checking open games…</p><progress aria-label="Saving and closing games"></progress><small class="completed"></small><div class="escape-wait"></div></div>'
    );
    try {
      await save();
      if (review && !checks) extraTools.acknowledge();
      else if (review) await api('reviewBackups', { keys: reviewKeys, retry: review === 'retry' });
      await api('parkProfile', { sessions: confirmedSessions });
      if (!(await waitForBackups())) return;
      if (steamReviews) {
        const reviews = await api('steamReviews');
        if (reviews.length) return cloudPrompt(reviews);
      }
      await save();
      await api('leaveProfile');
      integrations.reset();
      music(false);
      window.profileScope = '';
      window.grayjayPlayer = '';
      window.launcherLabels = {};
      P = db = null;
      document.body.className = 'picking';
      document.body.removeAttribute('style');
      $main.replaceChildren();
      $('header').replaceChildren();
      $('footer').replaceChildren();
      overlay.hidden = true;
      $('#toast').textContent = '';
      location.reload();
    } catch (e) {
      busy = false;
      refreshResume();
      const remaining = checklist.filter((s) => active[s.id]?.key === s.key);
      show(
        'problem',
        'Switch paused',
        `<div class="stack"><p>${q(e.message)}</p>
    ${list(checklist, (s) => (remaining.includes(s) ? 'Still open · Check progress' : completedKeys.includes(s.key) ? 'Saved and closed' : 'Closed · Check the last save'))}
    <p>You’re still signed in as ${q(P.name)}.</p>${btn('back', '', 'check', 'Back to my profile', 'primary')}
    ${remaining
      .filter((s) => byID[s.id] && !active[s.id].detached)
      .map((s) => option('play', s.id, 'play', s.name, 'Return to game'))
      .join('')}
    ${remaining.length ? btn('profiles', '', 'refresh-cw', 'Retry remaining games') : ''}</div>`
      );
    }
  }
  async function handle(a, v) {
    if (busy) return;
    switch (a) {
      case 'close':
        return api(a);
      case 'min':
        if (modal === 'pickerQuick') close();
        return api(a);
      case 'full':
        if (modal === 'pickerQuick') close();
        full = await api('full');
        return;
      case 'back':
        return cancel();
      case 'manage':
        managing = !managing;
        return paint();
      case 'rename':
        return requestAccess(v, 'edit');
      case 'switch':
        return requestAccess(v, 'open');
      case 'confirmSwitch':
        return enter(confirmId, true);
      case 'digit':
        return digit(v);
      case 'pinSet':
        return setPin();
      case 'pinClear':
        nextPin = '';
        return edit(editingId, $('#name').value);
      case 'face':
        face = Number(v);
        $$('.face-grid button').forEach((b, i) => b.setAttribute('aria-pressed', String(face === i)));
        return;
      case 'color':
        accent = col(v);
        $('#face-picker').style.setProperty('--tint', accent);
        $$('.swatch').forEach((b) => {
          b.classList.toggle('active', b.dataset.v === v);
          b.setAttribute('aria-pressed', String(b.dataset.v === v));
        });
        return;
      case 'savePlayer': {
        const name = $('#name').value.trim();
        if (!name) return toast('Enter a player name');
        busy = true;
        let result;
        try {
          result = await api('editProfile', {
            player: editingId,
            name,
            color: accent,
            face,
            ticket,
            newPin: nextPin,
          });
          roster = result.roster;
          ticket = '';
          nextPin = undefined;
        } finally {
          busy = false;
        }
        if (!editingId && !managing) return enter(result.id);
        paint(result.id);
      }
    }
  }
  function cancel() {
    if (busy) return;
    if (modal) return back();
    if (managing) {
      managing = false;
      paint();
    }
  }
  function control(k) {
    if (busy) return;
    if (k === 'b') return cancel();
    if (k === 'menu' && !modal) return quick();
    if (k === 'y' && !modal) return handle('manage');
    if (k === 'up' && !modal && document.activeElement.matches('.manage-players'))
      return focusCard(focusedPlayer);
    if (['left', 'right', 'up', 'down'].includes(k)) return move(k);
    if (k !== 'a') return;
    const el = document.activeElement;
    if (el.matches('input')) return api('keyboard');
    if (el.matches('button') && (!modal || dialog.contains(el))) el.click();
    else move('down');
  }
  return {
    nativeJobs: () => checks,
    steamChecks: () => steamReviews,
    confirmSteam,
    open,
    handle,
    control,
    cancel,
    ask,
    leave,
    avatar,
    step,
    pinKey,
    launcher,
    confirmExit,
    locked: () => busy,
  };
})();
