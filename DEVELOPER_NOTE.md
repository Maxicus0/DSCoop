# A note to the developers of DUNGEON SLASHER

DSCoop is an unofficial fan mod that adds LAN co-op for up to five players to the boss rush and the training room, including one-on-one duels (PvP) in the training room. It runs through BepInEx and changes the game in memory, without editing the game's files.

## Your feedback comes first
If you object to the mod or to any part of it, please tell me. I am ready to change it, remove a feature, or take the mod down entirely if you ask me to. Any other feedback is welcome too.

Once official co-op, which I understand is in development, is released, I will stop supporting DSCoop and take down its downloads.

## What it changes
In co-op, players fight together, bosses have more HP (1.8 times with two players, up to 4.2 times with five), and guests can join the host on bosses or levels they have not unlocked themselves. This is not meant to unlock them on their accounts.

Shared clears are designed to give no unlocks, quests, achievements or rewards, and their best times are kept in a separate local file. During shared runs, the mod also stops some of the game's reports from being sent, including boss kill logs, PlayFab battle logs, encounter and kill records, and mini pass kill counts. The aim is to keep co-op results out of solo data.

## An idea I would like your opinion on
I am considering a separate launcher for a modded copy of the game, so that the original installation stays unmodded. This is only an idea for now, and I would like to know whether you are comfortable with it.

Thank you for your time and for the game.

## More details
- Players connect directly over a local or emulated network. The mod has no server. Players send each other what is needed to play together, including pictures of the sprites on screen.
- The mod's one web request is for chat translation, which is off unless a player turns it on; then what other players type is sent to Google Translate.
- Two players can duel in the training room. Duels work, but the characters are not balanced against each other. Both are set to the highest level for the duel on the training room's own save, and their level and health are put back afterwards. Ability tiers that were empty are filled and stay filled there. A duel is meant to count for nothing: no unlocks, quests, achievements or rewards.
- This is version 0.2. So far, only the bosses in the Prison Camp and Toxic Swamp areas have been tested.
