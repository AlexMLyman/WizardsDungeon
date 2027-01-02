# Wizards Dungeon devlog

A diary of making the game, to look back on when it's time to write about it and publish it. Newest entry first.

## 2027-01-01: Buttons, rune wards, coffins and a crystal ball

First day of the year. The weapon-ready bar under the weapon was too loud once it looked like the armor bar, so it's dimmer now, and the health and mana bars are a couple of pixels shorter.

Then the next kind of lock. The Kenney lever and rune ring didn't match the 32 Rogues art at all, so the button is the 32 Rogues pressure plate put on the wall, with a grey rim to match the doors. I tried runes on it, but plain looked better. You shoot it. At first the pressed one was brighter than the unpressed one, which is backwards, so now it flashes white, swells a little, and stays dark and pushed in. Its door doesn't use a flame in the socket like the torch door does; it gets a little blue light instead.

Instead of piling every test into the Arena, there's now a Halls level: a corridor with rooms off it, one for each thing. You start with the gold key. The key door opens a lava room with the metal key past the lava. The metal key opens the prison gate to a poison room with the scroll in it. Two braziers in the hall open the torch door. The button opens a room with one of every enemy. The first version was funny: it looked right but still had the Arena's collisions, so you bumped into walls that weren't there and walked through ones that were. Then the enemies were buried up to their waists. Both fixed, and the torches are back to orange and mana isn't infinite here.

Later: rune wards. A burning pentagram on the floor (the 32 Rogues one, redrawn round) with embers coming off it so you can see it across a room. Step on it and it winds up, then blasts you into the air. The first blast was sparks plus a ring skidding out along the floor, and I didn't like it. The wind-up was too short to react to. Now it's 0.8 seconds with a fountain of sparks building up, then a pillar of fire and a puff of smoke that floats up. The smoke went through brown squares (gross) before it became white and grey puffs. Funny moment: the smoke stayed brown after the fix, because Unity had kept the old brown colour in memory. Renaming the setting fixed it.

