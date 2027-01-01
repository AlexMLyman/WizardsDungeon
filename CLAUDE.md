# Wizards Dungeon

First-person retro "boomer shooter" in Unity 6 (6000.5.2f1), URP. Billboarded sprite enemies and weapons, 16x16 Kenney 1-bit tiles, 3 m grid levels. Main gameplay scene: `Assets/Scenes/Starter.unity`.

## Where the notes are

Read the relevant part before changing a system. Update them when behavior or design changes.

- `DESIGN.md`: what the game is meant to be, art direction, order of work, and open decisions. Read this first.
- `Assets/Scripts/PROJECT_NOTES.md`: gameplay code, design decisions and their reasons, resolved bugs, working style. Long (~1,200 lines), so search its `##` headings first.
- `Assets/level_editor_notes.md`: level-building tools and the roadmap for procedural generation, rooms, keys/locks and autotiling. Sections 3-10 are plans, not existing features.
- `Assets/LevelBuilder/README.md`: how to use the text-map level builder.
- `Assets/VoxelEditor/PAINTING_WALLS.md`: how to paint windows, gates and pillars onto walls by hand.
- `DEVLOG.md`: Alex's diary of making the game, newest entry first.
- `ClaudeNotes/HANDOFF.md`: where the work stands, how Alex likes to work, and how to test safely. Read it at the start of a session, especially on a new device, and keep it current with each commit.

The notes can be stale; check them against the code.

## Constraints that are easy to break

- `Physics.autoSyncTransforms` is off. Don't write `transform` directly on an object also moved through its Rigidbody. Enemies are split into a physics root (`Rigidbody`, `Enemy`, `EnemyBrain`) and a visual child (sprite, collider, `Billboard`, `EnemySquashHop`) for this reason.
- Only one script may write a given Transform each frame. Weapon bob scripts implement `IWeaponBob` so `Weapon` can pause them during switch slides.
- Renaming a `[SerializeField]` field drops its Inspector values. Use `[FormerlySerializedAs]`.
- Serialized scene and prefab values override C# defaults. Check both.
- Camera lens and clip settings belong on the `CinemachineCamera` (`PlayerFollowCamera`), not `MainCamera`, which Cinemachine overwrites.
- The `Weapon` layer is drawn only by `WeaponCamera`. Tracers and other world objects must not use it.
- `VoxelLevel` data is the source of truth for voxel levels; meshes are derived from it.

## Design decisions

- Anything the player can interact with is in color. Off-white on black means it can't be interacted with. An enemy's color always means something (a zombie's skin shows how tough it is).
- Fully unlit: no `Light` components.
- Pixel sizes may be off by one for symmetry (a 33x33 sprite, a part moved a pixel) so that things meant to be centred are.
- 1-bit environment tiles use the `Custom/EnvironmentTile` shader; `EnvironmentPalette` sets their shared color.
- WebGL uses the `Mobile` quality level on purpose.
- Infinite ammo. Mana is the resource, intended for special attacks that aren't built yet.
- Enemy behavior is one state machine per enemy (`EnemyBrain`: one enum, one switch). No NavMesh: enemies walk using `LevelNav`, read from the voxel grid.
- Lava is a block type (a `BlockPalette` entry with a `LavaSettings`), not a separate object placed in the scene.
- Enemies so far: `Phantom` (shoots), `Zombie` (walks up and swings, comes apart when killed), `GoblinKnife` (zigzags, leaps and hops back), `GoblinClub` (slams, knocks the player back) and `GoblinMage` (keeps away, throws three fireballs). The old `Goblin` and `Devil`, mentioned in the notes, are out of scope and no longer in `Starter.unity`.

## Working in this project

- Prefer giving Inspector/Editor steps over hand-editing `.unity` or `.prefab` YAML.
- Unsaved Editor changes aren't on disk. Ask for a save before trusting a scene file that contradicts the user.
- Ask before removing a whole system or when scope is ambiguous.
- Update `DEVLOG.md` whenever Alex asks for a commit (before committing, so it's included) and at the end of each session. It's a private diary in Alex's voice, so that Alex remembers things when writing about the game and publishing it: what changed, why, what was tried and dropped, and funny or surprising moments. Keep it short and plain, with little code detail. Add to the current day's entry if there is one.
