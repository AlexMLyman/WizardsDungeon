# Wizards Dungeon: Design Overview

Written 2026-12-15 from a conversation with Alex. This is the direction for the game. For how the code works today, see `Assets/Scripts/PROJECT_NOTES.md`.

Items marked **(proposed)** were suggested by Claude and accepted as the working plan, but haven't been tested in the game.

## The game

An arcade-style boomer shooter: a short episode of levels beaten in sequence. It should feel fast and kinetic, closer to newer Doom than to a cover shooter. The player charges through the dungeon, and the monsters should be scared of them.

**Story:** you are the king's wizard, unjustly thrown in the dungeon. Escape to save the king. An arcade-style opening a few seconds long tells this.

**First release:** WebGL on itch.io. About 10 levels if they are very short, about 3 if they are longer, possibly only 1.

## Much later (Alex, 2026-12-16)

Not for a long time. Written down so that nothing built now gets in the way.

- **Story mode** is the game described here: 3 to 10 hand-picked, hand-finished levels across a few biomes.
- **Difficulty settings,** for story mode at least. They only change numbers: damage dealt and taken, and similar settings. There should be an extra easy one, possibly where health can't drop below 1; that part isn't decided.
- **Arcade mode,** after story mode: dungeons generated while you play, going on without end, so that players get more out of the game.

## Platform

- Desktop browsers, with keyboard and mouse or a gamepad. No phones or touch controls.
- Everything must work on a gamepad, including every menu.
- The game is lightweight, but smoothness comes first: don't trade away frame rate or resolution.

## Art direction

- **Environment and particle effects:** Kenney 1-bit tiles (16x16). The environment is off-white on black, adjustable in one place (`EnvironmentPalette`).
- **Enemies, items, weapons, props and dressing:** colorful 32x32 sprites from 32 Rogues. Don't use Kenney pieces for props. The mixed pixel scale is deliberate.
- **Color means you can interact with it.** Anything off-white on black can't be interacted with. The reverse isn't strict: a few colored things, such as torches, are only decoration.
- **Dithering is for magic and energy** (push spell, barriers, lava, poison, the special attack). Physical things stay solid. All of it in the world should use one dot size, which Alex cares about; the edges of the screen have their own.
- Everything is billboarded and unlit.
- **No frame animation by default.** Life comes from transforms (bob, sway, squash), color, particles and other juice. If a sprite comes with animation, using it is an option.
- **Keep as is:** weapon bob and firing deformation, Shuriken weapon particles, pickup animation, camera sway, dash FOV punch.

## Levels

- Generated in the editor, then hand-tweaked and vetted. In story mode, players get fixed, vetted levels.
- Goals are a mix of reaching the exit, finding keys, clearing rooms, and secrets. Don't get bogged down in key hunting.
- **Rooms:** the generator sticks rooms together: mostly big ones, each with its own layout and floor heights, with a few small ones between. Rooms worth keeping can be locked so regenerating leaves them alone. A room is what connects levels and enemies: it knows its floor space, doorways and role.
- **Sightlines stay short,** so whole rooms can be switched off when the player isn't near them, if performance needs it.
- **Locked-room fights:** doors shut until the room is clear, now and then, never by default. Built: one per level, behind red gates.
- **Key doors:** a square brown door with a gold lock that slides up, opened with a gold key found earlier. At most one per level. Key doors and fight gates must look clearly different, and both are in color.
- **Never hunt for the last enemy.** Whenever killing everything is required, stragglers teleport near the player. Being locked in is fine; five minutes of searching is not.
- **Floor:** drawn by code. Edge pieces around the border, plus scattered detail pieces that show where the floor is.
- **Stay on the 16x16 grid.** Repeat simple Kenney tiles with plain, regular spacing, like an 80s or 90s game. Change them only as much as tiling needs.
- **Tile placement follows rules, not chance.** Borders never break or jump in thickness, stones form whole patches, and pillars and windows are evenly spaced.
- **Ceiling:** dim stone slabs, so it reads as a ceiling without competing with the walls. Plain black looked unfinished. Kept for now; Alex isn't sold on any of the patterns yet.
- **Room height:** mix 1-block (3 m) and 2-block (6 m) spaces. Two blocks leave room for a full jump; one block suits passages and low side areas.
- **Torches, lanterns and braziers:** add life to rooms, using the 32 Rogues sprites. No Kenney candles or candelabras. No real lighting: a translucent orange halo, plus a soft orange tint on nearby tiles while black stays black. Keep the orange restrained. Other useful environment art in the 1-bit pack (`colored_packed.png`, column,row from the top left): arch 4,13; barred gate 12,11; hook 12,13.
- **Magic glow:** shots and impacts use the same halo and tile tint as the torches, each in its own color. No glow on held weapons. Keep flames and glows restrained.
- **Dressing:** blood, bones, slime and pentagrams from the 32x32 pack, placed by hand anywhere on floors and walls, off the grid.
- **Hazards:** lava that deals damage and bounces the player back up, not instant death. Built: a room crossed by a bridge, and a pool around a treasure island. Enemies knocked in die. Water is decorative for now (proposed).
- **Mantling:** the player pulls themselves up onto a one-block ledge at the top of a jump. Jump height stays as it is.
- **Height (proposed):** one floor with ledges, ramps and pits. No stacked storeys in the first release.