Sprint had been bugging me: a light tap on the stick sometimes didn't start sprinting. It took three guesses. A log finally showed it: the DualSense's stick click bounces when you let go, pressing a second time 5 milliseconds later, which switched sprint straight back off. Now presses right after a release are ignored. (Claude also broke the build once with a one-line typo. Unity wouldn't even compile.)

Coffins are spawners now, like Gauntlet's. A coffin stands shut until you hit it. Then the lid swings open, a grey light glows inside, and a zombie climbs out every few seconds. Three more hits crack it and dim the light, then it smashes. The first damage idea, chunks bitten out, looked like it was disintegrating, so it's cracks along the wood. The green glow read as poison, so it's grey. There's also a plain off-white pentagram on the floor as decoration (off-white means you can't interact with it).

Loot got sorted: pots and barrels always drop something. Pots are coins and food. The light barrel is health, the dark barrel is magic (mana or a grenade). Chests are mostly gold, sometimes with a grenade too. The pixel HUD is in the Starter level now, and trying a special without enough mana blinks the empty part of the mana bar. The book's floating runes now swing behind it when you dash (half as much sideways).

Special items: one slot, found once in a while, used up when you use them. The weapon special moved to the left trigger, and the left bumper is saved for the special item. Nothing else is decided, not even whether the scroll is one. I really wanted a crystal ball, and neither art pack has one, so we drew it. It went from a violet ball on a gold stand, to no stand, to rings of mist that looked like Saturn, to a glossy pearl-white ball. Opal flashes looked like sprinkles, so it's plain for now.

Then enemies, finally. Before the health and damage rework, I want to know what the whole roster looks like, so we laid out all three 32 Rogues sheets. Most of the monster sheet should end up in the game, plus some of the people from the rogues sheet (bandits, a shield knight, cultists, rival wizards). Hardly any animals. I also want a lich you can't kill until you kill the little familiar bound to it.

Slimes first, since they're the easiest. The big slime splits into two small ones when you kill it, and they go flying off to either side. They only get about by bouncing: squash flat, spring up tall, land with a splat. They hurt you by pouncing on you, and a pounce poisons you for a few ticks (on trial). Round by round: the first bounce was too floaty, then they were too fast twice over, so now they creep along and bounce slowly. Every hit knocks green flecks off them, and splitting gushes goo out both sides. The small ones leave little blobs of slime behind. We drew four little drops. Lying flat, they disappeared into the goo completely, so now they fly farther and land sitting upright, facing you, without rolling. The merged slime bodies are next.

The rune ward's recharge changed too: after it goes off, the five points of the star light up one at a time, then it's ready again.

## 2026-12-31: Poison, bricks, torches and locked doors

With the weapons mostly done, it was time for the to-do list.

Hazards first. Poison works like lava but bubbles, with a few motes drifting off it, and you can wade through it for some hit points. It slows you a little and keeps stinging for a bit after you get out. I swapped the Arena's lava for poison to test it. Oil slicks were out straight away, because black is already the background. Ice barely felt slippery, so it's shelved, and so are rune wards for now (they'll be a burning orange-red, not the staff's red).

Bricks. The bricks didn't line up where walls meet or around windows, and the ramp never met the wall it led up to. The first ramp fix, a jagged edge, looked worse than what we started with. In the end we kept the original striped look and made the bricks run on into the next wall, then fixed a one-pixel offset. The windows still have little doubled black edges. We tried a few rethinks and none of them looked better, so that one stays open.

I turned off aiming on the left trigger. Lots of boomer shooters don't have it, and this game is about running around shooting things, not sniping.

Torches and braziers. Each level can have its own flame colour now: an eerie blue, a hellish red, a ghostly green. Blue was the first try, and its middle came out too white. Fixing that made it read as grey. What worked was three tones, like the original brazier: an outer glow, the flame, and a small bright core. The lantern needed a few core pixels too. The flames flicker slower now. Torches can start unlit and you light them by shooting them, with any weapon. The storm staff's special didn't light them at first. Brazier hitboxes: I tried making them walk-through and then changed my mind. Shots no longer leave splats on props.

Locked doors. The torch door is grey, with little empty sockets that light up one by one as you light its torches, and it opens when they're all lit. It's 33 pixels wide so it can be symmetrical, which is now a project rule: anything can be a pixel off if that keeps it centred. The rattle opened a crack in the door, so I closed that up. There's a prison gate that needs a metal key, and both barrels stay: the old one recoloured to match the chest, plus a darker one. Maybe they'll drop different things later. Keys get their own row in the HUD, and a scroll (no idea what it does yet) sits top right. The health and mana bars are bigger, and a little steel bar under the weapon shows when it's ready to fire again.

## 2026-12-29: The amulet, and all four weapons done (mostly)

The amulet took from last night through today. It's teal now. The cord was the fussy part: a drawn loop looked dead, two little loops looked silly, and two sprites bobbing separately came apart at the top. What worked was keeping close to the original drawing and letting code redraw the loop each frame, so it swings a little behind the gem, like secondary motion. Then tuning: the bob was too fast when walking, and the cord barely moved standing still, so now it sways about the same all the time. Bigger by about a fifth, a bit lower, two pixels shorter, and sparkles that only land on the crystal (one kept flashing over the white bit and vanishing).

The shot is a spray of crystal shards with halos. The first ones were so small I could hardly see them. I kept the bouncing gem bits on the hit, since we took them off everything else and this is where they fit. The spread is flatter now, and shards leave little specks of crystal in the wall that fade. It shows it's ready again with a stronger halo that pops when it's charged, and slow motes circling while it waits.

The special took the longest. Darkening is now a rule: every special darkens the room, and each adds its own touch. A colour-flip idea felt perfect, just not here, so it went on a list of one-use magic items, along with the veins we cut from the staff, a life-draining attack, webs across the screen, and vines. The amulet's touch is constellations. I got excited about the old *Urania's Mirror* star charts, but most real constellations don't look like anything. In the end we drew our own in the Orion and Cassiopeia style: a few everyone knows (Orion, Cassiopeia, the Big Dipper), a few zodiac signs, and made-up wizard ones like a key, an owl, an hourglass, a wizard's hat and a bat. Stars fly out of the amulet and the figures draw themselves across the ceiling and walls, folding round corners. The first version was projected from my eye, so a column would cut a figure in half, and it made my GPU roar. Both fixed. The number of them now depends on how big the room is.

The attack is a wave. The rule I settled on: every special should clear a room, with only small differences, because in a tight spot you won't swap weapons, you'll use whatever special you have. The first wave swept the stars off the walls as it went, which threw away the whole sky. A big dome of stars over me just felt like something I was looking at. What works is a low ring wall of linked stars with a crystal top, rolling out across the floor like the push, in two layers turning opposite ways (one layer made it look like it was spinning). It carries on down off ledges. Enemies get thrown and hit by a swarm of sparkles in a few colours. One big star stuck on the front of them didn't read as a hit at all.

I'm calling all four weapons mostly done. Next: the small to-do items, environmental hazards and the brick tiling, then redoing enemy health and weapon damage from scratch, then more enemies.

## 2026-12-28: Crimson Bloom, take two

Small thing first: the fire grenade's ring used to climb walls as a full circle, so now it fades out going up, like the ice one does. Same for the poison cloud's edge.

Then the whole day on making Crimson Bloom as cool as the other two specials. My first thought was the room itself, since Skyfall gets a storm and the book gets Matrix rain while this one got a few red circles. Claude mocked up flowers blooming under every hit (I didn't want them at all) and veins shooting out from your feet across the floor and up the walls. The veins got built, and they looked like we were draining the life out of everyone, which is a weird thing for a staff that throws a ball. Back to the drawing board.

What fixed it was making it gratuitous. Now the ball goes back and forth through everyone, looping round in wide half circles at the end of each pass, so every enemy gets hit two or three times. Except it didn't at first, because every enemy we have dies on the first hit, and the ball skipped the dead. So nobody dies during the run anymore: every hit staggers them, and all the damage lands at once when time snaps back. That moment is the payoff now.

Then the hits didn't feel like hits. It turned out everything about a hit runs on game time, and the special slows the game to 15%, so every hit was playing seven times too slow while the ball zipped past. Now the hits run in real time, they're drawn in front of the enemy, and the ball stitches through each one, in front, then behind. Enemies pop up and tip a little on every hit, and that's when it finally felt like hitting them.

The room: the ball is the only light, motes hang in the air and get swept up as it passes (I love those), and it burns a line into the floor under its path, so by the end there's a web across the room that flashes white and burns out. For the floor, little boiling bubbles were too busy, glowing tile seams turned the whole room red, and a faint drifting crimson haze won. There's a fainter haze on the ceiling now too, which I haven't seen yet.

Next: the amulet.

## 2026-12-27: The book

All day on the book. First its bob: the staves bob with your steps, but the book floats, and adding the two together looked awkward, so Claude built a few versions I could flip between with a key while playing. Its lean while firing was also wobbling back and forth on its own, so now it just tips forward while you fire and settles back after. It shoots runes now, not coins, gold for the moment. I tried a dark outline around them so they wouldn't get lost against the walls, and it looked completely out of place, because nothing else in the game has one. Rapid fire turned out to be the whole problem with its look: every trail spark and hit particle was multiplied by ten shots a second, and the runes got lost in their own mess. So everything is toned way down. A hit is a small spark and a couple of broken rune pieces, and on a wall it leaves a flat amber mark that fades. Claude mocked up the rune being written onto the wall stroke by stroke, and it was too fast to read.

The book doesn't overheat, it needs to recharge. It's shown as a ring of little rune coins orbiting the book. Spending them leaves empty coins, and they fill back in faster than they go, even while the book is put away. I picked between a halo, a crown and an orbit. The halo's top runes sat right over what you're aiming at, so it's the orbit, on a little rubber band so it lags behind the book. The coins are drawn at twice the book's resolution and move smoothly, and that looks much better than snapping to pixels.

Then the numbers. Claude added up damage per second and the book was doing about twice what the staff does. I want it to hit, stagger and shove enemies back, and take a few shots to kill anything. So it's slower and weaker per shot, with more push.

The special was the fun part. The other two both find every enemy for you, so this one is the opposite: the book turned up to 11, and you aim. The world goes dark, time slows, and the book sprays huge runes by itself for four seconds while you sweep them across the room. The first runes came out double size right at the book and covered the crosshair, so now they grow as they fly. Both specials had the same darkness, so this one got Matrix rain: gold runes falling down every wall. It was way too busy at first, and the ceiling was a dead black lid, so the ceiling now has big rings of runes turning in opposite directions. One ring overhead didn't work, because you'd have to look straight up to see it. The gold grid lines on the ceiling are still there as a backup.

Tomorrow: Crimson Bloom doesn't look nearly as cool as the other two specials anymore, so that comes first, then the amulet. Once all four weapons are done, I want to redo enemy health and weapon damage from scratch, and then get back to making enemies.

## 2026-12-26: Making the starting staff feel alive

A whole day on the starting staff, the weapon you'll hold the most. First a hidden limit of five clicks a second, so an auto-clicker can't beat the book. I kept the kick as it is, because the staff flinging back feels like casting a fishing line.

Then bringing it to life. The first tries had a shine that nudged the whole staff over a pixel and a dithered halo that just sat there looking stupid. After a few rounds the gem is a brighter scarlet (Claude redrew it in a few reds and I picked "Scarlet 1"), with a soft halo, a glint, and three little motes orbiting it. The wisps drifting off it looked busy whenever I moved, so they're off.

The shot took the longest, and it's where I worked out what I actually want from every weapon. The storm staff already does it: drawn pixels on the weapon show it's alive, and when you fire, they become the shot. Shots should be drawn sprites in two or three colors, like the goblin mage's fireball and the Phantom's skull, not piles of particles. And when they hit, they break into pieces that make sense for what they were.

Getting there: an ember trail (no), a gem shot (no), a neat round orb that looked like an art class sketch sliding along a ruler (no), and finally a boiling scarlet blob. The first blob was lopsided and seemed to spin. The hit was glass shards first, and it really did feel like breaking a glass ball, not a magic one. Now the ball breaks back into the motes that made it: they burst out fast, twinkle and burn out. I missed the old bouncing flame bits, but the flame sprite never fit, so now there are a few tumbling droplets and blobs and one upright spark cross. On walls it leaves a splat whose glow starts dimming the moment it lands. The splat used to stick to enemies, and when one died and flew off, the splat hung in the air. Now it only goes on walls and floors.

Also: potions now throw me twice as far. Rocket-potion jumping is on.

Then the staff's special, Crimson Bloom. I decided what specials are for: clearing the room. You hit it and breathe a sigh of relief, even if your aim was sloppy, and each one has to look like it grew out of its weapon. The first try was a big blob that split, and it was just "shoot a big ball". Skyfall feels like the heavens opening; this didn't.

So now it's in beats, with the game slowed right down. The level goes dark in dithers (dark, not red, because red means you're hurt), and faint crimson rings sweep in across the floor. The staff lifts in your hand, its halo turns into dithered dots, and motes stream in from the room into the gem. Every enemy in view gets three motes circling it, the staff's own three handed out. Then a big blob goes Yondu's-arrow style through all of them, the one I aimed at first, leaving a scarlet trail that flashes white and bursts into sparks at the end as time snaps back.

Things that went wrong on the way: I asked for the staff upright in the middle, held in both hands, and it covered the crosshair and hid the ball, so it's just raised in the right hand now. Claude worked the angle out from the sprite instead of guessing, which I'd asked for. The first dither glow was chunky, then too filled in; now each ring outwards has fewer and fainter dots. The trail was a line of sparks, then a solid core that started as a big salmon block in your face. The motes being sucked in all drew over the staff, so they seemed to come from between me and it.

A rule for every special: casting one knocks enemy shots out of the air, and none get through while it plays. Getting shot four times the moment you cast your big move feels awful. Same for Skyfall.

To close the day: the staff and its special are now in every level, not just the Arena, and I turned the always-full-mana cheat back off. Two weapons I really like now. The next two days are for the last two, the amulet and the book. Then throwables and the HUD are good, and I can get back to enemies and levels.

## 2026-12-24: A quieter HUD, and smashing ice

Back on the HUD. The weapon slots had to go somewhere, and I'd been thinking they were needed so you could see each weapon's heat, since overheating and recharging are what stand in for ammo. First I sorted out what "heat" even means here: only the book really heats up. The amulet and the storm staff are shoot-then-wait weapons, like a shotgun that pumps itself between rounds. The book never locks until it's completely full, which should make it a little harder to learn. The starting staff gets no bar at all, just a hidden limit so an auto-clicker can't outdo the book.

Claude mocked up two places for the slots, on a real screenshot of the Arena, and both made the screen look busy. So the slots are gone. The storm staff already shows when it's ready on the staff itself, with the spark climbing up it and the ball missing from its tip, so the plan is to do something like that for every weapon, and maybe one small bar if that's not enough.

Small HUD fixes: the bars' ends leaned at an angle inside square boxes, which looked off, so now they're square. Potions are a stack now: the last one you picked up is the next one thrown. The first one you get sits at the right edge, the rest build up to its left, and the leftmost is the next. I got rid of the little marker under it, since the player can learn that. The bottles are bigger too. Twice size was too big and pixel art doesn't love in-between sizes, but 1.5 looks right. The full mana bar had some little sparkles over it that looked bad, so those are gone; the pulse and the shine stay.

New rule I like a lot: the push normally does almost no damage, but push a frozen enemy and it smashes. Freeze a crowd with an ice potion, push, and they all burst into ice. It works, and it feels great.

## 2026-12-23: Potions, and calling down a storm

Potion grenades are in: fire, ice and poison. G or the right bumper throws the next one. They smash on whatever they hit, no bouncing. I wanted each one to feel unmistakably like its element, not three colors of the same blast.

Fire was the most fun. Enemies keep burning after they leave the flames, and they keep fighting while they do. Then I remembered Broforce, where a dying enemy sometimes lives just long enough to do something silly, so now goblins that the fire is about to kill sometimes run off in a panic and burn up. Zombies don't. They just keep shambling at you on fire, which is somehow even better. The first version had goblins running towards me if the potion landed behind them, and the big club goblin ran like a little one, so both got fixed. The potions don't hurt you, but throw one at your own feet and it knocks you back.

Ice freezes enemies inside a big block of ice, the classic cartoon look. The first block floated and slid around as I moved, so now it's flat on the sprite. When they thaw they're slow for a moment, which meant building a slow for every enemy, and poison uses it too.

Poison took the most tries. The cloud was too big and didn't seem to do anything. Now poisoned enemies wince and give off green bubbles, take more damage while they're still in the cloud, and melt into a bubbling puddle when they die. Still tuning it.

Halfway through, the camera started drifting on its own in play mode and I thought we'd broken the input. First I blamed an old controller I'd thought was dead, which I'd jostled in its box and which had paired itself. It wasn't that, but something over Bluetooth was. Turning Bluetooth off fixed it.

Then the storm staff got its special, Skyfall. Press Q and the staff goes up, a huge purple storm cloud rolls out across the ceiling, the room goes dark, and lightning comes down on every enemy you can see while the whole game slows down for a second. It clears the room. In a normal three-block-high room you don't look up much, so you barely saw the cloud. Purple sparks raining down, in the room and down the screen, fixed that. Very happy with this one.

Then a pass on pickups. The rule is now that a bottle's shape tells you what kind of thing it is, and its color tells you which one. Big two-chambered bottles are a lot of health (red) or mana (blue), small round ones a little. Every grenade is the same thin-necked flask in its element's color, and the antidote is a tall teal vial. All of them have the same plain glass and cork, so the liquid is the only color. Food all heals 10. Coins come in four sizes, from one coin up to a purse. Armor is clothing you pick up: a robe for a little, a quilted coat for a full bar. That's also the start of an idea for the first level, where picking up your own gear teaches you the game: find your boots, and now you can dash.

Last thing today: a new HUD, in the Arena only for now. It's all pixel art on one chunky grid, so the bars, the heart and the icons look like they belong to the game. Health is bottom left with a heart, and armor is a thin bar sitting on top of it, Half-Life style. Mana is bottom right, and it glints when Skyfall is ready. The potions line up above it, with grayed-out bottles showing how many more you can carry (five now, any mix). Coins and keys are top left, and the coin count is the only number left on screen. Pick up something that matters and a line of Alagard text drops in at the top. My first look in the editor was a mess: everything was tiny, the old HUD kept switching itself back on, and the wave counter sat right on the health bar. Then the text needed to be bigger and bolder, and things needed a dark backing to read against the bright walls. A plain box looked wrong, so now each bottle, coin and word gets a soft dark halo that follows its shape. The weapon boxes in the middle cover a part of the screen I want clear, so they need a new home. Not sure where yet.

I also turned off the cheats in the Arena (endless potions, free specials) so I can actually play it. Mana fills from kills, and each wave drops potions and a small mana potion.

## 2026-12-22: Lightning, and why flat hits don't work

The plan was runes for the book. That turned into a bigger question about how every weapon should look, so the runes can wait.

Looking at what already works, nearly every effect in the game is two or three related colors, with particles blending between two of them: the splats, the hurt and freeze edges, the push ring, the mage's fireball, even the Phantom's skull (white, lavender, indigo). The player's shots are the odd ones out, one flat color with a glow. Each weapon will get its own little color set.

Then I tried making the staff shoot electricity. The first version was slow-motion lightning drawn as a flat picture, branching out from the hit. It looked nice in a mockup and bad in the game, because a flat picture sinks halfway into the floor whenever you shoot near it. That's when it clicked: what sells a hit is the bits that fly out and really bounce around the room. That's now a rule. Hits are made of things in the world, not drawings.

The second version was jagged 3D arcs that jump to the floor and walls, plus bouncing sparks. The arcs looked great, the best new effect in a while, but they were wasted on a quick shot. They need time to crackle. So the staff went back to its red hit, and the arcs got their own weapon: a staff that lobs a ball of electricity like a grenade launcher. It splats on whatever it hits and keeps lashing arcs at nearby enemies. It's held in both hands and pointed straight ahead, which I faked by turning the flat sprite in 3D instead of redrawing it.

Then a long afternoon of tuning the bomb, mostly me saying "bigger". The ball, the glow and the blast all grew, and the cooldown more than doubled because it was hitting way too hard. I asked for hold-to-charge, Claude built it, and I didn't like it, so it came out the same hour.

The real problem was that the blast didn't look like it could do what it did. An enemy at the very edge would go flying, but the floor just had a little scorch. So now the whole area crackles in the same dithered style as the push spell, and you can see exactly how far it reaches. First it read as a weird tree with a circle around it. What fixed it was the toy plasma ball from a science museum gift shop: a faint shell of dots and a tint, so it looks like a glass ball sitting on the floor, whooshing out when it lands. The arcs are now made of chunky world pixels too, so they match everything else.

Then I cut it back down. The blast lasts half a second, you can fire again just as it fades, and the damage is dead simple: one hard hit as the whoosh reaches you (enough for any goblin) and a few small zaps after. Barrels and pots inside it explode. It's still meant to get smaller, because the potion grenades later should be the big boom.

The last touches were on the staff itself. The ball in its cage used to grow back slowly, which made it hard to tell when you could fire. Now the cage is empty while it recharges, a little spark snakes up the shaft, and the ball pops in when it's ready. That pop is my favorite part. A few of its crackles are drawn in front of the cage bars, so it looks like it's inside the cage. A direct hit now charges the enemy, so the zaps chase it even after it's thrown, and even the toughest zombie dies.

Funny bug: smashed barrel pieces could get a rounding error that sent them backwards, twice as far every frame, until they were trillions of meters away and Unity filled the console with complaints.

The test arena doesn't get harder any more. It just sends one to three of each enemy in turn, because now I'm testing how the weapons feel, not how the fights escalate.

## 2026-12-16: A dungeon, some zombies and a lot of goo

You are the king's wizard, and you've been unjustly thrown in the dungeon. Escape and save the king.

That's the whole story of Wizards Dungeon, a fast, arcade-style boomer shooter I'm making in Unity. It will run in your browser on itch.io. It now has levels to explore, five kinds of enemies and a great deal of goo, so it's time for a first devlog.

### It started with the movement

The game began as a port. I had a first-person controller from an older 3D project that felt great to run around in, but making full 3D art, and animating the characters especially, was too much work.

So I kept the movement and threw out the 3D. Characters are flat sprites that always face you, and the dungeon is built from simple black and white tiles. While testing sprites, I noticed that detailed, colorful characters looked great against that plain background, a bit like an old JRPG. That accident became the art style.

It also gave me a useful rule: **if you can interact with it, it's in color.**

### Building a dungeon

A level generator joins rooms together in the editor, with ledges, ramps, pits, bridges and lava. The plan is to generate levels, pick the good ones and finish them by hand.

- **Lava** hurts and bounces you back out. Enemies aren't so lucky, so knock them in.
- **Locked rooms** trap you behind a magic barrier until everything inside is dead. The last enemies teleport to you, because nobody enjoys hunting for the final monster.
- **Torches** are faked. There isn't a single real light in the game. Each flame just tints the tiles around it.

### Teaching zombies to shamble

Enemies have almost no drawn animation. A few still drawings get leaned, squashed and bounced until they seem alive, and tiny changes matter a lot.

The zombie's first walk was a smooth sway, which looked wrong. Sudden jerks looked stilted. What worked was a limp that tips from leg to leg in lurches. I also tried having zombies stop and lunge at you, but that isn't what zombies do. Now they walk right up and keep swinging. One zombie isn't scary. A crowd is.

### Then came the goblins

I want swarms of enemies that are easy to kill, not a few that soak up damage. Goblins are perfect for that, and there are three so far:

- **The knife goblin** skitters at you in sharp zigzags, leaps in for a stab, then hops away.
- **The club goblin** is a stubborn little brute. Once his club goes up, shooting him won't stop the swing, so dodge it or kill him first. In an early version, one small step back was enough to avoid him. He now jumps at you.
- **The goblin mage** is a coward. He hangs back throwing three little fireballs at a time, and runs away if you get close.

### Goo, not blood

Kids will be playing this, so nothing here bleeds red. Every kind of enemy is full of its own stuffing instead.

Zombies are full of goo and come apart in different ways each time. Phantoms, the ghosts that shoot skulls at you, scream and burst into purple mist. Goblins go tumbling through the air trailing orange goo, and sometimes hit a wall and slide down it.

I did learn that there's such a thing as too much goo. After about 20 dead goblins, you couldn't see the floor.

### Things that didn't make it

- **Pausing for a split second on each kill.** Lots of games do this, but here it killed your momentum.
- **Goblins stuffed with straw.** Why would goblins be full of straw?
- **Goblins that explode like firecrackers.** Fun, but I'm saving it for something that should explode.
- **A goblin archer.** A bow pointed straight at you looks really weird.

### Rethinking the weapons

With levels and enemies to test on, it was time to look at the weapons again. The staff and the book turned out to be nearly the same weapon: click fast enough and the staff did just as much damage.

- **The plan:** four weapons, like a classic boomer shooter. The staff is the pistol, the amulet is the shotgun, the book is the machine gun, and a new flame staff will be the rocket launcher, rocket jumping included. Each gets a special attack, and they all share the same mana. Potions will be the grenades.
- **Ammo never runs out.** The idea is that weapons overheat, so you swap instead of waiting.
- **The book was shooting coins.** It was just a sprite I'd picked early on. We talked about having it shoot letters off its pages, but runes are a better idea, so I'm looking for some.
- **The first new shots I was shown were terrible.** They were drawn from the side, so they'd have looked wrong in flight. Everything has to face you, and simple is better.
- **I swapped the bouncing specks for a neat little burst when shots land,** and missed the specks straight away. They had something to them. Now the staff does both, and the other two have their old specks back while I compare.

### What's next

The weapons. Right now you have a staff, a spellbook and an amulet, and they behave like a pistol, a machine gun and a shotgun. They were a good start, but I made them before there were any levels or enemies to test them on. Now that there are both, I'm going back to work out what a wizard should really be fighting with.

After that come the orcs. They're already drawn, and they're bigger than the goblins.

*The dungeon tiles are from Kenney's 1-bit pack. Most of the characters and items are from, or based on, the 32 Rogues sprite pack.*
