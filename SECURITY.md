# Security

## Account safety

While this mod is built to minimize risks as much as possible, **no mod can guarantee you won't be banned**. DUNGEON SLASHER has no official mod support, and the chance that a future update will introduce an anti-cheat system is never zero. As of version **0.780.2**, using it has proven safe, though the developers can always change their stance or take action against modded accounts.

## Built-in protection

- **Multiplayer only where it is meant to be.** The connection closes by itself outside the boss rush, the training room and the menus, so there is no co-op anywhere else in the game.
- **Nothing is earned.** A shared boss rush gives no unlocks, quests, achievements or rewards, and its best times are kept apart from the solo ones. Duels have the same blocks.
- **Co-op results are not reported.** During shared runs and duels, the boss kill log, the battle log to PlayFab, the boss encounter and monster kill records and the mini pass kill counts are not sent.
- **Game files stay untouched.** Changes are made in memory through BepInEx.
- **Your login is left alone.** The mod has no server and no code that reads your Steam or game login. Players connect over their local network or through Steam. For Steam the mod uses the session the game is already signed in to: it reads your Steam ID and friends list, and never your password or a login ticket.

## Records
Co-op best times are stored encrypted and signed, masked in memory, and not recorded when a speed hack is detected.
This protects against casual editing only: anyone who decompiles the mod can get the key.

## What you can do

- **Download from one place.** Get the mod only from the [releases page](https://github.com/Maxicus0/DSCoop/releases).
- **Check official rules.** Read the game's terms and announcements for rules on mods, and check again after updates.
- **Wait after patches.** After a game update, wait until the mod has been checked against it. If the game shows that CoopTool failed to load, or the log says a shared clear may still count, do not play with it.

## Connection

### Who can join

| Way in | Who can join while you host |
| --- | --- |
| Steam, private room (default) | Your Steam friends who have the mod |
| Steam, public room | Anyone who has the mod and your Steam ID |
| Local network (either setting) | Anyone who can reach your PC on UDP port 27777 |

- **Nobody is asked to approve.** Whoever the table allows gets in as soon as they press F7, up to four players. There is no password and no way to remove one player. F5 disconnects everyone.
- **Private on Steam does not close the local network.** With `Connection = Auto` (default), F6 listens on both. On a network you share with people you do not know, set `Connection = Steam`.
- **Joining.** In a private room, F7 ignores Steam messages from people who are not your friends. With `Connection = Auto`, a host on your local network can answer too.

### Public rooms
Visibility is Private by default. One setting covers hosting and joining, and is switched in the F8 menu or in the config file. It applies to Steam only.

- **Your Steam ID is not a password.** Anyone who can see your Steam profile can find it. Treat a public room as open to anyone, for as long as it is open.
- **What the mod does while public.** It asks Steam to notify it of every incoming connection request and accepts them. F5, or leaving the places where co-op is allowed, ends this.
- **Your IP address.** While public, the mod turns off Steam's direct connections, so Steam traffic goes through Valve's relays and others are not told your IP address. This has not been verified in the real game. It does not cover the local network port.
- **What strangers see.** Your Steam ID, your nickname, your character and what you type in chat.
- **Public joining.** Use a Steam ID only from someone you trust: the host controls the monsters, the boss rush room and the shared times you see.
- **Switch back.** The setting is saved. Set it to Private again when you are done.

### Connected players are trusted
This applies to every kind of room, and matters most in a public one.

- The mod does not check that another player's copy is unmodified. A changed copy could cheat in co-op and duels, disrupt your run or send a flood of messages.
- A host does not accept best times or boss rush room contents from a guest. Other messages have not been reviewed against a deliberately hostile copy, so a crash or other misbehaviour cannot be ruled out.
- **Duels trust the other PC.** Each PC reports its own hits and applies the damage to its own player. Duel only people you trust.

### Privacy of the traffic
- Steam traffic is encrypted by Steam. **Local network traffic is not encrypted.** Play on a private network with people you know, and do not forward the port on your router.
- **Chat translation** is off by default. If you turn it on, other players' messages, including strangers' in a public room, are sent to Google.