**First level (decided 2026-12-16, not being built yet):** the player starts with none of their gear and collects it on the way through: the wizard hat (`items_89`), blue boots (`items_85`), blue gloves (`items_81`) and blue tunic (`items_75`), all in 32 Rogues `items.png`. What each piece does, if anything, isn't decided. **These pickups teach the game's mechanics** (Alex, 2026-12-23): e.g. picking up the boots is what lets the player dash. Not being built yet.

## Combat

- **Weapons:** the player starts with only the staff, which works like a pistol. The others are acquired along the way; how is undecided.
- **Weapon overhaul (planned 2026-12-16; nothing built):** the staff, book and amulet were a first start, made before there were levels or enemies. Comes before the orcs. What Alex wants:
  - Never run out of ammo. Overheating or recharging is probably what makes the player swap weapons (Alex's original idea, not certain). Today a weapon doesn't cool while put away, which would have to change.
  - Keep the 32 Rogues weapon sprites, but make them feel much stronger: more kick, glow and other juice.
  - Each weapon has its own colors and its own special attack.
  - **Agreed by Alex 2026-12-16:** four weapons: staff (pistol), amulet (shotgun), book (machine gun) and a flame staff (rocket launcher: a big fireball that explodes). No beam. The blast can launch the player too, so rocket jumping works, at the cost of a little health. All the specials spend the same mana, which is the one special attack this document used to leave open.
  - Suggested specials, not agreed one by one: staff, a huge bolt through a whole line of enemies (the sniper); book, lightning that jumps between enemies; amulet, a blast all around the player. Flame staff: none yet.
  - **Heat (Alex, 2026-12-23):** ammo is never a resource; overheating and recharging are, in two kinds:
    - **Recharge** (amulet and storm staff): each shot fills it and locks the weapon out until it has drained, like a shotgun that pumps itself between shots. "Heat" isn't really the word for these.
    - **Heat** (the book, the machine gun): each shot adds a little and it drains when not firing. Filling it completely locks the weapon until it has cooled; short of that it never locks. This makes the machine gun a bit harder to learn.
    - Suggested, not agreed: full means it can't fire on both kinds; weapons drain while put away. The staff has no bar and nothing on screen (Alex, 2026-12-23), but a hidden cap on how fast it fires, so auto-clickers can't beat the book.
    - Not built yet: today only the book has a limit (30 rounds, then 1.5 s), and it resets when the trigger is let go.
  - **No weapon slots on the HUD for now** (Alex, 2026-12-23, after seeing `ClaudeNotes/mockups/slots.png`): they make it too busy, and the HUD should be minimal. Taken out of `PixelHUD` the same day. Heat and recharge should show on the weapon itself, the way the storm staff does (the spark climbing the staff, the ball missing from its tip). If that isn't enough, one cooling bar for the weapon in hand could go on the HUD.
  - **Potion grenades: yes** (Alex: "We should definitely build potion grenades"). Suggested: found and limited to about three, starting with a fire potion, with ice and poison later.
  - Lean into the genre's classic weapons.
  - **(Superseded 2026-12-18 by the look direction below.) Shots stay simple:** one Kenney tile in the weapon's color, always facing the player, with the soft glow. Side-on shapes such as a comet looked terrible to Alex. Keep all weapons' shots, flashes and hits in one matching style.
  - Built 2026-12-16, waiting for playtesting: where the staff's shots land, a quick burst and then specks that scatter and bounce. A three-stage burst alone was tried on all the weapons, and Alex missed the bouncing particles; the amulet and book have theirs back. Also a round spark as the staff's shot in place of the flame (Alex isn't sure about the spark). The staff's flame and the mage's orange fireball aren't too alike: which is which is clear in motion (Alex).
  - **The book should shoot runes** (Alex), not coins. Possible source, from Alex: the Junicode font, https://github.com/psb1558/Junicode-font (SIL Open Font License 1.1). It's a smooth medieval font, so its runes (Unicode 16A0 to 16FF) would need redrawing as chunky one-color 16x16 tiles to match the Kenney ones. Check that it has the ones we want.
  - New projectiles: Kenney 1-bit sprites or our own drawings. The effects packs in `Sprites/fx` are too detailed for this game (Alex), but are kept just in case.
  - Heat or charge has to be visible, so this goes with the HUD redesign.
  - **Look direction (Alex, 2026-12-18), replacing "one Kenney tile in the weapon's color" above:**
    - Nearly every effect in the game is 2-3 related colors, with particles blending between two of them. The weapons are the exception, each one flat color. Being one color isn't terrible, but each weapon should get a set of about 3 colors for its shot and special. Work this out together with the HUD. Weapon sprites can be recolored to match their shots.
    - There will be more enemies and projectiles than there are colors, so colors will repeat.
    - The best projectiles so far are the Phantom skull and the goblin fireball: a few colors, particles, a sprite with more than one color. A halo helps. What sells a hit, beside knockback, is the shot **exploding into particles simulated in the world** that fly and bounce. Replacing that with a flat bursting sprite lost a lot. Not every weapon needs extra pieces, and they can fly outwards or upwards. Each weapon should look distinct and cool. Alex's ideas: bolts of electricity that spread a little on hit; globs that leave a splat.
    - **Hits are 3D, not drawn (Alex, 2026-12-22), and this is fundamental to the game:** the important part of a hit is the pieces bouncing in 3D. A drawn, camera-facing picture of a hit (a flat lightning tree, a burst sprite) is half sunk into the floor or ceiling whenever you shoot near them, and looks flat however good its art and animation are. The staff's flat lightning tree (`LightningHit`, built and playtested that day) was judged "too flat". Hit effects are made of things that exist in the world: particles that fly and bounce, marks on real surfaces, arcs between real points. Flat sprites only as small pieces (a particle, a speck), never as the whole hit.
    - **Crackling arcs (Alex, 2026-12-22):** the 3D arcs built for the staff (`ElectricArc`, `ElectricSparks`) "look very good" and are visually distinct from everything else, but they don't suit a quick single shot: they need time to crackle, lash around and feel high-intensity. Their home is either a beam that does more damage the longer it stays on an enemy, or a lobbed electric bomb. The sparks the staff's shot drops along its flight are "a bit much".
    - **Electric bomb weapon (Alex, 2026-12-22):** the arcs go on a weapon that lobs electric bombs, like a genre grenade launcher. The shot arcs across, splats somewhere, and arcs shoot out from the splat in several directions. The staff went back to its red hit (`StaffHit`) meanwhile. Decided the same day: a **fifth weapon** (the flame staff stays). Its arcs **do damage**. It **splats on first contact**, no bounce, which suits an energy weapon. What the player holds: the 32 Rogues cross staff, held in both hands and pointed straight ahead, foreshortened by turning the flat sprite in 3D rather than redrawing it (Alex's way). A crackling ball sits in its cage and is gone for a moment after each shot. First version built 2026-12-22 for playtesting. Alex's first playtest: very powerful, so the cooldown went from 0.8 s to 1.8 s; the shot and the area effect were made much bigger (ball, glow, scorch, arcs, sparks, and a swell when it splats) so the look matches the power; the staff's position (low, toward the player) is "perfect". Then Alex asked for fire-on-release with a charge: built the same day, with the charge setting distance and power together (a tap plops a small, weak bomb close; a full one-second charge throws the full bomb far), and the ball in the staff growing as it charges. **Alex didn't like the charging; it was taken out the same day.** Alex's verdict on the look: still not big enough. An enemy at the very edge of the area goes flying, so the whole area should crackle like it could do that, "not like it should be making their toes hurt". So the floor and walls within reach now crackle in the game's dither style (like the push ring), with a shockwave racing out to the edge as it lands. Later the same day: it reads as a sphere (plasma-ball glass: a shell of dots and a tint, whooshing out with the floor ring); a 0.5 s blast; the staff can fire again just as the last blast fades; breakables inside explode; damage is one 25-point whoosh hit (kills every goblin) plus a few small zaps, and the arcs are only for show. **Alex: the playtest "feels okay now"; keep it as is for now, but it should end up smaller.** It must stay clearly smaller and weaker than the potion grenades to come, which will be bigger and hit harder, as boomer shooters usually make hand grenades bigger than the grenade launcher's. Still open: enemies avoiding danger areas (to build with the potions' lingering fields) and maybe a slow.
    - **Potion grenades (built 2026-12-23):** fire, ice and poison, each looking unmistakably like its element. Thrown with G or the right bumper. **A stack (Alex, 2026-12-24): the last one picked up is thrown first, and it's the leftmost on the HUD; nothing else marks it, the player learns it.** The row grows leftward from the right edge: the first potion picked up is rightmost, with the empty slots as faint bottles to its left. No bouncing. They never hurt the player but throw them back when close. Fire sets enemies burning (low damage, they keep fighting); goblins that fire would kill may run off in a panic and burn up (Broforce), zombies keep coming. Ice encases enemies in a block of ice, then they're slowed as they thaw. **A push smashes a frozen enemy (Alex, 2026-12-24; playtested, works):** the push usually does almost no damage, but 40 to a frozen one (`PushWave` Frozen Damage), which kills every enemy so far and shatters it. Maybe later: one that survives smashes when it hits something. Poison: bubbles rise off poisoned enemies (not drips), heavier damage while still in the cloud than after, a slow, and they melt when killed. Alex: fire and ice approved; poison approved for now (2026-12-23). **Bottles (Alex, 2026-12-23): shape says what kind of pickup, liquid color says which one.** All are 32 Rogues potion shapes recolored, with the same neutral glass and brown cork (`Assets/Sprites/potions/`). Big two-chamber bottle: lots of health (red, 50) or mana (blue, 50). Small single-chamber round bottle: a little health (red, 25) or mana (blue, 25). Every food gives 10 health. Coins come in four sizes worth more as they grow: `Coin` 5 (the loot barrels, pots and chests drop), `Coins` 10, `CoinPile` 25, `CoinBag` 50. Armor is picked up as clothing (Alex): `LightArmor`, the robe (`items_76`), +25, and `HeavyArmor`, the quilted coat (`items_77`), +100. Armor has no HUD bar yet. Thin-necked flask: every grenade (fire orange, poison green, ice pale blue). Tall vial: the antidote (teal). The banded round bottle is unused. Prefabs `HealthPotion`, `ManaPotion`, `SmallHealthPotion`, `SmallManaPotion`; one of each, and one of each coin, sits in the Arena.
    - **Storm staff special, Skyfall (built 2026-12-23):** a huge storm cloud spreads across the ceiling and lightning strikes nearly every enemy in view: a room clear that only a mini-boss would survive (100 per strike). The staff is raised, the world under the cloud dims, purple sparks rain in the world and down the screen (so it reads without looking up), and the game slows for about a second at the first strike, with a big shake. Costs the full mana bar. Alex: "This is great. Let's keep this for now."
    - **Held items are open (Alex, 2026-12-22):** none of the weapons has to keep its current item; the shotgun needn't be a pendant or the machine gun a book. Several weapons can be staves: each gets its own color and energy effect, and the HUD makes clear which one is in hand ("the red bolt staff", "the yellow rune staff"). Alex likes the red crystal staff as the starting weapon. Claude's worry that staves would look alike in hand was wrong.
    - **Specials are spectacular and very strong:** energy arcs between every enemy on screen, lightning from the sky. They use their weapon's colors. Blue for mana is only a HUD detail; specials don't use it.
    - **Any field** a shot or special makes uses the game's dithering, matching the push spell.
    - **Relics (maybe):** a one-use slot, separate from grenades, for very rare pickups such as a scroll of darkness that makes a black hole, or an amulet that opens a portal to the underworld. A home for specials that don't fit a weapon.
    - Rejected: a ring, outline, dither disc or stone behind the book's runes (`ClaudeNotes/mockups/runes_looks.png`), and the first 3-color sets with a mana-colored accent on specials (`palettes.png`).
    - Suggested by Claude, not agreed: staff shoots electricity that forks to a nearby enemy, special "arc storm"; amulet sprays crystal shards that splinter and skitter, special "nova" (a lethal dithered push ring); book runes break into their own strokes, special "judgment" (a rune brands every enemy in view, then they all detonate); flame staff lobs witchfire that leaves a burning dithered splat, special "skyfall" meteors; potions shatter into glass and a splat, leaving a dithered status field. Watch the WebGL particle budget, especially for the book's rapid fire.
  - **Book runes (Alex, 2026-12-18):** all 24 Elder Futhark, drawn as 16x16 tiles with Kenney-letter strokes (`ClaudeNotes/mockups/runes.png`), each centered on its pixel center of mass. Picked at random with no repeat within about 12 shots, and runes that look like English letters kept from coming close together.
- **Armor:** wanted, as in Duke Nukem and Half-Life. A simple bar above the health bar, and pickups that fill it. `PlayerStats` already handles armor.
- **Enemies:** about 4 types with about 4 variants each, using as much of the sprite sheet as possible. Enemies are a main source of visual variety.
- **Enemies can leave their room** and chase the player through doorways.
- **Boss:** at least one.
- **Special attacks:** one per weapon, all spending the same mana, which kills refill. They should feel very powerful.
- **Dash effect:** streaks fly past opposite to the dash: outward from the middle going forward, inward going back, and across the screen with a camera lean going sideways. Forward and sideways must read completely differently. Built 2026-12-15.
- **Phantom charge-up:** built, being tuned. Specks pull inward and a skull grows at its chest while it squashes and its own colors brighten, then it springs up as it fires. No solid color flash.
- **Phantom projectile:** built, being tuned. A pale Kenney skull with an indigo glow and trail. Walls stop it.

## Sound (later)

Chiptune, 8-bit to 64-bit in feel. Medieval, possibly leaning toward early-Doom-style rock. Sound effects to match.

## Order of work

1. **Foundation:** sprite import cleanup, one-color control for the off-white, WebGL quality fix, then a test WebGL build.
2. **Level look:** automatic floor, taller rooms.
3. **Combat feel:** dash, then Phantom's charge-up and projectile.
4. **Levels and enemies together,** in rounds. Play several generated levels after each round before adding more.
   - Round 1: 5 or 6 connected flat rooms with a start, an exit and Phantoms that wake, move around and stay out of walls. Built 2026-12-15 in `Generated.unity`. Judged a good starting point.
   - Round 2: larger, more distinct rooms with ledges, pits and ramps (built 2026-12-15, waiting for playtesting), then a melee enemy that rushes the player (the zombie, built 2026-12-16).
   - Round 3: a third enemy, plus room roles: ambushes, keys, secrets and locked-room fights with the last-enemy teleport.
   - Round 4: a fourth enemy and the variants.
5. **Other content:** weapon pickups, special attack, boss.
6. **Finish:** menus, sound, opening cutscene. Also WebGL performance: the first browser build (2026-12-15) worked, but the frame rate was a little low.

## To-do: feedback, juice and status effects

Alex's ideas, 2026-12-15. Not built unless it says so. The juice for what exists is nearly done (2026-12-16): only pickup feedback is undecided. **Next is new enemy types,** each made with its own stuffing and, where it suits them, flying apart. Sound is its own pass later. Items marked **(proposed)** are Claude's and haven't been agreed.

**Telling the player what is happening**

- **Getting hit and lava:** built 2026-12-15, waiting for playtesting. Red edges, plus a small arc around the crosshair that points at the attacker (the streak from the edge is turned off; the user didn't want it); orange flames along the bottom for lava. The edges are dithered and thin. Hits pulse in and out without rippling; lava ripples, and poison should too.
- **Phantom death:** bursts into mist, chosen by Alex 2026-12-16 so it feels like a ghost next to the zombies' goo: it swells, its pixels swirl upward, a ring of purple mist pushes out, and its robe tears into five ragged pieces, cut from the sprite itself, that flutter down and crumble. Made-up triangles looked bad. An enemy mustn't gain detail when it dies: a whole empty cloak with folds looked wrong. Its own face stays and screams, the mouth opening wider over three drawings, then breaks up (Alex's idea). A face flying up with a tail looked like the Phantom was still alive, and like a sperm; the skull it shoots wasn't wanted here either. Waiting for playtesting.
- **Bodies and splats:** bodies stay 15 seconds, then crumble; their splats follow 2 to 3 seconds later. On a crowded floor the oldest kill goes first, body and then splats.
- **Status effects:** enemies that change the player's state, each with its own screen color.
  - Cold: built 2026-12-16, waiting for playtesting. Stuck for 0.4 seconds, then 35% speed, half-height jumps, slow starts and stops and a dragging weapon until 2.5 seconds are up. **No dashing while frozen: it should feel like a punishment.** The push spell breaks the ice completely (Alex was unsure how much it should do). It can't happen again for 2 seconds after thawing. The frame is short ice shards that get longer towards the corners. Meant for a wizard's ice shot, which doesn't exist yet: press O in the editor to try it.
  - Poison: built 2026-12-16, waiting for playtesting. Two layers of green waves all the way around the screen, darker in front of lighter, that surge each time it hurts. 3 damage at once and then each second for 5 seconds (placeholder numbers). Being poisoned again starts the time over without stacking, and it stops at 1 health. Nothing in the game is poisonous yet: press P in the editor to try it. Poison tints the world green, and ice turns it blue and fades the colors by half.

**Enemies**

- **Zombie (melee):** built 2026-12-16, waiting for playtesting. Walks right up to the player, presses in, and swings over and over, about once a second, until one of them is dead. Alex tried it stopping and lunging first: wrong for a zombie. The lunge is still in the code for a goblin or minotaur. Full of green goo. Goblins in packs, then a charging minotaur, were suggested as the next ones.
- **Most enemies are easy to kill** (Alex, 2026-12-16): the idea is swarms of easy-to-get guys, which suits a boomer shooter better than "sniper elite" play where you have to be careful and strategic. There will be a few hard enemies. Goblins should be pretty easy, orcs a little harder.
- **Knife goblin:** built 2026-12-16, approved by Alex. Dies to one staff hit. Scurries at the player in sharp zigzags, skids to a stop, ducks, springs up with the knife raised, the knife flashes once its aim is locked, then it leaps and hops back. At most three attack at once; the others run around in front of the player. 5 damage. `GoblinKnifeBouncy` is the first version's bouncing walk with the same telegraph, kept for comparing. Alex, after playing it: "the knife goblins feel great now. The skittering is perfect."
- **Club goblin:** built 2026-12-16 (Alex picked it from three ideas), approved with the others. A stubborn little brute, the opposite of the knife: easy to hit, but ignoring it gets the player knocked around. A bit bigger, takes two staff hits. Shots hurt it but can't stop it once it has begun its windup, so the player has to dodge or kill it (Alex); before that a hit knocks it back, and the push spell always throws it. Comes straight in dragging its club, heaves it overhead while still coming, then jumps at the player and smashes it down for 10 damage, throwing them 2 m back. The first version stood still for a long windup and barely moved as it swung, so stepping back a little always dodged it (Alex). The smash throws out one clear white ring of dust and shakes the view, so that dodging it feels like dodging something big (Alex). Gray dust got lost against the gray walls (Alex). Now backing away at a walk mostly fails: kill it, dash, sprint or step aside early. If it misses, it stays bent over its club, out of breath, for about a second. Never hops away. Alex didn't like it stumbling around dizzy. Suggested mix: one club to every three knives. Not chosen: batting rocks (the mage may want to be the ranged one) and whirling across the room. Saved for the club orc: a slam that sends out a shockwave.
- **Goblin mage:** built 2026-12-16. Alex, after playing all three goblins together: "I like how the goblins play." A coward (Alex likes this): hangs back about 10 m, and scurries away if the player gets within 5.5 m, though a walking player can catch it. Throws three small fireballs in a row (Alex's idea), each aimed at where the player is at that moment, 4 damage each, so strafing dodges most and standing still takes all three. One staff hit kills it, and a hit that doesn't kill it ends the burst. At most two mages throw at once, counted apart from the melee goblins. The fireball is cut from the flame it holds. When it dies that flame goes out and it tumbles like the others.
- **Sprites move about their feet** (Alex, 2026-12-16): lean, squash and mirror around the middle of the feet, which isn't the middle of the drawing when a weapon sticks out. Never turn one so far that its weapon goes into the floor.
- **Goblin death:** built 2026-12-16; Alex likes the tumble. Goblins are small and alive, so a kill sends one tumbling through the air in one piece, trailing orange goo; it bounces once and lies there, or splats on a wall and slides down it, leaving a smear. The shotgun from within 6 m always blows it apart, and any other shot does 1 time in 5 (Alex asked for this on the staff); the push spell never does. Goo on the floor is kept low, because 20 dead goblins covered all of it (Alex). Their bodies last 10 seconds instead of 15, with the goo going 2 to 3 seconds later, because there are so many of them (Alex). Orange is meant for the whole tribe, so it always means goblin (suggested). Orcs should topple rather than fly (suggested). Rejected by Alex: straw (weird that goblins are full of it), stolen junk (looks like bones) and a firecracker (saved for something that should explode).
- **Skeletons (idea, Alex):** burst into bones. Keep bones for them.
- **Goblins and orcs (in progress, 2026-12-16):** seven from the pack, three small and four big, as one tribe. No goblin archer: a bow looks really weird head-on (Alex). Each has a standing, windup and hit drawing (all roughed out). The knife, club and mage goblins are in the game. Suggested and not agreed: small ones quick and weak, big ones slow and tough; build the knife goblin first. Their skin color is undecided (Alex). Their heads are turned most of the way towards the player, like the pack's orc wizard: far eye half hidden, mouth off-center. Alex found perfectly mirrored faces iffy, and whole bodies redrawn front-on looked stiff. **Keep proportions steady between frames:** reuse the same head, chest and weapon pixels, moved or turned, with arms of one length and thickness. Up to about 20% bigger is fine for perspective. Alex disliked earlier poses where parts grew and shrank. Alex's own edits show the way: keep the body as it stands, move only the weapon arm, keep the weapon close in and the hand clear.
- **Who draws what:** Claude blocks out new frames and Alex may polish them in Aseprite. One PNG per enemy with its three frames side by side, no Aseprite project files. Never overwrite them: they may hold Alex's edits.
- **Enemies fly apart into pieces,** but not Phantoms. Weak hits take off one or two parts (an arm, or cut at the waist) and hard hits scatter everything. Which parts come off is random, so that every kill feels distinct. Claude cuts up the sprites; Alex may redraw pieces.
- **Enemies never drop food** or seem to: eating something that came out of a zombie is gross. Food comes from barrels, pots and the level itself.
- **Zombies are slow** and shamble: a limp that tips from leg to leg in lurches, speeding up with each one, with almost no bounce. A smooth sway looked wrong, and sudden jerks with stops between them looked stilted. A bouncy walk looks energetic; save it for goblins (Alex, 2026-12-16). One alone isn't scary, only a crowd, as in The Walking Dead: easy to kill, and slow. Faster or harder-hitting enemies come later. Slowed again 2026-12-16 (about 1.7-2.6 m/s; the player walks at 5).
- **Color always means something** (Alex, 2026-12-16). Zombie skin shows how tough it is, and its goo matches: brown dies to 1 staff hit and is a little quicker, green takes 2, gray takes 3 and is slowest. Clothes are only for variety.
- **Attacks have to telegraph with more than squashing and brightening:** the outline should change, or something should visibly build up. The zombie throws its arms up, stretches and brightens for half a second, then slams down. Goo being pulled in and big reaching hands were tried and dropped (2026-12-16).
- **Undecided: should shots interrupt windups and swings?** Alex wants to think about it for all enemies. For now any hit stops a Phantom, and a hit stops a zombie at most once every 1.2 seconds.
- **No identical twins:** each enemy is a slightly different size (0.9 to 1.1) and half are mirrored. Zombies also get a random mix of three skin tones (green, brown, gray; Alex likes these) and peasant clothes: creams, whites, tans, grays and browns, nothing bright. Their goo is always green.
- **Kills are a huge mess** (Alex, 2026-12-16): "extremely satisfying, just all over the place", like the gouts of blood on old sprite sheets, in each enemy's stuffing color. Soft kills are as messy as the hardest hit used to be, and hard hits shatter it completely. Built for zombies; Phantoms burst into mist instead. Splashes must be as chunky as the enemies, never finer. The first, huge version was too much for a normal enemy; save it for a boss. Zombies use about half of the next version; that fuller amount is for enemies that should really pop (`mess` 1 on `Enemy`). Hits that don't kill throw nothing, except from wet enemies such as slimes.
- **Stuffing, not blood:** each enemy bursts into its own harmless stuffing, because Alex's young nieces and nephews will play. Red blood, if any, only on a few enemy types; decide when building them. Phantom built 2026-12-15: rising purple wisps and wall splats.
- **Ideas Alex liked earlier:** flyers; rushers; a bomb carrier whose bomb can be shot from range to hurt other enemies; enemies that can hurt each other but try not to; slimes that split; a few enemies that stay put.

**Weight**

- **Killing blow:** tried and removed (2026-12-16). Pausing the game when an enemy dies feels bad while moving, because it kills momentum. Don't pause the game on normal kills.
- **Pickup feedback:** maybe. Not designed yet.
- **Screen shake:** built 2026-12-15, waiting for playtesting. Small for the shotgun, bigger for the push spell and being hurt. Never moves the aim. Needs an on/off option when there is an options menu.
- **Coins don't need to bounce.** They already bob.
- **No brick chips, dust or holes where shots hit walls.** Shots are magic, and the glow and colored specks they already have are enough.
- **Low health:** from 25 health down, dark red edges beat like a heart and the world turns dull and red: barely at 25, much stronger when almost dead, but everything stays readable. Alex chose both together (2026-12-15).
- **Narrow escapes (later, with combat tuning):** near death, a hit shouldn't simply kill. Going from 5 health to 3, then 3 to 1, gives the player close calls.
- **Push spell (the `Kick` input in the code):** built 2026-12-15, waiting for playtesting. A blue ring of magic races out 9 m across floors and lava, up ramps and over ledges, with puffs along it, and throws everyone about 10 m. 1 damage, no mana, 4 seconds between uses.
- **Bars instead of numbers on the HUD, after the juice:** the numbers are hard to read. In the same redesign, match the crosshair to the color of the bricks.
- **HUD (Alex, 2026-12-23, not settled):** Alex likes the corners layout more, but icons mustn't get lost against the walls. Icons were too small in the first mockup, the potions especially. Bars should be pixelier and continuous, not notched. The coin count, with a coin icon, is the only number left on screen. A short line of text at the top middle for pickups is OK (Alex isn't sure it's the best way). All HUD text in **Alagard**. Contrast is the hard part. No beaten-up face, but the wizard could appear in the pause menu as a reminder of who you are. Round 2 mockup: `ClaudeNotes/mockups/hud_looks2.png` (`hud2.py`), corners on black plates vs. floating with black outlines.
  - **Built 2026-12-23 as `PixelHUD`, Arena only:**
    - Pixel art on one grid, about 270 rows tall. Each HUD pixel is a whole number of screen pixels (4 at 1080p); only tiny windows scale by a fraction.
    - Bottom left: a heart, with a thin armor bar on top of the health bar and no label.
    - Bottom right: the mana bar, glinting when the special is ready, with the potions above it, evenly spaced, against the right edge, the first picked up rightmost and the next to throw leftmost, empty slots as dim bottles to their left. Size 1.5x (`PixelHUD` Potion Scale): 1x too small, 2x too big, 1.5x right (Alex, 2026-12-24). A full mana bar pulses and a shine sweeps across it; the little sparkles above it were taken out (Alex: bad). Bar fills are square, like their boxes (Alex: the leaning end against a square box looked weird).
    - Top left: coins and keys. Top middle: an Alagard pickup message, set per pickup in Pickup's HUD Message.
    - White text, not cream.
    - Soft dark halos that hug each icon and letter. Each is worked out once and only redone when its contents change.
  - **Weapon slots taken out (2026-12-23):** the HUD shows no weapons; each weapon shows its own heat or recharge (see Combat).
  - **Arena tuning (Alex, 2026-12-23):** 5 potions in all, any mix.
- **Locked-room gate:** a red magic barrier that breaks up when the room is clear. Alex likes it as tuned (2026-12-15). The skull idea is dropped. The plain red bars are still there behind the `Magic` checkbox; not planned, but keep them (2026-12-16).

**Pickups**

- **Built 2026-12-16, waiting for playtesting:** health potion 25 health; cheese and bread 10; tomato 5 (the pack calls it an apple). The green antidote stops poison, heals 10 and prevents poison for 2 seconds. Barrels and pots can drop food as well as coins.

## Undecided

- **Ice and push:** both were blue, so the ice shards became white (2026-12-16). The world still turns blue while frozen, a little less than at first: Alex tried fading it to grey and wanted it bluer. Alex accepts that colors will repeat across the game. Fallback: a purple push.

- **Biomes:** 3 to 5 distinct areas over the levels, each with its own enemies, light color, hazards and dressing. Which ones isn't decided.

- **Environment color:** too white makes the background busy, too dark makes it dull. Look at this again later.
- What happens on death (not needed while testing; 0 health does nothing for now): restart the level, restart the episode, or lose a life.
- What score is for.
- How weapons are acquired.
- What each weapon's special attack does.
