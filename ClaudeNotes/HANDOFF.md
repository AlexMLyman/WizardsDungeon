# Handoff notes for Claude

For a Claude session on another device. Written 2026-12-16, on branch `level-foundation`. These are the things that aren't in the code or the other notes. Read `CLAUDE.md` and `DESIGN.md` first; `Assets/Scripts/PROJECT_NOTES.md` covers the code.

If this disagrees with `DESIGN.md` or with Alex, they win. Update **Where things stand** whenever Alex asks for a commit.

## Working with Alex

- **Alex decides when to commit.** Never ask, offer, or end a reply with it. Update `DEVLOG.md` first, so it's included.
- **Leave `ProjectSettings/ProjectSettings.asset` out of commits.** The Editor keeps emptying its `preloadedAssets` list.
- **Talk about looks before building them.** For anything with a new look or feel, describe it, give options with a recommendation, and wait for a yes. Pictures mocked up on a real screenshot work well. Agreeing to a topic isn't agreeing to a look. Bug fixes, tuning Alex asked for and agreed behavior don't need this.
- **Alex judges by playing.** Work in small rounds and end replies with what to playtest.
- **Don't delete things or systems without asking.** The effects packs in `Assets/Sprites/fx` are unused but stay, just in case.
- **Never overwrite or regenerate the goblin and orc PNGs** in `Assets/Sprites/enemies/goblins`. Alex edits them in Aseprite.
- **The 32 Rogues license is settled:** its AI clause is about training models. Don't raise it again, and never train on the sprites.
- Use they/them for anyone whose pronouns haven't been stated.

## Taste, learned the hard way

- Shots and effects must face the player. Drawings seen from the side look terrible in flight.
- Simple Kenney tiles in one color beat detailed effects. All weapons' shots and hits should look like one family.
- Things with weight beat things that play in place: Alex missed the bouncing specks as soon as they were gone.
- Effects are as chunky as the enemies, never finer. Made-up geometric shapes look bad; cut pieces from the sprite instead.
- Dithering means magic. Physical things are solid.
- No solid color flashes on enemies, and no pause on kills.
- No red blood by default, because children will play. Each enemy has its own colored stuffing. Not too much goo on the floor.
- Sprites lean, squash and flip around their feet, and weapons never go into the floor.
- An attack has to be a real threat: stepping back slightly shouldn't dodge it.
- Most enemies are easy to kill and come in swarms.
- Smoothness comes first.

## Where things stand

**Finished and approved:** zombie, Phantom, and the knife, club and mage goblins.

**Now: the weapon overhaul.** The plan is in `DESIGN.md` under Combat. Only the shot visuals have been started:

- Staff: a round spark. Its hit is a quick pop, then flame specks that scatter and bounce (`StaffHit`).
- Amulet and book: their original specks, for comparison.
- `AmuletHit` and `BookHit` are the burst alone, and unused.

**Waiting for Alex:**

1. Is the staff's mix better than the plain specks? If so, do the same for the amulet and book in their own colors. If not, put `FireParticles` back as the staff's hit.
2. Is the spark better than the old flame?
3. Do the staff's red flame specks look like blood drops?
4. Which HUD: corners, or a Doom-style status bar with the wizard's face getting beaten up (suggested)? See `mockups/hud_looks.png`.
5. Should a weapon that overheats lock until it's cool (suggested)?
6. Runes for the book to shoot instead of coins. Alex found a possible source: https://github.com/psb1558/Junicode-font (details in `DESIGN.md`). Next step: show Alex a sheet of pixel runes to choose from.

**Suggested order after that:** a stronger kick for each weapon; heat and its display, then rebalance the amulet and book; the HUD with armor; potion grenades; the flame staff; special attacks; then the four orcs, which are drawn but not in the game.

**Facts about the weapons today**

- `Weapon.Tick` only runs for the weapon in hand, so the others don't cool down while put away. Heat needs that changed.
- Letting go of the trigger resets the book's round counter to zero.
- The staff and book both do 15 damage, up to 10 times a second. The amulet does 8 x 5, twice a second.
- All three have nearly the same kick: `recoilAngleX` 30 on `UIWeaponFireAnim`.
- Armor works in `PlayerStats` (absorbs half) and `Pickup`, but has no bar and no pickups.
- Alex tried steady glows on held weapons before and didn't want them. A brief flash when firing hasn't been tried.

**Small leftovers**

- `Arena.unity` still has switched-off `flames` and `popping` objects under MainCamera > Weapons > Book and Amulet. Alex agreed to delete them; the other scenes are done.
- `GoblinKnifeBouncy.prefab` was only for comparison. Alex hasn't answered about deleting it.
- `Starter` and `LevelLook` each have one Phantom that isn't linked to its prefab.
- A WebGL build hasn't been tested since the goblins were added.

## Testing without touching the real project

Never run Unity in batch mode on the real project. Use a copy outside the repo:

```
sh ClaudeNotes/tools/make_test_copy.sh <copy folder>
UNITY=<path to Unity 6000.5.2f1> sh ClaudeNotes/tools/run_test.sh <copy folder>
```

It opens the Arena, plays 5 seconds, prints lines starting with `CI` and saves a picture in `<copy folder>/shots`. Put the real test in `Assets/Editor/TestRun.cs` in the copy. Checked on Windows with Git Bash.

- Make changes in the copy, test, look at the pictures, then copy the files and their `.meta` files to the real project.
- Before copying, check that Alex hasn't changed those files in the meantime.
- Don't edit a scene on disk while it's open in the Editor. Give Alex the steps instead.
- `WaitForEndOfFrame` never fires in batch mode, so the run hangs. To measure sprite poses, use `CinemachineCore.CameraUpdatedEvent`.
- If a run hangs, stop only the Unity process using the test copy, then delete `Temp/UnityLockfile` in the copy.

## What's in this folder

- `tools/make_test_copy.sh`, `run_test.sh`, `TestRun.cs.txt`: the test setup above.
- `tools/patch_helper.py`: `patch(file, [(old, new)])` replaces exact text and stops if it isn't found exactly once. Keeps line endings.
- `tools/cut_club_goblin.py`, `cut_goblin_mage.py`: recut the goblins' pieces, dead sprite and fireball from their PNGs, if Alex redraws them. Run with the path to `Assets`. They write the `_parts` and `_dead` files, never the originals.
- `tools/example_make_prefab.cs.txt`, `example_fight_test.cs.txt`: examples of building a prefab in code and testing a fight. They rely on helpers that aren't included, so use them for reference only.
- `mockups/`: the pictures Alex was shown, and the Python scripts (Pillow) that drew the HUD and shot ones. Run them from inside that folder.
  - `staff_looks.png`: A and B rejected; C's hit stages liked.
  - `one_family.png`: the simpler direction Alex reacted to.
  - `new_shots.png`: the spark was tried; letters became runes.
  - `hud_looks.png`: not answered yet.
