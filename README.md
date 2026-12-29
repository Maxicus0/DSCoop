# CoopTool 0.1

> **Warning: with this mod the game takes quite a long time to launch.** On one tested PC the mod alone took
> about 34 seconds to load. Wait for it; the game has not frozen.

Co-op for DUNGEON SLASHER, up to 5 players: one host and four others, over a local or emulated network.

This is an unofficial fan mod. A game update can break it.

## Tested so far
**Only the bosses in the Prison Camp and Toxic Swamp areas have been tested.** Treat all other bosses as untested: attacks
there may look or land differently for each player.

## Requirements
- DUNGEON SLASHER. BepInEx is already in the release, and nothing has to be built.
- A LAN emulator, unless all PCs are on the same local network (see below).

## Installation
1. Close the game.
2. Download the release archive from https://github.com/Maxicus0/DSCoop/releases.
3. Extract it into the game folder, the one that holds the game's .exe. In Steam: right-click the game,
   **Manage > Browse local files**.
4. Start the game and wait. The first launch after installing can take even longer than later ones, while
   BepInEx prepares its files. Stay online for it.

## Playing together
1. Every player installs the same release.
2. Join the same local network. To play over the internet, set up a LAN emulator first (see below).
3. The host presses F6, the others F7. No address needs to be set.
4. Go to the same place. The others are shown with their own characters and skins.

If the host is not found (some networks, Tailscale among them, carry no broadcasts): the host sends you the IP
that F6 shows for your shared network. Copy it, then press F7. It is remembered in HostAddress.

If nothing connects, allow the game through Windows Firewall (UDP 27777) on the host.
The log (BepInEx\LogOutput.log) says "Connected: P..." on both sides.

## LAN emulator
To play over the internet, every player needs to download and install a LAN emulator. It makes your PCs act as
if they were on one local network. Pick one; all players must use the same one.

- Radmin VPN: https://www.radmin-vpn.com/ (Windows)
- Hamachi: https://vpn.net/ (free for up to 5 computers per network, enough for a full group)

### Radmin VPN
1. Everyone installs and opens Radmin VPN.
2. The host presses **Create network**, enters a network name and a password, and presses **Create**.
3. The host sends the name and password to the others.
4. The others press **Join network**, enter both, and press **Join**.

### Hamachi
1. Everyone installs and opens Hamachi, signs in if asked, and presses the power button.
2. The host chooses **Network > Create a new network** and sets a network ID and a password.
3. The host sends the ID and password to the others.
4. The others choose **Network > Join an existing network** and enter both.

Then check that everyone appears in the program's list, start the game, and press F6 (host) or F7 (join).

## Keys
| Key | What it does |
| --- | --- |
| F5 | Disconnect. A host's F5 disconnects everyone. |
| F6 | Host |
| F7 | Join |
| F8 | Show or hide the FPS counters (temporary test tool, hidden at start) |
| F9 | List the sprites around you in the log, for a missing weapon or effect |
| Enter | Chat (can be changed in the game's keyboard controls) |
| F (Interact) | At a banner in the boss rush room: switch between solo times (red) and co-op times (blue) |

## Settings
In BepInEx\config\local.cooptool.cfg. Restart the game after changing one.

The config file is generated after you launch the game with the mod installed. To choose your nickname, open the file,
set `Nickname`, save it and restart the game.

| Setting | Meaning |
| --- | --- |
| Nickname | Shown above your character, up to 24 characters |
| OtherTransparency | 0: other players are solid, 1: invisible |
| HostAddress | Extra addresses to search for the host, usually empty |
| Port | UDP port, the same for all |

## On screen
- The typing field is at the bottom centre.
- Messages are in the upper right.
- Boss rush invites are in the upper left.
- The banner's key prompt is above the banner.

## What is shared
- Characters, pets, weapons, effects, sounds and chat.
- Monsters stand where they do in the host's game. The host picks the bosses' attacks, and in older bosses
  also what their attacks roll after waiting.
- Damage, boss deaths and status effects. The friend's damage shows as a blue number.
- The training room's Spawn and Delete buttons.
- While connected, the pause menu does not stop time.

## Boss rush together
Everyone waits in the boss rush room. Any player can start: the others press Y to join or N to decline. The run
starts once all have accepted and every PC is ready. Bosses have 1.8 times their HP. If you die while a friend is
still fighting, you watch them. Shared best times are the host's: press Interact at a banner to turn it blue and see them. A shared clear
counts for nothing else: no unlocks, quests, achievements or rewards on either account.

## Known issues
- Bosses outside Prison Camp and Toxic Swamp are untested.
- The game takes a long time to launch.
- A very large sprite is sent at a lower resolution, so it can look coarser to the other players.
- To remove the mod, delete BepInEx\plugins\CoopTool in the game folder.

## Reporting a problem
Send BepInEx\LogOutput.log from both the host and a joined player, and say which boss or area it was.

## Testing alone, with two Steam accounts
1. Install Sandboxie-Plus and create a box named CoopTest.
2. Start the game as usual with your first account.
3. Run tools\second-player.bat. The first time, switch the sandboxed Steam to your second account.
4. Press F6 in one game window and F7 in the others.

tools\play-both.bat starts both copies at once. tools\play-four.bat starts four (boxes CoopTest, CoopTest2,
CoopTest3). The second account needs access to the game. The sandboxed game's log is inside the box's folder.

## Building from source
Only needed if you change the code. It requires BepInEx in the game folder, the game started once with it, and
the .NET SDK 6 or newer. Close the game and run build.bat. For a game outside
D:\SteamLibrary\steamapps\common\DUNGEON SLASHER: `build.bat "path to the DUNGEON SLASHER folder"`

## Folders
| Folder | Contents |
| --- | --- |
| src | Plugin.cs (start and settings) and Session.cs (keys and the frame loop) |
| src/Network | The UDP link and the messages |
| src/Players | How players are captured, drawn, named and watched |
| src/Boss | Boss attacks, boss rush, its room and records |
| src/World | Monsters, damage, effects, sounds, training dummies |
| src/UI | Chat and on-screen text |
| tools | Scripts for testing with several copies |
| tests | Checks that run without the game: `dotnet run --project tests` |

Changes by version are in CHANGELOG.md.

## Credits
The release includes [BepInEx](https://github.com/BepInEx/BepInEx), licensed under LGPL-2.1.
