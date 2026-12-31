# CoopTool 0.3

> ## Just be Steam friends and play
> **No IP addresses, no port forwarding, no VPN and no settings.** Add each player to the host's Steam friends list,
> then the host presses **F6** and the others press **F7**.
>
> ## Not friends? Open a public room
> Play with anyone, such as someone you have just met on a forum or a chat server. Both of you set **Visibility** to
> **Public** (**F8**), the host presses **F6** and sends the Steam ID shown on screen, and the other copies it and
> presses **F7**. There is no room list or random matchmaking: you need the host's ID.
> [How public rooms work, and their risks](#private-and-public-rooms).
>
> Every player needs the Steam version of the game, with Steam running and signed in, and the same release of the mod.
> Rooms are **private** (friends only) unless you make them public.

> **Warning: with this mod the game takes quite a long time to launch.** On one tested PC the mod alone took
> about 34 seconds to load. Wait for it; the game has not frozen.

Co-op for DUNGEON SLASHER, up to 5 players: one host and four others, through Steam or a local network. Two of them
can also [duel each other (PvP)](#duels-pvp) in the training room.

This is an unofficial fan mod. A game update can break it. Read [SECURITY](SECURITY.md) before playing with strangers.

## Tested so far
**The Steam connection, public rooms and the F8 menu have not been run in the real game yet.** The connection logic
passes tests with a simulated Steam.

**Only the bosses in the Prison Camp and Toxic Swamp areas have been tested.** Treat all other bosses as untested: attacks
there may look or land differently for each player.

**PvP (duels) works, but the characters are not balanced against each other.** Some are far stronger in a duel than
others. See [Duels (PvP)](#duels-pvp).

## Requirements
- DUNGEON SLASHER. BepInEx is already in the release, and nothing has to be built.
- To play over the internet: the Steam version of the game, with every player on the host's Steam friends list.

## Installation
1. Close the game.
2. Download the release archive from https://github.com/Maxicus0/DSCoop/releases.
3. Extract it into the game folder, the one that holds the game's .exe. In Steam: right-click the game,
   **Manage > Browse local files**.
4. Start the game and wait. The first launch after installing can take even longer than later ones, while
   BepInEx prepares its files. Stay online for it.

## Playing together
1. Every player installs the same release. 0.2 and earlier have no Steam connection.
2. Be on the host's Steam friends list, or join the same local network.
3. The host presses F6, the others F7. No address needs to be set.
4. Go to the same place. The others are shown with their own characters and skins.

### How the Steam connection works
- **F6 does not connect you to anyone.** It makes you the host, who then waits. In a private room, only your Steam
  friends are accepted.
- **F7 searches.** It sends a greeting to every friend whom Steam shows as playing DUNGEON SLASHER, and to the Steam ID
  you copied, if it belongs to a friend. The host's mod answers and you are connected.
- You do not need to be on the same network. Steam gets past routers, directly or through Valve's relay servers.
- The mod uses the game's own Steam session (Steam's `ISteamNetworkingMessages`), under DUNGEON SLASHER's app ID. It
  does not use Valve's test app Spacewar.
- With `Connection = Auto`, F6 and F7 use the local network at the same time as Steam.
- If more than one host can be found, you join whichever answers first. A copied Steam ID does not change that.

If a Steam friend who is hosting is not found (for example because they appear offline), the host sends you the Steam ID
that F6 shows. Copy it, then press F7.

On a local network, if the host is not found (some networks, Tailscale among them, carry no broadcasts): the host sends you the IP
that F6 shows for your shared network. Copy it, then press F7. It is remembered in HostAddress.

If nothing connects, allow the game through Windows Firewall (UDP 27777) on the host.
The log (BepInEx\LogOutput.log) says "Connected: P..." on both sides.

## The settings menu (F8)
Press **F8** in the game. Click a value or use the arrow keys and Enter. **F8** or **Esc**
closes the menu (Esc while typing only cancels the typing). Changes are saved at once and none needs a restart.
While you host or are joined, a change of connection, port or host address is applied when the menu closes, by making
the connection again. A host who does this disconnects the others for a moment. During a shared boss rush run or a duel it waits until that is
over. Changing Visibility disconnects nobody.

It holds the mod's settings only. The game's own settings stay in the game's menu.

## Private and public rooms
**Visibility** covers both hosting and joining, and is Private by default. Private: only your Steam friends can join
you, and F7 looks only for them. Public: non-friends can join or be joined by Steam ID.

**To play with someone who is not your friend:**
1. The host sets Visibility to Public, presses F6 and sends the Steam ID shown on screen.
2. The other player sets Visibility to Public, copies that ID and presses F7.

Both sides must be Public. There is no list of public rooms: without the ID, a stranger is not found. A public host has
no password, no approval step and no way to remove one player; F5 disconnects everyone. Read
[SECURITY.md](SECURITY.md#public-rooms) before using it.

While a room is public, Steam's direct connections are turned off, so that strangers do not get your IP address. All
Steam traffic then goes through Valve's relays, which can add delay, for friends too.

**The local network is always private in this sense: the setting does not apply to it**, and the menu cannot be
switched with `Connection = LAN`. The local network has never checked Steam friendship: anyone on your network who has
the mod can join a host.

## Playing without Steam
The local network still works, and so does a LAN emulator such as Radmin VPN or Hamachi. Set `Connection = LAN`
to leave Steam out, or `Connection = Steam` to leave the local network out.

## Keys
| Key | What it does |
| --- | --- |
| F5 | Disconnect. A host's F5 disconnects everyone. |
| F6 | Host |
| F7 | Join |
| F8 | Open or close the settings menu |
| F9 | List the sprites around you in the log, for a missing weapon or effect |
| F4 | Training room: challenge the others to a duel; during a duel, end it (can be changed in the game's keyboard controls) |
| Y / N | Accept or decline a duel, a boss rush or a cutscene skip |
| Enter | Chat (can be changed in the game's keyboard controls) |
| F (Interact) | At a banner in the boss rush room: switch between solo times (red) and co-op times (blue) |

## Settings
In BepInEx\config\local.cooptool.cfg. All of them can be changed with F8, or by editing the file and saving it. Neither needs a restart.

The config file is generated after you launch the game with the mod installed. To choose your nickname,
set `Nickname` with F8. A copy started by one of the scripts in `tools` can get its own
nickname from the script instead (see [Testing alone](#testing-alone-with-two-steam-accounts)).

| Setting | Meaning |
| --- | --- |
| Nickname | Shown above your character, up to 24 characters |
| DuelDistance | How far apart duellists start, default 14 |
| OtherTransparency | 0: other players are solid, 1: invisible |
| HostAddress | Extra addresses or the host's Steam ID to search for, usually empty |
| Connection | Auto (default): Steam and local network. Steam or LAN: only that one |
| Port | UDP port, the same for all |
| Visibility | Private (default): only Steam friends. Public: non-friends too, by Steam ID |
| HitLog | false (default). true: log what touched a monster whenever it took damage |
| Translate | false (default). true: translate what the other players type (see below) |
| TargetLanguage | Language to translate into, as a code (see below). Default en |
| ShowOriginal | true (default): show what was typed in brackets after a translation |

### Language
The mod has no language setting of its own: it follows the language drop-down in the game's settings. All of its text
is available in English, Russian and Arabic, and changes as soon as another language is picked, including messages already on
screen.

The game has no Russian or Arabic of its own. Install [DSTranslator](https://github.com/Maxicus0/DSTranslator), which
adds `Русский` to the drop-down. For Arabic, also create a folder named `العربية` in `BepInEx\Translation\Text`, as
DSTranslator's instructions describe, and restart the game. Without DSTranslator, Arabic is not supported. In other
languages the mod is in English; Korean, Japanese, Chinese and Thai also translate a few prompts.

### Account security
The mod has no server, no account and no sign-in, and connects players over Steam or your local network. [SECURITY.md](SECURITY.md) lists
the precautions against losing your account, what each kind of room lets others do, and what cannot be guaranteed.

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
- In the training room, while connected, the duel key is shown above the game's key hints in the bottom right.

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
3. One player presses the duel key (F4 by default). The others are asked, and the first to press Y is the opponent. N declines. A challenge
   that nobody answers is dropped after 30 seconds.

With more than two players connected, only the challenger and the player who accepted take part. A duel ends when
one player is defeated, when the time runs out, when either presses the duel key or when a duelling character changes.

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
- Counters, parries and character shields are meant to block duel hits too: the Mercenary's counter (which also
  fills his fury), the Guardian's parry, the Fighter's barrier, the Vampire's blood shield and the Slime's charge.
- Effects that need you to hit or kill a monster do not start from hitting a player.
- Attacks that pick a monster as their target, instead of touching it, do not reach a player. The Gunslinger's
  mortar turrets are the exception: they fire at the opponent's position.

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

## Co-op records
Shared best times are kept in BepInEx\config\local.cooptool.records.dat.

- The file is encrypted and signed. A changed or damaged file is renamed to `.rejected` and not loaded.
- In memory the times are masked, so a scanner does not find them by value, and changes are noticed.
- A time is not recorded if the game's timer ran faster or slower than the system clock during the run.
- The text file of earlier versions is imported once and then deleted. It was never protected, so its contents are
  taken as they are.

This stops casual cheating, not a determined one: the key is inside the DLL, and the game's own timer and code can
still be changed.

## Known issues
- Bosses outside Prison Camp and Toxic Swamp are untested.
- The game takes a long time to launch.
- Duels are not balanced between characters.
- With more than one host available, F7 joins whichever answers first, even if you copied another host's Steam ID.
- In duels, attacks that pick a monster as their target do not reach a player, except the mortar turrets.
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

**Nicknames.** To name the second player, right-click tools\second-player.bat, choose **Edit**, and change the line
`set "NICK2=NotMaxicus"`. play-both.bat and play-four.bat have the same lines, one per copy. Save the file as UTF-8
and do not use quotation marks in a name. An empty name means the one in the config file is used. The script passes
the name as the launch argument `-coopnick`, so close a copy before starting it with a new name. You can also put
`-coopnick "Name"` in the game's Steam launch options.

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
