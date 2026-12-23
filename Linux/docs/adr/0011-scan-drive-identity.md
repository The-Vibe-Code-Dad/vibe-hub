# Keep drive changes specific to the player who unlinked the folder

Accepted on 22 December 2026.

The [library is shared](0002-share-games-separate-player-progress.md). A [relink](0001-portable-game-folders.md) intentionally changes an entire folder's location. An unlink can leave several copies, a separately added game or no replacement at all. Reassigning a shared ID in that case would change another player's history and checkpoint lookup.

Keep location IDs in the shared catalog. Store the last known match information for a missing game locally, outside the visible list. Only a committed unlink can associate that information with a player. A scan can associate one matching destination with the original ID for that player. Bind the destination so another copy cannot take its place while it is offline. Reinstating the original source releases that association. Folder maps omit this local information.

The original ID keeps the player's existing checkpoint location. The interface combines that player's library references and sessions. This does not combine binary save files. An uncertain match leaves the copies independent. See the [drive change review](../scan-drive-review.md).
