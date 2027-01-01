# VibeHub

Players share one library on a Windows or Linux account. Each player keeps their own favorites, layout and history.

## Language

**ROM folder**

A system directory in a linked game library. Multiple folder names can share one system in Library. Each file keeps its path, game identity and player history.

**Missing cover**  
An available game with no cover chosen by this player and no usable local box art. A launcher icon alone does not count as a cover.

**Artwork match**  
A title in an artwork catalogue corresponding to a game in the shared library. Players can choose different artwork for the same game.

**Connected service**  
An optional provider set up for one local player on one computer. A saved connection can still require renewed credentials.

**Rich Presence**  
An optional Discord status showing the current game and platform to people allowed to see the player's activity.

**Launch setup**  
The choice of a trusted installed emulator and, when needed, a core for the selected game. A player can save a platform default or repair a game-specific override.

**Upscaler**

A **Local player**’s choice of picture resolution for one emulated game. The player can follow their default, choose a target resolution or leave scaling to the emulator.

**Full-screen launch**  
A request to start RetroArch across the display. The Hub window has its own full-screen preference.

**Shared library**  
The games, installed launchers and linked locations available to every **Local player** on this device. Each **Local player** can organize and hide titles independently.

**Game folder**  
A folder or drive the player chooses as a source of games for the shared library.

**Unlink**

Removing a **Game folder** from the shared scan list. An unplugged drive stays linked until someone removes it.

**Emulator folder**  
A trusted location where a player keeps programs for running games. A **Game folder** and an **Emulator folder** have separate purposes.

**Folder map**  
A portable list of **Game folders** and their platform and subfolder choices. Each location is matched to a folder on the destination PC.

**Relink**  
A change of location for the same **Game folder** after a move. Games with the same relative names keep their identities.

**Recommendation**  
A suggested emulator or **Core** for a platform in the library. A player must choose it before it becomes the default for that player and platform.

**Core**  
A plug-in that lets RetroArch run games for a particular platform.

### Controllers and navigation

**Active controller**  
The connected gamepad currently directing Vibe Pad or VibeHub. Changing the **Active controller** leaves the **Active player** and **Session owner** unchanged.

**Controller labels**  
The button names and symbols shown for a controller layout. A label change keeps each action in the same physical position.

**Desktop controls**  
The actions Vibe Pad sends to desktop apps, such as moving the pointer and typing. VibeHub can still accept navigation when **Desktop controls** are paused.

**Focused control**  
The button, tile or field that will receive the next Select press. A highlighted tab shows the current page even when focus has moved into its content.

**Home row**
A horizontal strip on a local player’s Home screen. Hiding a row or tile keeps its games and apps available in Library or Media.

**Quick launch**  
The Home row for opening games, applications and launchers. A launcher may start a separate program with its own save and exit behavior.

### Playing and returning

**Local player**  
A person’s VibeHub profile on a shared device. Favorites, collections, layout and play history belong to that profile.
_Avoid_ using “account” alone when a store or operating system account could also be meant.

**Player picker**  
The screen where someone chooses a **Local player** by name and avatar. Choosing a profile identifies whose Home to open. On Windows, a locked profile requires its PIN to open or edit it.

**Active player**  
The **Local player** whose Home, activity and settings are open. The **Player picker** has no **Active player**.

**Session owner**  
The **Local player** who launched a **Live session**. Their progress belongs to them even when VibeHub restarts.

**Live session**  
A game that is still running for a **Local player**. Returning to Home can leave the game running even while play continues in the background.

**In-game save**  
Progress recorded by a game through its own saving system.

**Checkpoint**  
An emulator save state for a specific moment of play. Loading it requires a compatible emulator and, where applicable, a compatible **Core**.
_Avoid_ using “snapshot” alone when it could mean a **Preview**.

**Linked save**  
An **In-game save** or **Checkpoint** a **Local player** has identified for a game. Linking a file leaves the game’s own save destination unchanged.

**Preview**  
The picture on a recent game’s card. It may show a moment from play, an image from a save or game artwork.

**Offline title**  
A game still linked to the **Shared library** whose file is currently unavailable. Removing the link takes the title out of the library.

**Player backup**  
An export of the active VibeHub profile and its referenced media. **In-game saves** and **Checkpoints** are separate.

**Switch player**  
Leaving the **Active player** and returning to the **Player picker**. Returning to Home alone keeps the same **Active player**.

