'use strict';
const body = $('main'),
  exitRow = $('#exit'),
  q = esc;
$('#brand').innerHTML = icon('gamepad-2', 28);
$('#dismiss').innerHTML = icon('x', 20);
let s = null,
  page = 'main',
  items = [],
  pending = false,
  confirmKey = '',
  prevMarkup = '',
  typing = false;
let generation = 0,
  volumeRequest = 0;
const trail = [];
const call = (action, key = '', value = 0, extra = {}) =>
  api('guideAction', { action, key: String(key), value, ...extra });
function button(a, label, ic = '', cl = '', on = null, disabled = false, sub = '') {
  return `<button data-action="${q(a)}" class="${cl}" aria-label="${q(label)}" ${on === null ? '' : 'aria-pressed="' + on + '"'} ${disabled ? 'disabled' : ''}>${ic ? icon(ic, 18) : ''}${sub ? '<div>' + q(label) + '<small>' + q(sub) + '</small></div>' : '<span class="cut">' + q(label) + '</span>'}</button>`;
}
const row = (a, l, ic, txt = '', cl = '') => button(a, l, ic, 'big ' + cl, null, false, txt);
const heading = (a, b = '') => `<h3>${q(a)}<span>${q(b)}</span></h3>`;
const text = (t) => `<p class="sub">${q(t)}</p>`;
const tip = (t) => `<div class="note">${q(t)}</div>`;
const group = (name, ...children) => `<div class="${name}">${children.join('')}</div>`;
function sound(k, label) {
  const t = s.audio[k];
  return `<div class="sound"><button class="round" data-action="mute:${k}" aria-pressed="${t.muted}" aria-label="${t.muted ? 'Unmute' : 'Mute'} ${q(label)}" ${t.available ? '' : 'disabled'}>${icon(t.muted || !t.available ? 'volume-x' : 'volume-2', 17)}</button><span class="name">${q(label)}</span>${
    t.level == null
      ? '<span class="dim">' +
        (t.available ? (t.muted ? 'Muted' : 'Mute available') : 'No separate audio') +
        '</span>'
      : `<input type="range" data-action="level:${k}" aria-label="${q(label)} level" min="0" max="100" step="1" value="${t.level}"><b>${t.mixed ? 'Mixed' : t.muted ? 'Muted' : t.level + '%'}</b>`
  }</div>`;
}
function inputModes() {
  if (typeof s.mouseControl !== 'boolean') return '';
  const reason = {
    Disconnected: 'Connect a controller, then center both sticks.',
    Paused: 'Desktop controls are paused. Resume in Vibe Pad.',
    NoWindow: 'Windows is switching apps. Release the controls.',
    Game: 'Game input is protected. Switch to the pop-up first.',
    Reserved: 'The game has control. Select the player to switch.',
    Fullscreen: 'Full screen detected. Use mouse control for an app.',
    Popup: 'Pop-up over full screen. Use mouse control to click it.',
    Neutral: 'Release all buttons and center both sticks.',
    Keyboard: 'The on-screen keyboard had control.',
    Picker: 'The file picker has its own controls.',
    MoveFailed: 'Windows refused pointer movement. Check the active window.',
    Hub: 'VibeHub navigation',
    Media: 'Media controls',
    Desktop: s.overlayPriority ? 'Overlay priority · Mouse only on desktop' : 'Desktop pointer',
    Mouse: s.mouseControl
      ? 'Left stick moves · ' +
        (padGuide.label?.('A') || 'A') +
        ' clicks · ' +
        (padGuide.label?.('B') || 'B') +
        ' right-clicks'
      : 'Move the left stick first, then press ' +
        (padGuide.label?.('A') || 'A') +
        ' to click in the pop-up.',
  };
  const info = reason[s.padRoute] || 'Waiting for Vibe Pad';
  return group(
    'inputModes',
    group(
      'grid',
      button('controls:app', 'App control', 'gamepad-2', '', !s.mouseControl),
      button('controls:mouse', 'Mouse control', 'mouse-pointer-2', '', s.mouseControl)
    ),
    '<p class="sub" role="status">' + q(info) + '</p>'
  );
}
function priorityRow() {
  return typeof s.overlayPriority === 'boolean'
    ? row('priorityOptions', 'Overlay priority', 'mouse-pointer-2',
        (s.overlayPriority ? 'On' : 'Off') + ' · Mouse and Windows navigation')
    : '';
}
function home() {
  const windowControls = group(
    'flex block window-controls',
    s.active && !s.game ? button('home', 'VibeHub', 'house') : '',
    s.trayHidden === undefined
      ? button('minimizeHub', 'Minimize Hub', 'minus')
      : s.trayHidden
        ? ''
        : button('trayHub', 'Hide Hub in tray', 'minus')
  );
  if (!s.active)
    return (
      text('Choose a player in VibeHub to see games, services and chat.') +
      row('home', 'Choose player', 'users', '', 'cta') +
      row('xboxOptions', 'Xbox button', 'gamepad-2', 'Vibe Guide and Windows Game Bar shortcuts') +
      row(
        'pauseOptions',
        'Pause game in Guide',
        'pause',
        s.pauseGames ? 'On · Supported offline games' : 'Off'
      ) +
      priorityRow() +
      system() +
      windowControls
    );
  const g = s.audio.game,
    m = s.audio.media,
    can = g.available && m.available,
    video = s.picture === 'video' || s.picture === 'game';
  const v = s.videoName || 'Media',
    name = s.mediaName === 'Video' ? 'Media' : s.mediaName;
  const preset =
    can && !g.mixed && !m.mixed
      ? g.muted
        ? m.muted
          ? ''
          : 'media'
        : m.muted
          ? 'game'
          : 'both'
      : '';
  const paired = video && s.game && s.video && !s.parked;
  const action = paired ? 'swap' : s.video ? 'pinVideo' : 'services';
  const control = paired
    ? heading('Controller', 'Choose what to control') +
      group(
        'grid controlPair block',
        button(
          'game',
          'Control game',
          'gamepad-2',
          'big',
          s.control === 'game',
          false,
          s.picture === 'game' ? 'Corner' : 'Main screen'
        ),
        button(
          'video',
          'Control ' + v,
          'monitor-play',
          'big',
          s.control === 'video',
          false,
          s.picture === 'video' ? 'Corner' : 'Main screen'
        )
      ) +
      (s.emulatorPause && s.gamePaused && s.pauseForVideo
        ? text(
            'The emulator stays paused while you control ' + v + '. Choose Control game to resume.'
          )
        : s.emulatorPause && !s.gamePaused
          ? text(
              'The emulator can still read your controller. Pause it before controlling ' + v + '.'
            )
          : !s.emulatorPause && !s.checkpoint
                  ? text(
                      'If the game still responds in the background, pause in-game before controlling the player.'
                    )
                  : '')
    : '';
  let content = group(
    'trio',
    button(s.video ? 'videoOptions' : 'services', s.video ? v : 'Video', 'monitor-play', '', video),
    button(
      'discordOptions',
      'Discord',
      'headphones',
      '',
      s.picture === 'chat' || s.picture === 'voice'
    ),
    button('music', 'Music', 'music', '', s.picture === 'music')
  );
  content += group(
    'flex block',
    button(
      action,
      action === 'swap' ? 'Swap views' : action === 'pinVideo' ? 'Play in corner' : 'Add picture',
      action === 'swap' ? 'arrow-right-left' : 'picture-in-picture-2',
      'cta'
    ),
    button('size', ['Small', 'Medium', 'Large'][s.size], 'scaling'),
    button(
      'hide',
      s.picture === 'hidden' ? 'Show' : 'Hide',
      s.picture === 'hidden' ? 'eye' : 'eye-off',
      '',
      null,
      s.picture === 'none'
    )
  );
  content +=
    heading('Preferred corner', ['Small', 'Medium', 'Large'][s.size] + ' · ' + s.display) +
    group(
      'corners',
      ...[3, 0, 2, 1].map(
        (i) =>
          `<button data-action="corner:${i}" aria-pressed="${s.corner === i}"><i aria-hidden="true"></i>${['Top right', 'Bottom right', 'Bottom left', 'Top left'][i]}</button>`
      )
    );
  if (s.game && s.video) {
    const unavailable = s.grayjayState === 'idle' || s.grayjayState === 'unknown';
    const pause = s.grayjayState === 'playing' || s.grayjayState === 'waiting';
    const label = pause
      ? 'Pause video'
      : s.grayjayState === 'paused'
        ? 'Play video'
        : 'Play / pause';
    content +=
      heading('Play and watch', s.pref ? 'Saved for this game' : 'This display') +
      group(
        'flex block',
        button(
          'smart',
          s.side === false ? 'Use side space' : 'Side space on',
          'scaling',
          '',
          s.side !== false
        ),
        button('balance', s.cap ? 'Game cap ' + s.cap + '%' : 'Auto mix off', 'volume-2')
      ) +
      group(
        'flex block',
        s.managed && !s.input
          ? button('togglePlayback', label, pause ? 'pause' : 'play', '', null, unavailable)
          : '',
        video && s.managed && s.tracked && !s.parked
          ? button('pausePair', 'Park both', 'house', '', null, unavailable)
          : ''
      ) +
      (unavailable
        ? text('Open a video in Grayjay to use playback controls.')
        : s.tracked
          ? text(
              !s.stickShortcuts
                ? 'Use the Guide to change the picture. Both sticks stay with the game.'
                : s.input
                  ? 'Hold the right stick button. Tilt left to move, right to resize or down to hide. Use the Shield remote for playback.'
                  : 'Hold the right stick button. Tilt left to move, right to resize, up to play or pause, down to hide or show.'
            )
          : '') +
      (video && s.managed && s.tracked
        ? text('Park both keeps the game open. Choose Resume both in the library to return.')
        : '');
  }
  content +=
    heading('Listen to', g.muted && m.muted ? 'Both muted' : 'Chat stays separate') +
    group(
      'trio',
      ...['game', 'both', 'media'].map((k, i) =>
        button('preset:' + k, ['Game only', 'Both', name + ' only'][i], '', '', preset === k, !can)
      )
    );
  content += sound('game', 'Game') + sound('media', name) + sound('discord', 'Discord');
  if (!can)
    content += text(
      'Start playback to enable separate sound. Shared audio stays under the app’s own controls.'
    );
  if (!paired)
    content += group(
      'flex block',
      button(
        s.game ? 'game' : s.video ? 'games' : 'pickGame',
        s.game ? 'Control game' : s.video ? 'Play a game' : 'Select game',
        'gamepad-2'
      ),
      button(
        s.video ? 'video' : 'services',
        s.video ? 'Control ' + v : 'Open media',
        'monitor-play'
      )
    );
  content +=
    group(
      'flex block',
      button('outputs', 'Audio outputs', 'headphones'),
      button('more', 'More', 'settings-2')
    ) + windowControls;
  const session = s.game
    ? heading(s.gameName || 'Game', s.gamePaused ? 'Paused' : '') +
      row('home', 'Return to Hub', 'house', 'Leave the game running') +
      row(
        'askGame',
        s.checkpoint && !s.video
          ? 'Save & return to Hub'
          : video
            ? 'Quit game'
            : 'Quit game & return to Hub',
        'square',
        s.checkpoint ? 'Create a checkpoint before closing' : 'Save in the game first'
      )
    : '';
  return (
    control +
    session +
    heading(
      'Picture in picture',
      s.parked
        ? 'Layout parked'
        : s.picture === 'game'
          ? 'Game in corner'
          : s.picture === 'video'
            ? v + ' in corner'
            : ''
    ) +
    content.replace('class="trio"', 'class="trio block"')
  );
}
function system() {
  return (
    heading('System volume') +
    group(
      'trio block',
      button('system:down', 'Lower', 'volume-1'),
      button('system:up', 'Raise', 'volume-2'),
      button('system:mute', 'Mute', 'volume-x')
    ) +
    group(
      'flex block',
      button('mixer', 'Windows mixer', 'volume-2'),
      button('pad', 'Vibe Pad', 'gamepad-2')
    )
  );
}
function routes() {
  const devices = s.outputs.devices,
    def = devices.find((d) => d.primary);
  const section = (k, label) => {
    const t = s.outputs[k],
      a = s.audio[k],
      isOff = a.available && a.muted;
    const match = devices.find((d) => d.id.toLowerCase() === t.saved?.toLowerCase());
    const option = (id, name, sub, active, off = false) =>
      button(
        'output:' + k + ':' + id,
        name,
        id === 'none' ? 'volume-x' : id === 'default' ? 'monitor-play' : 'headphones',
        'big route',
        active,
        off,
        sub
      );
    let part = heading(label, isOff ? 'Muted' : t.ready ? '' : 'Start playback');
    if (!t.ready) {
      part += text(
        'Start audio in this app to choose a device. If the app shares audio, use its settings.'
      );
    } else {
      if (t.actual && !isOff) part += text('Playing on ' + t.actual);
      if (t.saved && !match) part += tip('Saved device disconnected. Choose an available output.');
      const expected = t.saved ? match : def;
      if (expected && t.actual && expected.name !== t.actual && !isOff)
        part += tip('Waiting for the app to switch. Resume playback or reopen the app if needed.');
      part += option(
        'default',
        'Windows default',
        def?.name || 'Follow Windows',
        !isOff && !t.saved
      );
      part += devices
        .map((d) =>
          option(d.id, d.name, d.primary ? 'Current system output' : '', !isOff && match === d)
        )
        .join('');
    }
    part += option('none', 'None', 'Mute this source', isOff, !a.available);
    if (isOff && !t.ready) part += row('mute:' + k, 'Unmute', 'volume-2');
    return part;
  };
  return (
    text(
      'Choose a device for each source. Windows remembers it for the whole app, including other windows. None mutes this session.'
    ) +
    section('game', 'Game') +
    section('media', s.mediaName || 'Media') +
    (s.chat || s.audio.discord.available || s.picture === 'voice'
      ? section('discord', 'Discord')
      : '') +
    heading('Troubleshooting') +
    row('mixer', 'Windows mixer', 'settings-2', 'For apps that manage their own output')
  );
}
function subPage() {
  const m = s.music,
    v = s.videoName;
  let title = '',
    content = '';
  switch (page) {
    case 'outputs':
      title = 'Audio outputs';
      content = routes();
      break;
    case 'priorityOptions': {
      title = 'Overlay priority';
      const mode = s.controllerNavigation;
      const state = { on: 'On', off: 'Off', default: 'Default · On' }[mode];
      content =
        heading('Overlay priority', s.overlayPriority ? 'On' : 'Off') +
        group('flex block',
          button('overlayPriority:off', 'Off', '', '', !s.overlayPriority),
          button('overlayPriority:on', 'On', '', '', s.overlayPriority)) +
        text('Keep the Guide above desktop apps. Use the controller as a mouse on the desktop without sending keyboard shortcuts. Games and media keep their own controls.') +
        text('Windows may block input in administrator windows or exclusive full screen.') +
        heading('Windows controller navigation', state || 'Unavailable') +
        text('If moving the pointer also changes the highlighted setting, turn Windows navigation off. This affects all users, even after Pad closes.') +
        (state ? group('trio block', ...['off', 'on', 'default'].map((key, i) =>
          button('askNavigation:' + key, ['Off', 'On', 'Default'][i], '', '', mode === key)))
          : tip('Windows navigation settings are unavailable on this PC.')) +
        text('Apps that read the controller directly can still respond.');
      break;
    }
    case 'askNavigation': {
      title = 'Windows navigation';
      const [before, target] = confirmKey.split('/');
      const change = target === 'off' ? 'Turn off navigation' :
        target === 'on' ? 'Turn on navigation' : 'Restore Windows default';
      content =
        heading(change) +
        tip('This changes controller navigation for everyone on this PC and requires administrator approval.') +
        text(target === 'off'
          ? 'Windows will stop turning gamepad input into navigation keys in supported apps. Use Pad for mouse clicks.'
          : 'Supported Windows apps can respond to the controller and the mouse at the same time.') +
        text('Save your work before restarting Windows if the change does not take effect.') +
        row('back', 'Cancel', 'arrow-left') +
        (s.controllerNavigation === before
          ? row('applyNavigation', change, 'settings-2', 'Apply to all Windows users', 'cta')
          : tip('The Windows setting changed. Go back to review it.'));
      break;
    }
    case 'pauseOptions':
      title = 'Pause game in Guide';
      content =
        heading('Automatic pause', s.pauseGames ? 'On' : 'Off') +
        group(
          'flex block',
          button('pauseGames:off', 'Off', '', '', !s.pauseGames),
          button('pauseGames:on', 'On', '', '', s.pauseGames)
        ) +
        text(
          'On Windows 11, VibeHub pauses supported offline emulator sessions in the Guide and while you control a video. Choose Control game to resume.'
        ) +
        tip('Turn off before online play. Pausing can cause stutter or disconnects.') +
        text(
          'RetroArch, Dolphin and mGBA also read this setting at launch. In RetroArch with an Xbox controller, use F1 for Quick Menu when the logo opens Vibe Guide.'
        );
      break;
    case 'xboxOptions': {
      title = 'Xbox button';
      const state = {
        off: 'Off',
        on: 'On',
        default: 'Windows default · On',
        unknown: 'Check Windows settings',
      }[s.gameBar];
      content =
        heading('Open Vibe Guide', s.guideLogo ? 'On' : 'Off') +
        group(
          'flex block',
          button('guideLogo:off', 'Off', '', '', !s.guideLogo),
          button('guideLogo:on', 'On', '', '', s.guideLogo)
        ) +
        text(
          'Also applies to PS and Home. Use Back to close the Guide. Ctrl + Alt + G works separately.'
        ) +
        heading('Open Game Bar', state) +
        text(
          'Turn off to keep the Microsoft menu closed. Applies to this Windows account. Win + G still works.'
        ) +
        (s.gameBar === 'unknown'
          ? ''
          : group(
              'trio block',
              ...['off', 'on', 'default'].map((k, i) =>
                button('gameBar:' + k, ['Off', 'On', 'Default'][i], '', '', s.gameBar === k)
              )
            )) +
        text('If Windows still opens Game Bar, sign out and back in after saving your game.') +
        row('gameBarSettings', 'Windows Game Bar settings', 'settings-2') +
        row('pad', 'Vibe Pad', 'gamepad-2', 'Test the logo button or change the fallback shortcut');
      break;
    }
    case 'more':
      title = 'Windows & sound';
      content =
        row(
          'pickGame',
          'Select game',
          'gamepad-2',
          s.game ? s.gameName : 'Choose a running game window'
        ) +
        (s.managed
          ? ''
          : row(
              'pickVideo',
              'Select video window',
              'monitor-play',
              s.video ? v : 'Use an open player'
            )) +
        row(
          'xboxOptions',
          'Xbox button',
          'gamepad-2',
          'Guide ' +
            (s.guideLogo ? 'on' : 'off') +
            ' · Game Bar ' +
            { on: 'on', off: 'off', default: 'default', unknown: 'unavailable' }[s.gameBar]
        ) +
        row(
          'pauseOptions',
          'Pause game in Guide',
          'pause',
          s.pauseGames ? 'On · Supported offline games' : 'Off'
        ) +
        priorityRow() +
        (s.stickShortcuts === undefined
          ? ''
          : row(
              'stickShortcuts',
              'In-game PiP shortcuts',
              'gamepad-2',
              s.stickShortcuts
                ? 'On · Hold and tilt the right stick'
                : 'Off · Use the Guide for playback and layout'
            )) +
        row(
          'outputs',
          'Audio outputs',
          'headphones',
          'Choose speakers, a headset or silence for each app'
        ) +
        row('restore', 'Restore volume and mute', 'volume-2', 'Keep saved output devices') +
        row(
          'release',
          'End picture in picture',
          'square',
          'Restore window sizes and sound. Leave apps running.'
        ) +
        system() +
        text(
          'Some games still read input in the background. Pause in-game before navigating. Use windowed or borderless mode if the panel is hidden.'
        );
      break;
    case 'services':
      title = 'Add picture';
      content =
        text(
          'Choose a service. Select what to watch, then open Guide again and choose Play in corner.'
        ) +
        row('pickVideo', 'Choose an open window', 'monitor-play') +
        items
          .map((a) =>
            row(
              'launch:' + a.id,
              a.name,
              'play',
              a.id.startsWith('preset:') ? 'Add to Media and open' : ''
            )
          )
          .join('');
      break;
    case 'videoOptions':
      title = v;
      content =
        row(
          'pinVideo',
          'Play in corner',
          'picture-in-picture-2',
          s.game ? 'Return control to the game' : 'Keep watching over other apps',
          'cta'
        ) +
        (s.managed && !s.input
          ? row('togglePlayback', 'Play / pause', 'play', 'Keep the Guide open')
          : '') +
        (s.canSeek
          ? group(
              'flex block',
              button('seek:back', 'Back 10s', 'rewind'),
              button('seek:next', 'Forward 10s', 'fast-forward')
            )
          : '') +
        row('video', 'Control ' + v, 'monitor-play') +
        (s.game
          ? row('large', 'Make video large', 'maximize', 'Play the game in the corner')
          : '') +
        (s.managed
          ? row(
              'serviceControls',
              'Media controls',
              'play',
              s.input
                ? 'Return to the Shield or close the input'
                : 'Play, seek and browser controls'
            )
          : row('pickVideo', 'Choose another window', 'monitor-play')) +
        row('askVideo', 'Close ' + v, 'x', '', 'danger');
      break;
    case 'discordOptions':
      title = 'Discord';
      content =
        sound('discord', 'Discord') +
        text('The speaker controls what you hear. Use Discord for microphone mute and deafen.') +
        row('discord', 'Open Discord', 'headphones') +
        row(
          'pickDiscord',
          'Choose a Discord window',
          'monitor-play',
          'Select a call pop-out to place in the corner'
        ) +
        (s.chat
          ? row('pinChat', 'Show Discord in corner', 'picture-in-picture-2') +
            row('chat', 'Control Discord', 'headphones')
          : '') +
        row('voice', 'Compact audio panel', 'volume-2', 'Show Discord volume over the game');
      break;
    case 'music':
      title = 'Music';
      if (m.selected) {
        content =
          `<div class="track">${m.art ? '<img alt="" src="data:image/png;base64,' + q(m.art) + '">' : icon('music', 32)}<div><strong class="cut">${q(m.title || m.name)}</strong><small class="cut">${q(m.artist || m.name)}</small></div></div>` +
          group(
            'trio block',
            button('transport:prev', 'Previous', 'skip-back', '', null, !m.prev),
            button(
              'transport:toggle',
              m.playing ? 'Pause' : 'Play',
              m.playing ? 'pause' : 'play',
              '',
              null,
              !m.play
            ),
            button('transport:next', 'Next', 'skip-forward', '', null, !m.next)
          ) +
          group('flex block', button('mini', 'Show mini player', 'music', 'cta'));
      }
      content +=
        heading('Windows players') +
        (m.sessions.length
          ? m.sessions
              .map((t, i) =>
                row(
                  'session:' + t.key,
                  t.name +
                    (m.sessions.filter((x) => x.name === t.name).length > 1 ? ' · ' + (i + 1) : ''),
                  m.selected === t.key ? 'check' : 'music'
                )
              )
              .join('')
          : text(
              'Start a song in Spotify, TIDAL or another app that shares playback controls with Windows.'
            )) +
        (s.managed
          ? row('video', 'Open ' + v, 'monitor-play')
          : group(
              'flex block',
              button('launch:preset:Spotify', 'Spotify', 'music'),
              button('launch:preset:TIDAL', 'TIDAL', 'music')
            ));
      break;
    case 'pickDiscord':
    case 'pickGame':
    case 'pickVideo':
      title =
        page === 'pickGame'
          ? 'Game window'
          : page === 'pickVideo'
            ? 'Video window'
            : 'Discord window';
      content =
        text('Select the exact window to use. Its position and size may change.') +
        items.map((w) => row('window:' + w.key, w.name, 'monitor-play', w.title)).join('') +
        (items.length ? '' : tip('No eligible windows. Open the app and refresh.')) +
        row(page, 'Refresh list', 'refresh-cw');
      break;
    case 'askDolphinQuit':
      title = 'Quit without a checkpoint?';
      content =
        tip('Dolphin will close without a new VibeHub checkpoint. Unsaved progress will be lost.') +
        row('back', 'Cancel', 'arrow-left') +
        row('closeGame', 'I saved in-game · Quit Dolphin', 'x', 'Request a normal exit', 'danger');
      break;
    case 'askGame':
    case 'askVideo': {
      const game = page === 'askGame',
        snapshot = game && s.checkpoint,
        paired = s.video && s.picture !== 'none' && !s.parked;
      title = 'Close ' + (game ? s.gameName : v) + '?';
      content =
        tip(
          game
            ? snapshot
              ? 'VibeHub will verify a fresh checkpoint before asking the game to close.'
              : 'Save in the game before closing. This game does not support a verified automatic snapshot.'
            : 'This closes the selected media window. Other tabs in that window may also close.'
        ) +
        row('back', 'Cancel', 'arrow-left') +
        (snapshot
          ? row(
              'snapshot',
              paired ? 'Save snapshot & close' : 'Save & return to Hub',
              'archive',
              'Load state from Home to resume',
              'cta'
            )
          : '') +
        (game && s.tracked && !s.video
          ? row('park', 'Keep running & return', 'house', 'Resume later while the game stays open')
          : '') +
        (snapshot && s.dolphin
          ? row(
              'askDolphinQuit',
              'Quit without a checkpoint',
              'x',
              'Save in the game first',
              'danger'
            )
          : '') +
        (!snapshot
          ? row(
              game ? 'closeGame' : 'closeVideo',
              game
                ? paired
                  ? 'I saved · Quit game'
                  : 'I saved · Quit & return to Hub'
                : 'Close ' + v,
              'x',
              game
                ? paired
                  ? 'Keep the video open'
                  : 'Request a normal game exit'
                : s.game
                  ? 'Keep the game running'
                  : 'Return to VibeHub',
              'danger'
            )
          : '');
      break;
    }
  }
  return (
    `<h2>${button('back', 'Back', 'arrow-left')}<span class="cut">${q(title)}</span></h2>` + content
  );
}
function renderPower(level) {
  const el = $('#padPower');
  const labels = {
    Empty: 'Critical',
    Low: 'Low',
    Medium: 'Medium',
    Full: 'Full',
    USB: 'Wired',
    Unknown: 'Unknown',
  };
  const pct = /^(?:100|[1-9]?\d)%$/.test(level) ? parseInt(level, 10) : null;
  if (pct === null && !Object.hasOwn(labels, level)) {
    el.hidden = true;
    delete el.dataset.value;
    return;
  }
  if (el.dataset.value === level) return;
  el.hidden = false;
  el.dataset.value = level;
  el.dataset.level =
    pct === null ? level : pct <= 10 ? 'Empty' : pct <= 20 ? 'Low' : pct >= 75 ? 'Full' : 'Medium';
  if (pct === null) el.style.removeProperty('--empty');
  else el.style.setProperty('--empty', 90 - pct * 0.8 + '%');
  const label = pct === null ? labels[level] : pct + '%';
  el.innerHTML = '<i aria-hidden="true"></i>' + label;
  el.title = 'Controller battery · ' + label;
  el.setAttribute('role', 'img');
  el.setAttribute('aria-label', el.title);
}
// Distinguish several buttons that open the same page, including the fixed Close row.
function locationInGuide(action = document.activeElement.dataset?.action) {
  const matches = $$('[data-action]').filter((el) => el.dataset.action === action);
  return {
    page,
    items,
    confirmKey,
    action,
    index: Math.max(0, matches.indexOf(document.activeElement)),
    scroll: body.scrollTop,
  };
}
function visit(next, list = [], from = next) {
  if (next !== page) trail.push(locationInGuide(from));
  page = next;
  items = list;
  if (next === 'askNavigation') confirmKey = s.controllerNavigation + '/' + list[0];
  if (next === 'askGame') confirmKey = s.game;
  if (next === 'askVideo') confirmKey = s.video;
  paint(true);
}
function returnToParent() {
  const parent = trail.pop();
  page = parent?.page || 'main';
  items = parent?.items || [];
  confirmKey = parent?.confirmKey || '';
  paint(true, parent);
}
function resetGuide() {
  trail.length = 0;
  page = 'main';
  items = [];
  confirmKey = '';
}
function paint(reset = false, restore = null) {
  if (!s || typing) return;
  padGuide.set(s.family);
  renderPower(s.power);
  let html =
    (s.warning ? tip(s.warning) : '') + (page === 'main' ? inputModes() + home() : subPage());
  const close =
    page === 'main' && s.active && s.video ? button('askVideo', 'Close ' + s.videoName, 'x') : '';
  const footer =
    ctrl('A', 'Select') +
    ctrl('B', 'Back') +
    '<span class="cut">' +
    (s.emulatorPause
      ? s.gamePaused
        ? 'Emulator paused'
        : 'Emulator running'
      : 'Return to ' + q(s.target)) +
    '</span>';
  if (!reset && html + close + footer === prevMarkup) return;
  prevMarkup = html + close + footer;
  const old = document.activeElement;
  const {
    action: anchor,
    index,
    scroll: y,
  } = restore || (!reset && locationInGuide()) || { index: 0, scroll: 0 };
  body.innerHTML = html;
  exitRow.innerHTML = close;
  $('footer').innerHTML = footer;
  body.scrollTop = y;
  if (!reset && old.id === 'dismiss') return;
  const anchors = $$('[data-action]').filter((b) => b.dataset.action === anchor && !b.disabled);
  const mode =
    page === 'main' &&
    (s.mouseControl
      ? 'app'
      : ['Popup', 'Fullscreen', 'MoveFailed'].includes(s.padRoute)
        ? 'mouse'
        : '');
  const target =
    anchors[index] ||
    anchors[0] ||
    (mode && $('main button[data-action="controls:' + mode + '"]')) ||
    (page === 'main' &&
      s.game &&
      ($('main .controlPair button[aria-pressed=true]') ||
        $('main .controlPair button') ||
        $('main button[data-action=home]'))) ||
    $('main button.cta:not(:disabled):not(.danger)') ||
    $('main button:not(:disabled)');
  const first = page.startsWith('ask') && !anchor ? $('main button[data-action=back]') : target;
  first?.focus({ preventScroll: true });
  if (first?.parentElement === exitRow && reset) body.scrollTop = body.scrollHeight;
  if (reset) first?.scrollIntoView({ block: 'nearest' });
}
async function act(a) {
  if (!s || pending) return;
  const sep = a.indexOf(':'),
    kind = sep < 0 ? a : a.slice(0, sep),
    k = sep < 0 ? '' : a.slice(sep + 1);
  const opened = generation;
  // Replies may arrive after the panel was closed and opened for a different game.
  const request = async (...args) => {
    const result = await call(...args);
    if (opened !== generation) throw Error('Guide reopened');
    return result;
  };
  let response;
  pending = true;
  try {
    if (a === 'askDolphinQuit') {
      if (page !== 'askGame' || !s.dolphin || confirmKey !== s.game)
        throw Error('Game changed. Open the Guide again.');
      return visit(a);
    }
    if (a === 'back' && page !== 'main') return returnToParent();
    if (a === 'back' || a === 'dismiss') {
      await request('dismiss');
      return;
    }
    if (a === 'stickShortcuts') {
      s = await request(a, s.stickShortcuts ? 'off' : 'on');
      paint();
      return;
    }
    if (kind === 'askNavigation' && page === 'priorityOptions') {
      if (s.controllerNavigation !== k) visit('askNavigation', [k], a);
      return;
    }
    if (a === 'applyNavigation' && page === 'askNavigation') {
      const [previous, target] = confirmKey.split('/');
      if (s.controllerNavigation !== previous) throw Error('Windows settings changed. Go back to review.');
      const updated = await request('controllerNavigation', target, 0, { previous, confirmed: true });
      if (updated) {
        s = updated;
        returnToParent();
        toast('Saved. Restart Windows if navigation has not changed.');
      }
      return;
    }
    if (kind === 'controls') {
      await request(kind, k);
      return;
    }
    if (a === 'minimizeHub' || a === 'trayHub') {
      await request(a);
      return;
    }
    if (
      [
        'pickGame',
        'pickVideo',
        'pickDiscord',
        'more',
        'xboxOptions',
        'pauseOptions',
        'priorityOptions',
        'outputs',
        'services',
        'music',
        'discordOptions',
        'videoOptions',
        'askGame',
        'askVideo',
      ].includes(a)
    ) {
      const list = a.startsWith('pick')
        ? await request('windows', a.slice(4).toLowerCase())
        : a === 'services'
          ? await request('services')
          : [];
      return visit(a, list);
    }
    let main = false;
    if (kind === 'window') {
      const role = page.slice(4).toLowerCase();
      response = await request('select', k, 0, { role });
      if (role === 'discord') response = await request('layout', 'chat');
      main = true;
    } else if (['swap', 'pinVideo', 'large', 'mini', 'voice', 'pinChat', 'hide'].includes(a)) {
      const mode = {
        swap: s.picture === 'game' ? 'video' : 'game',
        pinVideo: 'video',
        large: 'game',
        mini: 'music',
        voice: 'voice',
        pinChat: 'chat',
        hide: s.picture === 'hidden' ? s.showMode || 'video' : 'hidden',
      }[a];
      response = await request('layout', mode, 0, { play: a === 'pinVideo' });
      main = page !== 'main';
    } else if (kind === 'output') {
      const [role, device] = k.split(':');
      const source = role === 'game' ? s.game : role === 'media' ? s.mediaKey : s.chat;
      response = await request('route', role, 0, { device, source: source || '' });
    } else if (kind === 'preset' || kind === 'mute')
      response = await request('audio', k, 0, { mode: kind });
    else if (kind === 'corner' || kind === 'session') response = await request(kind, '', +k);
    else if (a === 'size') response = await request('size', '', (s.size + 1) % 3);
    else if (['game', 'video', 'chat'].includes(a))
      response = await request('focus', a, 0, { source: s[a] || '' });
    else if (['closeGame', 'closeVideo', 'snapshot', 'park'].includes(a)) {
      if (a === 'snapshot') {
        body.innerHTML =
          '<h2>Saving snapshot…</h2>' + text('Waiting for a verified save and a clean exit.');
        prevMarkup = '';
      }
      response = await request(a, confirmKey);
    } else if (kind === 'level') return;
    else {
      response = await request(kind, k);
      main = kind === 'release';
    }
    if (response) s = response;
    if (main) resetGuide();
    paint(main);
  } catch (e) {
    if (opened === generation) {
      toast(e.message);
      paint(true, kind === 'controls' ? locationInGuide(a) : null);
    }
  } finally {
    if (opened === generation) {
      pending = false;
      paint();
    }
  }
}
function nav(k) {
  if (!s || pending) return;
  if (k === 'b') return act('back');
  const el = document.activeElement;
  if (k === 'a') return el === document.body ? paint(true) : el.click();
  if (!['left', 'right', 'down', 'up'].includes(k)) return;
  const horizontal = k === 'left' || k === 'right',
    sign = k === 'left' || k === 'up' ? -1 : 1;
  if (horizontal && el.type === 'range') {
    el.value = +el.value + sign * 5;
    el.dispatchEvent(new Event('input', { bubbles: true }));
    el.dispatchEvent(new Event('change', { bubbles: true }));
    return;
  }
  // Keep the fixed header and Close action outside all scrollable rows in D-pad order.
  const coords = (e) => {
    const r = e.getBoundingClientRect();
    const offset =
      e.parentElement === exitRow
        ? body.scrollHeight - body.clientHeight - body.scrollTop
        : e.id === 'dismiss'
          ? -body.scrollTop
          : 0;
    return [r.x + r.width / 2, r.y + r.height / 2 + offset];
  };
  const [x, y] = coords(el);
  let best,
    cost = Infinity;
  for (const b of $$('button:not(:disabled),input:not(:disabled)')) {
    if (b === el || !b.getClientRects().length) continue;
    const [a, t] = coords(b),
      dy = sign * (horizontal ? a - x : t - y),
      dx = Math.abs(horizontal ? t - y : a - x);
    if (dy < 8 || (horizontal && dx > 18)) continue;
    const dist = dy + dx * 0.46;
    if (dist < cost) {
      best = b;
      cost = dist;
    }
  }
  best?.focus({ preventScroll: true });
  best?.scrollIntoView({ block: 'nearest' });
}
$('#dismiss').onclick = () => act('dismiss');
document.addEventListener('click', (e) => {
  const a = e.target.closest('button[data-action]');
  if (a) act(a.dataset.action);
});
bindBackNavigation(() => act('back'));
document.addEventListener('keydown', (e) => {
  if (e.defaultPrevented) return;
  if (e.key.startsWith('Arrow')) {
    e.preventDefault();
    nav(e.key.slice(5).toLowerCase());
  }
});
body.oninput = (e) => {
  if (e.target.type === 'range') {
    typing = true;
    e.target.nextElementSibling.textContent = e.target.value + '%';
  }
};
body.onchange = async (e) => {
  const t = e.target;
  if (t.type !== 'range') return;
  const request = ++volumeRequest;
  try {
    const next = await call('audio', t.dataset.action.split(':')[1], +t.value, { mode: 'level' });
    if (request === volumeRequest && next) s = next;
  } catch (err) {
    if (request === volumeRequest) toast(err.message);
  } finally {
    if (request === volumeRequest) {
      typing = false;
      prevMarkup = '';
      paint();
    }
  }
};
window.receive = (d) => {
  if (d.key) return nav(d.key);
  if (!d.state) return;
  if (d.opened) {
    generation++;
    volumeRequest++;
    pending = typing = false;
    resetGuide();
  }
  // Keep the latest state during list loads. The pending action repaints on completion.
  s = d.state;
  if (!pending) paint(!!d.opened);
};
api('init').then((data) => {
  if (!s) {
    s = data;
    paint(true);
  }
});
