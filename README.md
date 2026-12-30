# [SECURITY](SECURITY.md)
# [DEVELOPER NOTE](DEVELOPER_NOTE.md)

# CoopTool 0.2

> **Warning: with this mod the game takes quite a long time to launch.** On one tested PC the mod alone took
> about 34 seconds to load. Wait for it; the game has not frozen.

Co-op for DUNGEON SLASHER, up to 5 players: one host and four others, over a local or emulated network. Two of them
can also [duel each other (PvP)](#duels-pvp) in the training room.

This is an unofficial fan mod. A game update can break it.

## Tested so far
**Only the bosses in the Prison Camp and Toxic Swamp areas have been tested.** Treat all other bosses as untested: attacks
there may look or land differently for each player.

**PvP (duels) works, but the characters are not balanced against each other.** Some are far stronger in a duel than
others. See [Duels (PvP)](#duels-pvp).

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
1. Every player installs the same release. Versions 0.1 and 0.2 cannot connect to each other.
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
| F9 | List the sprites around you in the log, for a missing weapon or effect |
| F4 | Training room: challenge the others to a duel; during a duel, end it |
| Y / N | Accept or decline a duel, a boss rush or a cutscene skip |
| Enter | Chat (can be changed in the game's keyboard controls) |
| F (Interact) | At a banner in the boss rush room: switch between solo times (red) and co-op times (blue) |

## Settings
In BepInEx\config\local.cooptool.cfg. Restart the game after changing one.

The config file is generated after you launch the game with the mod installed. To choose your nickname, open the file,
set `Nickname`, save it and restart the game.

| Setting | Meaning |
| --- | --- |
| Nickname | Shown above your character, up to 24 characters |
| DuelDistance | How far apart duellists start, default 14 |
| OtherTransparency | 0: other players are solid, 1: invisible |
| HostAddress | Extra addresses to search for the host, usually empty |
| Port | UDP port, the same for all |
| Language | The mod's own prompts: English (default), Russian, Korean, Japanese, Chinese, or Game |
| Translate | false (default). true: translate what the other players type (see below) |
| TargetLanguage | Language to translate into, as a code (see below). Default en |
| ShowOriginal | true (default): show what was typed in brackets after a translation |

### Account security
The mod has no server, no account and no sign-in, and connects players directly. [SECURITY.md](SECURITY.md) lists
the precautions against losing your account, and what they cannot guarantee.

### Chat translation
What another player types appears at once as written, then changes to the translation, in their speech bubble and in
the message list. The original follows in brackets; set `ShowOriginal = false` to show the translation only.

It uses Google Translate, so **other players' typed messages are sent to Google**, and your PC needs internet access.
It is off unless you set `Translate = true`. That is the only setting to change for English: `TargetLanguage` is `en`
and `ShowOriginal` is `true` by default. A config file you already have keeps its own values. The service is used without an account through an unofficial address, which
can limit requests or stop working; messages then stay as written.

| Code | Language | Code | Language |
| --- | --- | --- | --- |
| en | English | zh-CN | Chinese (simplified) |
| es | Spanish | zh-TW | Chinese (traditional) |
| pt | Portuguese | ja | Japanese |
| fr | French | ko | Korean |
| de | German | th | Thai |
| it | Italian | vi | Vietnamese |
| nl | Dutch | id | Indonesian |
| pl | Polish | hi | Hindi |
| ru | Russian | tr | Turkish |
| uk | Ukrainian | ar | Arabic |

Arabic needs [DSTranslator](https://github.com/Maxicus0/DSTranslator), which joins the letters and writes them right to
left. The game itself can stay in any language. Without DSTranslator, `ar` translates into English instead.

## On screen
- In a shared boss rush, a tab under the left end of the boss's HP bar shows your share of the damage dealt to it.
- In a duel, the time left is at the top centre and the opponent's hearts and indicators are under your hearts.
- The typing field is at the bottom centre.
- Messages are in the upper right.
- Boss rush, skip and duel questions are text with key pictures, below the middle of the screen.
- The banner's key prompt is above the banner.

## What is shared
- Characters, pets, weapons, effects, sounds and chat.
- Monsters stand where they do in the host's game. The host picks the bosses' attacks, and in older bosses
  also what their attacks roll after waiting.
- Damage, boss deaths and status effects. The friend's damage shows as a blue number.
- The training room's Spawn and Delete buttons.
- While connected, the pause menu does not stop time.
- In a shared boss rush, skipping a cutscene needs every player: the first to press Skip puts a question
  to the others, as a boss rush invite does: Y agrees, N declines. It skips for all at once when everyone has agreed.
  One decline, or 30 seconds without an answer, keeps the cutscene. A player whose cutscene has already ended is not
  asked, nor is a fallen player while you are still standing.
- While you watch a friend, the hearts on screen are theirs.

## Duels (PvP)
Two players can fight each other in the training room. Duels work, but **there is currently no balance between
characters**: each keeps the range, speed, attacks and abilities it has against monsters, so some matchups are very
one-sided. A duel counts for nothing: no unlocks, quests, achievements or rewards.

### Starting and ending
1. Connect as for co-op (F6 to host, F7 to join) and go to the training room.
2. Choose your character and abilities.
3. One player presses F4. The others are asked, and the first to press Y is the opponent. N declines. A challenge
   that nobody answers is dropped after 30 seconds.

With more than two players connected, only the challenger and the player who accepted take part. A duel ends when
one player is defeated, when the time runs out, when either presses F4 or when a duelling character changes.

### What happens at the start
- Both are set to the highest level with full ability points. Empty tiers of the ability tree are filled up to the
  last tier, and abilities you had picked stay. Your level is put back afterwards; the filled tree is not undone.
- Your character starts fresh, so no beast form, stacks, gauges, summons or buffs carry over.
- Both get full red hearts.
- Character, level and abilities are locked, and the training menu stays shut.
- The training dummies are removed.
- The players are placed apart (`DuelDistance`, default 14). No hit counts for the first half second.

### Damage
| Attack | Takes |
| --- | --- |
| Basic attack | Half a heart |
| Skill | One heart |
| Weapon skill and special attack | One heart |

- After a hit you cannot be hurt again for 0.8 seconds.
- Weapon skills and special attacks ignore that pause. Between two of them there is a pause of 0.3 seconds.
- A dash, or any other moment in which the game makes you invincible, avoids the hit.
- Shields, temporary and cursed hearts and the werewolf's beast health work as they do in the game.
- Attacks that pick a monster as their target, instead of touching it, do not reach a player.

### Winning
- Whoever runs out of health first is defeated. The fallen player lies for a few seconds and gets up; the run does
  not end.
- A duel lasts two minutes. If both still stand, the one with less health is defeated. Red hearts count as they are
  (a half heart is half), and every other heart or shield counts as one full heart. Equal health is a draw.
- Afterwards your red hearts, extra hearts and shields are as they were before the duel.

### What you see
- The time left, at the top centre. It turns red for the last 10 seconds.
- The opponent's hearts under yours, with their dash and weapon skill indicators to the right.
- Sparks and damage numbers on hits.

## Boss rush together
Everyone waits in the boss rush room. Any player can start: the others press Y to join or N to decline. The run
starts once all have accepted and every PC is ready. A boss's HP grows with the number of players, *n*:

**HP multiplier = 1 + 0.8 × (n − 1)**

Each player after the first adds 80% of the boss's solo HP. If you die while a friend is
still fighting, you watch them. Shared best times are the host's: press Interact at a banner to turn it blue and see them. A shared clear
counts for nothing else: no unlocks, quests, achievements or rewards on either account.

## Known issues
- Bosses outside Prison Camp and Toxic Swamp are untested.
- The game takes a long time to launch.
- Duels are not balanced between characters.
- In duels, attacks that pick a monster as their target do not reach a player.
- Not every character and weapon has been tried in a duel.
- A very large sprite is sent at a lower resolution, so it can look coarser to the other players.
- To remove the mod, delete BepInEx\plugins\CoopTool in the game folder.

## Reporting a problem
Send BepInEx\LogOutput.log from both the host and a joined player, and say which boss or area it was, or, for a duel,
which characters and weapons fought.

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
| src/PvP | Duels: the rules (DuelRules.cs, tested) and the in-game side (the Duel*.cs files) |
| tools | Scripts for testing with several copies |
| tests | Checks that run without the game: `dotnet run --project tests` |

## Credits
The release includes [BepInEx](https://github.com/BepInEx/BepInEx), licensed under LGPL-2.1.