**Save & switch**  
A **Switch player** action that creates a **Checkpoint** for each supported **Live session** and waits for the games to close. A **Preview** alone cannot restore play.

**Save archive**  
A separate backup of supported **Checkpoints** and selected **In-game saves**.

**Display preset**  
A **Local player**’s saved layout for a particular viewing distance or screen size.

## Media

**Service**  
A streaming shortcut belonging to a **Local player**. It can open a website or a **Grayjay feed**.

**Grayjay feed**  
A set of videos and live streams from one or more sources. Switching feeds can reuse the same **Streaming session**.

**TV section**  
A destination in Grayjay’s left menu. **Following** shows subscribed channels. The star in **Edit sections** marks the section that opens when you select Grayjay.

**Live chat**  
Messages supplied by a stream while you watch. Full-screen Grayjay can show them beside the video or over it, and **Picture in picture** hides both chat layouts.

**Quick launch pin**  
A **Local player**’s reference to a game or **Service** on Home. Removing the pin leaves the original item available.

**Preferred browser**  
The **Local player**’s default browser for websites. A choice saved for a particular **Service** takes precedence.

**Streaming session**  
The time a **Local player** has a **Service** open, including browsing, playback and pauses. Grayjay uses its linked installation, while website sign-ins are separate for each player and browser.

**Enhancement**  
An optional streaming feature. Grayjay feeds share their own settings, while websites can inherit defaults or use overrides for a **Service**.

**Media controls**  
Commands directed to the current **Streaming session**. A playback shortcut can operate the video while a game remains the **Control target**.


### Playing and watching together

**Guide button**  
The controller's central system button. Its label can be Xbox, PS, Home or a manufacturer's symbol.

**Vibe Guide**  
The temporary panel for managing sound, picture and chat during play. The **Guide button** is one way to open it.
_Avoid_ using “Home” for this panel because Home is the player's library screen.

**Main view**  
The large picture on the display. Either a game or a video can fill it.

**Picture in picture**  
A layout with a **Main view** and an **Inset**. Grayjay shows only the video in either position, and swapping the views leaves the **Control target** unchanged.

**Park both**  
Return to Home while keeping a game and its **Streaming session** open. Resume both restores the layout and can restart a video that Park both paused.

**Inset**  
The smaller view over the **Main view**. It can show a game, a video, a call or a **Mini player**.
_Avoid_ using “pin” alone because a **Quick launch pin** is a shortcut on Home.

**Mini player**  
A compact view of a selected music source with its available playback controls.

**Control target**  
The game, panel or app the player intends to control. A game in the **Inset** can still be the **Control target**.

**Audio mix**  
The player's chosen levels and mute states for game, media and chat. The **Main view** and **Control target** can change independently of the mix.

**Preferred corner**  
The **Inset** location a **Local player** chooses for a display. A game can have its own choice on that display.

**Audio output**  
The playback device assigned to an application in Windows. Choosing None temporarily mutes a source.

**ROM organiser**

A tool for previewing and confirming moves or filename changes in the shared library. Other players keep their game history when the location changes.

**Hide Hub in tray**

Close the library window while the Guide and any active game or video stay available. Use the tray menu to reopen the library or exit.

**Copy to emulator**
A confirmed copy of one system file from the firmware library into the detected emulator’s folder. Existing files stay in place. Some system updates need a separate installer in the emulator.

**EmuDeck import**
A link to the ROM folder of an existing EmuDeck library. VibeHub shares the linked games across local players. EmuDeck keeps its own programs, settings and saves.

**Automatic controller preset**
A player's preference for VibeHub to supply controls for a supported system when the emulator starts. Existing custom mappings take priority.

**Emulator repair**
Installing a clean copy of a supported emulator for the selected system. The player can return to the previous selection. Other players keep their choices.

**App control**
The usual setting in Vibe Guide. The active app determines whether the controller navigates VibeHub, controls a player, moves the desktop pointer or stays with a game. A pop-up over an ordinary full-screen app can temporarily use the pointer inside its window. Move the left stick before clicking.

**Overlay priority**
A Windows account setting enabled by default that keeps a previously focused Guide visible above desktop apps and limits Pad to mouse actions on the desktop. Windows controller navigation is a separate PC-wide setting.

**Mouse control**
A temporary choice in Vibe Guide that lets the active controller move, scroll and click in apps and pop-ups. Protected games keep their controller input.
