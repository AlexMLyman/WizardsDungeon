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

**Now: the weapon overhaul.** The plan is in `DESIGN.md` under Combat.

**2026-12-24 (committed):** potions are a stack, drawn at 1.5x; the full-mana sparkles are gone; HUD bar fills square; a push does 40 to a frozen enemy (`PushWave.frozenDamage`).

**2026-12-26 (committed; Alex: "seems good"): the starting staff's look is done.** All of it is in DESIGN.md (Combat, the staff bullet), round by round. In short:
- Hidden cap of 5 clicks a second (`Weapon.maxClicksPerSecond`), early clicks held 0.12 s. The fling-back kick stays.
- `StaffLife` on the held staff in the Arena (only there so far): scarlet gem ("Scarlet 1" recolor of `staff.png`), glint, halo, three orbiting motes that squeeze into the gem on each shot (`squeezeTime`). Wisps are off.
- The shot (`Tracer.prefab`, every scene): a 12x12 boiling scarlet blob (`staff_blob_0..5`, 15 fps), no wobble. `ShotTrail` (ember trail) is on it but disabled.
- The hit (`StaffOrbHit.prefab`, `OrbShatter.cs`): a drawn flash; on walls and floors only, a splat with a glow that dims from the moment it lands; the orb breaks back into twinkling motes (Pieces = Motes; Shards kept as plan B); plus 1-3 tumbling droplets/mini blobs (`Specks`) and one upright spark cross (`Sparks`), from `staff_specks.png` on `StaffSpecks.mat`. `StaffHit.prefab` is no longer used by the staff.
- The look rule for every weapon came out of this (DESIGN.md): drawn pixels on the weapon show it's alive; firing, they become the shot; shots are 2-3 color drawn sprites; the hit breaks into pieces that suit the shot.
- Potion push on the player doubled (fire 7 m / lift 6, ice 5/4, poison 3/2.5).
- `ElectricSparks.prefab` shows modified from a Unity re-save only; left out of the commit.

