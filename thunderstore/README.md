# Co-op Pause

Any player can pause a co-op run for everyone. Press **P** and the whole party freezes, with "PAUSED" and the name of whoever
paused on everyone's screen. To go on, players vote by pressing P: once enough have voted (2 of 3 by default), the game counts
down 3, 2, 1 before it goes on, so nobody gets hit while their hand is still on the mouse. One player can't resume a
co-op game alone. Press P again to take your vote back, or during the countdown to pause again. The host can press P a
second time to go on without waiting for votes.

Opening the game's Escape menu pauses everyone too, and closing it starts the countdown. Closing your menu only
resumes a pause your menu started, so it never cancels a teammate's pause.

## Who needs it

- **The host must have the mod.** Enemies and timers run on the host's game, so that's where the pause happens. If
  the host doesn't have it, pressing P tells you so and nothing else happens.
- **Everyone who wants to pause, or see the countdown, needs it too.** A player without the mod sees the enemies stop
  but can still walk around, and gets no warning before the game goes on.
  The pause screen names anyone in the run who doesn't have the mod.

In single player the mod does nothing: the game's own pause works as always.

## Settings

In `BepInEx/config/com.stefanws0.spellbrigadecooppause.cfg`, created on first launch:

- `Enabled`: on or off
- `PauseKey`: the key (default `P`)
- `PauseWithMenu`: the Escape menu pauses everyone too (default on)
- `CountdownSeconds`: countdown length, 0 to 10 (default 3). The host's setting is used.
- `PauseCooldownSeconds`: after their pause ends, a player waits this long before pausing again (default 10, 0 is
  off). The host never waits. The host's setting is used.
- `ResumeVote`: how many must vote to go on: `Majority` (more than half: 2 of 2, 2 of 3, 3 of 4), `Half`
  (1 of 2, 2 of 3, 2 of 4) or `All`. Only players with the mod vote. The host's setting is used.
- `HostCanForce`: the host can go on without enough votes by pressing P again (default on)
- `Look` (under `[Overlay]`): `Banner` (default, a dark band with gold lines across the middle, the game stays
  visible above and below) or `Plain` (text over the darkened game)
- `[Sound]`: the countdown ticks and the GO sound can be changed, made quieter or switched off

Source and bug reports: https://github.com/stefanws0/Spell-brigade-coop-pause
