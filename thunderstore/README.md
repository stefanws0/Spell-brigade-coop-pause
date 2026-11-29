# Co-op Pause

Any player can pause a co-op run for everyone. Press **P** and the whole party freezes, with "PAUSED" and the name of whoever
paused on everyone's screen. Press P again and the game counts down 3, 2, 1 before it goes on, so nobody gets hit while their
hand is still on the mouse. Press P during the countdown to stop it again.

Opening the game's Escape menu pauses everyone too, and closing it starts the countdown. Closing your menu only
resumes a pause your menu started, so it never cancels a teammate's pause.

## Who needs it

- **The host must have the mod.** Enemies and timers run on the host's game, so that's where the pause happens. If
  the host doesn't have it, pressing P tells you so and nothing else happens.
- **Everyone who wants to pause, or see the countdown, needs it too.** A player without the mod sees the enemies stop
  but can still walk around, and gets no warning before the game goes on.
  The pause screen names anyone in the run who doesn't have the mod.

It also works on your own, as a pause with a countdown.

## Settings

In `BepInEx/config/com.stefanws0.spellbrigadecooppause.cfg`, created on first launch:

- `Enabled`: on or off
- `PauseKey`: the key (default `P`)
- `PauseWithMenu`: the Escape menu pauses everyone too (default on)
- `CountdownSeconds`: countdown length, 0 to 10 (default 3). The host's setting is used.
- `PauseCooldownSeconds`: after their pause ends, a player waits this long before pausing again (default 10, 0 is
  off). The host never waits. The host's setting is used.
- `OnlyPauserResumes`: only the player who paused, or the host, can resume (default off). The host's setting is used.

Source and bug reports: https://github.com/stefanws0/Spell-brigade-coop-pause