**2026-12-26 (committed; Alex: "This is great", then "commit the working staff"): the staff's special, `CrimsonBloom`** (Q, on the Arena staff only). Every round is in DESIGN.md (Combat, "What a special is for"). Gather (dithered dark via `CrimsonDark.hlsl` in the tile and lava shaders, crimson rings, staff lifted in the right hand, halo turns to graded dither, motes sucked in, half behind the staff), Mark (three motes on each enemy in view), Run (one big blob chains through them, aimed one first; ArcPixels core from 6 m out, sparks, sideways motes), Release (trail flashes white and bursts, time snaps back). Specials guard the player: `SpecialCast.ClearShots` on cast and `SpecialCast.Guard` while it plays (enemy shots fizzle before moving); Skyfall uses it too. After the commit: **Always Full Mana** is off again in the Arena, and the staff's `StaffLife` and `CrimsonBloom` were copied from the Arena onto the staff in Starter, LevelLook and Generated (their staffs otherwise matched the Arena's). Tested in Starter: 8 of 9 killed, no errors. Saving LevelLook made Unity reorder the whole file (a 23,000-line diff of the same objects); Starter and Generated only gained the two components.

**2026-12-27 (committed; Alex: "a great start", "looking good overall"): the book, done for now.** All of it is in DESIGN.md (Combat, the book bullets). In short, all on the Arena's book only:
- The shot (`RuneShot.prefab`, `RuneShot.cs`): gold runes (`book_runes.png`, 24 runes, 30% bigger), look B "shedding", no outline (Alex: nothing else in the game is outlined). Trail and halo toned down for rapid fire. Light dimmed for ordinary fire (`RuneHit.NormalLight` 0.55; prefab GlowSource 0.55); the special's shots light up as before.
- The hit (`RuneHit.cs`, look Spark, the default; H cycles looks and J fades in the Editor): spark hit with a small shatter; on walls a flat amber mark cut to the wall, dithering out by 0.8 s, its light fading with it.
- Charge (`MachineGun` Recharges, on in the Arena only): 17 shots, 20 a second back from 0.2 s after the last shot, 0.5 s lock when empty, recharges while put away (it counts the time since it last ran). Retuned (Alex: hits, staggers, pushes, a few shots to kill): 8 damage, Fire Rate 0.15 (about 6 a second), push 90.
- `BookRunes`: 10 runes in gold coins (twice the book's resolution, smooth) on a tilted orbit (Shape 1; K cycles halo, halfway, orbit), on a spring from the book; spent ones leave dark empty coins.
- The special, `RuneTorrent` (Q): gather 0.6 s (dark, rune rain down the walls, rings of runes on the ceiling, big gold rune marks scorched into walls, orbit spins up), then the book fires by itself for 4 s at 0.3 game speed: 20 double-size runes a real second, 25 damage, 400 push, flying in real time and growing from normal size over 5 m so they don't cover the aim. You aim. Then release. Darkness: `CrimsonDark.hlsl` with `_DarkStyle` 1 (`RuneRain`, about 60% of columns, only heads bright) and `_CeilStyle` (L cycles: rings every 6 m turning opposite ways, the default; twinkle; gold grid lines). Alex: the opposite rings are great.
- New shared bits: `Weapon.FireBonus` (a special firing the weapon's own shot), `Projectile.RealTime` and `GrowTo`, `MachineGun.Held`.
- **Always Full Mana** is on in all four scenes and is now the script's default (Alex wanted it for testing). Turn it off when mana should count again; ask first.
- LevelLook.unity is in this commit with Unity's whole-file reorder from 2026-12-26.

**2026-12-28 (committed): Crimson Bloom reworked, and grenade fades.** Every round is in DESIGN.md (Combat, "Crimson Bloom reworked").
- The run: back and forth through everyone in view (`PlanRoute`): a swing out to the side, then passes nearest to nearest, a 1.5 m overshoot and a half-circle loop 5 m across between passes, 70 m/s. Hits: 3 per enemy, max 20, at least 2 each. **No kills during the run:** hits stagger and push (`TakeDamage(0)`); the damage (60 a hit, +100 on the first hit of the aimed one) is held in `_owed` and paid at the release (`PayOut`, also when cut short). The old Run Speed, Damage, Aimed Damage and Force fields were replaced (their scene values no longer apply).
- Hits in real time (the special slows the game to 0.15, so game-time effects were swallowed): the staff hit at 1.8x with `OrbShatter.RealTime`, a white flash, ring and sparks pulled 0.6 m to the camera side of the sprite (`frontPull`); far off they keep their world size (`Dot.world`); `Enemy.HitPop` pops and tips the sprite (`EnemySquashHop.Pop`, `Billboard.Tip`, unscaled time; each still the only writer of its transform). The ball stitches through each enemy, 0.8 m in front then behind, alternating (`stitchDepth`).
- The dark (`darkTouch` BallLight, `_DarkStyle` 3): the ball is the room's only light with an afterglow (`_CrimsonBall`, `_CrimsonGlow[32]`); 160 motes hang in the air and get swept up (Alex likes them a lot); burns along the floor under the path and scorch lines on close walls (`_CrimsonBurn[80]`), flashing white at the release; a faint crimson haze on the floor (`floorTouch` Haze; F cycles None, Boil, Haze, Seams in the Editor) and a fainter one on the ceiling (not yet seen by Alex). Veins (`DarkTouch.Veins`) and rings are kept as options. Colors go to the shader with `ForShader` (linear), or they come out pale.
- Fire grenade rim and whoosh, and poison rim, fade with height on walls like the ice's (Alex: good).
- Test GIFs are in `ClaudeNotes/mockups/crimson_bloom/` (about 90 MB, left out of git).

**2026-12-29 (committed; Alex: all four weapons "mostly done"): the amulet.** Arena only. Details in DESIGN.md (Combat, the amulet and Constellation paragraphs).
- Look: teal crystal (`amulet_crystal.png`), cord loop redrawn by code each frame with secondary motion (`AmuletLife`), sparkles only on the crystal, readiness halo that pops when charged plus slow orbiting motes while ready.
- Shot: `ShardShot.prefab` (`ShardShot.cs`), crystal shards with halos (`GlowHaloShard.mat`), flatter spread; hit `ShardHit.cs`, bouncing gem bits kept, specks left in walls that fade.
- The book's empty rune coins are a little brighter. No weapon switching during a special.
- Special `Constellation` (Q): darkens (`CrimsonDark.hlsl` `_DarkStyle` 4), stars fly from the amulet, then 23 drawn figures (6 familiar, 6 zodiac, 11 made up; `ClaudeNotes/mockups/urania/sky_set.py` writes their data) laid flat on ceiling and walls and folded round corners, one per 60 m2 of floor (3 to 16). Per-figure bounding spheres keep the shader cheap. Attack Wave (Hail kept as an option): a low ring wall of stars (`StarDome.shader`, `Resources/StarDome.mat`, 1.6 m, two layers turning opposite ways, carries on down off ledges); enemies in sight are thrown like the push and hit by a swarm of multicoloured sparkles; 140 damage, kills anything left under 30%. Rule: every special clears a room, with mild differences.
- DESIGN.md also has: darkening means special (every special darkens), and a list of one-use magic item ideas (colour flip, veins, life drain, webs, vines).
- Left out of git: `mockups/crimson_bloom/` (90 MB) and `mockups/urania/` plates, debug renders and downloaded scans.

**Next (Alex, 2026-12-29):** the small to-do items: finish environmental hazards and a couple of things with the brick tiling. Then a full rework of enemy health and weapon damage, then more enemies. (The amulet's kick was dropped, 2027-01-01: Alex likes the amulet as it is.)

**Damage today (Arena):** crimson staff 15 a click, 5 clicks a second at most (60-75 a second); storm staff about 40 a ball on a direct hit plus 25 to each enemy within 4 m, about one ball a second; book 8 a shot, about 6 a second (about 48 a second), 17 shots a charge. Enemy health: knife goblin and mage 10, club goblin 20, Phantom 30, zombie 35.

**2026-12-31 (committed): hazards, bricks, flames, puzzle doors, HUD.** Details in PROJECT_NOTES ("Doors, keys and locked rooms", hazards) and DESIGN.md.
- Poison pool block (`Poison.asset`, `PoisonPool.mat`, `PoisonSplash.prefab`): bubbles, motes, damage lingers about 3 s after leaving, slows walking. The Arena's lava is poison for testing (`SwapPool.cs.txt` in an old scratchpad restored it; rebuild if needed). Ice (`Ice.cs`, `IceFloor.mat`) shelved: barely slippery, removed from the Arena. Rune wards pinned: burning orange-red.
- Bricks: ramp kept striped, bricks run on into the next piece, the 1 px offset fixed; UvInset 0.00002. The window double-black edges are **unresolved** (Alex: keep what we have).
- Aim zoom off (`aimZoom = false`).
- Flames: `FlameProp.shader`/`FlameProp.mat`, per-level flame look on `EnvironmentPalette` (Arena: EerieBlue), three-tone sprites, 7 fps. `Lightable` torches are lit by any weapon's hits, including the storm staff's special. Props take no marks (`SurfaceMarks`). Brazier hitbox back on. `torch_unlit.png` is a stand-in for Alex to redraw.
- `TorchDoor` (+ `TorchDoor1`, `TorchDoor3` prefabs): grey 33x33 door, sockets light as its torches do, opens when all are lit. `GateDoor` (see-through bars, needs a `MetalKey`; `KeyKind` Gold/Metal). `Scroll` pickup: one special item, HUD top right; what it does is open. Barrels: tiles.png barrel recoloured to the chest (original in `mockups/puzzle_doors/originals/`), plus `BarrelDark`.
- HUD: health 122 and mana 137 wide, 11 high; keys on their own row; a steel readiness bar (like armor, 40x3) under the weapon that flashes white when ready. Arena only.
- Arena test props: TorchDoor (test), GateDoor (test), keys, scroll, BarrelDark, unlit brazier and lantern.
- Next: other locks (pressure plates, rune hits, switches), rune wards, set dressing (pentagrams, coffin spawners), then the enemy health/damage rework and more enemies.

**2027-01-01, evening (committed): slimes, and the rune ward's points.** The roster sources are decided (DESIGN.md, Combat: most of the monster sheet, some rogues-sheet people, hardly any animals; the lich and familiar). Labelled sheets: `ClaudeNotes/mockups/enemies/`. `SlimeBig` splits into two `SlimeSmall` (`SlimeSplit`); they bounce (`EnemyBrain.hopHeight`, `EnemySquashHop.bounceSquash`), pounce, and poison on a hit (3 ticks of 3, on trial). Small slimes leave four upright blobs (`BodyParts.allRound`, `upright`). One big slime at the far end of the Halls hallway; `SlimeBig` is in the Arena roster. Details in PROJECT_NOTES ("Zombie and flying apart": Slimes). The rune ward recharges by lighting its five points in turn (`ward_points.py`). **Next (Alex): the merged slimebodies** (they split into slimebodies).

**2027-01-01, later (committed): rune wards, coffin spawners, loot, sprint fix, special item groundwork.** Rune wards (pillar of fire, white smoke puffs), coffin spawners, a decorative off-white pentagram, the Arena cleaned for combat testing (lava restored, extra doors and braziers gone; Always Full Mana still on there), the HUD in Starter, a mana-bar blink when a special is refused, book runes swinging on a dash, the loot split (pots coins and food, light barrel health, dark barrel magic, always one drop; chests gold plus a 30% grenade), the sprint toggle debounced (DualSense release bounce). Bindings: weapon special on the left trigger, grenade right bumper, left bumper free for the special item. Crystal ball sprite drawn. Details in PROJECT_NOTES ("Doors, keys and locked rooms": Rune wards, Decorative pentagram, Coffin spawners; `Inputs.cs` sprint) and DESIGN.md (Hazards, Special items, loot). Special items are parked: what each does and whether the scroll is one are open; candidates are listed in DESIGN.md. **Next (Alex): enemies.**

**2027-01-01 (committed): wall buttons and the Halls test level.** Details in PROJECT_NOTES ("Doors, keys and locked rooms": Wall buttons, Halls test level).
- Readiness bar dimmer (half-bright steel, no shine); health 122, mana 137.
- `Props/Button.prefab`: 32 Rogues pressure plate, door-grey rim, plain; shot: white flash, swell, stays dark. A `Lightable` (new Lit Sprite, Flash Sprite, Pop fields), so `TorchDoor` takes buttons. `ButtonDoor1.prefab` has a blue pip socket. Kenney art was rejected for these (style mismatch).
- `Assets/Scenes/Halls.unity` (Alex: "This all works"): corridor and rooms for each door and hazard, one of each enemy, a spare room. Orange flames, Always Full Mana off. Made by `ClaudeNotes/tools/HallsSetup.cs.txt` (must `Bake()`). Not in Build Settings. The Arena still has its button/door test pieces.
- Next: rune wards, set dressing (pentagram from 32 Rogues, coffin spawners), more locks if wanted (pressure plates on the floor), then the enemy health/damage rework.

**Plan for the next two sessions (Alex, 2026-12-26):** now that two weapons are liked (the starting staff and the storm staff), work through the last two, the amulet and the book: each gets the look rule (drawn aliveness on the weapon, the shot made from it, a 2-3 color sprite shot, a fitting shatter), its heat or recharge shown on the weapon itself, and its own special (darkening with its own touch, enemy shots guarded). After that, throwables and the UI are in good shape, and the work moves on to adding enemies and designing levels.

**Potions and the storm staff's special (2026-12-23):** fire, ice and poison potion grenades and the Skyfall special are built and committed; details in PROJECT_NOTES "Potion grenades and status effects" and "Skyfall". Fire and ice approved; poison approved for now (2026-12-23) after a retune (cloud 3.5 m, 4.5 per tick inside, 2.25 after, 3 bubbles a sting). Skyfall: Alex "This is great. Let's keep this for now." **Test switches:** off in the Arena since 2026-12-23 (Alex wanted it playable for real); still on (Infinite potions, kind Poison) in Starter and LevelLook. **Free Specials** is now one switch on `PlayerStats` for every special (Alex, 2026-12-26; it replaced each weapon's own `freeSpecial`): on in Starter and Generated, off in the Arena and LevelLook. Ask Alex before turning those off. Bottles follow Alex's shape-means-kind scheme (DESIGN.md, Combat); health and mana pickups come big (50) and small (25); food gives 10; coins come in four sizes (5, 10, 25, 50; `Coin` is the breakables' loot, a variant of `Coins`, so don't overwrite it). Armor: `LightArmor` (robe, +25) and `HeavyArmor` (quilted coat, +100), no HUD bar yet. Panic chances now 0.5 each (Alex). Open items resolved 2027-01-01: phantom panic dropped (Alex); enemies avoiding danger areas parked under **upgrade wayfinding** (DESIGN.md), a major job once there are more enemies; a refused special now blinks the empty part of the mana bar; the HUD is in Starter.

**Electric bomb launcher (2026-12-22):** "StormStaff", `BombLauncher` + `ElectricBomb`, weapon 4; details in PROJECT_NOTES "Weapons roster". Alex: the playtest "feels okay now". Blast cut to 2.6 m; it should end up smaller than the potion grenades. The staff's ball, crawl and pop, the hit radius and the direct-hit charge are done; Alex calls it the one weapon that looks good. Next: potion grenades (reusing the bomb's sphere, field, whoosh and danger-area ideas), then this weapon's special. The Arena's `steady` waves (1-3 of a shuffled roster of all five enemies, no escalation) are for testing weapon feel. The flat-lightning files and `StaffElectricHit`/`ElectricHit` were deleted. Electric colors: violet, not formally chosen.

**Waiting for Alex:**

1. The amulet and book still have their original specks; they get the staff's look rule later.
2. HUD: `PixelHUD` is built, in the Arena only (2026-12-23); details in DESIGN.md ("HUD"). The weapon slots were taken out (2026-12-23, too busy). Brought to Starter 2027-01-01 (a copy of the Arena's, hiding Starter's old Health, Mana, HealthNumber, ManaNumber and ScoreNumber; checked in play).
3. (The book's is done: `BookRunes`, see 2026-12-27.) Heat and recharge, decided 2026-12-23: the amulet and storm staff lock out after each shot until their bar drains; the book heats and locks only when completely full. Not built. The staff has no bar, only a hidden fire-rate cap. The weapon slots exist to show each weapon's heat (see DESIGN.md). Placement mockups: `mockups/slots.png` (from `slots.py`, on a real Arena frame), shown 2026-12-23: 1. held weapon's bar under the crosshair plus a column of slots on the right edge; 2. a row of slots above health, bottom left. Alex turned both down: too busy, and the slots were taken out of `PixelHUD`. No slots; each weapon shows its own heat or recharge, like the storm staff, with maybe one bar for the weapon in hand as a fallback.
4. (Done 2026-12-27: the book shoots runes.) Runes for the book to shoot instead of coins. Alex found a possible source: https://github.com/psb1558/Junicode-font (details in `DESIGN.md`). Next step: show Alex a sheet of pixel runes to choose from.

**Suggested order after that:** a stronger kick for each weapon; heat and its display, then rebalance the amulet and book; the HUD with armor; potion grenades; the flame staff; special attacks; then the four orcs, which are drawn but not in the game.

**Facts about the weapons today**

- `Weapon.Tick` only runs for the weapon in hand, so the others don't cool down while put away. Heat needs that changed.
- The book (Arena) recharges, and keeps recharging while put away; elsewhere letting go still resets its round counter.
- The staff does 15 damage, up to 5 clicks a second; the Arena's book 8, about 6 times a second. The amulet does 8 x 5, twice a second.
- All three have nearly the same kick: `recoilAngleX` 30 on `UIWeaponFireAnim`.
- Armor works in `PlayerStats` (absorbs half) and `Pickup`, but has no bar and no pickups.
- Alex tried steady glows on held weapons before and didn't want them. A brief flash when firing hasn't been tried.

**Small leftovers**

- `Arena.unity` still has switched-off `flames` and `popping` objects under MainCamera > Weapons > Book and Amulet. Alex agreed to delete them; the other scenes are done.
- `GoblinKnifeBouncy.prefab` was only for comparison. Alex hasn't answered about deleting it.
- `Starter` and `LevelLook` each have one Phantom that isn't linked to its prefab.
- A WebGL build hasn't been tested since the goblins were added.

## Automatic tests in batch mode

- In batch mode `Time.unscaledDeltaTime` is the real time per frame, about 0.002 s, even with `captureFramerate` set. Anything timed in real seconds (the specials) runs about 8 times slower than in the game; time captures by `Time.unscaledTime`, not by frame count. Use `RuntimeInitializeOnLoadMethod(AfterSceneLoad)` with a SessionState flag to start a test runner, not `playModeStateChanged`, and don't wait on `WaitForEndOfFrame` (it never comes in batch mode).

Running Unity in batch mode on the real project is allowed (Alex, 2026-12-22). Unity refuses if the Editor already has the project open, so it only works when Alex isn't in it.

```
UNITY=<path to Unity 6000.5.2f1> sh ClaudeNotes/tools/run_test.sh <project folder>
```

It opens the Arena, plays 5 seconds, prints lines starting with `CI` and saves a picture in `<project folder>/shots`. Put the test in `Assets/Editor/TestRun.cs` (from `tools/TestRun.cs.txt`). Checked on Windows with Git Bash. On this PC (the Windows desktop) Unity is at `C:/Program Files/Unity/Hub/Editor/6000.5.2f1/Editor/Unity.exe`.

- In the real project, take `TestRun.cs`, `shots/` and anything the test made back out afterwards, and don't let a test save changes to prefabs or scenes Alex didn't ask for.
- For a test that has to change prefabs or scenes to try something out, a throwaway copy is still handy: `sh ClaudeNotes/tools/make_test_copy.sh <copy folder>` (outside the repo). Copying `Library` takes a while (several GB).
- Don't edit a scene on disk while it's open in the Editor. Give Alex the steps instead.
- `WaitForEndOfFrame` never fires in batch mode, so the run hangs. To measure sprite poses, use `CinemachineCore.CameraUpdatedEvent`.
- If a run hangs, stop only the Unity process the test started, then delete `Temp/UnityLockfile` in that project.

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
  - `runes.png` (from `runes.py`, which takes the Junicode .ttf path): the 24 Elder Futhark as 16x16 tiles with Kenney-letter strokes, shown to Alex 2026-12-18. Alex wants all 24, centered on their pixel center of mass.
  - `runes_looks.png` (from `runes_looks.py`): six ways to make the rune shots more substantial. None appealed to Alex, which led to the palette question below.
  - `staff_bolt.png` (from `staff_bolt.py`): the staff as an electricity bolt (crackling frames, hit burst, fork to a neighbor, bouncing sparks) in red, violet and blue-white. Alex (2026-12-22): no fork; wants pulses spreading out in a fractal pattern like slow-motion lightning, and wants it done in a performant way.
  - `bomb_weapon_choices.png` (from `bomb_weapon_choices.py`): 32 Rogues items the electric bomb launcher could be (staves, crossbows, spear, trident, pendants, potions, scrolls). Shown 2026-12-22. Alex: any item can be any weapon, staves can repeat (color and effects tell them apart). The bomb launcher got the cross staff, held two-handed and pointed forward.
  - `staff_lightning.png` (from `staff_lightning.py`, which imports `staff_bolt.py`): the staff hit as slow-motion lightning. Stepped leaders pulse out and branch, one reaches the floor, the channel flashes, then it dithers away, in violet and blue-white. Planned as one billboard quad with a baked distance-along-branch texture and a time-threshold shader (like the push ring). Shown 2026-12-22. Built for playtesting the same day: `LightningHit` (on the new `StaffLightningHit` prefab, now the `Tracer`'s Hit Effect in place of `StaffHit`) starts a pooled `LightningStrike`; trees are baked once by `LightningTrees`; drawn by `Custom/Lightning`. No floor sparks yet, and the shot itself is still the red tracer. To go back, set the Tracer's Hit Effect to `StaffHit`.
  - Alex (2026-12-22): "too flat". A drawn hit sinks into the floor or ceiling; the 3D bounce is what matters (now a rule in DESIGN.md). Replaced the same day by **arcs and sparks**: the `Tracer` has an `ElectricBolt` (crackling frames drawn in code, drops sparks, glow recolored) and its Hit Effect is `StaffElectricHit` (`ElectricHit`: sparks thrown back at the shooter, plus up to 3 pooled `ElectricArc`s to the floor or nearby walls, each throwing sparks where it lands). All sparks go into one shared copy of `ElectricSparks.prefab` (world collision, a zap sub-emitter on bounces). Colors from `ElectricPalette` (violet by default; not chosen yet). The flat lightning files were deleted later that day. `StaffHit` is unused by the staff but kept.
  - Later the same day Alex loved the arcs but not on a quick shot, and the in-flight sparks were too much. The `Tracer` was restored from git (red `StaffHit` again, no `ElectricBolt`). `ElectricSparks.prefab`, `Electric.mat` and the `Electric*` scripts went into the electric bomb weapon (`StaffElectricHit` was deleted later) (see DESIGN.md).
  - `palettes.png` (from `palettes.py`): effect colors in the game now, and proposed 3-color sets for each weapon and potion. Shown 2026-12-18. Alex's framing: nearly every effect is 2-3 related colors with particles blending between two of them; weapons should get a ~3-color set for their shot and special, worked out together with the HUD. There will be more things than colors, and weapon sprites may be recolored to match their shots.
