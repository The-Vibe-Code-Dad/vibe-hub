# Pair a game launched after video playback starts

When the active player starts a game, retain the nominated video and wait for that player's tracked game window to become usable. Then give the game the main view, put the video in the preferred corner and direct controls to the game. This extends ADR 0006 with a pending launch instead of treating a new game as a request to end the streaming session.

Use the existing reversible window layout and keep the original video open. A changed owner, lost window or canceled launch invalidates the request. Selecting a different profile, restoring a backup and installing an update still require the service to close. The launcher never chooses an unrelated browser window by its title.
