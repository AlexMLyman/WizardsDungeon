# Wizards Dungeon: Design Overview

Written 2026-12-15 from a conversation with Alex. This is the direction for the game. For how the code works today, see `Assets/Scripts/PROJECT_NOTES.md`.

Items marked **(proposed)** were suggested by Claude and accepted as the working plan, but haven't been tested in the game.

## The game

An arcade-style boomer shooter: a short episode of levels beaten in sequence. It should feel fast and kinetic, closer to newer Doom than to a cover shooter. The player charges through the dungeon, and the monsters should be scared of them.

**Story:** you are the king's wizard, unjustly thrown in the dungeon. Escape to save the king. An arcade-style opening a few seconds long tells this.

**First release:** WebGL on itch.io. About 10 levels if they are very short, about 3 if they are longer, possibly only 1.

## Platform

- Desktop browsers, with keyboard and mouse or a gamepad. No phones or touch controls.
- Everything must work on a gamepad, including every menu.
- The game is lightweight, but smoothness comes first: don't trade away frame rate or resolution.

## Art direction

- **Environment and particle effects:** Kenney 1-bit tiles (16x16). The environment is off-white on black, adjustable in one place (`EnvironmentPalette`).
- **Enemies, items, weapons, props and dressing:** colorful 32x32 sprites from 32 Rogues. Don't use Kenney pieces for props. The mixed pixel scale is deliberate.
- Everything is billboarded and unlit.
- **No frame animation by default.** Life comes from transforms (bob, sway, squash), color, particles and other juice. If a sprite comes with animation, using it is an option.
- **Keep as is:** weapon bob and firing deformation, Shuriken weapon particles, pickup animation, camera sway, dash FOV punch.

## Levels

- Generated in the editor, then hand-tweaked and vetted. Players get fixed, vetted levels.
- Goals are a mix of reaching the exit, finding keys, clearing rooms, and secrets. Don't get bogged down in key hunting.
- **Floor:** drawn by code. Edge pieces around the border, plus scattered detail pieces that show where the floor is.
- **Stay on the 16x16 grid.** Repeat simple Kenney tiles with plain, regular spacing, like an 80s or 90s game. Change them only as much as tiling needs.
- **Tile placement follows rules, not chance.** Borders never break or jump in thickness, stones form whole patches, and pillars and windows are evenly spaced.
- **Ceiling:** dim stone slabs, so it reads as a ceiling without competing with the walls. Plain black looked unfinished. Kept for now; Alex isn't sold on any of the patterns yet.
- **Room height:** mix 1-block (3 m) and 2-block (6 m) spaces. Two blocks leave room for a full jump; one block suits passages and low side areas.
- **Torches, lanterns and braziers:** add life to rooms, using the 32 Rogues sprites. No Kenney candles or candelabras. No real lighting: a translucent orange halo, plus a soft orange tint on nearby tiles while black stays black. Keep the orange restrained. Other useful environment art in the 1-bit pack (`colored_packed.png`, column,row from the top left): arch 4,13; barred gate 12,11; hook 12,13.
- **Magic glow:** shots and impacts use the same halo and tile tint as the torches, each in its own color. No glow on held weapons. Keep flames and glows restrained.
- **Dressing:** blood, bones, slime and pentagrams from the 32x32 pack, placed by hand anywhere on floors and walls, off the grid.
- **Hazards:** lava pits that deal damage and bounce the player back up, not instant death. Build during level design. Water is decorative for now (proposed).
- **Height (proposed):** one floor with ledges, ramps and pits. No stacked storeys in the first release.

## Combat

- **Weapons:** the player starts with only the staff, which works like a pistol. The others are acquired along the way; how is undecided.
- **Enemies:** about 4 types with about 4 variants each, using as much of the sprite sheet as possible. Enemies are a main source of visual variety.
- **Boss:** at least one.
- **Special attack:** charged by mana. Hits many enemies for heavy damage and should feel very powerful. Exact form undecided.
- **Dash effect:** streaks fly past opposite to the dash: outward from the middle going forward, inward going back, and across the screen with a camera lean going sideways. Forward and sideways must read completely differently. Built 2026-12-15.
- **Phantom charge-up:** built, being tuned. Specks pull inward and a skull grows at its chest while it squashes and its own colors brighten, then it springs up as it fires. No solid color flash.
- **Phantom projectile:** built, being tuned. A pale Kenney skull with an indigo glow and trail. Walls stop it.

## Sound (later)

Chiptune, 8-bit to 64-bit in feel. Medieval, possibly leaning toward early-Doom-style rock. Sound effects to match.

## Order of work

1. **Foundation:** sprite import cleanup, one-color control for the off-white, WebGL quality fix, then a test WebGL build.
2. **Level look:** automatic floor, taller rooms.
3. **Combat feel:** dash, then Phantom's charge-up and projectile.
4. **Generator:** rooms and connections, then keys, secrets and room clears.
5. **Content:** enemy types and variants, weapon pickups, special attack, boss.
6. **Finish:** menus, sound, opening cutscene. Also WebGL performance: the first browser build (2026-12-15) worked, but the frame rate was a little low.

## Undecided

- **Environment color:** too white makes the background busy, too dark makes it dull. Look at this again later.
- What happens on death: restart the level, restart the episode, or lose a life.
- What score is for.
- How weapons are acquired.
- What the special attack does.
