# Keep player browser sessions separate from the Hub interface

A service belongs to one local player. Home pins reference its ID, so changing a website or its artwork leaves the pin intact. Media history stays separate from game sessions, checkpoints and playtime.

## Browser selection

An explicit service choice takes priority over the player default. The first launch asks which browser to use. Missing browser choices return to the picker. Keeping a service-specific preference requires a successful launch. This prevents a cancelled warning from silently changing future launches.

## Browser boundary

Each player and browser has separate local storage. Embedded content runs outside the Hub's privileged interface. External browsers use a dedicated profile. Hub never needs a service password. A shared desktop account still permits anyone to choose a local player. Browser data is excluded from player exports.

## Enhancements

Enhancements start off. A service can inherit or override player defaults. Use Brave's own Shields controls in Brave. App-specific extras run only in supported browsers and decline to change browser automatically. Site code, community skip data and filter rules have separate update paths. A service can play without community lookups.

## Consequences

A change of player or browser can prompt another sign-in. Protected video, third-party sign-ins, supported shortcut keys and external window focus vary by provider and desktop. A browser choice cannot guarantee playback. This release does not attempt to transfer cookies between browsers.
