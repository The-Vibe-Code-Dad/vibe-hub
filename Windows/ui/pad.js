$('#logo').innerHTML = brand('Pad');
$('#hub').innerHTML = icon('layout-grid', 18) + 'VibeHub';
$('#kbd').innerHTML = icon('keyboard');
$('#kbd').onclick = () => {
  $('input').focus();
  api('board');
};

$('#pause').onclick = () => api('pause');
$('#dash').onclick = () => tab(false);
$('#prefs').onclick = () => tab(true);
function tab(v) {
  $('main').hidden = v;
  $('section').hidden = !v;
  $('#prefs').classList.toggle('active', v);
  $('#dash').classList.toggle('active', !v);
  $('#prefs').setAttribute('aria-pressed', v);
  $('#dash').setAttribute('aria-pressed', !v);
}
let lastStatus = null, liveDeadZone = 0.21;
let keyGuide = false,
  wasTyping = false,
  knownFamily = '';
function guide(showKeys = keyGuide) {
  keyGuide = showKeys;
  $('#desktopGuide').setAttribute('aria-pressed', String(!keyGuide));
  $('#keysGuide').setAttribute('aria-pressed', String(keyGuide === true));
  $('#mediaGuide').setAttribute('aria-pressed', String(keyGuide === 'media'));
  const fmt = padGuide.label;
  const shortcuts = [
    ['D-pad', 'Move between keys', 15],
    ['A', 'Type selected key', 4096],
    ['X', 'Backspace · hold to repeat', 16384],
    ['Y', 'Space', 32768],
    ['LB', 'Shift once', 256],
    ['LT', 'Toggle Caps', 65536],
    ['RB / Menu', 'Enter', 528],
    ['B', 'Hide keyboard', 8192],
  ];
  const desktop = [
    ['Left stick', 'Move pointer · ' + fmt('LT') + ' slows down', 64],
    ['Right stick', 'Scroll', 128],
    ['A / RT', 'Click or drag', 135168],
    ['B', 'Right-click', 8192],
    ['X / Y', 'Keyboard / Start menu', 49152],
    ['D-pad', 'Arrow keys', 15],
    ['LB / RB', 'Previous / next field', 768],
    ['View / Menu', 'Switch app / Enter', 48],
    ['View + Menu', 'Hold to pause or resume', 48],
    ['L3 + R3', 'Open VibeHub', 192],
  ];
  const media = [
    ['Left stick', 'Move pointer', 64],
    ['Right stick', 'Scroll', 128],
    ['A', 'Click or drag', 4096],
    ['B', 'Go back', 8192],
    ['X', 'Keyboard', 16384],
    ['Y', 'Play / pause', 32768],
    ['LB / RB', 'Rewind / forward', 768],
    ['LT / RT', 'Volume down / up', 196608],
    ['D-pad / View', 'Arrows / Enter', 47],
    ['Menu', 'Media controls', 16],
    ['L3 + R3', 'Close and return', 192],
  ];
  $('#mapping').innerHTML =
    (keyGuide === 'media' ? media : keyGuide ? shortcuts : desktop)
      .map(
        ([k, txt, bits]) =>
          `<div class="row between"><kbd data-k="${bits}">${esc(fmt(k))}</kbd>${esc(txt)}</div>`
      )
      .join('') +
    (keyGuide === true
      ? '<small>Caps affects letters on this keyboard until you close it.</small>'
      : '');
  $('#tryHint').textContent = fmt('Select with A or RT, or press X.');
  paintStatus();
}
$('#mediaGuide').onclick = () => guide('media');
$('#desktopGuide').onclick = () => guide(false);
$('#keysGuide').onclick = () => guide(true);
function layout(family) {
  padGuide.set(family);
  knownFamily = padGuide.family();
  const ps = knownFamily === 'ps',
    swap = ps ? 'translate(-55 -55)' : 'translate(0 0)';
  $('#ls').setAttribute('x', ps ? 165 : 110);
  $('#ls').setAttribute('y', ps ? 156 : 101);
  $('#dpadBase').setAttribute('transform', swap);
  $('#dpadArrows').setAttribute('transform', swap);
  $('#pad').setAttribute('aria-label', padGuide.title() + ' controller');
  $$('#faces text').forEach((el, i) => {
    el.textContent = padGuide.label(['Y', 'A', 'X', 'B'][i]);
    el.setAttribute(
      'fill',
      ps
        ? ['#78efc6', '#84c5ff', '#ff9de0', '#ff909d'][i]
        : knownFamily === 'switch'
          ? '#f0f6fb'
          : ['#ffd472', '#77e9a0', '#75baff', '#ff8080'][i]
    );
  });
  guide();
}
layout('generic');
const tell = (id, value) => {
  const el = $(id);
  if (el.textContent !== value) el.textContent = value;
};
$('#portal').onclick = async () => {
  const button = $('#portal');
  button.disabled = true;
  try {
    await api('portal');
  } catch (err) {
    toast(err.message);
  } finally {
    button.disabled = false;
  }
};
function connectionState(d) {
  const { connected, paused, game, portalPending, portalError } = d;
  const permit = d.portal && d.desktopReady === false;
  const button = $('#portal');
  button.hidden = !permit;
  button.disabled = !!portalPending;
  tell('#portal', portalPending ? 'Waiting for permission…' : 'Connect desktop');
  const model = padGuide.title(),
    pair = padGuide.label('View + Menu');
  const [state, heading, hint] = paused
    ? [
        'paused',
        'Controls paused',
        connected
          ? 'Hold ' + pair + ' to resume desktop controls.'
          : 'Resume controls and turn on a paired controller.',
      ]
    : permit
      ? [
          'permission',
          portalPending ? 'Waiting for permission' : 'Desktop access needed',
          portalPending
            ? 'Approve pointer and keyboard access in your desktop prompt.'
            : portalError
              ? 'Access unavailable. Retry or use an X11 session. Hub navigation still works.'
              : 'Allow pointer and keyboard access for desktop control. Hub navigation works independently.',
        ]
      : !connected
        ? [
            'waiting',
            'Waiting for controller',
            'Turn on a paired controller. Pad listens even with Hub closed.',
          ]
        : d.route === 'Popup'
          ? [
              'game',
              'Pop-up over full screen',
              'Open Vibe Guide and choose Mouse control to use this pop-up.',
            ]
          : d.route === 'Fullscreen'
            ? [
                'game',
                'Full-screen window',
                'For an app, choose Mouse control in Vibe Guide. Games keep their controls.',
              ]
            : d.route === 'Reserved'
              ? ['game', 'Game has control', 'Choose the player in Vibe Guide to switch controls.']
              : d.route === 'NoWindow'
                ? [
                    'waiting',
                    'Waiting for a window',
                    'Switch to the app, release the buttons and center the sticks.',
                  ]
                : d.route === 'Mouse' && !d.mouseControl
                  ? [
                      'connected',
                      'Pop-up controls',
                      padGuide.label(
                        'Move the left stick first, then press A to click inside the pop-up. App control stays on.'
                      ),
                    ]
                  : d.mouseControl && !game
                    ? [
                        'connected',
                        'Mouse control',
                        padGuide.label(
                          'Left stick moves, A clicks and B right-clicks. Choose App control in Vibe Guide to switch back.'
                        ),
                      ]
                    : d.media
                      ? [
                          'media',
                          'Media controls',
                          'Use the Media guide for playback shortcuts. Press both sticks to return to Hub.',
                        ]
                      : game
                        ? [
                            'game',
                            'Game mode',
                            'Open Vibe Guide to return to the Hub or quit a game. Both stick clicks stay in the game.',
                          ]
                        : [
                            'connected',
                            model + ' connected',
                            'Move the left stick to control your cursor. Release held buttons when switching controllers.',
                          ];
  document.body.dataset.mode = state;
  tell('#mode', heading);
  tell('#hint', hint);
  const pause = $('#pause');
  if (pause.getAttribute('aria-pressed') !== String(!!paused)) {
    pause.setAttribute('aria-pressed', !!paused);
    pause.innerHTML = icon(paused ? 'play' : 'pause', 18) + (paused ? 'Resume' : 'Pause');
  }
  $('#kbd').disabled = !!paused;
  tell(
    '#tryHint',
    paused
      ? 'Resume controls to use the keyboard.'
      : padGuide.label('Select with A or RT, or press X.')
  );
}
window.receive = (d) => {
  if (d.guideTest) {
    toast(d.guideTest);
    return;
  }
  if (!d.status) return;
  lastStatus = null;
  if (d.family && d.family !== knownFamily) layout(d.family);
  if (!!d.typing !== wasTyping) {
    wasTyping = !!d.typing;
    guide(wasTyping);
  }
  lastStatus = d;
  paintStatus();
};
// Reapply held input after changing guides or settings, even if Pad is idle.
function paintStatus() {
  const d = lastStatus;
  if (!d) return;
  const { connected, buttons } = d;
  connectionState(d);
  tell(
    '#state',
    connected ? (d.device || padGuide.title()) + ' · ' + Number(d.slot || 1) : 'No device'
  );
  $('#state').title = d.device || '';
  if ($('#detected'))
    $('#detected').textContent = connected
      ? 'Detected · ' + (d.device || padGuide.title())
      : 'Waiting for a controller';
  tell('#battery', d.battery ? 'Power · ' + d.battery : '');
  tell(
    '#live',
    connected
      ? buttons
        ? 'Button pressed'
        : Math.max(Math.abs(d.x), Math.abs(d.y), Math.abs(d.rx), Math.abs(d.ry)) > liveDeadZone
          ? 'Stick moving'
          : 'No input'
      : '—'
  );
  $$('[data-k]').forEach((b) => b.classList.toggle('lit', !!(+b.dataset.k & buttons)));
  $('#ls').setAttribute('transform', `translate(${d.x * 10} ${-d.y * 10})`);
  $('#rs').setAttribute('transform', `translate(${d.rx * 10} ${-d.ry * 10})`);
}
api('init').then(({ settings, startup, version, guideKey, gameBar, pauseGames }) => {
  $('footer span').textContent = 'v' + version + '  ·  ' + $('footer span').textContent;
  const defaults = {
    batteryAlerts: true,
    guideLogo: true,
    guideCombo: 'rb',
    family: 'auto',
    speed: 1150,
    dead: 21,
    size: 100,
    scroll: 14,
    auto: true,
    guard: true,
    fullscreen: true,
  };
  let s = { ...defaults, ...settings };
  liveDeadZone = s.dead / 100;
  const options = [
    [
      'batteryAlerts',
      'Low battery alerts',
      'Show a silent alert for four seconds at 20% and 10%, or when the controller reports low or critical.',
    ],
    [
      'auto',
      'Automatic QWERTY',
      'Open on a controller click in a text field. Mouse clicks stay separate.',
    ],
    ['guard', 'Game mode', 'Pause mappings for emulators and games launched in Vibe.'],
    [
      'fullscreen',
      'Protect full-screen apps',
      'Extend game mode to borderless full-screen windows.',
    ],
    ['speed', 'Pointer speed', 'Pixels per second at full tilt.', 300, 2800, 50],
    ['dead', 'Stick dead zone', 'Increase if the pointer drifts.', 8, 45, 1],
    ['scroll', 'Scroll speed', 'Wheel steps per second.', 3, 35, 1],
    ['size', 'Keyboard size', 'Percentage of the standard width.', 80, 125, 5],
    [
      'startup',
      'Start with Windows',
      'Detect controllers in the background, even with Hub closed.',
    ],
  ];
  // The bridge writes the whole settings object. Build each request from the
  // last acknowledged values so a failed edit cannot leak into a later save.
  let writes = Promise.resolve();
  const pending = new WeakSet();
  const refreshControls = [];
  function enqueue(work) {
    writes = writes.then(work).catch((err) => toast(err.message));
    return writes;
  }
  function bindButton(button, work) {
    button.onclick = () => {
      if (pending.has(button)) return;
      pending.add(button);
      button.setAttribute('aria-busy', 'true');
      return enqueue(async () => {
        try {
          await work();
        } finally {
          pending.delete(button);
          button.setAttribute('aria-busy', 'false');
        }
      });
    };
  }
  async function saveField(id, value) {
    await api('save', { v: { ...s, [id]: value } });
    s[id] = value;
    if (id === 'dead') {
      liveDeadZone = value / 100;
      paintStatus();
    }
  }
  function bindValue(id, range = false) {
    const el = $('#' + id);
    let revision = 0;
    function render() {
      el.value = s[id];
      if (range) el.nextSibling.textContent = el.value;
    }
    render();
    refreshControls.push(render);
    if (range)
      el.oninput = () => {
        revision++;
        el.nextSibling.textContent = el.value;
      };
    el.onchange = () => {
      const value = range ? +el.value : el.value,
        edit = ++revision;
      return enqueue(async () => {
        try {
          await saveField(id, value);
        } finally {
          if (edit === revision) render();
        }
        if (id === 'family' && value !== 'auto') layout(value);
      });
    };
  }
  function draw() {
    $('.settings').innerHTML =
      `<div class="row"><div class="grow"><h3>Controller labels</h3><small id="detected">Detecting your controller…</small><small>Choose a layout if an adapter hides the model. Button positions stay the same.</small></div><select id="family" aria-label="Controller labels"><option value="auto">Automatic</option><option value="xbox">Xbox</option><option value="ps">PlayStation</option><option value="switch">Nintendo Switch</option></select></div>` +
      options
        .map(
          ([id, title, sub, min, max, step]) =>
            `<div class="row"><div class="grow"><h3>${title}</h3><small>${sub}</small></div>${min ? `<input type="range" aria-label="${title}" min="${min}" max="${max}" step="${step}" value="${s[id]}" id="${id}"><b>${s[id]}</b>` : `<button class="switch ${(id == 'startup' ? startup : s[id]) ? 'on' : ''}" aria-label="${title}" id="${id}"></button>`}</div>`
        )
        .join('') +
      '<button style="margin-top:1rem" id="reset">Restore control defaults</button>';
    if (typeof guideKey === 'boolean') {
      $('#openGuide').hidden = false;
      $('.settings').insertAdjacentHTML(
        'afterbegin',
        `<div class="row wrap"><div class="grow"><h3>Xbox button opens Vibe Guide</h3><small>Also applies to PS and Home. ${guideKey ? 'Ctrl + Alt + G still works.' : 'Keyboard shortcut unavailable.'} Hold the fallback for 0.6 seconds.</small><small id="logoStatus" aria-live="polite"></small></div>
    <button id="testLogo">Test button</button><button id="logoToggle" role="switch" aria-label="Xbox button opens Vibe Guide" class="switch"></button></div>
    <div class="row"><div class="grow"><h3>Fallback shortcut</h3><small>Use this if Windows or Steam opens first.</small></div><select id="guideCombo" aria-label="Fallback shortcut">${[
      ['rb', 'View + RB'],
      ['lb', 'View + LB'],
      ['y', 'View + Y'],
      ['off', 'Off'],
    ]
      .map(([k, t]) => ' <option value="' + k + '" data-padkey="' + esc(t) + '">' + esc(padGuide.label(t)) + '</option>')
      .join('')}</select></div>`
      );
      $('#logoToggle')
        .closest('.row')
        .insertAdjacentHTML(
          'afterend',
          `<div class="row wrap"><div class="grow"><h3>Xbox button opens Game Bar</h3><small>Turn this off to use Vibe Guide. Applies to your Windows account. Win + G still works.</small><small id="barStatus" aria-live="polite"></small></div><button id="barSettings">Windows settings</button><button id="barSwitch" role="switch" aria-label="Xbox button opens Game Bar" class="switch"></button></div>`
        );
      const bar = $('#barSwitch');
      function renderBar(value) {
        if (!bar.isConnected) return;
        gameBar = value;
        const enabled = value === 'on' || value === 'default';
        bar.classList.toggle('on', enabled);
        bar.setAttribute('aria-checked', String(enabled));
        bar.disabled = value === 'unknown';
        tell(
          '#barStatus',
          {
            on: 'On',
            off: 'Off',
            default: 'Windows default · On',
            unknown: 'Check Windows settings',
          }[value]
        );
      }
      renderBar(gameBar);
      $('#barSettings').onclick = () => api('gameBarSettings');
      bindButton(bar, async () => {
        renderBar(await api('gameBar', { mode: gameBar === 'off' ? 'on' : 'off' }));
        toast('Saved. If the Xbox button hasn’t changed, sign out and back in.');
      });
      bar
        .closest('.row')
        .insertAdjacentHTML(
          'afterend',
          `<div class="row"><div class="grow"><h3>Pause game in Guide</h3><small>Pause supported offline emulator sessions in the Guide and while controlling a full-screen or corner player on Windows 11. Choose Control game to resume. Turn off before online play. RetroArch, Dolphin and mGBA apply this setting at next launch.</small></div><button id="pauseGames" role="switch" aria-label="Pause game in Guide" class="switch"></button></div>`
        );
      const hold = $('#pauseGames');
      function renderPause(value) {
        pauseGames = !!value;
        hold.classList.toggle('on', pauseGames);
        hold.setAttribute('aria-checked', String(pauseGames));
      }
      renderPause(pauseGames);
      bindButton(hold, async () => {
        renderPause(await api('pauseGames', { enabled: !pauseGames }));
        toast(
          pauseGames
            ? 'Automatic pause on for supported games.'
            : 'Automatic pause off for the next Guide or emulator launch.'
        );
      });
      const logo = $('#logoToggle');
      function renderLogo(value) {
        if (!logo.isConnected) return;
        s.guideLogo = !!value;
        logo.classList.toggle('on', s.guideLogo);
        logo.setAttribute('aria-checked', String(s.guideLogo));
        tell('#logoStatus', s.guideLogo ? 'On' : 'Off');
      }
      renderLogo(s.guideLogo);
      refreshControls.push(() => renderLogo(s.guideLogo));
      window.onfocus = () =>
        enqueue(async () => {
          const [prefs, pause] = await Promise.all([api('buttons'), api('pauseGamesState')]);
          renderBar(prefs.gameBar);
          renderLogo(prefs.guideLogo);
          renderPause(pause);
        });
      $('#testLogo').onclick = () => {
        api('testGuide');
        toast('Press the controller logo or hold the fallback within 10 seconds.');
      };
      bindButton(logo, async () => renderLogo(await api('guideLogo', { enabled: !s.guideLogo })));
      bindValue('guideCombo');
    }
    bindValue('family');
    for (const [id, , , min] of options) {
      if (min) {
        bindValue(id, true);
        continue;
      }
      const el = $('#' + id);
      el.setAttribute('role', 'switch');
      function render() {
        const value = id === 'startup' ? startup : s[id];
        el.classList.toggle('on', value);
        el.setAttribute('aria-checked', String(value));
      }
      render();
      refreshControls.push(render);
      bindButton(el, async () => {
        const value = id === 'startup' ? !startup : !s[id];
        if (id === 'startup') {
          await api('startup', { v: value });
          startup = value;
        } else await saveField(id, value);
        render();
      });
    }
    const reset = $('#reset');
    bindButton(reset, async () => {
      await api('save', { v: defaults, reset: true });
      // Keep focused nodes and any queued edits alive through a slow reset.
      s = { ...defaults };
      liveDeadZone = s.dead / 100;
      paintStatus();
      refreshControls.forEach((render) => render());
    });
  }
  draw();
  paintStatus();
});
