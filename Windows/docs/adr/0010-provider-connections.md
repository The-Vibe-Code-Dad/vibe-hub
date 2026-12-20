# Keep provider connections separate from player exports

**Status** Accepted for 2.13.0

## Context

A local player can restore a profile on another device. Restoring that backup should never reuse another machine’s secrets or silently begin sharing activity to Discord.

## Decision

Store credentials per player using the Windows account or Linux Secret Service. Store Discord consent locally and keep it off until explicitly enabled. Only the host contacts service endpoints with credentials. Keep returned ScreenScraper media URLs containing secrets out of the web view. Download image previews into bounded memory and write only accepted images to the media store.

## Consequences

Players reconnect services on another computer. Steam and Libretro remain available without signing in. Linux players need a working keyring to remember connections. The UI distinguishes saved credentials from a successful provider response.
