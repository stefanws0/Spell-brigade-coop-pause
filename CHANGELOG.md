# Changelog

## 0.1.4

- The banner look (dark band with gold lines, game visible above and below) is now the default for the pause text. Set `Look = Plain` under [Overlay] for the old look. If you already ran 0.1.3, your config keeps its saved value until you change it.

## 0.1.3

- New optional look for the pause text: a dark band with gold lines across the middle of the screen, with the game still visible above and below. Set `Look = Banner` under [Overlay]; the plain look stays the default.

## 0.1.2

- The resume countdown now ticks on 3, 2, 1 and plays a sound on GO, so you hear the game coming back even when you look away. Each number (and GO!) also pops in instead of just appearing. They are the game's own sounds and can be changed or switched off under [Sound].

## 0.1.1

- Lighter for the host: the players in the run are read from the game's own list instead of searching the whole level every 2 seconds (a dropped frame each time on a slower PC), and nothing is built every frame while nobody has paused.

## 0.1.0

- First version: any player pauses everyone (P or the Escape menu), resuming goes by vote (more than half of the players with the mod by default), then counts down 3-2-1. Not tested in game yet.
