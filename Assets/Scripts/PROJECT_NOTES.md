# Project Notes — Kenney Jam Boomer Shooter

Living notes on design goals and current state, written so a fresh session can pick up
without re-deriving all of this from scratch. Written 2026-07-21, last updated 2026-08-07 (later same day).
Update this file as things change — it will go stale otherwise.

## Origin & goals

This is a port of a previously-working first-person character controller (dash, jump
buffering/coyote time, kick attack, "bulldozer" push physics, Cinemachine camera) from
an earlier 3D-visuals project. That project felt smooth and fun to move around in, but
the full 3D visuals were too much work (animating NPCs especially) and were causing
renderer/build problems.

The new approach: keep the same controller feel, but radically simplify the visuals —

- Levels are built from 16x16 Kenney 1-bit sprite assets: flat wall/floor tiles and
  billboarded objects, not full 3D meshes.
- Enemies are billboard sprites. Instead of real animation, life is faked with
  squash/stretch/hop cheap tricks (see "Enemy system" below) — first enemy is a "Goblin"
  and currently just stands/patrols/dies for testing; no attacking or player-awareness yet.
- The weapon (originally a single wizard staff, now three - see "Weapons roster" below) was
  originally a 3D held object; it has been ported to a 2D sprite treated as a real object in
  world space (see "Weapon rendering" below) rather than a 3D model.

**Art direction, discovered rather than planned**: while testing sprite options, bigger/more
detailed sprites for enemies and items against the minimalist 1-bit background read well —
evocative of old JRPGs/fantasy RPGs with detailed characters against intentionally minimal
environments. User has decided to lean into this contrast deliberately rather than making
everything uniformly 1-bit. No code implications yet, but worth knowing if level-of-detail
or rendering-treatment differences between "environment" and "character/item" sprites come
up later — that split is now an intentional style choice, not an inconsistency to fix.

The project is a git repo (since August 2026). Still be careful with scene file surgery.

Renderer: **URP** (confirmed via `ProjectSettings/GraphicsSettings.asset`).

## Core scripts (`Assets/Scripts/`)

- **`Inputs.cs` sprint (2027-01-01):** sprint is a toggle (stick click / Shift). Light taps often didn't start a
  sprint; a firm hold did. A raw-event log found it: the DualSense's stick click bounces on release (a phantom 4 ms
  press 5 ms after letting go), which toggled sprint straight back off. Now a press within `sprintReleaseBounce`
  (0.06 s) of a release is ignored. Also, sprint used to stop the instant `Move` read zero; now `Update` stops it
  after `sprintStopDelay` (0.1 s) still. Tried and dropped: faster polling (the DualSense is event-driven, HID, not
  polled), a 0.35 s stop grace (kept you sprinting through quick stops), a debounce timed from the press (a held
  press let the release bounce through).
- **`FirstPersonController.cs`** — the ported movement controller. CharacterController-based
  move/jump/gravity (with coyote time + jump buffering + gentle-fall/jump-cut multipliers),
  dash (with air-dash count, i-frames, steer lock - `dashIFrameTime`/`_dashIFrameTimer` were
  already fully wired as a timer but had **zero consumers** anywhere in the codebase until the
  ranged-enemy pass gave them one, see "Ranged enemy attack" below; exposes `IsDashInvulnerable`
  now so `PlayerStats` can read it), a "bulldozer" push-physics system for
  walking into/dashing through enemies, strafe camera tilt, sprint/dash/zoom FOV blending,
  a pushback AoE attack (OverlapSphere-based - see "Push spell" below),
  weapon switching, and per-frame ties into
  `Weapon.Tick()`. Weapon switching (`SwitchWeaponCoroutine`) no longer dips a shared
  `weaponHolder` transform off/on screen and swaps the active `GameObject` at the bottom of
  the dip - it now just calls the outgoing weapon's own `SlideOutRoutine()`, hides it, shows
  the incoming weapon, and calls *its* `SlideInRoutine()` (see "Weapon switching & per-weapon
  effects" below for why). `weaponHolder`/`weaponSwitchDuration`/`weaponUnequipPosition`/
  `_weaponHolderInitialPos` were all removed as dead fields once nothing referenced them.
  `HandleShooting()` now skips calling `Weapon.Tick()` entirely while `_isSwitchingWeapon` is
  true (still records `_attackInput` into `_lastAttackInput` every frame regardless, so a
  semi-auto weapon held through a switch doesn't read as a fresh press and fire the instant
  it's ready) - previously a shot could fire mid-slide since nothing gated `Tick()` on the
  switch state. Look rotation (`CameraRotation()`) runs
  in `Update()`, not `FixedUpdate()`, and chases short `SmoothDamp` targets rather than
  snapping straight to raw input — see "Mouse look felt stepwise" under Resolved issues.
  Jump/gravity now has an explicit `riseGravityMultiplier` (default 1, i.e. off) applied only
  while actively rising with jump held — previously only the *fall* side had an asymmetric
  multiplier (`fallGravityMultiplier`), so a held jump decelerated at a flat, floaty 1x on
  the way up with no equivalent lever. Raising it makes the launch feel explosive (fast off
  the ground, quickly loses steam) but also means the actual peak height falls short of
  `JumpHeight`, since the launch velocity formula still uses the un-multiplied `Gravity` -
  bump `JumpHeight` up too if max height needs to stay the same. General floatiness (not
  specific to the rise) is mostly a `Gravity`/`JumpHeight`/`fallGravityMultiplier` tuning
  question, not a code one - see "Jump tuning" under Resolved issues for the reasoning and
  suggested ranges tried.
- **`Weapon.cs`** — was `abstract` with zero subclasses (dead end from the old project,
  where different gun types would've subclassed it). Made **concrete** (the staff uses it
  directly) but now also has two real subclasses (`Shotgun.cs`, `MachineGun.cs`, see below)
  now that there are three weapons - see "Weapons roster" below for which is currently which.
  `Tick()`'s inline ammo check was pulled out into `protected virtual bool CanFire()` (default
  just `return true` now - see "Ammo removed" below for why) so a subclass can layer extra
  firing conditions on top (used by `MachineGun`'s continuous-fire cap/reload) without
  duplicating the cooldown/automatic-vs-semi logic in `Tick()` itself. Handles fire-rate/
  cooldown, a raycast hitscan from the camera, and spawning a `Projectile` tracer.
  **Muzzle flash removed entirely** (`muzzleFlashParent`/`muzzleParticles`/
  `muzzleFlashDuration`/`MuzzleFlashRoutine()`/`_initialFlashScales`, plus the earlier-removed
  `muzzleLight`) - see "Going unlit: lights and muzzle flash removed" below. Confirmed dead
  before removal: every weapon instance in `Starter.unity` had `muzzleFlashParent`/
  `muzzleParticles` unassigned (`fileID: 0`), so this had been doing nothing at runtime already.
  The raycast still resolves the hit instantly (so aim stays
  fair/responsive), but no longer applies damage/impact force itself — that's now packaged
  into a closure (`onArrive`) handed to the spawned `Projectile`, so the enemy's reaction is
  deferred until the visible tracer actually arrives (see Resolved issues). Has debug tools:
  `OnDrawGizmosSelected` (Scene view) and an editor-only `OnGUI` marker (Game view) showing
  where the tracer will actually spawn.
  `Fire()`'s guts were split into three reusable `protected` pieces once `Shotgun` needed to
  fire multiple pellets per trigger pull instead of one clean raycast: `PlayFireEffects()`
  (recoil animation + audio - was also muzzle flash before that got removed, meant to fire
  once per trigger pull, not once per pellet),
  `ResolveHitscan(origin, direction, range, damage, force, damageFalloff = null)` (one
  raycast → tracer endpoint + deferred hit-application callback, now with an optional
  distance→multiplier function), and `SpawnTracer(...)` (spawns/initializes the tracer, or
  applies the hit immediately if there's no projectile prefab). Base `Fire()` is now just
  these three calls in sequence.
  Also now owns its own **switch-slide animation** (`switchSlideOffset`/`switchSlideDuration`/
  `switchSlideCurve`, `SlideOutRoutine()`/`SlideInRoutine()`) and its own **fire recoil**
  (`fireAnim`, a `UIWeaponFireAnim` auto-resolved via `GetComponent` in `Initialize()` if not
  assigned) and **bob** (`_bob`, an `IWeaponBob` auto-resolved the same way) — see "Weapon
  switching & per-weapon effects" below for why this all moved from being
  `FirstPersonController`/`weaponHolder`-owned to being per-weapon. Exposes
  `CooldownProgress` (0 = just fired, 1 = ready) for `WeaponCooldownAura` to read - now
  `virtual` so a subclass with its own recovery state (e.g. `MachineGun` reloading) can
  override what "ready" means instead of always deferring to the base fire-rate timer.
- **`Projectile.cs`** — the tracer. Lerps a Transform between two world points and, on
  arrival, invokes an optional `System.Action onArrive` callback (supplied by `Weapon.Fire()`)
  before spawning its hit effect — this is what defers damage/knockback until the tracer
  visually connects instead of applying it the instant the trigger is pulled. Falls back to
  applying the hit immediately if no projectile prefab is configured. Doesn't otherwise care
  whether it's a 3D mesh or a sprite, so no other code changes were needed to make tracers
  sprite-based (just prefab composition: swap `MeshRenderer` for `SpriteRenderer` + a
  `Billboard` component).
- **`Billboard.cs`** — rotates a sprite to face the camera, and owns an *optional* "walk
  waddle" (Z-axis rock) on top of the camera-facing rotation, driven by
  `EnemyBrain.WalkPhase` found via `GetComponentInParent` — deliberately lives here rather
  than in `EnemySquashHop`, since both would otherwise write to `rotation` and fight over
  it (see "Enemy system" below for why that matters on this project specifically). Faces the
  camera via `CinemachineCore.CameraUpdatedEvent` rather than `LateUpdate` — `CinemachineBrain`
  moves the actual render camera in its own (later) `LateUpdate`, so a plain `LateUpdate` here
  always read last frame's camera pose; this event fires right after the brain finishes for
  the frame instead of racing it. The waddle checks `_brain.enabled` (not just `IsMoving`)
  specifically so it goes cleanly to zero when `Enemy.Die()` disables `EnemyBrain`, rather
  than freezing at whatever tilt it had the instant of death — camera-facing is deliberately
  left running through death so corpses keep facing the camera; only the waddle needs to stop.
  (Was `EnemyPatrol` before that script got absorbed into `EnemyBrain` - see "Ranged enemy
  attack" below - purely a rename here, same field, same guard, same behavior.)
- **`PlayerStats.cs`** — health/armor/mana/score. Implements `IDamageable`. Mana starts at 0
  (charges up toward a future special attack, unlike health which starts full) and is shaped
  like the old ammo API (`AddMana`/`ConsumeMana`/`HasEnoughMana`) since it's meant to be
  *spent*, not just regenerated like health/armor - `ConsumeMana` has no caller yet since
  there's no special attack built, but it's there so mana is actually usable the moment one
  exists. Score is a pure accumulator (`AddScore`), no max. `maxHealth`/`maxMana` are both
  capped at 100 (in code default *and* confirmed in the scene's serialized values - the two
  don't always agree, see the working-style note on stale serialized defaults). Subscribes to
  `GameEventManager.onEnemyKilled` (`OnEnable`/`OnDisable`) and grants `manaPerKill` (default
  10) per kill - this is what took `GameEventManager` from fully dead code to actually used.
  `onHealthChanged`/`onArmorChanged`/`onManaChanged`/`onScoreChanged` UnityEvents exist for UI
  binding (see `PlayerStatsHUD.cs`) but nothing else in the project reads them directly, so
  their exact signatures were free to extend without breaking wiring. Also gained non-mutating
  capacity checks (`HasRoomForHealth`/`HasRoomForArmor`/`HasRoomForMana`) so `Pickup.cs` can
  ask "would this actually grant anything" up front, before playing its magnet/flash
  animation, rather than only finding out after the fact via the mutating `Add*` methods.
  **Ammo removed entirely** (see "Ammo removed" below) - weapons have infinite ammo in this
  game, unlike the project this codebase started from. `TakeDamage` now early-returns entirely
  (before touching armor or health) while `FirstPersonController.IsDashInvulnerable` is true -
  see "Ranged enemy attack" below for why this got wired in and what it's protecting against.
- **`PlayerStatsHUD.cs`** — thin TMP text formatter for the HUD numbers (health/mana/score).
  Deliberately has *no* reference to `PlayerStats` itself - its `UpdateHealth`/`UpdateMana`/
  `UpdateScore` methods are meant to be wired to `PlayerStats`'s UnityEvents by hand in the
  Inspector, and its own `TMP_Text` target fields are also Inspector-assigned and individually
  optional (null = ignored). This is deliberate since the HUD layout isn't finalized -
  swapping which text objects are hooked up, or adding more later, is a pure Inspector change
  with zero code edits either direction. Not yet wired up as of this writing (user is doing
  that manually). ~~There's a duplicate `HealthNumber (1)` object~~ - **resolved**, confirmed
  via a dead-content audit that only one `HealthNumber` exists in the scene now (alongside
  `ManaNumber`/`ScoreNumber`) - the duplicate was cleaned up since this note was written.
- **`Pickup.cs`** — redesigned from an enum-based "pick exactly one resource type" pickup
  into a flexible one: individual amount fields (`healthAmount`, `armorAmount`, `manaAmount`,
  `scoreAmount`), each defaulting to 0 ("doesn't affect this resource"). Ammo fields
  (`ammoAmount`/`ammoType`) were removed along with the rest of the ammo system - see "Ammo
  removed" below. One pickup can now grant any combination at once (e.g. a gem worth both score
  and a little mana). Only consumed (destroyed + feedback) if at least one configured
  resource actually got applied, so a multi-resource pickup still gets collected for the
  part that wasn't already maxed out. Safe to redesign freely since **no pickup
  prefab/instance exists in the project yet** - confirmed via scene GUID search, not broken,
  just unplaced content, so there was nothing to migrate or risk breaking.
  Since then, grew a full "juice" pass on top of the plain grant-on-touch behavior, in two
  parts the user asked for separately:
  **(1) Idle life** — `PickupBob.cs` (see below) bobs/squashes the sprite while it sits on
  the ground.
  **(2) Magnetic Snap + Flash/Pop on collect** — the pickup's own trigger `Collider` (sized
  slightly larger than the sprite) now starts a fly-to-player animation instead of collecting
  instantly: `MagnetRoutine()` eases the item toward a point `magnetTargetDistance` in front
  of the camera (**not** the exact camera position - that's past the near clip plane and the
  item would clip out of view right as it should be flashing) over `magnetDuration`, with
  `magnetTargetVerticalOffset` letting it aim at a HUD element instead of dead center. Only
  *then* are resources actually granted, and only then does `FlashAndPopRoutine()` run: flash
  the sprite to `flashColor` (needs the `Custom/PickupFlash` shader, see below - toggleable
  off via `flash` if the material isn't set up), scale up by `popScaleMultiplier`, fade alpha
  to 0, destroy. Before any of this plays at all, `CanCollect()` checks
  `PlayerStats.HasRoomFor*` up front and bails silently if nothing would actually be granted
  (e.g. standing next to a health pickup at full health) - without this check, the trigger
  kept re-entering every time its collider got disabled/re-enabled around the animation,
  playing the suck animation on a loop for an item that could never actually be collected.
  If the magnet flight completes but a *different* pickup filled the same resource in the
  meantime, it reverts to idle in place rather than destroying itself for nothing.
- **`PickupBob.cs`** — idle bob + squash/stretch for a pickup sitting on the ground, both
  driven off one phase value (same "single source of truth" reasoning as
  `EnemySquashHop`/`Billboard`'s `WalkPhase`). `Pickup.cs` disables it the instant a pickup
  is magnetized so it can't fight the fly-to-player tween for control of the transform - see
  "Weapon switching & per-weapon effects" below for why this exact bug (two scripts writing
  `localPosition` in the same frame) is a recurring shape in this project, and how
  `IWeaponBob` generalized the fix once the *same* script got reused on a weapon.
- **`Shotgun.cs`** — first real `Weapon` subclass. Fires `pelletCount` independent hitscan
  pellets per trigger pull instead of one precise raycast, each within `spreadAngle` degrees
  of center (via `Random.insideUnitCircle`, so the spread fills a cone evenly instead of
  biasing toward the corners the way two independent `Random.Range` axes would), each with
  its own tracer. Per-pellet damage falls off with distance via an Inspector-editable
  `AnimationCurve` (`damageFalloff`, evaluated against `hit.distance / weaponRange`) -
  defaults to full damage up close, tapering to 25% at max range, so it rewards getting in
  close. "Does more damage" and "takes longer between fires" needed **no new fields at all**
  - those are just `Weapon`'s existing `weaponDamage`/`fireRate`, tuned differently on the
  shotgun's own Inspector values (along with `isAutomatic = false` and a shorter
  `weaponRange`).
- **`MachineGun.cs`** — second `Weapon` subclass, much thinner than `Shotgun` since it doesn't
  touch hitscan/tracer/effects at all. "Fires continuously while held" needs no code either -
  that's just `Weapon`'s existing `isAutomatic`, set to `true` on this weapon's own Inspector
  values (same "it's just a tuned field, not a new mechanic" pattern as `Shotgun`'s damage/
  fire-rate). What it actually adds is a **continuous-fire cap that forces a real cooldown**:
  `maxContinuousRounds` rounds can fire in one held trigger-pull before it overheats, tracked
  via `_roundsFiredThisHold` - incremented by overriding `Fire()` (calls `base.Fire()` first,
  then increments and starts the reload if the cap was just hit), enforced by overriding
  `CanFire()` (`!_isReloading && base.CanFire()`). Releasing the trigger early (before hitting
  the cap) still resets `_roundsFiredThisHold` to 0 for free, same as before - but actually
  overheating forces `reloadDuration` seconds of `_isReloading`, ticked down in `Tick()`
  regardless of trigger state, before it can fire again. Also overrides `CooldownProgress` to
  report reload progress while reloading (falls back to the base fire-rate cooldown otherwise),
  so `WeaponCooldownAura` visibly shows the overheat recovering instead of reading as
  instantly ready. This replaced an earlier version where overheating was effectively
  permanent if the trigger stayed released and re-pressed (see "Ammo removed" below - that bug
  report is what surfaced this).
- **`IWeaponBob.cs`** — a marker interface with no members to implement (`Behaviour.enabled`,
  already inherited by any `MonoBehaviour`, satisfies it) so `Weapon.SlideOutRoutine`/
  `SlideInRoutine` can pause/resume "whatever bob script happens to be on this weapon"
  without needing to know or care whether that's `UIWeaponBob` or `PickupBob` - see "Weapon
  switching & per-weapon effects" below for the bug that motivated this.
- **`WeaponCooldownAura.cs`** — optional per-weapon glow effect (motivated by wanting a magic
  tome to visibly show its cooldown state - see "Weapons roster" below for which weapon that
  actually is now, since it's moved): grows a separate aura `SpriteRenderer` from
  `auraStartScale` (default 0.6) to `auraEndScale` (default 1) and fades its alpha from
  `auraStartAlpha` (default 0) to `auraEndAlpha` (default 1) as `Weapon.CooldownProgress`
  goes from 0 to 1, through an `AnimationCurve` (`growthCurve`) so the growth can be biased
  toward the end of the cooldown instead of linear. Deliberately reads `Weapon` rather than
  duplicating cooldown math itself.
- **`Inputs.cs`** — new Input System callback sink. Grenade-throw plumbing (`isAimingGrenade`,
  the `Heavy()` callback) was removed as dead weight. `block`/`spin` bools were flagged as
  orphans (declared, set by input callbacks, read by nothing) in an earlier dead-code pass but
  left alone since removing them wasn't asked for at the time - now resolved: **`block` deleted
  entirely** (field + `Block()` callback, explicit user call - no plans for a block mechanic),
  **`spin` given a real job** - see `FirstPersonController.HandleSpin()` below.
- **`IDamageable.cs`** — interface, implemented by `PlayerStats` and `Enemy`. `IKickable.cs` is
  **deleted** — see "Push spell" below; this game has no scripted
  "kickable" environment objects, deliberately, so the interface had no reason to exist once
  the kick attack itself stopped being an aimed single-target interaction.
- **`DestroyAfterTime.cs`** — small utility, attach + set `Lifetime`, self-destructs.
  General purpose (e.g. for one-shot particle effects), not tied to anything specific yet.
- **`Enemy.cs`** — health, non-lethal knockback, and two-stage death. See "Enemy system"
  below for full detail; lives on the physics-root GameObject (has the `Rigidbody`).
  `KnockbackRoutine()`/`Die()` disable `_brain` (an `EnemyBrain`, see below - was `_patrol`/
  `EnemyPatrol` before that got absorbed, same call sites, just a rename) alongside
  `_squashHop`, so a reeling or dead enemy stops moving *and* stops mid-attack instead of still
  counting down to fire on schedule. Stage 1
  → stage 2 transition is now settle-detected (waits for the ragdoll to actually stop moving,
  not a fixed timer), and stage 2 is a "steamrolled flat" pose - lying flush with whatever
  surface it actually settled against, camera-facing turned off, **no collider at all** rather
  than the layer-switch approach used earlier (see "Enemy system" below for why the layer
  switch was replaced, not just patched). **No longer squashes at all on death** - the corpse
  stays full size the whole time now, purely sold by the ragdoll physics + flatten pose, not a
  scale change; `deadScale` and the intermediate "squashed" scale step were removed entirely
  per an explicit design change (squash read as less powerful than a clean splat). The flatten
  target is no longer assumed to be the floor either: `Enemy` now tracks the ragdoll's actual
  physics contacts (`OnCollisionEnter`/`OnCollisionStay`) while dead, and if the most recent
  one it settled against isn't roughly floor-like (its normal isn't close to straight up), it
  flattens against *that* surface instead - a hard launch into a wall now splats the corpse
  onto the wall, not the floor underneath it. Falls back to the original ground raycast
  whenever the resting contact reads as floor-like (or there wasn't one).
- **`EnemyPatrol.cs`** — **deleted**, fully absorbed into `EnemyBrain.cs` — see "Ranged enemy
  attack" below. Its ping-pong movement and shared walk-cycle timing (`WalkPhase`, `IsMoving`)
  live there now under the same public API, so `Billboard`/`EnemySquashHop` needed only a type
  rename, not a behavior change.
- **`EnemyBrain.cs`** — new. Single per-enemy state machine (`Patrol → Windup → Cooldown →
  Patrol`) that replaced `EnemyPatrol` rather than sitting alongside it — see "Ranged enemy
  attack" below for the full rationale and design.
- **`EnemyProjectile.cs`** — new. The ranged attack's actual projectile - a real, dodgeable
  hazard, deliberately not built on the player's `Weapon`/`Projectile` hitscan model. See
  "Ranged enemy attack" below.
- **`EnemySquashHop.cs`** — idle squash/stretch pulse + walk-cycle hop for the enemy
  sprite. Lives on the visual child (see "Enemy system" below), not the physics root.
  Walk-cycle squash/stretch is now optional (`squashStretchWhileWalking`, default off, so
  existing behavior is unchanged unless opted into) - when on, it reuses the same hop-phase
  value that already drives hop height (0 at foot-plant, 1 at the peak) as the squash driver
  too, so it's locked to the hop by construction rather than a second timer. Its `isWalking`
  read was missing the `.enabled` guard `Billboard` already had on the identical read - a
  latent bug that had never been exercised (see "Ranged enemy attack" below for the fix and why
  `EnemyBrain`'s `Windup` state is what finally exposed it).
- **`UIWeaponBob.cs`** / **`UIWeaponFireAnim.cs`** — originally drove a `RectTransform`
  (`weaponRect`, UI Canvas space: `anchoredPosition`/pixel units). Converted to drive a
  plain `Transform` (`weaponTransform`, world space/meters) as part of the weapon
  world-space migration (see below). Bob amounts were rescaled from pixel values (15/35)
  to meters (0.015/0.035) — **still need in-editor tuning**, the old numbers don't map
  1:1. Their "UI" name prefix is now inaccurate but they haven't been renamed (renaming
  a Unity script file safely requires the Editor to preserve the script GUID — doing it
  via raw file edits risks breaking existing component references, so left alone
  pending an in-Editor rename).
  Both moved from being one shared instance on `weaponHolder` to being genuinely per-weapon
  (see "Weapon switching & per-weapon effects" below for the full story). `weaponTransform`/
  `playerController` (on `UIWeaponBob`) now default to `transform`/
  `GetComponentInParent<CharacterController>()` when left empty in the Inspector, so adding
  one to a new weapon needs zero manual wiring. `UIWeaponFireAnim` no longer listens to the
  raw Fire input action directly (it used to, via its own `InputActionReference` +
  `performed` subscription) - it's now just a public `PlayFireAnimation()` method that
  `Weapon.PlayFireEffects()` calls once a shot is *actually* confirmed to fire, which also
  fixed a latent bug where it used to play on an empty-ammo click or on a weapon that wasn't
  even equipped. Also gained `recoilAngleZ` (roll), applied alongside the existing X/Y in the
  same `Quaternion.Euler` and thrust/recovery slerp.
  `UIWeaponBob` gained a **Static Bob** section (`staticBob` toggle, off by default,
  `staticBobSpeed`/`staticBobHeight`): a `PickupBob`-style idle sine float, but mutually
  exclusive with the walk/run bob by construction (both live inside the same
  `currentSpeed > 0.1f` if/else, so only one branch ever runs per frame - they were briefly
  additive and the user asked for them to switch instead of compose). Also gained
  `enableWalkBob` (default `true`) - turning it off means `currentSpeed > 0.1f` alone can
  never enter the walk/run branch, so a weapon with it off and `staticBob` on just floats
  continuously regardless of movement (e.g. a hovering tome).
- **Ammo removed** — `AmmoType.cs` (the single-value `Standard` enum) is deleted, along with
  every reference to it: `Weapon`'s `ammoType`/`ammoCost` fields, `PlayerStats`'
  `_ammoCounts`/`maxAmmo`/`HasEnoughAmmo`/`ConsumeAmmo`/`GetMaxAmmo`/`AddAmmo`/
  `HasRoomForAmmo`/`onAmmoChanged`, and `Pickup`'s `ammoAmount`/`ammoType` fields. Root cause
  that surfaced this: ammo had already been collapsed to one shared pool back when only the
  staff existed (see git history/old notes), and nobody revisited that once the machine gun
  and shotgun were added - all three weapons were silently drawing from the exact same
  counter, so the machine gun's rapid-fire burning it to 0 made *every* weapon report
  "can't fire" at once, and it looked permanent since nothing in the project actually
  refills ammo (no pickups configured). Turns out this was a leftover mechanic from the
  project this codebase started from - in this game, every weapon has infinite ammo; the
  actual resource-management mechanic is **mana**, shared across weapons and spent on
  (not yet built) special attacks. The machine gun's own continuous-fire cap became a real
  time-based reload instead (see `MachineGun.cs` above) so it still self-limits, just without
  touching a shared resource that blocks unrelated weapons.
- **`PauseManager.cs`** — **done, game is pauseable.** Attached to a GameObject in the scene
  and wired to the `Pause` input action (which already existed in `PlayerControls.inputactions`,
  bound to Escape + gamepad Start, just never used before). Hardened while wiring it up:
  added null-guards for `pauseMenuUI`/`pauseAction` so a not-yet-assigned reference doesn't
  NRE on `Awake()`, removed a redundant private `isPaused` bool (was duplicating the static
  `IsPaused` flag), reset `IsPaused = false` in `Awake()` (guards against stale static state
  if domain reload is ever disabled), and added `Cursor.lockState`/`Cursor.visible` toggling
  in `TogglePause()` so the cursor actually frees up to click the pause menu. `FirstPersonController`
  already early-returned on `IsPaused` in `Update()`, and `FixedUpdate` (movement/camera/firing)
  freezes for free once `Time.timeScale = 0` since Unity stops calling it entirely at
  timescale 0 — no extra pause-guards were needed there.
- **`GameEventManager.cs`** — was a genuine orphan (flagged for deletion, never deleted) until
  the mana-on-kill feature gave it an actual job: `Enemy.Die()` now calls `EnemyKilled()`, and
  `PlayerStats` subscribes to `onEnemyKilled` to grant `manaPerKill`. No longer dead code -
  don't remove it. ~~The old commented-out `FirstPersonController` subscriber is still there~~
  - **resolved**, a dead-content audit confirmed the file is a clean 16 lines with no commented
  code left - already cleaned up since this note was written.

## Weapon rendering: UI → world-space migration (done)

The staff was originally a `UI.Image` on a Screen-Space-Overlay Canvas (`Staff` under a
`Weapons` RectTransform holder). Problem discovered: a screen-space UI element doesn't get
perspective-scaled like everything else in the 3D world, so when the camera gets close to
a wall (which fills most of the frame), the fixed-size staff visually read as "too small" —
the illusion that it's really out there in the scene broke.

Fix: moved the staff into actual world space as a billboarded sprite, rendered through a
dedicated **overlay weapon camera** (`FirstPersonController.weaponCamera` — this field
already existed, left over from the original 3D-weapon-camera setup, and got repurposed
rather than being dead weight after all) on its own culling layer, with a tiny near-clip
plane so it doesn't get clipped by nearby geometry. This also gives a real 3D muzzle-point
transform for the tracer, replacing the earlier hand-tuned camera-relative offset hack.

**All steps complete and confirmed by the user:**
- `Weapon.cs` has a `muzzlePoint` Transform field (takes priority when assigned) with a
  `muzzleOffset` Vector3 fallback (local offset from the camera) for when it isn't. Both
  feed a shared `GetMuzzlePosition()` helper also used by the debug gizmo/marker.
- `UIWeaponBob`/`UIWeaponFireAnim` converted to operate on `Transform` instead of
  `RectTransform` (see above).
- `WeaponCamera` (Render Type = Overlay, culling mask scoped to a custom layer) added to
  `MainCamera`'s **Camera Stack** — a URP-specific requirement (Overlay cameras don't
  render unless part of a Base camera's stack). Confirmed working.
- `Staff` converted from `Image` to a world-space `SpriteRenderer` object, with a
  `MuzzlePoint` child transform at the tip; `weaponTransform`/`muzzlePoint` fields rewired
  in the Inspector.
- Bob amounts rescaled/retuned for world-space units (meters instead of UI pixels).

Still a heads-up for later, not yet hit: Overlay cameras don't clear depth by default, so
if a wall ends up literally closer to the camera than the weapon sprite, the sprite could
still get depth-occluded — i.e. a variant of the original problem could resurface. Fix
if/when it comes up: disable depth testing on the weapon sprite's material, or clear depth
on the Overlay camera.

## Weapon switching & per-weapon effects

Originally, bob (`UIWeaponBob`), fire recoil (`UIWeaponFireAnim`), and the switch animation
all lived as one shared instance each on `weaponHolder`, the parent transform under
`MainCamera` that holds every weapon. That worked while there was only one weapon, but broke
down once a second weapon (`Shotgun`) existed and the user wanted per-weapon feel (a
different recoil kick, a different bob, a weapon that floats like a pickup instead of
bobbing with footsteps) - a single shared instance can't have per-weapon settings, and worse,
**every one of these effects wants to write to a `Transform` every frame, and there was
nothing stopping two of them from owning the same one at once.** This surfaced as the same
underlying bug shape three separate times:

1. `UIWeaponBob` (on `weaponHolder`) vs. the old switch coroutine (also animating
   `weaponHolder.localPosition`) - fighting over the holder's position during a switch.
2. `Pickup.cs`'s `PickupBob` component (on a pickup) vs. its own `MagnetRoutine()` - already
   fixed earlier (before `Shotgun`/per-weapon effects existed) by having `Pickup` explicitly
   `_bob.enabled = false` during the fly-to-player tween.
3. The same `PickupBob` script, reused on a **weapon** (the user wanted a "floats like a
   pickup" weapon) vs. `Weapon`'s new switch-slide tween - `Weapon` only knew to disable a
   `UIWeaponBob`, not a `PickupBob`, so nothing paused it. After enough rapid weapon
   switches, the two tweens fighting every frame left the weapon parked wherever they last
   fought to a standstill - often the hidden offscreen position.

**Fix, in order**: `UIWeaponBob` and `UIWeaponFireAnim` both moved to living directly on each
weapon `GameObject` (alongside `Weapon`/`Shotgun`), auto-resolved via `GetComponent` in
`Weapon.Initialize()` if not manually assigned - since `Weapon.Show()`/`Hide()` already
`SetActive` the non-equipped weapons off, one bob/fire-anim per weapon is enough by itself to
make both per-weapon for free (an inactive `GameObject`'s `Update()` doesn't run). The
switch-slide animation moved the same way, directly onto `Weapon` (`SlideOutRoutine()`/
`SlideInRoutine()`, see above). For bug #3 specifically: rather than have `Weapon` special-
case every concrete bob script that might exist, added `IWeaponBob` (see above) - a marker
interface with nothing to implement, since `Behaviour.enabled` already satisfies it - so
`Weapon` looks up `GetComponent<IWeaponBob>()` once and disables/re-enables *whatever* bob
script is present (currently `UIWeaponBob` or `PickupBob`, either works interchangeably)
around each slide, without needing to know which concrete type it is.

**Rule of thumb this established for future per-weapon effects**: if it writes to the
weapon's own `Transform` every frame, it needs to either (a) be paused by `Weapon` during
`SlideOutRoutine`/`SlideInRoutine` (implement `IWeaponBob` and it's automatic), or (b) not
run at all while the weapon is inactive (already free via `SetActive`). Skipping this is
exactly how bug #3 happened.

## Weapons roster

Four weapons exist now, each a GameObject wired up entirely in the Inspector (script +
visual + effects components assigned by hand, not spawned/configured from code) - **which
visual maps to which script has moved at least once already, so don't assume from an older
mental model**:
- **Staff** → `Weapon.cs` directly. The original/baseline weapon - single precise hitscan,
  pistol-like fire rate.
- **Book/tome** → `MachineGun.cs`. Originally prototyped *as* the shotgun's visual (a
  "magical tome" flavor for what was then going to be the shotgun, see the `WeaponCooldownAura`
  motivation above) - since reassigned to be the machine gun instead once the amulet took over
  as the shotgun's visual. If old context (this file included) says "the shotgun is a tome,"
  that's stale.
- **Amulet** → `Shotgun.cs`. New object, added specifically to carry the shotgun.
- **StormStaff** → `BombLauncher.cs` (2026-12-22), fourth in the switch order, in Starter, Arena and Generated (not LevelLook, which
  Unity reserialized wholesale when saved, so it was restored). It lobs an `ElectricBomb` (gravity, sphere-cast flight starting from the
  camera so it can't start inside a wall). On first contact it splats: a direct hit damages and the bomb drops to the floor below.
  It leaves an `ElectricScorch` (a runtime dithered mark lying on the surface) and sends out pulses of pooled `ElectricArc`s for
  `discharge` seconds, the first one biggest. Each pulse arcs to enemies first (in reach, not behind a wall; each landing arc does
  `arcDamage`), then fans across the surface and out into the room. All sparks go to one shared `ElectricSparks`. The held sprite
  is the cross staff (`items_64`), turned in 3D so its butt→cage axis runs from low right to the middle of the screen with its face
  to the camera; `MuzzlePoint` is at the cage and the `Charge` child (an `ElectricBolt`) is the ball hidden after each shot until
  `chargeBackAt` of the cooldown. Its recoil is a straight thrust plus a small upward tilt, no sideways flick.
  Hold-to-charge with fire-on-release was tried the same day and dropped (Alex didn't like it). What stayed: the `Charge` ball
  re-forms from nothing over the cooldown (`fireRate` 1.8 s), and the bomb leaves the staff at the ball's world size and swells to
  its own over `growTime`, so a small ball never turns into a big orb at once. `ElectricBolt.Rate` (crackle speed) is unused now.
  **The field:** while a bomb discharges, `ElectricField.hlsl` (included by `EnvironmentTile` and `Lava`, after `PushRing.hlsl`,
  whose `PushNoise` it uses) draws dithered cracks and haze on every floor and wall within `arcReach`, plus a shockwave band
  racing out over `shockTime` as it lands. The bomb sets the globals `_ShockAt` and `_ShockShape` each frame; only one field
  shows at a time (the newest bomb owns it), and it clears in `OnDestroy`. Walls facing away from the splat are skipped.
  `ElectricBolt.look`: `Ball` (the bomb: bright core, 6 tendrils) or `Cage` (the staff's head: tiny core, 7 thin crackles, drawn
  behind the staff sprite at sortingOrder 499 so the cage bars cross over it). Frames are 24 px, still 1 unit wide at scale 1.
  After splatting, the bomb flashes (`landPop` 4) and settles to a small knot (`restScale` 0.45): the field and arcs are the show.
  **Sphere, not disk** (same day, after Alex's column screenshot): the field is centred on the knot (`lift` 0.35 m off the surface)
  and paints every surface inside the sphere, skipping only those with the middle more than 1 m behind them (the far side of a
  wall), so it wraps around columns. Cracks spread in each surface's own plane, and a rim marks where the sphere cuts a surface.
  Plasma-ball tendrils (`tendrilEvery`, `tendrilsEach`, no damage) crackle from the knot to the sphere's edge or the surface in the
  way. The flat `ElectricScorch` sprite was deleted: it hung off the edges of columns into the air.
  **Arcs are world pixels** (`ArcPixels`): each arc walks its path in half-dot steps, keeps each 3D grid cell (`DITHER_DOT`) once,
  and draws a camera-facing square per cell (core) plus a bigger darker one behind every other cell (glow), all in one mesh rebuilt
  each frame. Vertex colors are converted to linear by hand. Dots within 1 m of the camera are left out.
  **Glass, on trial** (Alex: it read as "a weird tree with a circle around it"): a shell of `shellDots` dots spread evenly
  (Fibonacci) over the sphere, turning slowly about a random axis and flickering, left out below the surface it splatted on; they
  bunch up at the outline in perspective. Surfaces seen through the sphere are tinted towards the dark color by how much of the line
  of sight runs through it (ray-sphere chord, in `ElectricField.hlsl`, global `_ShockGlass`). The sphere grows with the shockwave.
  `floorCracks` turns the branching cracks off to compare. Alex is open to dropping the glass if it's better in the head than in play.
  **Whoosh and timing** (same day): the sphere, its floor rim and haze all grow out together on the push spell's curve over `shockTime`
  (0.3 s), the shell all lit and bright while it grows. Discharge `duration` 0.5 s. The staff fires again `readyEarly` (0.15 s) before
  the last bomb is gone (`CanFire`/`CooldownProgress` read the live bomb; scene Fire Rate 0.25 is just a minimum gap).
  **Damage, simplified** (Alex: 54 was too much): the arcs are only for show. The whoosh hits each enemy it reaches once with the
  launcher's Weapon Damage (25, kills every goblin) and Impact Force, outward; then `zaps` (5) small shocks of `zapDamage` (1.5) hit
  whatever is still inside, each drawn as a thin arc. No extra direct-hit damage. Breakables inside explode as the whoosh reaches them.
  Still open: enemies avoiding the area, and maybe a slow.
  Then cut down: `arcReach` 2.6 m (from 4), `shellDots` 260. The unused flat lightning (`LightningHit`, `LightningStrike`,
  `LightningTrees`, `Custom/Lightning`, `StaffLightningHit`) and the staff's electric hit (`ElectricHit`, `StaffElectricHit`) were deleted.
  **Ball in the staff** (Alex: "way better"): nothing in the cage while recharging. A spark (`BombLauncher` crawl settings) snakes up
  the shaft over the last `crawlTime` (0.3 s), scaled by depth so it stays one size on screen, and the ball pops in (`readyPop` 1.6x
  over 0.15 s, crackling 3x faster) as it arrives. The `Cage` look is 16 px and hollow, so nothing bright shows through the cross
  staff's checkered cage; Charge scale 0.27.
  A second, sparser `CageFront` copy (made in `BombLauncher.MakeFront`, sorted in front of the staff) puts a couple of crackles over
  the bars, so the ball looks inside the cage rather than behind it.
  **Hitting enemies:** walls and floors are met with `radius` 0.15 m (doorways), enemies with `enemyRadius` 0.45 m, about the size it
  looks, plus an overlap check for an enemy that steps into it (a sphere cast misses what it starts inside); it used to fly past
  enemies it visibly touched. **A direct hit** does `directDamage` 10 and charges the enemy: every zap reaches it wherever the whoosh
  threw it, so 10 + 25 + 5 x 1.5 = 42.5 kills a gray zombie (40) by the end of the blast (tested three times).

## Potion grenades and status effects (2026-12-23)

**Throwing.** `PotionBag` on the player: a queue of potions (`kinds` by name, `startWith`), thrown with the `Throw` action
(G, right bumper) as a `ThrownPotion` that flies (no bounce) and shatters on first contact, then starts its `PotionBurst`
(`Begin(point, normal)`). `PotionHUD` shows the next one's icon. Pickups add to the queue (`Pickup.potion`). Test switch
**Infinite** (on in all three scenes): every throw is `infiniteKind` (Poison now; set it to whichever potion is being worked on)
and nothing is used up; the HUD shows INF. Bottles are recolored 32 Rogues potions in `Assets/Sprites/potions/` (the sheet is untouched).
Potions never hurt the player but push them back when close: `PotionBurst.PushPlayer` (`FirstPersonController.Shove(distance, lift)`
plus a camera knock and shake), strongest at the middle, nothing through walls.

**Fire** (`FireBlast`, approved): a whoosh of fireball puffs and bouncing sparks, standing flames (`PixelFire`), and `FireField.hlsl`
on the surfaces. The whoosh hits 40 with force 450. Enemies it reaches catch fire (`Burning`): 1 damage per 0.5 s (via
`Enemy.TakeDamageOverTime`, which never staggers), for 2.5 s after leaving the fire, flames at their feet scaled by `Enemy.Size`.
**Panic** (Alex: Broforce): an enemy fire would kill may run instead, if its `EnemyBrain.panicsOnFire` is on (the four goblins;
zombies and the Phantom keep coming). It runs wildly away from the player (not the blast) in the `Panic` state, can't attack, any
hit finishes it, and after `panicTime` it burns up. Distances scale with its size. `whooshPanic`/`burnPanic` default 0.35/0.6;
**both are 1 on the prefab for testing**, waiting for Alex's numbers.

**Ice** (`IceBurst`, approved): frost needles race out over the floor (`FrostField.hlsl`; on walls it thins with height, rim
included), crystal spikes (`IceShards.Spike`) and shards. 15 damage; enemies are frozen 3 s (`Frozen`), encased in an ice block
drawn in the sprite's own plane (so no parallax) from the floor to just over the collider, flat-topped. A kill while frozen
shatters it (`SpritePieces.Shatter`). On thaw: shards crack off and it's slowed to half speed for 1.5 s, the icy tint fading.

**Poison** (`PoisonCloud`): green globs splat around, a low cloud of puffs (radius 3.5 m, 5 s) that sinks to the floor, and
`PoisonField.hlsl` haze, bubbles and splats. Poisoned enemies (`Poisoned`) take `cloudDamage` 4.5 per 0.5 s tick while still in
the cloud and `afterDamage` 2.25 for 3 s after leaving, move at 70% speed, are tinted sick green, and each tick wince
(`Enemy.Wince(0.4)`, a small `EnemySquashHop.Jolt`), flash and give off 3 bubbles; bubbles rise between ticks too. Killed while
poisoned, they melt (`PoisonMelt`: the sprite slumps into the floor and leaves a bubbling puddle) instead of the usual death burst.

**Slow** (`EnemyBrain.Slow(factor, seconds)`, also `Enemy.Slow`): scales all brain timing (`Dt`/`FixedDt`) except falling. A
stronger slow replaces a weaker one; the same or weaker only lasts longer. Used by the thaw and by poison.

**Fields in the shaders:** each potion's look on surfaces is a `*Field.hlsl` included by `EnvironmentTile` and `Lava`, driven by
globals the newest burst of that kind owns (cleared in `OnDestroy`). Avoid HLSL keywords as names (`flat`, `patch` broke builds).

## Skyfall, the storm staff's special (2026-12-23)

`Heavy` action (Q, middle mouse, left bumper; the bumper was moved from the unused `Block`). `BombLauncher.TrySpecial` spends
`cost` mana (the full 100-point bar; test switch **Free Special** is on in all three scenes), raises the staff
(`Weapon.RaiseRoutine`, real time, bob paused like the switch slides) and starts a `StormCall`. Settings are on the staff under
Special: Skyfall.
- **Cloud:** `StormField.hlsl` (same include pattern as the potions) churns a dithered cloud on every ceiling within `radius`
  (20 m) of the player, with a bright front as it spreads over `gather` (0.6 s); floors and walls underneath are dimmed (dithered
  `color * 0.35`, not tinted: tinting turned the floor purple). Puffs of cloud dots hang under the ceiling. Bolt landings flash a
  ring on the floor (`_StormHits`, 6 slots).
- **Rain:** world-pixel streaks fall within `rainRadius` of the player (none within 3 m: near the camera dots are big blocks), and
  `ScreenRain` draws streaks and lens drops on an overlay canvas (sortingOrder -1, under the HUD) at the screen effects' pixel size
  (101 high). Alex: "This is great."
- **Strikes:** every live enemy within `radius` with a clear line from the camera, nearest first, `strikeGap` apart (all within
  `strikeTime`), plus `extraStrikes` onto empty floor. Each bolt is drawn with `ArcPixels` (jagged walk re-made every 1/20 s, forks,
  white flash then fading) from the cloud to the enemy's collider centre and does `damage` 100 with force upward, sparks, arcs to
  nearby surfaces, and breaks breakables within `smashRadius`.
- **Slow motion:** the first bolt starts `SlowMotion` (0.3 speed for 0.6 real s, easing back over 0.4 s; `fixedDeltaTime` scaled with
  it), a short hit pause and a full shake. `HitPause` and `PauseManager` now return to `SlowMotion.Scale`, not 1.
- Tested in batch: 8 enemies including two 40-health zombies all died. The staff raise isn't visible in batch shots (only the main
  camera is captured) and hasn't been checked.

## Going unlit: lights and muzzle flash removed

Explicit user decision: **this game is going fully unlit, for both performance and aesthetic
reasons** - no dynamic `Light` components anywhere, on weapons or otherwise. Investigated before
touching anything (rather than assuming there was a lot to remove):

- **No C# script has ever referenced `UnityEngine.Light`** as of this pass (confirmed via
  project-wide grep) - `Weapon`'s old `muzzleLight` field was already removed in an earlier pass
  (see the `Weapon.cs` entry above), so the code side was already clean going in.
- **`Starter.unity` (the actual gameplay scene) has zero `Light` components already** - also
  confirmed via grep. Whatever the level's ambient look is, it isn't coming from a placed light.
- **`MainMenu.unity` has exactly one**: the default "Directional Light" Unity auto-creates in
  every new scene - vestigial, not something anyone placed deliberately. **Not deleted by this
  pass** - flagged for the user to remove via the Hierarchy rather than hand-edited out of the
  scene file directly, consistent with this project's general caution around scene/prefab YAML
  surgery (see "Working style notes" below) for something this trivial and low-risk to just do
  in the Editor in one click.
- **Muzzle flash removed entirely from `Weapon.cs`**: `muzzleFlashParent` (mesh-based flash),
  `muzzleParticles` (`ParticleSystem`), `muzzleFlashDuration`, `MuzzleFlashRoutine()`, and the
  `_initialFlashScales` cache that only existed to support it. This wasn't itself a `Light` -
  it was mesh/particle-based, already unlit-shader-safe on its own - but the user asked for it
  removed alongside the lighting cleanup rather than kept as a separate unlit-only effect.
  Confirmed dead before deleting anything: every weapon instance in `Starter.unity` had
  `muzzleFlashParent`/`muzzleParticles` unassigned (`fileID: 0`), so nothing currently visible
  changes - this had already been doing nothing at runtime. `PlayFireEffects()` now just plays
  the fire recoil animation + audio. `Weapon.cs`'s own `hitEffect` field (a *different* concept
  from muzzle flash - an impact-effect-on-hit prefab reference) was left alone at the time, but
  turned out to be dead too - see "Dead-code audit" below.

## Dead-code audit

Prompted by the muzzle-flash removal above ("is there anything else like this?"). Ran two
parallel investigations - one over the C# scripts, one over the scene/prefab files - rather than
guessing, since several things flagged as dead in older notes had already been quietly fixed and
several new things turned up that weren't documented anywhere. **Doc corrections made purely from
this audit** (all confirmed resolved, not touched further): the `HealthNumber (1)` duplicate
noted under `PlayerStatsHUD.cs` is gone (only one `HealthNumber` exists now), the leftover
commented-out `FirstPersonController` subscriber noted under `GameEventManager.cs` is gone (the
file is a clean 16 lines), and `PickupFlash.mat` - flagged as "not yet assigned" in the "Ranged
enemy attack" section above - is now actually assigned to `Phantom`'s `Visuals` sprite (and to
the `HealthPotion`/`ManaPotion`/`Coins` pickups).

**Findings acted on, each an explicit user call rather than a blanket "delete everything found":**
- **`Weapon.cs`'s `hitEffect` field — deleted.** Never referenced anywhere in `Weapon.cs`,
  `Shotgun.cs`, or `MachineGun.cs` - fully superseded by `Projectile.cs`'s own separate
  `hitEffect` field (the one actually instantiated on tracer arrival). Confirmed dead code, not
  a stub for anything.
- **`Weapon.cs`'s `adsTarget` field (the whole "Aim Down Sights" header) — deleted.** Explicit
  user call: "this was valuable when my weapons were 3d objects. don't want anymore" - i.e. this
  wasn't dead code so much as a feature that stopped making sense once weapons became world-space
  sprites (see "Weapon rendering: UI → world-space migration" above) and was never cleaned up
  after that migration.
- **`Inputs.cs`'s `block` field/`Block()` callback — deleted.** No plans for a block mechanic.
- **`Inputs.cs`'s `spin` field — kept, and finally given a job.** See "Quick Turn" below.
- **`InputDeviceTracker.cs`'s `OnSchemeChanged` event — kept, deliberately unused for now.**
  Explicit user call: wants it for planned onscreen control prompts (e.g. swapping "Press E"/
  "Press A" icons) that should react the instant the input scheme changes, not poll every frame.
  Same "not consumed yet, but there for when it is" reasoning already established for
  `PlayerStats.ConsumeMana` - the comment on the event itself now says so.

**Found but deliberately left alone, pending the user's own Editor-side judgment** (scene/prefab
content - not something to hand-edit out of a YAML file per this project's usual caution, and
some carry enough history to want confirmation first): an inactive `Weapons` GameObject (leftover
UI-layer weapon holder, predates the world-space migration), two prefabs with zero references
anywhere (`GreenParticles.prefab`, `EmptyWall3x3.prefab`), two more prefabs superseded by the
`VoxelLevel` procedural system and only reachable from the stale `_Recovery/0.unity` crash file
(`SpriteCube.prefab`, `Square.prefab` - the same two involved in the "Ground layer bug" fix
documented under Resolved issues, hence wanting confirmation rather than assuming they're safe to
cut), and an **active** `Ground`/`Ceiling` pair under `Greybox > Primitives` sitting alongside the
new generated level geometry - not confirmed dead, just odd, worth an Editor look to see if it's
a redundant collision backer or actually visible/wasteful.

## Quick Turn: `spin` implemented as a fast 180

`Inputs.cs`'s `spin` bool existed but was never read anywhere - the user wanted a real "quick
180" turn on that input, the kind of snap-turn common in games where fast spatial reorientation
matters (checking a flank, recovering from a bad approach). `FirstPersonController.HandleSpin()`
does the entire thing in four lines:

```csharp
private void HandleSpin(){
    if (_spinInput){
        _targetYaw += spinTurnAngle;
        _input.spin = false;
    }
}
```

No new animation system, no coroutine - it reuses the exact mechanism normal mouse look already
drives `_targetYaw` with: `CameraRotation()`'s existing `Mathf.SmoothDampAngle(currentYaw,
_targetYaw, ref _yawSmoothVelocity, lookSmoothTime)` chase. Adding `spinTurnAngle` (default 180°)
straight onto `_targetYaw` and letting that same chase resolve it turns out to produce exactly
the "fast, snappy rotation" a quick-turn wants for free - `SmoothDampAngle` has no speed cap in
this call, so a big single jump in the target converges in roughly the same wall-clock time
`lookSmoothTime` (0.03s) already governs for normal look, just covering more distance, which
reads as a quick snap rather than a slow pan. Deliberately did **not** give the quick-turn its
own separate smoothing constant - `spinTurnAngle` is the only new tunable, kept minimal since a
second smoothing knob wasn't asked for and the shared one already produces the right feel.

`HandleSpin()` runs in `Update()`, right before `CameraRotation()` (not in `FixedUpdate()`/
`HandleNormalMovement()` like the pushback/dash physics checks) - `_targetYaw` is a render-facing
value only ever consumed inside `CameraRotation()`, itself an `Update()`-driven call, so this
keeps the write and the read in the same tick without an extra frame of lag. Input consumption
mirrors `HandlePushback()`'s existing pattern exactly: no edge-detection flag needed, just reset
`_input.spin = false` once handled, since `context.performed` only reports `true` again on a
genuinely new press.

## Enemy system

**Scope note, easy to get wrong from older context (this file included) or from the scene**: the
scene has three separately-authored enemies - `Goblin`, `Devil`, `Phantom` - but only `Phantom`
is actually being implemented; `Goblin`/`Devil` are explicit non-goals for now, not oversights.
Everything below (death, physics-root/visual-child split, walk-cycle phase-locking, and the
ranged attack in "Ranged enemy attack" below) is written against `Phantom`, though it's the same
generic architecture and would apply to any enemy using it. If you see a "Missing Script"
component on `Goblin`/`Devil` in the Inspector, that's expected - it's the old `EnemyPatrol`
reference left dangling after that script was deleted (see "Ranged enemy attack" below), not
something to fix.

Two big design pieces:

**Death is two-stage**, per explicit user design, and the design intent behind each stage
matters for tuning it: **stage 1 sells the hit** (sail through the air, bounce off things,
**at full size the whole time - no squash**, see below), **stage 2 is inert** (flat, out of
the way). (1) On lethal damage, `Enemy.Die()` flips the `Rigidbody` non-kinematic and applies
a knockback impulse + random torque using the `hitDirection`/`force` already passed through
`IDamageable.TakeDamage` - that's it, the corpse just rides the impulse wherever physics takes
it. **There used to be an intermediate squash step here** (`deadScale`, a proportional scale
flatten applied immediately on death, before the final flatten) but it was removed entirely -
explicit user call: a squashed enemy read as *less* powerful than a clean full-size ragdoll
splat, which undercut the "sell the hit" goal stage 1 exists for. (2) The transition into
stage 2 is **settle-detected, not a fixed timer**: `DeathSequence()` polls the Rigidbody's
linear/angular velocity every frame and only proceeds once both have stayed below
`settleLinearThreshold`/`settleAngularThreshold` continuously for `settleStillTime` (default
0.2s) - any motion above the thresholds resets the counter, so a hard launch that bounces
around keeps tumbling while a light knock settles almost immediately, instead of both waiting
out the same delay. `maxTumbleTime` (default 5s) is a safety cap in case it never settles
(stuck rocking right at the threshold, fell somewhere endless). Once settled: Rigidbody frozen
back to kinematic, `Billboard` disabled (camera-facing stops) with its local rotation reset to
identity (it was overwriting that every frame; without resetting, it holds an arbitrary
leftover value), and the corpse is snapped into a flattened "steamrolled" pose against
whatever surface it actually landed on - **not always the floor**. `Enemy` tracks the
Rigidbody's live collision contacts while dead (`OnCollisionEnter`/`OnCollisionStay`, both
feeding a shared `RecordContact` - `Stay` alone would miss the very first contact frame, since
it only starts firing the frame *after* `Enter`), keeping the most recent contact
point/normal. If that contact's normal isn't close to straight up (`Vector3.Dot` against world
up below `groundNormalThreshold`, default 0.7) - i.e. it settled against a wall or something
else non-floor-like - it flattens directly against that contact's point/normal. Otherwise (or
if there was no recorded contact at all) it falls back to the original downward raycast against
`groundLayerMask`: position = hit point + `groundClearance` along the hit normal (not just
world Y - matters on slopes). Either way, rotation =
`Quaternion.FromToRotation(Vector3.up, surfaceNormal) * Quaternion.Euler(90, facingYaw, 0)` -
this formula needed **no changes at all** to support walls, it already generalizes to any
surface normal. The Euler part alone reproduces the flat-level-ground pose (X=90 lays it flat
face-up; yaw is captured from `Billboard`'s last facing angle right before disabling it, which
- combined with the X tilt - lands the head opposite of the direction the sprite was facing,
i.e. it topples straight backward from wherever it was looking, not a random spin). The
`FromToRotation` part then tilts that whole pose to lie flush with whatever `surfaceNormal`
turned out to be - identity (no change) on level ground, tips to match on a slope, and now
also correctly orients flush against a wall. **The collider is disabled entirely at this
point, not layer-switched** - see the note on this below, it used to be layer-based and got
replaced. After `corpseLifetime` more, `Destroy(gameObject)`. Non-lethal hits get a much
smaller, brief knockback (`ApplyKnockback`/`KnockbackRoutine`) that returns the Rigidbody to
kinematic after `knockbackRecoveryTime`, since the enemy stays kinematic while alive so a
future AI/movement script gets uncontested control between hits.

**Why the corpse has no collider at all, instead of the `Corpse` layer it used to switch to**:
the original design kept a collider alive post-death, switched to a `Corpse` layer configured
in the Layer Collision Matrix to still collide with `Environment` (so it wouldn't fall through
the floor) but not `Player` (so it wouldn't block movement). That made sense while the corpse
was still physically *resting* on the ground via collision. Once stage 2 became an explicitly
kinematic, explicitly-posed flat pose (see above), there was no longer anything relying on
collision to hold it up - so the whole layer-switch mechanism (a `corpseLayerName` field and
a recursive `SetLayerRecursively` helper, since the collider lives on the child, not the root)
became dead weight, replaced by just disabling the collider outright. Simpler, and it's what
directly fixed a floating-corpse visual bug: the *old* collider's rest height (from mid-tumble,
before the shape got rotated 90° into the flat pose) didn't correspond to where the flat
sprite actually needed to sit, leaving a small gap. The raycast-based ground-snap (described
above) replaced that physically-derived height with an explicit, correct one.

**Critical project-specific gotcha, worth knowing before touching any enemy physics/visual
script**: `Physics.autoSyncTransforms` is disabled project-wide (`ProjectSettings/
DynamicsManager.asset`, `m_AutoSyncTransforms: 0`). This means a script that writes
`transform.position`/`.rotation` directly on an object that's *also* being moved via
`Rigidbody.MovePosition`/`MoveRotation` will intermittently read/write stale, pre-move
values and silently fight whatever else is driving that Rigidbody — no errors, just motion
that partially or fully cancels itself out. This bit us three separate times while building
the enemy (death sinking through the floor because `Billboard` fought the ragdoll's
rotation every frame; `EnemyPatrol` movement being invisibly undone every frame by
`EnemySquashHop` writing stale position back; the same thing again once `Billboard`'s
rotation write started fighting the Rigidbody-driven movement). **The eventual fix was
architectural, not more patching**: enemies are split into a physics root (`Rigidbody`,
`Enemy`, `EnemyBrain` — the thing that moves through the world and gets shot) and a
**child** visual object (`SpriteRenderer`, `BoxCollider`, `Billboard`, `EnemySquashHop` —
purely cosmetic). The collider is on the child *deliberately*, not the root, so the hitbox
tracks the sprite's squash/stretch/hop and matches what the player actually sees — Unity
treats colliders on a child of a Rigidbody as part of that Rigidbody's compound shape
automatically, and `Weapon.Fire()`'s `hit.collider.GetComponentInParent<IDamageable>()`
already walks up to find `Enemy` on the root with zero code changes needed. Once
`Billboard`/`EnemySquashHop` live on a GameObject with no Rigidbody of its own, they went
back to plain direct Transform writes — the Rigidbody-routing workarounds were only ever
needed because everything was jammed onto one Transform; **prefer this split over
Rigidbody-aware branching if this class of bug shows up again elsewhere.**
(`Enemy.Awake()` now finds `_squashHop` via `GetComponentInChildren`, not `GetComponent`.)

**Walk-cycle animation is phase-locked, not independently tuned.** `EnemyBrain` is the
single source of truth (was `EnemyPatrol` before it got absorbed - see "Ranged enemy attack"
below): `walkAnimSpeed` and public `WalkPhase` (advances only while
`IsMoving`, which itself requires both real distance-to-target *and* `moveSpeed > 0` — a
zero move speed used to leave `IsMoving` stuck true forever, since the enemy would never
close the distance to its target). `Billboard`'s waddle is `Sin(WalkPhase) * waddleAngle`;
`EnemySquashHop`'s hop is `Abs(Cos(WalkPhase)) * walkHopHeight`. Using `Cos` instead of a
second `Sin` timer isn't a style choice — it guarantees the hop bottoms out exactly when
the waddle is at a corner (its extremes), because `Cos` is 90° phase-shifted from `Sin` by
definition, rather than by tuning two independent speeds to happen to line up. Idle (not
moving) squash/stretch is a separate, always-smooth pulse (`(Sin(x)+1)/2`, no kink) with
its own independently-configurable `squashStretchSpeed`.

**Deliberately deferred, not forgotten:**
- ~~No attack or player-awareness.~~ **Done for `Phantom`** - see "Ranged enemy attack" below.
  Still true for `Goblin`/`Devil` (out of scope, not being implemented).
- ~~Kick → "pushback spell" rework — discussed but not started.~~ **Done** - see "Kick reworked
  into an AoE pushback" below. The "breaks certain objects" part of the original framing was cut
  from scope entirely (not deferred) — explicit user call, this game doesn't want breakable/
  kickable environment objects at all.
- ~~`IKickable` on `Enemy` — waiting on the above.~~ **No longer applicable** - `IKickable` is
  deleted, not implemented; see below for why.
- Sprite flip-by-movement-direction (`spriteRenderer.flipX`) — mentioned as a reference-game
  detail, not implemented; needs camera-relative direction math for a 3D billboard setup
  (the reference was a flat 2D game where `movement.x` was enough).
- ~~`GameEventManager.EnemyKilled()` — still fully dead code~~ **No longer true** - now used
  to grant mana on kill, see `PlayerStats.cs` above. Left here so the history of "this was
  once considered for deletion" isn't lost, not because it's still deferred.

## Level generator, rooms and enemy movement (2026-12-15)

Levels and enemies are being built together in rounds (see `DESIGN.md`). Round 1 is in
`Assets/Scenes/Generated.unity`: rooms, Phantoms, a start and an exit. Larger rooms with their own
layouts and heights followed after the first playtest.

- **`LevelGenerator`** (on the `Level` object) fills the `VoxelLevel` with rooms, one wall apart, joined
  by one-block-high doorways or passages. The exit goes in the room the most doorways from the start.
  The same seed gives the same level. `Generate` replaces everything, including hand edits; locking
  single rooms isn't built yet.
  - Big rooms use one of nine layouts in `MakeRoom`: Pillars, Balcony, Platform, Pit, Split, Gallery,
    Corner, Bridge, Island. Each is used once before any repeats, then turned and mirrored. The layout is
    in the room object's name. To add one, add it to the `Layout` enum (between Pillars and Island) and the
    switch. Every level gets at least one of the two lava layouts, Bridge and Island.
  - A new room is placed at whatever height makes the floors meet at the doorway, so doorways can open
    onto ledges. Passages with a ramp change height too. Rooms never overlap from above.
  - Every height has a ramp except a Corner room's perch, which holds coins and needs a mantle.
- **`Room`** components under `[Rooms]` hold each room's floor rectangles, doorways and role.
- **`LevelNav`** reads walkable cells and ramps from the blocks and keeps one map of distances to the
  player, shared by every enemy. It is recalculated only when the player changes cell. Enemies use ramps
  but never ledges; if the player is on a perch they gather below it. Any hand-built `VoxelLevel` can use
  it: add the component.
- Enemies slide along walls when a step is blocked. Without that, a chasing enemy stuck for good on the
  first corner it clipped, because its route is checked more coarsely than each step.
- **`EnemyBrain`** is now `Patrol -> Fight <-> Windup`. Patrol wanders. An enemy wakes for good when it
  sees the player, the player enters its room, or it is hurt. Fight circles at `preferredDistance`
  between shots and chases through doorways when it can't see the player. Without a `LevelNav` it only
  avoids walls and doesn't chase. This replaces the fixed patrol line and the `Cooldown` state
  described in the older section below.
- **Deaths** should have momentum. A hit throws the body (`force / mass`, capped at `maxLaunch`), it
  gets one sharp turn that eases off (`Billboard.Knock`: random, usually 100 degrees or so, now and then a
  full cartwheel) and rocks back if hit head-on, so it's clearly dead at once, and the flight ends on the first impact: it
  splats on a wall at the angle it hit, or lands and slides on a floor. `LieDown` shifts it up to 1.5 m so the
  whole sprite lies on the surface; a wall with no room for it drops it to the floor. Never left upright on a
  wall. While flying its collider is a small box (`bodySize`), because the full-size one catches on everything.
  Tried and rejected: tumbling until still (hard to tell who was dead), darkening corpses, just falling
  over on the spot (no momentum), spinning every body (silly), and tipping at
  a steady speed to a fixed angle (slow, no impact). This replaces the settling described under "Enemy system" above.
- **Piles of bodies:** each body lies 1.2 cm above any already there (`Place`), and the `PickupFlash` shader
  skips empty pixels. Without both, overlapping bodies flickered and cut holes in each other.
- **Weapon kick** (`impactForce`, set on each weapon in each scene): shotgun 225, staff 100, machine gun 60,
  which throw a body at 45, 20 and 12 m/s. `hitForceMultiplier` on enemies sets the shove from hits that
  don't kill.
- **`LevelExit`** moves on to the next seed while playing. This is for testing; what follows a level
  isn't decided.

## Lava (2026-12-15)

- Lava is a block type: any `BlockPalette` entry with a `LavaSettings` asset (`Assets/VoxelEditor/Lava.asset`).
  Paint it in place of floor blocks and bake. `VoxelLevel` sinks its surface a quarter block below the floor,
  draws the strip of wall around it, adds one `GlowSource` per pool, and gives it a solid collider with a
  `Lava` component. There's no trigger: whatever lands on the collider checks for `Lava`.
- **Player** (`FirstPersonController.TouchLava`): 15 damage and thrown 3.5 m up with full steering and a
  fresh air dash. The height is the same whether or not jump is held. One bounce gets you out from the middle
  of a three-cell pool; running straight across one costs three. Falling in next to the edge while pushing
  towards it mantles out unhurt.
- **Enemies** treat lava as a wall when walking (`LevelNav`), so they never walk in. If the player is across
  it they gather on the near side. One pushed in dies and counts as a kill; the push spell is strong enough to do it.
  Bodies that land in lava sink (`Enemy.Sink`).
- **Look:** `Custom/Lava` slides two copies of a noise texture past each other a whole pixel at a time and
  splits the sum into four colors, dithered into each other (the user chose this over flat patches, 2026-12-15). The dots are `DITHER_DOT` in
  `Dither.hlsl`, shared with the push ring and the same size as the fight gate's; use it for any new dithered effect in the
  world. They give way to hard edges far away so they don't flicker. Too much black crust reads as safe floor.
- **Poison pools (2026-12-29)** are the same block: a `LavaSettings` with Kind Poison (`Assets/VoxelEditor/Poison.asset`,
  palette block `Poison`, symbol `%`, surface `PoisonPool.mat`, splash `PoisonSplash.prefab`). The player wades instead
  of bouncing (`FirstPersonController.WadePoison`): Damage (5) on stepping in, then `PlayerStats.Poison(Tick Damage 3,
  Linger Seconds 3)` topped up every frame while in it, so it ticks each second and stops 3 s after leaving (poison alone
  never kills); walking slowed to Wade Speed (60%); mantling is allowed while standing in it, so walking into the edge
  climbs out. Enemies are treated exactly as with lava (they avoid it, and sink if knocked in). The shader is `Custom/Lava`
  with Bubbles above 0 (on flat faces only).
- Coyote time: `lastGroundedTime` was never set, so it did nothing until 2026-12-15. It now counts for 0.15 s
  after stepping off a ledge, and never after a jump, launch or lava bounce, so it can't give a double jump.

## Doors, keys and locked rooms (2026-12-15)

- **`Door`** is something solid filling one doorway that slides up out of the way. While shut, `LevelNav` treats
  the doorway as a wall, so enemies neither walk through nor plan routes through it. Bodies don't stick to
  doors, because they'd be left hanging when it opens.
- **`KeyDoor`** (prefab `KeyDoor`: square brown door, gold lock) opens when the player comes within about 2 m with a
  key, early enough to run straight through. Without one it rattles and shows a key. The key is used up.
- **Keys** are a `Pickup` with `isKey` on. `PlayerStats` counts them, `PlayerStatsHUD` shows an icon at the
  top right (wired up in `Generated` only), and they don't carry over to the next level.
- **`LockedRoom`** sits on a `Room` (prefab `FightGate`: a red wall of magic, shader `MagicBarrier`, that breaks up when it opens; untick `Magic` on its `Door` for the sliding red bars, `Sprites/doors/fight_gate.png`). The way in stands open and the
  other gates start shut. Once the player is inside they all shut, the room's enemies wake, and any that
  wandered off teleport back. With two or fewer left, if the player sees none of them for 5 seconds they
  teleport to about 8 m away. Gates open 0.6 s after the last kill.
- **Generator:** one locked room per level (`lockedRooms`) and a key door in about 60% (`keyDoorChance`). The key
  door only goes where there's no way round it, with the key on the near side, preferably in a side room or
  somewhere that takes a jump. A doorway never gets two doors, and a locked room never touches the key door.
- The door art in `Assets/Sprites/doors` is cut from or drawn to match 32 Rogues.
- **Kinds of key (2026-12-31):** `KeyKind` Gold or Metal. `PlayerStats` counts each (`KeyCount`, `AddKey(kind)`, `UseKey(kind)`); `Pickup` has Key Kind; `KeyDoor` has Kind. Gold opens the wooden `KeyDoor`, metal opens the prison gate, **`GateDoor`** (prefab: KeyDoor with `gate_leaf.png` from `ClaudeNotes/mockups/puzzle_doors/gate33.py`, the 32 Rogues cell door with see-through bars in greys and its lock plate in the metal key's blue, in the torch door's grey frame). Prefabs `MetalKey` and `Scroll` are copies of `Key`. **Special item:** `Pickup` Special Item (a sprite) gives the player one carried special item (`PlayerStats.SpecialItem`, one at a time; what it does isn't decided). **HUD (mockup C):** keys on their own row under the coins, gold then metal, one icon each (`PixelHUD` Metal Key Icon); the special item alone in the top right. The Arena has a test gate at (10.5, 0, 10.5), a gold key, a metal key, a scroll and a `BarrelDark`.
- **Wall buttons (2027-01-01):** `Props/Button.prefab`, from the 32 Rogues pressure plate (`button_up/flash/down.png`, drawn by `ClaudeNotes/mockups/locks/button_sprites.py`): door-grey rim, plain blue plate. Shoot it: a white flash (0.1 s) and a 1.35x swell, then it stays pressed, visibly darker (Alex: pressed should be dark). It is a `Lightable` ("lit" means pressed; new optional fields Lit Sprite, Flash Sprite, Pop), so any `TorchDoor` takes buttons as well as torches. Kenney art was turned down for these (doesn't match). `ButtonDoor1.prefab` is TorchDoor1 with a blue pip (`button_door_pip.png`) in the socket instead of a flame. Arena test: ButtonDoor (test) at (22.5, 0, 10.5), Button (test) on the pillar at (25.5, 1.4, 6).
- **Halls test level (2027-01-01):** `Assets/Scenes/Halls.unity`, for trying every door and hazard in one walk (Alex asked, instead of piling tests into the Arena). A copy of the Arena (player, weapons, HUD, palettes, flame look) without its waves, pickups and test props. A 3-wide corridor runs north from a start room (gold key, potions); off it: an open dressing room (every prop) and a gold key door to a lava room (the metal key past the lava); a gate to a poison room (the scroll) and a torch door lit by two braziers in the corridor (a flame room); a button door (button on the corridor wall) to a fight room with one of each enemy, and an open spare room for the next features. Made by `ClaudeNotes/tools/HallsSetup.cs.txt` (copy it into `Assets/Editor` and run `HallsSetup.Run` in batch mode); re-running it rebuilds the scene from the Arena, losing hand edits. It must end with `VoxelLevel.Bake()`, not just `RebuildSurface()`: the first version did only that and kept the Arena's colliders, so nothing collided where it looked. Not in Build Settings.
- **Rune wards (2027-01-01):** `Props/RuneWard.prefab`, `RuneWard.cs`. Sprites `ward_armed/windup/flare/recharge_0..5.png` (33 px, ppu 13, lying flat), drawn by `ClaudeNotes/mockups/wards/ward_sprites.py`; the recharge frames since by `ward_points.py` (frame k has k of the star's points lit, clockwise from the top; Alex, 2027-01-01; they were 8 frames of the lines tracing back round). A trigger box on the Ignore Raycast layer (so shots pass through); the player or an enemy standing on it starts a 0.8 s wind-up (flicker; Alex: 0.45 was too short to react), then the blast (overlap box 2.5 m high): the player takes 30 as a lava burn and gets `FirstPersonController.Bounce(2.5)` (lava's bounce, split out of TouchLava so it ignores the jump button; a plain ApplyLaunch only reached 0.7 m), enemies 60 and a 400 push up. Then 4 s recharging, 6 frames. Embers: a particle system built in code like the pools' motes (`PixelSpeck.mat`), 7 a second, during the wind-up a fountain building from a trickle to 165 motes a second. The blast (Alex: more than sparks, no outward ring; chose pillar + smoke): a column of flame, `WardPillar.shader` on `Resources/WardPillar.mat` on an open cylinder built in code (4.2 m, radius 0.7, 0.5 s; shoots up in the first fifth, then burns down and thins; chunky dithered pixels like the amulet's wave, flame tongues scrolling up), 40 embers up through it, and as it shoots a puff of 26 smoke puffs bursting out low, slowed by drag, then floating up on negative gravity (-0.12) over 1.6 s. Each puff is drawn by `WardSmoke.shader` (`Resources/WardSmoke.mat`): a round, lumpy cloud in 8 chunky pixels across, dithered thinner at its edge and as its alpha fades, white and light grey (`smokeWhite`/`smokeGrey`; Alex: brown blobs and plain squares looked wrong; the lump pattern comes from the StableRandom.x vertex stream). The colour fields were renamed from smokeLight/smokeDark because an open Editor kept the first, brown defaults in memory. Plus the pentagram swelling 1.35x and a screen shake (0.6 on it, fading out by 12 m). Three in the Halls spare room. Tested: a zombie on one was blown apart, the player took 30 and rose 2.4 m, it re-armed.
- **Decorative pentagram (2027-01-01):** `Props/Pentagram.prefab`: the ward's round pentagram, outline only (`pentagram_plain.png`, white, no dark fill, no motes, no collider), tinted the level's tile colour by `TileTint.cs` (reads `EnvironmentPalette.TileColor`), so it reads as scenery. One in the Halls dressing room.
- **Coffin spawners (2027-01-01):** `Props/Coffin.prefab`, `CoffinSpawner.cs` (an `IDamageable`, built from the barrel: Environment-layer `Solid` collider, billboarded sprite at 2.7 scale). The 32 Rogues coffin standing upright. Shut and harmless until hit; then ajar for 0.25 s and open, and a zombie climbs out every 4 s, 1.1 m toward the player, woken, at most 3 of its own alive. Each later hit (0.15 s apart at least, so one blast counts once) cracks it and dims the two-tone grey grave-light inside; the third smashes it with `SpritePieces.Shatter` and `WoodSplinters`, and spawning stops. Every hit jolts the sprite (1.12x) and throws splinters. Sprites `coffin_closed`, `coffin_ajar`, `coffin_open_{hits}_{shimmer}` drawn by `ClaudeNotes/mockups/coffin/coffin_sprites.py` (Alex chose cracks along the wooden edge over bites knocked out, which read as disintegrating, and a grey glow over green, which read as poison). One in the Halls dressing room. Tested: opened, first zombie at 4 s, capped at 3, smashed on the third hit, none after.
- **Bars and readiness (2026-12-31):** `PixelHUD` health bar 122x11 (was 104x9), mana 137x11 (Alex: a couple of pixels shorter) (was 112x9). A readiness bar (40x3, bottom middle, under the weapon, drawn with the same `Bar` as the armor bar but a steel ramp at about half brightness and no shine, since full brightness was too conspicuous) fills as the weapon in hand readies and flashes white when ready; the book's shows its charge; weapons firing faster than 0.2 s stay full. Tunable under Readiness bar. `Weapon.FireInterval` exposes the fire rate for it.
- **Barrels (2026-12-31):** the barrel in `tiles.png` is recolored in the chest's colors (light orange, grey-violet bands); a darker second barrel, `BarrelDark` (`props/barrel_dark.png`), is in the Dressing tool. From `ClaudeNotes/mockups/puzzle_doors/barrel.py`; the original sheet is in `originals/`. Alex: maybe later each drops different pickups (one health, one something else).
- **`TorchDoor`** (2026-12-31; prefabs `TorchDoor` for 2 torches, `TorchDoor1`, `TorchDoor3`): the key door's prefab in greys, 33x33 so its plate sits dead centre, with an iron plate of one socket per torch. Drag the torches (any `Lightable`) into its `torches` list. Each one lit pops a flame into the next socket (`FlameProp`, so it takes the level's flame color; a front and a back sprite per socket); when all are lit it opens 0.5 s later. Walking into it while locked rattles it. Torches that start lit count at once. Sprites come from `ClaudeNotes/mockups/puzzle_doors/torchdoor33.py`. The Arena has a freestanding one, `TorchDoor (test)`, opened by the unlit test brazier and lantern.

## Food and the antidote (2026-12-16)

- `Cheese`, `Bread`, `Tomato` and `Antidote` in `Assets/Prefabs` are copies of `HealthPotion` with another sprite, and are in the
  Dressing tool with it. `Pickup` has `curesPoison` and `poisonImmunity`, which call `PlayerStats.CurePoison`.
- The antidote is left on the ground at full health unless the player is poisoned, like other pickups that would do nothing.
- Barrels drop something half the time: 60% coins, 30% food, 10% a health potion (it was 25%, before the potion went from 10
  health to 25). Pots drop something 35% of the time: two thirds coins, one third food.
- The health potions in `Starter` and `LevelLook` are loose copies, not linked to the prefab. Change them by hand.

## Breakable barrel, pot and chest (2026-12-15, first version)

Prefabs `Barrel`, `Pot` and `Chest` in `Assets/Prefabs/Props`, placed by hand from `Tools > Dressing`. The generator doesn't
use them yet.

- **`Breakable`** (barrel, pot) smashes on any hit: shots, the push spell and enemy shots through `IDamageable`, a dash through
  `FirstPersonController.OnControllerColliderHit`, and a thrown body through `Enemy.RecordContact`. The body flies on,
  because one resting on a barrel would be left in the air when it broke.
- **Dashing into one** breaks it up to 3 m ahead (`dashSmashReach`), throws the pieces and loot past the end of the dash,
  and almost stops the game for 0.06 s (`HitPause`, first barrel of a dash only). Breaking on contact happened behind the
  camera within three frames, which the user found "supremely unsatisfying".
- **`Chest`** opens once when the player comes near and throws out everything in `contents`. It also has a `Breakable`,
  which stays off until the last of the loot is out: closed chests can't be broken, open ones can. Loot goes to the player's left
  and right: thrown straight ahead, it filled the screen.
- **`LootToss`** throws a pickup in an arc, stops at walls and avoids lava. **`SpritePieces`** cuts a sprite into 12 pieces
  that fly apart. Neither uses physics bodies.
- The solid colliders are on the `Environment` layer, so props can be stood on and block enemies' shots and sight.
  **`LevelNav` doesn't know about them**: enemies walk through, so keep props near walls.

## Floatier jumps (2026-12-16)

`Gravity` went from -35 to -24 in all three scenes because the user wanted floatier jumps. The height is the same (2.35 m), since the launch
speed is worked out from `Gravity`, but a jump lasts 0.73 s instead of 0.60 s, so it also goes about a fifth further.

## Getting hurt, stuffing and wall splats (2026-12-15)

- **`ScreenFeedback`**: dithered colored edges that say what just happened. `PlayerStats` loads it from
  `Assets/Resources/ScreenFeedback.prefab`, so scenes don't contain it; tune the looks on that prefab. `Hit` is red.
  An arc around the crosshair points at the attacker, and keeps doing so as the player turns; a short streak from the screen
  edge does too (`showArc`, `showSlash`; the user likes the arc and had the streak turned off). `Lava` is flames along the bottom.
  The user chose: hit edges hold still but pulse in and back out (`pulses`); only lava, and later poison, ripple. Straight edges
  use three steps (solid, checker, dots), because the ordered dither the flames use makes S shapes in such a thin band.
  Rows and columns of pixels are both odd numbers so that opposite edges match exactly. Keep `_Rows` odd.
  The first arc and slash were too big, heavy and long-lasting for the user; they were cut to about half (2026-12-15).
  It sits under the HUD (canvas order -1). The middle of the screen is kept clear on purpose.
- **Poison**: `PlayerStats.Poison(damage, seconds)` hurts at once and then every second, and leaves at least 1 health. A dash dodges
  getting poisoned, not the damage after that. It doesn't knock the camera. The look is `ScreenPoison.shader`, with its settings
  under Poison on the `ScreenFeedback` prefab: it stays while poisoned and surges at each hurt. The user chose it over an even haze and a
  slime line, and wants wide, slow waves rather than peaks. The dark layer has a hole in every fourth dot
  (`poisonSolid` 0.75): solid was too strong, and a checkerboard (0.5) too weak. Don't make it thinner: at this width it and a hit's red edges show together, which the user likes. The dying edges (`Heartbeat`) are drawn over it. **P poisons and O freezes the player, in the editor only**; remove that `Update`
  from `PlayerStats` once an enemy does it.
- **Ice**: `PlayerStats.Freeze(seconds)` calls `FirstPersonController.Freeze` (settings under Frozen on the player), which shows `ScreenIce.shader`.
  Solid first, then slow: `Heaviness` goes from 1 to 0 over the thaw and scales speed, acceleration, jump height, and the bob and drag
  in `UIWeaponBob`. Only lowering the top speed didn't feel frozen. Dashing is off on purpose; a push calls `BreakIce`.
  In the air the player keeps gliding instead of stopping dead.
  The user tried snowflakes in the corners and chose shards only; full-length shards were too extreme.
- **Tints**: poison (`poisonTint`), ice (`iceTint`, `iceColorLoss`) and low health are multiplied together and drawn in one `ScreenDullPass`.
- **Low health** (from 25% down): `lowHealthLook` on the same prefab picks the look. The user chose `Both`: `Heartbeat`, thin
  dark red edges that beat, and a `Dull` that is barely there at 25 health (19% of the color gone) and grows to 70% when
  almost dead. `dullTint` and `dullColorLoss` are the look at 0 health; `dullAmount.x` is the share of it at 25. A strong
  `Dull` from the start was too much for the user. `Dull` is `ScreenDullPass`, a full-screen pass that adds itself after the weapon camera
  only while it shows, so scenes and renderer assets hold nothing. The HUD and hit edges are overlays, so they keep their color.
- Being hurt also knocks the camera (`FirstPersonController.KnockCamera`: mostly a tilt, so aim isn't spoiled) and shakes the
  health number white (`PlayerStatsHUD`).
- **Stuffing** (`Enemy`): each enemy has two colors and a `stuffingBurst` prefab for what comes out when it dies and when it
  hits a wall. The Phantom uses `WispBurst` (purple mist that rises). The user found heavy specks (`StuffingBurst`) wrong
  for it, but maybe right for another enemy. No red blood: the user wants that on a few enemy types at most, later.
- **`WallSplat`**: a blot drawn in code where stuffing lands on a flat wall or floor, never on lava. It drips on walls, then breaks up
  when its kill's `Remains` says so. Above 180 the oldest kill goes early. Each is its own small texture and draw call, so look here first if WebGL
  slows down during fights. They get their drawing order from `FlatOrder`. One inside a bigger one is skipped.
  `VoxelLevel` is checked per pixel, so it stops at doorways and corners.

## Zombie and flying apart (2026-12-16)

- **Melee** is `attack` on `EnemyBrain`, not a separate script. The zombie uses `Swing`: it keeps walking (`Chase`) up to `pressUpTo`, winds up on
  the move, hurts the player if they're still within `swingReach`, waits `swingPause` and goes again.
- `Lunge` is built but no enemy uses it now: Fight (`Rush`: straight at the player, weaving, each to its own
  side) -> Windup (backs up, follows the player only until `aimsUntil`) -> Lunge (one try at hurting them) -> Recover.
  It doesn't attack a player more than 1.3 m above or below it, so jumping over a lunge works.
- **Throws into lava**: `Enemy.IntoLava` changes the speed of a push that would carry an enemy over lava, or nearly to it, so it comes down in the
  middle. Without it most flew right over a 6 m pool. Only `Enemy.Throw` does this, not weapon kills.
- **Shambling**: with `EnemyBrain.lurch` above 0, `Sway` lurches and holds instead of following a sine, and `StepPush` speeds it up with each
  lurch, averaging out at 1. First versions: a plain sine (too smooth), then 0.09-stride snaps with full stops at `lurch` 0.75 (too strong
  and stilted). Now 0.22-stride lurches at 0.45, `waddleAngle` 7.5. Each has its own pace and
  bad leg. The amounts of hop and sway are on `EnemySquashHop` and `Billboard`.
- **Speed**: `chaseSpeed` went from 4.8 to 3.6 to 2.3 over playtests, times the kind's speed; the player walks at 5.
- **Kinds**: `EnemyLook.kinds` gives each option of the first swap (skin) its own health, speed and stuffing colors, which `Enemy.Awake`
  applies over its own. They override `maxHealth` and `stuffing` on `Enemy`. Health 10, 25 and 40 are 1, 2 and 3 staff hits (15 each); one full
  shotgun blast (40) kills any of them.
- **`staggerGap`** on `Enemy`: hits don't stop the zombie in its tracks more than once per 1.2 s. Without it the machine gun holds it in
  place forever, because every hit switches the brain off for `knockbackRecoveryTime`. 0 (the Phantom) keeps the old behavior.
- **`BodyParts`** on an enemy makes it come apart instead of becoming a body. `zombie_parts.png` has one 32x32 square per part (chest, hips,
  head, left arm, right arm, left leg, right leg) which overlay to make the whole sprite. `joints` connect them. A kill breaks between
  `jointsBroken.x` and `.y` joints by launch speed, usually starting with the one nearest the hit; parts still joined fly as one `BodyChunk`.
  For another enemy: make a sheet like that (Read/Write on, uncompressed), add `BodyParts`, fill in the joints.
- **`Splatter`** makes the mess when an enemy with `gouts` set is killed: one gout (an animation from `gouts.png`, three grays swapped for
  the stuffing's light and dark colors and one halfway between), and ropes of stuffing that fly in arcs and leave a `WallSplat` where they land. All the ropes of one kill are a
  single mesh. It scales with the same hardness that decides how many joints break,
  and with `Enemy.mess`: 0.45 for zombies, 1 for enemies that should pop. Leave `gouts` empty for enemies like the Phantom that burst
  into mist. Gouts have the same pixel size and exact colors as `WallSplat` (tinting by multiplying gave the wrong dark green), and are never turned or resized: the first version (up to six per
  kill, turned and scaled, shaded) looked far finer than the enemies and hid the fight. Its sheet is kept, unused, as `gouts_boss.png`
  (5 rows of 10 64-pixel frames: two bursts, two jets, a crown) because the user liked it for a boss.
- **Hits that don't kill** throw nothing (`hitStuffing` 0). The user wants that only for wet enemies such as slimes.
- **`Remains`** is shared by everything left from one kill: the body until `corpseLifetime` (15 s), its splats `SplatsAfter` (2.5 s, give or
  take half) later. Too many splats ends the oldest kill, body first. **`Crumble`** breaks a sprite up pixel by pixel (`_Crumble` in `PickupFlash`).
- **`MistBurst`** is the Phantom's death, used by any enemy with `scraps` set on `Enemy` (`phantom_scraps.png`: like `zombie_parts.png`, one sprite-sized square per piece with only that piece drawn, so each starts where it
  was on the body) and
  `pixels` (a plain particle material). The pixels are read from the sprite, so its texture needs Read/Write on. They are one mesh, moved by
  formula instead of simulated. `scream` (`phantom_scream.png`) is its face screaming: 11 frames of 24x28 (three drawings, repeated to hold them, then a dithered fade). The first is
  only the face, lined up with the sprite by `FaceOnSprite`, and those pixels are left out of the mist. Another ghost needs its own sheet and spot. It no longer becomes a body, so the tumbling and wall-hitting code in `Enemy` has no user at the moment except
  as the default for new enemies. Lava deaths still sink.
- **`FlatOrder`** stops flat things on the floor from flickering against each other: each gets a material with its own render queue and no depth
  writing, so the newest is always on top. Used by `WallSplat` and by `BodyChunk` once it lies flat. Small differences in height weren't enough.
- **`BodyChunk`** isn't a physics body. It sweeps a sphere each frame, marks walls, breaks barrels, sinks in lava and lies flat. The head
  (`roundPart`) rolls and stays facing the player.
- **`Assets/Scenes/Arena.unity`** is for trying out fights: one hand-placed room (pillars, a ledge with a ramp, a lava pool) with `ArenaWaves` on
  `Level`, which sends in waves and repeats the last with one more enemy each time. `startAt` skips ahead. It has no `LevelGenerator`.
  Since 2026-12-22 it runs in `steady` mode for trying out weapons: every wave is `steadyFewest`-`steadyMost` (1-3) enemies taken in
  turn from a shuffled `roster` (all five enemies), so each kind comes round and it never escalates. Untick `steady` to get the old waves.
- **`EnemyLook`** swaps the sprite between poses (`zombie_poses.png`: standing, arms up, and optionally a lunge) by reading the brain, and recolors the sheets: each
  `swap` is a set of colors as drawn, and the options they can become. `BodyParts` asks it for the parts sheet in the same colors. The poses sheet
  has 4 spare rows on top for the raised arms.
- **Variety**: `Enemy.sizes` and `mirrorSome` set the root's scale and the sprite's `flipX` in `Awake`; walk and breathing start at random points.
  Anything that reads the sprite's left and right has to allow for `flipX`, as `BodyParts` does.
- **Pickups never share a spot**: `LootToss.FreeSpot` moves a landing one at least 0.9 m from the others, because two at one depth flicker.
- **`LevelGenerator.moreEnemies`**: other kinds to mix in evenly with `enemy`.
- **Slimes** (2027-01-01): `SlimeBig` and `SlimeSmall`, built from the `GoblinKnife` prefab without `BodyParts` or `EnemyLook`; sprites are the 32 Rogues big and small slime, moved down a pixel to sit on the floor. They get about only in bounces: `EnemyBrain.hopHeight` > 0 makes one walk cycle one bounce, sitting squashed for `hopRest` of it and moving only in the air (`StepPush` is 0 on the floor, so that case skips the blocked-by-a-wall check). A bounce once begun is finished. `HopStretch` (-1 flat to 1 tall) drives `EnemySquashHop.bounceSquash`, which keeps the volume roughly the same. They attack with the ordinary `Lunge` and a `leapHeight`: a pounce. `SlimeSplit` on the root: `Enemy.Die` calls it however the slime dies, short of lava, and a slime leaves no body, only goo (`Splatter`). The big one throws `count` small ones off to the player's left and right with `Enemy.Throw`; `SlimeSplit.Born` lets `ArenaWaves` count them in the wave. Big: 30 health, 12 a pounce; small: 10 and 5. Wet, so hits knock goo out (`hitStuffing` 14 and 8; 5 was too few to notice). The big one's first bounce (0.9 m, 60% of a slow cycle in the air) was too floaty: now 0.65 m, `hopRest` 0.55, a faster cycle, so about 0.3 s in the air; its pounce is 1.1 m over 0.4 s. `SlimeSplit.gush` is the least hard it bursts however softly it's killed, and `moreGouts` throws extra, smaller `Splatter` kills to either side as it splits (big: 1 and 2). Slowed (Alex): chase 2.2 and 3, with `walkAnimSpeed` raised to keep the bounce rate, so each hop is shorter. A small slime also leaves blobs of itself: `BodyParts` with `slime_small_parts.png` (four hand-drawn drops, `ClaudeNotes/mockups/slimes/blobs2.py`) and all three joints always breaking; `Enemy.Die`'s slime branch calls `Break` when there are parts (and then throws no goo of its own, since `Break` does). Lying flat they couldn't be seen among the goo, so `BodyParts.allRound` makes every lone part roll and stand facing the player (and `upright`, on trial, stops them turning at all: no spin in the air, no rolling, sitting on their bottom edge), and they fly farther and floatier (`bodyGravity` 1.8, `outward` 4-8, `upward` 4-7; 1.2 and 5-9 were too floaty once upright). Slowed again (Alex): chase 1.4 and 2; the bounce is as high, so slower bounces are a bit floatier. A pounce that lands also poisons for 3 ticks of 3 (`EnemyBrain.poisonTicks`), on trial: Alex may take it off.

## Mantling (2026-12-15)

A full jump reaches about 2.5 m and a block is 3 m, so `FirstPersonController` pulls the player up the
rest of the way. It needs the player in the air, pushing towards a wall, with a flat top at most
`mantleReach` (1.5 m) above their feet and room to stand. It waits until the jump has nearly peaked. The
jump height was left alone on purpose.

## Ranged enemy attack: `EnemyBrain` state machine + dodgeable projectiles

`Phantom` can now actually attack: it notices the player, telegraphs, and fires a real projectile
the player can dash out of the way of. This was designed, not just built - two rounds of explicit
user pushback reshaped it before any code was written, both worth keeping in mind for future
enemy work:

**1. Scope correction.** Earlier context (including this file) only ever talked about "Goblin" as
*the* enemy. The scene actually has `Goblin`/`Devil`/`Phantom` as three separate enemies, and only
`Phantom` is being implemented - see the scope note at the top of "Enemy system" above.

**2. Architecture pushback: one state machine, not multiple components toggling each other.** The
first draft of this bolted a separate `EnemyRangedAttack` component onto the existing
`EnemyPatrol`, coordinating via `.enabled` toggling (mirroring how `Enemy.Die()` already disabled
`EnemyPatrol`). **Rejected** - explicit user call: `EnemyPatrol` was always a placeholder, and the
project wants one real per-enemy state machine going forward (more states - a room-local
"reposition" behavior specifically was named - are coming), not components fighting over control
via enable/disable flags. Confirmed shape: **one component, one enum, one switch**, not a full
pluggable `EnemyState`-per-class framework - matches this codebase's existing taste for small,
concrete, timer/coroutine-driven components over generic frameworks (see `Pickup.cs`'s own
`private enum State` for the established precedent). "Pathfinding" (mentioned as a future state)
was clarified to mean **room-local repositioning** via the same direct `Vector3.MoveTowards`-via-
`Rigidbody.MovePosition` approach `EnemyPatrol` already used, toward a computed point instead of a
fixed waypoint - **not** NavMesh. So no movement abstraction was pre-built; a `Reposition` case
can just be added to the switch later using the exact pattern `Patrol` already establishes.

**Result: `EnemyPatrol.cs` is deleted, fully absorbed into `EnemyBrain.cs`.** One component now
owns everything about an enemy's behavior - the old ping-pong movement (as the `Patrol` state,
byte-for-byte the same movement math, same `WalkPhase`/`IsMoving` public API so `Billboard`/
`EnemySquashHop` needed only a type rename) plus the new `Windup`/`Cooldown` states for the
ranged attack. `Patrol → Windup → Cooldown → Patrol`: movement runs during `Patrol` **and**
`Cooldown` (resumes walking/waddling immediately after firing - reads as "alive," not frozen) and
only actually stops during `Windup` (stands still to aim). `Enemy.cs`'s `KnockbackRoutine()`/
`Die()` disable the single `_brain` field now instead of separately tracking a patrol component
and an attack component - a direct simplification the requested architecture gave for free.

Detection (`InRangeAndSighted()`) is a flat-plane distance check against `attackRange` plus a
`Physics.Linecast` against `losBlockingLayers` (set to `Environment`) - cheap enough to run every
frame, no navmesh or pathfinding involved, consistent with "enemies are stuck in their room, no
crazy AI needed." Losing the shot mid-`Windup` (player breaks LOS or dashes out of range) cancels
cleanly back to `Patrol` instead of firing blind at a stale position. "Face the player" needed
**no rotation code at all** - `Billboard.UpdateFacing()` already sets the visual child's world
rotation every frame based on the camera, independent of the physics root, so aiming is purely the
`direction` vector math fed into the projectile at fire time.

**Windup visuals (2026-12-15)** replaced a solid red flash, which Alex found overwhelming. `EnemyBrain`
still owns all the timing; the visuals only read `WindupProgress`, `TimeSinceFired` and `FirePoint`:

- `EnemySquashHop` squashes the sprite with its feet planted, shakes it late on, then springs it up as
  the shot leaves. It reads its rest pose once, in `Awake`, so a hit mid-windup can't leave it squashed.
- `EnemyCharge` (the `EnemyCharge` prefab, a child of the Phantom) pulls specks in, grows a copy of the
  shot at the fire point and builds its glow.
- `EnemyBrain` brightens the sprite's own colors with `_Brighten` on `PickupFlash.shader`, so `Phantom`'s
  visual child must use `PickupFlash.mat`.

The shot is `PhantomShot` (was `EnemyProjectileTest`): a Kenney skull with a halo, tile light and trail,
in indigo so it isn't confused with the player's cyan shots. Its `hittableLayers` was once Player only and
`losBlockingLayers` was empty, so Phantoms saw and shot through walls. Both need `Environment`.

**3. Performance pushback: the projectile has no Rigidbody and no Collider.** The first draft
gave `EnemyProjectile` a real dynamic `Rigidbody` + trigger `Collider`, moved by physics and
detected via `OnTriggerEnter` - the standard Unity way to make something a "real" hazard. Flagged
by the user as a "lightweight game" concern before it was built. Revised: `EnemyProjectile` moves
via plain `transform.position` writes each frame and sweeps a `Physics.SphereCast` for exactly the
distance it's about to travel that frame, checking against `hittableLayers` (`Player` +
`Environment` - `Enemy`/`Corpse`/`Weapon` deliberately excluded so it can never hit the enemy that
fired it or any other enemy). Same "can't tunnel through a thin collider in one step" reasoning
`CollisionDetectionMode.Continuous` exists for, done manually instead of via a persistent physics
body - no Rigidbody, no Collider, nothing sitting in PhysX's world for the lifetime of a shot.
Reuses the existing `DestroyAfterTime.cs` utility (~4s) as the "missed, flew into the void" safety
net rather than writing a second lifetime timer.

**Why this is safe despite the project's `autoSyncTransforms` gotcha** (see the "Critical
project-specific gotcha" note above): that gotcha is specifically about a script writing
`transform.position` on an object *also* being moved via `Rigidbody.MovePosition`, or reading back
a Rigidbody's freshly-moved position stale. `EnemyProjectile` has no Rigidbody of its own -
nothing to race - and `hittableLayers` deliberately excludes `Enemy`, the only Rigidbody-moved
layer in the game, so its `SphereCast` never needs to see a mid-frame Rigidbody position at all.
The one thing it does need to detect, the Player, moves via `CharacterController`, which isn't
subject to this staleness class of bug in the first place.

**Dash i-frames, wired in for real.** `FirstPersonController.dashIFrameTime`/
`_dashIFrameTimer` were already fully set/ticked-down every dash - a real timer - but had **zero
consumers anywhere in the codebase** until now (confirmed via grep before touching anything).
Explicit user choice (offered as a "leave dodging purely spatial" vs. "wire in a bonus
invulnerability window" tradeoff): wire it in. `FirstPersonController` now exposes `public bool
IsDashInvulnerable => _dashIFrameTimer > 0f;`, and `PlayerStats.TakeDamage` early-returns before
touching armor or health while it's true. This is deliberately **global** (all damage sources, not
just `EnemyProjectile`) and layered on top of the primary dodge mechanic, which stays spatial - a
projectile only misses if its swept `SphereCast` genuinely doesn't overlap the player. At the
default 0.08s (~5 frames at 60fps), the i-frame window is small enough to read as "forgive a
near-frame-perfect graze," not a substitute for actually dodging - left at that default since
rebalancing it wasn't asked for; worth widening in the Inspector if playtesting shows it's
unnoticeable.

**Tuning, reasoned from the dash's actual numbers** (10m over 0.22s ≈ 45.5 m/s burst, 0.5s
cooldown; level geometry built from 3m `VoxelLevel` cells, so a modest room is realistically
9–18m across): `attackRange` 11m (fits a small-to-medium room without sniping across the whole
level), `windupDuration` 0.55s (reaction time ~0.25s + dash execution 0.22s ≈ 0.47s floor, small
buffer above it - start generous, tighten after playtesting), `projectileSpeed` 14 m/s (at 11m
range, ~0.79s flight time - a *second*, independent dodge window layered on top of the windup;
~3x slower than the dash's burst speed so a dash thrown even after the shot is airborne can still
clear it - don't confuse this with `Weapon.projectileSpeed = 200`, that's a pre-resolved cosmetic
tracer speed and means something entirely different), `cooldownDuration`/`cooldownJitter` 1.75s ±
0.4s (real counter-attack window after a successful dodge; jitter keeps multiple enemies in one
room from firing in lockstep), `projectileDamage` 12 (guess, tune to the health/armor curve -
costs ~6 effective HP armored, ~12 unarmored against `PlayerStats`'s 50% absorption ratio).

## Push spell (2026-12-15)

Replaces the kick/pushback. `FirstPersonController.HandlePushback` (the `Kick` input) calls `PushWave.TryCast`.

- **`PushWave`** has every setting on `Assets/Resources/PushWave.prefab`, which loads itself, so scenes hold none. 9 m reach
  in 0.3 s, 4 s between uses, 1 damage, no mana. Enemies, barrels, pots and enemy shots are hit as the ring reaches them,
  unless a wall or closed door is in between.
- **The ring** is drawn by `PushRing.hlsl`, which `EnvironmentTile.shader` and `Lava.shader` include, from global values (`_PushRing`...), so it follows floors, ramps and walls
  exactly. Materials with another shader (doors) don't show it. It covers every floor up to 4.5 m above the player and
  climbs walls 0.9 m from the floor next to them, not from the player's feet (that first version vanished up ramps).
  The shader reads those floors from a small texture that `LevelNav.WriteGround` fills at each cast. It assumes the level
  isn't rotated or scaled; without a `LevelNav` it falls back to the player's feet.
- **What it reaches** follows the ground too (`PushWave.Follow`): up ramps and over ledges up to one block high, so
  enemies on top are thrown as well. The puffs are particles (`MagicPuff`, `puff_sheet.png`).
- **`Enemy.Throw`** makes a living enemy a physics body until it lands (about 10 m on open floor), then it gets up.
  It flies as a small ball (`flyingRadius`) that only meets the level, because the Phantom's own collider reaches about 2 m
  behind its sprite: near a wall it started out inside it and hardly moved. Don't use that collider's center for sight checks. Hits
  in the air push it further instead of stopping it. Lava kills it.

## Screen shake (2026-12-15)

`ScreenShake.Add(0 to 1)` from anywhere. `FirstPersonController` applies it to `CinemachineCameraTarget` as roll and a few
centimeters of movement, never yaw or pitch, so shots (cast from the camera) aren't affected. Strengths: `fireShake` on
`Shotgun`, `pushShake` and `hurtShake` on the player. `ScreenShake.Amount` is the player's own setting, saved in PlayerPrefs;
nothing in the game changes it yet because there is no options menu.

## Dash streaks and lean (2026-12-15)

Replaced the ring of sprites, which looked the same for every direction.

- `DashStreakVisual` + `DashStreaks.shader`: 3D lines moving past the camera opposite to the dash.
  Perspective makes the directions differ: outward going forward, inward going back, across the screen
  going sideways.
- **They follow the view, not the true world direction.** Within 50 degrees of straight ahead or back,
  which includes keyboard diagonals, they stream from the middle of the screen, shifted slightly
  towards the dash. More sideways than that, they are bent to at least 68 degrees, so the point where
  the lines meet is off screen. With the true angle that point sat on screen off to one side, which
  Alex disliked. A 22.5 degree limit made slightly off-center dashes look far too sideways.
- **Clear area**: forward and back get a circle with a ragged edge: most streaks stop well short of the
  middle, a few reach further in. Sideways gets a band with no lines in it. Don't cut a circle out of
  sideways lines; the edge shows.
- **Blocked dashes**: `Move()` compares the distance moved with the distance wanted and scales the
  streaks, lean and FOV punch by it. Against a wall there is almost no effect; sliding along one gives
  about half.
- The shader places everything around the rendering camera, so the object's Transform doesn't matter.
  The mesh only stores corner numbers and random seeds.
- No transparency. Streaks break into dashes at the tail and drop out one by one. A black outline keeps
  them readable on bright bricks.
- Color, width and the clear area are on `Assets/Materials/DashStreaks.mat`; count, speed, length and
  curves are on the `DashStreaks` object; duration is `dashStreakDuration` on `FirstPersonController`.
- **Dash Lean** on `FirstPersonController` rolls the camera into sideways dashes, added to the strafe tilt
  in `CameraRotation()` so that stays the only writer of that Transform.

## Environment color, sprite imports, WebGL quality (2026-12-15)

- **Tile color**: every material under `Assets/LevelBuilder/` uses `Custom/EnvironmentTile`
  (`Assets/Shaders/`). It treats the texture as a mask: black stays black, anything else is drawn
  in one shared color. `EnvironmentPalette.cs` sets that color. Put one in each level scene;
  without one, tiles use the material's fallback off-white. The 45 tile images those
  materials use are pure black and white. Colored tiles would be flattened to
  the one color, so don't use this shader for them.
- **Sprite imports**: `Assets/Editor/PixelArtImporter.cs` gives new textures under
  `Assets/Sprites`, `Assets/kenney` and `Assets/UI` crisp settings on first import only. Existing
  sheets and effect packs under `Assets/Sprites` were corrected by hand. Unused duplicates under
  `Assets/kenney` and `Assets/UI/PNG/Double` still have blurry settings.
- **WebGL quality**: WebGL uses the `Mobile` quality level on purpose. Its render scale is now 1
  (was 0.8) and shadows are off. The `PC` level also copies depth and opaque textures every frame,
  which this game doesn't use.

## Automatic room tiles (2026-12-15)

`TileTheme.cs` (asset: `Assets/VoxelEditor/DungeonTheme.asset`) holds the art and rules. A block
type in `BlockPalette` can point to a theme. `VoxelLevel.RebuildSurface()` applies it every time.
Nothing is stored per face: picks come from position, the rules and `lookSeed` ("Shuffle Look"
changes it). Faces painted by hand are stored as overrides and always win.

A first version picked tiles at random, weighted to match the hand-drawn `Starter` floor. The user
rejected it: missing and thick edges side by side, unrelated debris, and columns and windows
scattered at random all looked bad. Keep placement rule-based.

- **Floor edges** are always drawn where the floor meets a wall or a drop. Thickness (thin, medium,
  thick) follows smooth noise along the wall, so thin never sits next to thick. A ramp climbing to a
  ledge counts as joined, not as a drop.
- **Floor patches** are either four corner pieces meeting at one point or one whole tile. They never
  touch each other.
- **Walls** repeat one 16x16 brick tile: Kenney's own layout, with the end bricks of every other row
  extended so they join across tiles. The original's black border showed a seam every 3 m. Each tile is
  mortar, then five courses, the top one 3 px tall instead of 2. That fills 16 px exactly, so blocks stack
  to any height without a seam. Two versions swap the course order (`TileTheme.BrickVersion`).
  `VoxelLevel.AddWallOutline` draws black lines only where a wall ends: its top and its corners. The user
  wants black outlines at edges, but no double line across the middle of a wall.
  All wall tiles are in
  `Assets/Sprites/1-bit/dungeon/wall_sheet.png` (listed in `TileTheme.wallSheet`'s tooltip).
  A sheet of irregular, non-repeating bricks was tried and rejected: the user wants the plain
  regularity of an 80s/90s game on a 16x16 grid.
- **Pillars and windows** depend only on the length of a straight wall: a pillar beside each opening,
  evenly spaced pillars on stretches of 7 or more cells, and a window centered in each gap (two matching
  ones if the gap is an even number of cells). Equal walls therefore match. Walls one block high get no
  pillars. A stretch ends where the foot of the wall changes height (`VoxelLevel.CountColumns`). The wall
  over a doorway is always plain brick: pillars used to start there in mid-air, and the user didn't want
  windows there either.
- **Wall styles** (`TileTheme.wallStyles`): each room has one, so its windows match and differ from the
  next room's. Plain, Prison (cell gates at floor level), Keep, Chapel (only in rooms 3 high), Shrine, Sewer
  (floor drains), Storehouse. `LevelGenerator.ChooseWallStyles` deals them out; the start is always the
  first. Passages and walls outside any room have no windows.
  - Only one outer wall per room has windows: the one with the fewest doorways, then the longest. Gates and
    drains go on the wall opposite. Windows on every wall were tried: too many.
  - Windows are two blocks of art, in the bottom two blocks of the wall, about eye level. One-block windows
    up by the ceiling were tried: the user found them too small and high, "up in the middle of nowhere".
    Only Chapel and Shrine sit high (`highWindows`). The small ones are only
    placed by hand now.
  - Torches stand either side of anything low.
  - `SmallHole` (broken brick) is drawn but unused. The user doesn't want holes high on walls, but might use
    them as enemy spawn points.
  - To add a piece, draw its rows in `wall_sheet.png` and add it to `TileTheme.WallPiece`. Changing the
    sheet's layout means rebuilding every scene's surface, because the texture coordinates are baked in.
    If `TileTheme.SheetRows` changes, `VoxelSurfaceUpdater` does that when a scene is opened in the editor
    (save it afterwards). It doesn't notice rows being moved around.
- **Painting walls by hand** (`Tools > Paint Walls`, or Wall mode in the Voxel Paint tool): pick a window,
  gate, drain, hole or pillar from pictures and click a wall. Erasing leaves plain brick, even where the
  rules had put something; "Auto" gives the wall back to the rules. `VoxelLevel.paintedWalls` stores the wall
  sheet row per face, so painted pieces always match the bricks. Colliders are kept. Generating a level
  removes the paint (it asks first); keeping chosen rooms when regenerating isn't built.
  Small pieces snap to the middle of a block or the line between two (`VoxelLevel.SnapWallPiece`). The ones
  between blocks are separate two-block pieces in the sheet (`WallPiece.MidBarred` and so on), because the
  brick courses don't repeat every half block.
  The older way, `TileTheme.wallPaint` materials in Face mode, still works but only has six small windows.
- **Ceiling**: one repeating tile on the underside of every themed block, dimmed with the material's
  `_Shade`. Unused alternatives: `ceiling_grid`, `ceiling_studs`, `ceiling_beams`.
- **One-cell-wide passages** get the thin edge on both sides: a line with a few tiny stones. Full edges
  met in the middle, and a bare line looked empty.
- **Outside corners**: the tile diagonal to a wall or drop gets a one-pixel join (`AddBorderJoins`), so
  the border runs all the way around.
- **Dressing** (blood, bones, slime, pentagram) is placed off the grid with `Tools > Dressing`
  (`DressingWindow`). Each piece is a plain unlit SpriteRenderer under a `Dressing` object, with no
  collider. The sprite list is `Assets/VoxelEditor/DressingSet.asset`.
- **Coins** come in three sizes, also placed from that window: `Coin` (5 points), `Coins` (10) and `CoinsLarge` (25).
  `Coin` and `CoinsLarge` are prefab variants of `Coins`, so tune the bob, magnet and pop there. The generator puts
  `Coins` in dead ends, and one `CoinsLarge` (`bigTreasure`) with a `Coins` on perches and lava islands.
  The window raises a prop by the height saved in its prefab, which is how pickups float.
- **Torch, lantern, brazier** (`Assets/Prefabs/Props`, placed from the same window): `GlowSource` plays
  the flame frames and sends the nearest 16 lights to `EnvironmentTile.shader`, which tints tiles in
  chunky steps. `GlowHalo.shader` draws the halo. Color and strength are on `EnvironmentPalette`;
  reach and flicker are on each prefab. There are no shadows, so light can reach the floor of the
  room next door. Tiles are assumed to be 3 m and lined up with the world grid (`TEXEL`).
- **Room height** can vary. An optional `[HEIGHT]` section in a text map lowers the ceiling per cell,
  in blocks; by hand, place blocks on an upper layer. Brick courses follow the block's y, so walls
  line up across height changes.
- **Ramps**: exposed sides use `ramp_side`, built from the wall sheet's two brick tiles (Alex, 2026-12-29) so its courses match the wall beside it. It keeps the original's slope edge (`ramp4.py`) and is four tiles wide: the second pair has each tile's bricks flipped. The side's texture runs the way the ramp climbs, while walls run left to right as you face them, so a ramp climbing to the viewer's left showed mirrored bricks that could never meet the wall's joints; `AddRampFaces` now picks the flipped pair there. Tried and dropped: only whole bricks (a black band that read as a hole), bricks cut along the slope, and a white coping stripe (jagged in game). The old Kenney-style side didn't match the redrawn walls. Window pieces had a pass that merges brick slivers under 3 px beside their frames. A second pass (`doubles.py`) closes 2 px black gaps: where the frame's 1 px ring met a brick joint or mortar line, the brick grows 1 px toward the frame, so it reads frame, one black pixel, brick. Only gaps 2+ px long; the round pieces (rows 18-19, 46-49, 78-81) and the full-width Gate and Drain (26-29) are left alone because growing bricks round a circle left spikes, and on the gate it notched the brick by its top corner. The gate's 1 px edge columns can't match the bricks either way: a sliver or a double black, and the sliver looked better. The last 1 px offset at the ramp's join (Alex, 2026-12-30) was `UvInset`: 0.0002 in UV is 0.4 px at each edge of the 2048-tall wall sheet, so walls drew 15.2 of their 16 rows over a block, 5% taller than the ramp side, and the brick lines drifted apart up the join. Now 0.00002 (0.04 px); every voxel scene was rebuilt, and walls are 5% shorter bricks than before. Both scripts are in `ClaudeNotes/mockups/bricks/`.
  Exposed sides: faces against walls, floors or a parallel ramp are
  skipped, so ramps can run between walls. Parallel ramps join into one wide ramp. Pillars and
  windows are left out where a ramp would cut through them.
- Floor tiles appear mirrored east-west from above: a texture's left side faces **east**. That is why
  `SideLeft` is in the theme's East slots.
- Baked colliders use the level object's layer, which must be `Environment` or the player can't jump.
- Text map import can add a ceiling block. Rooms are 2 blocks (6 m) tall by default.
- `Assets/Scenes/LevelLook.unity` is the `Starter` layout rebuilt this way, from `Assets/VoxelEditor/LevelLook.txt`
  plus two platforms and four ramps added in code. Importing the map again removes the platforms.

## Glow on shots and impacts (2026-12-15)

`GlowSource` is the one script for every fake light: props, shots, impacts and the Phantom's charge. A light uses the
torch color on `EnvironmentPalette` unless `ownColor` is on. `radius` 0 gives a halo with no tile light.

- **Flame yellow** is toned down with the SpriteRenderer color on the three prop prefabs. The halo
  doesn't use that color, so the two can be tuned separately.
- **Held weapons have no glow at all.** Alex tried halos, then only tile light, and wanted neither.
- **Staff sprite:** `Assets/Sprites/weapons/staff.png` is `items_61` with a redder jewel, to suit its shots.
- **Shots** (`Tracer`, `BlueTracer`, `YellowTracer`) use `GlowHaloShot`. Amulet pellets have halos only,
  to save lights.
- **Weapon hits** (2026-12-16, being compared): the amulet and book use the original bouncing specks
  (`BlueParticles`, `YellowParticles`). The staff uses `StaffHit`: `HitBurst` pops two Kenney tiles in 0.1 s, then
  the `Specks` child throws the original flames out at once. `AmuletHit` and `BookHit` are unused: the burst
  alone, three tiles, near white, then the weapon's color, then dim. Size, time and color are on each prefab. The tiles and
  the staff's spark are in `Sprites/1-bit/burst_sheet.png`. It moves 0.35 m towards the camera so it doesn't
  sink into what it hit. To swap, set `Hit Effect` on the
  tracer. The staff's original is `FireParticles`. The staff's old flame is
  `colored-transparent_packed_504`, with its color set to white.
- **Other impacts** stay lit while their particles last (`particles` field); weapon hits use `fadeTime`. The
  newest impact takes over the light of any within 1 m, so rapid fire doesn't use up the lights.
- `Level` dims a light and its halo together. The Phantom's charge-up uses it.

## Flame color per level and unlit torches (2026-12-30)

- **Flame color:** `EnvironmentPalette.flame` picks Orange, Eerie Blue, Hellish Red, Ghostly Green or Custom. The
  three prop prefabs draw with `FlameProp.mat` (`Custom/FlameProp`), which swaps eleven exact colors (flame
  flame, two glow shades, torch wood light and dark, five metal shades, bright core) for the look's own: wood and metal are
  tinted toward the flame (Alex chose this over recoloring the flame only, or one darker brown;
  `ClaudeNotes/mockups/puzzle_doors/flames.png`). Matching is exact in sRGB, so the sprites need point filtering
  and no compression. The look also sets the torch light (`_GlowColor`); `glowColor` is used only for Custom.
  Picking Custom fills `customFlame` from the look it was on. Pixels in other colors (the brazier's coals, the
  lamp's glass) are left alone.
- **Three-tone flames (2026-12-31):** the pack's orange glow pixels stay glow, its yellow flame stays the flame, and
  a small bright core (a new key color, 255/255/230, the 11th swap) is drawn into the torch frames (`props/torch.png`)
  and the lit brazier frames (row 2 of `32_rogues/animated-tiles.png`) by
  `ClaudeNotes/mockups/puzzle_doors/threetone.py`, from the originals in `originals/` there. The core is about a third
  of the flame, low down; the brazier's runs 3 px further down, to the coals, with
  the two end pixels of its bottom row left flame-colored so it tapers. Every core has at least 2 pixels. The lamps get only a few core pixels (15% of
  the flame, row 8 of the sheet), at Alex's request. A first try that turned the flame's edge into glow color was dropped.
- **Unlit torches:** `Lightable` on the Torch, Brazier and Lantern prefabs. Untick `startLit` on an instance.
  While unlit, its `GlowSource` is off, the Flame child (halo) is hidden and the sprite shows the unlit frame
  (`props/torch_unlit.png`, a stand-in charred head for Alex to redraw; `animated-tiles_0` and `_21` from the pack).
  Player shots light it: `Weapon.ResolveHitscan` looks for a `Lightable` on what the ray hit, so it needs the
  `Hitbox` child (BoxCollider, Environment layer), a trigger so nothing bumps into it (Alex). The ray passes
  through a torch's trigger and goes on to what is behind, lighting the torch as well; enemy shots don't light it.
  Hitboxes are about 35% bigger than the drawn pixels, to be easy to hit. Fire grenades light every one within the
  fireball (`FireBlast` calls `Lightable.LightWithin`), the storm staff's bombs every one inside their sphere
  (`ElectricBomb.Smash`), and its special's bolts any within 3 m of where they land (`StormCall.Land`). It flares (`flareLevel`, `flareTime`) and stays lit.
  `Lit` is the event puzzle doors will listen to.
- **No marks on props (2026-12-31):** enemy goop and shot residue go only on the level. `SurfaceMarks` says whether a
  collider may take marks (not if it belongs to a `Lightable`); `WallSplat.Spawn`, the staff's splat (`OrbShatter`), the book's rune stamp (`RuneShot`,
  `RuneHit`) and the amulet's mark (`ShardShot`) check it, and the amulet's chips fall through props instead of
  bouncing or resting on them.
- **Flame speed:** the three prefabs' `framesPerSecond` went from 10 to 7 (Alex, 2026-12-31).
- **Arena test setup:** flame look Eerie Blue; the four torches nearest the player start start unlit; test props
  named `(lit test)` / `(unlit test)`: braziers at (16.5, 16.5), (12.5, 16.5), (19.5, 13.5) and lamps on the south wall.

## Layers

Full layer list (`ProjectSettings/TagManager.asset`), indices matter below: `0 Default`,
`1 TransparentFX`, `2 Ignore Raycast`, `3 Environment`, `4 Water`, `5 UI`, `6 Enemy`,
`7 Player`, `8 Weapon`, `9 Corpse`.

**`MainCamera` and `WeaponCamera` deliberately split rendering along layer 8 (`Weapon`)**:
`WeaponCamera`'s culling mask is `256` (layer 8 only) - it exists specifically to render the
held viewmodel close-up with its own FOV/near-clip, independent of the world. `MainCamera`'s
culling mask is `767` (everything *except* layer 8) - it explicitly excludes `Weapon` so the
viewmodel doesn't render twice or get clipped by the main camera's far-away-tuned settings.
**Anything that needs to travel through the world and be seen at normal world scale/FOV -
tracers included - belongs on `Default` (or another non-`Weapon` layer), not `Weapon`.**
Putting a tracer on `Weapon` would render it through `WeaponCamera` instead, which is tuned
for something sitting right in front of the lens - a tracer flying across the room would
inherit that camera's perspective and visually swim/misalign as it travels away from the
player. Also worth checking: if a tracer prefab has a `Collider` (not required by
`Projectile.cs` itself, which just Lerps a `Transform`), make sure its layer isn't included
in `_hittableMask` or any line-of-sight checks, so a flying tracer can't get raycast-hit as
if it were a wall.

## Camera & rendering

Several distinct, unrelated bugs all happened to surface around the same time and initially
looked like they might share a cause - they didn't. Keeping them straight here since
"camera feels off" symptoms are easy to misattribute to the wrong one of these in a future
session.

**Mouse look stepping** — covered in full under Resolved issues below (`CameraRotation` in
`Update` not `FixedUpdate`, Input System Update Mode, then `SmoothDampAngle` chasing). Fully
resolved.

**Flat sprites (corpses, and floor tiles at steep viewing angles) z-fighting/flickering** —
root cause: `MainCamera`'s far clip plane (and the `CinemachineCamera` Lens driving it) was
`5000` against a near clip of `0.1`, a 50,000:1 ratio, while `m_LinearFogEnd` is `300` - so
practically all of that range was wasted depth-buffer precision beyond what's ever visible.
Since the whole level is built from separate flat sprite tiles, every tile seam is a
near-coplanar pair - exactly the setup this kind of z-fighting needs. It's worst looking
straight down specifically because that fills the whole screen with ground at a steep,
precision-sensitive angle, whereas at the horizon the same seams are compressed into a thin
sliver and easy to miss. **Important gotcha for editing this**: don't edit the Far Clip Plane
on the `MainCamera` GameObject's own `Camera` component directly - `CinemachineBrain`
continuously overwrites it (in Play Mode *and* Edit Mode, since Cinemachine live-previews
outside Play) from the `CinemachineCamera`'s own **Lens** settings, which is the actual
source of truth. Edit it on the `CinemachineCamera` (`PlayerFollowCamera` in this scene)
instead. Brought down to `1000` - reduced corpse z-fighting but user reports it alone didn't
fully explain the ground jitter when looking straight down (see next item), so there may
still be room to bring it down further toward the fog distance.

**Ground/world jitter, worst when looking straight down while moving** — ruled out as pure
z-fighting (persisted after lowering the far clip plane). Likely cause: the player moves via
`CharacterController.Move()` inside `FixedUpdate()` (physics tick, ~50Hz), but
`CinemachineBrain` reads the tracking target's position in `LateUpdate()` (every rendered
frame) - same category of bug as the mouse-look stepping (something `FixedUpdate`-driven read
by something on the render loop), just position instead of rotation, and on a different
object (the player body, not camera rotation) so the earlier `Update()` fix didn't touch it.
Tested two fixes on `CinemachineBrain`'s Update Method / `CinemachineThirdPersonFollow`'s
Damping: **Smart Update + zero damping** → jitter gone, but the transition out of a dash
feels slightly less smooth. **Fixed Update + nonzero damping** → dash-exit stays smooth, but
overall render feels notably less smooth (camera position capped near the physics tick rate
instead of render rate). **User's decision: Smart Update, damping zero** - jitter was the
more distracting artifact of the two, dash-exit softness is minor and accepted as a
tradeoff. If this ever needs revisiting, that's the axis to trade along.

**Weapon appears in a different spot in the Game view (not playing) vs. in Play mode, and
FOV visibly changes too** — a multi-step investigation, kept here in full since the first
theory was wrong and got corrected mid-investigation:
- The weapon holder is parented under `MainCamera`. First theory: `MainCamera`'s static,
  edit-time Transform is stale/meaningless since `CinemachineBrain` only really drives it in
  Play mode - so the fix would be to enable **Solo** on `PlayerFollowCamera` to force a live
  edit-mode preview. **This theory was wrong** - the user reported Solo didn't help, and
  manually dragging `MainCamera` in the Editor got overridden instantly, which is actually
  evidence `CinemachineBrain` *was* already live-driving it correctly in Edit mode.
- Traced the actual hierarchy instead of continuing to guess: `PlayerFollowCamera` and its
  `TrackingTarget` are both children of the Player, at local offset `(0, 1.375, 0)`, and
  `CinemachineThirdPersonFollow`'s `Damping`/`VerticalArmLength`/`CameraDistance` are all
  `0` - so the computed camera pose is just the target's world position, no arm. Confirmed
  the math actually lines up: Player edit-time Y (`0.6`) + `1.375` = `1.975`, which matched
  `MainCamera`'s then-current Y exactly. **Cinemachine was correctly tracking the Player the
  whole time** - the real question was why the Player's own position differs once Play
  starts, not why Cinemachine was "wrong."
- User confirmed: `MainCamera` Y drops from `1.975` to `1.455` the instant Play starts (→
  Player Y `0.6` to `0.08`, a `0.52` unit drop.) Initial theory: `CharacterController` +
  gravity settling the Player onto the real floor collider from a stray edit-time gap above
  it. **User tested this by moving the Player down - the drop persisted, same amount** -
  ruling gravity-settling out as the (sole, or possibly at all) cause. This part is still
  genuinely unresolved as of this writing; worth checking `CharacterController`'s
  `Center`/`Height`/`Skin Width` against the Player's actual authored position if it comes up
  again, since "moving the player didn't change a fixed-amount drop" wasn't fully explained.
- The FOV-changing part turned out to be **two unrelated causes layered together**, same
  "looked like one bug, was actually two" pattern as the earlier corpse-floating issue:
  (1) `CinemachineBrain`'s `Default Blend` was `Style: EaseInOut, Time: 2` (a 2-second smooth
  transition applied whenever the Brain treats a camera as newly "becoming live," which
  Play mode start apparently triggers even though edit-mode preview was already correct) -
  animating both position and lens smoothly instead of cutting instantly. **Fixed** by
  setting Default Blend to `Cut`. (2) Separately, and *not* fixed by the above:
  `FirstPersonController.HandleFOV()` unconditionally overwrites
  `cinemachineCamera.Lens.FieldOfView` every frame with `baseFOV + (sprint/dash/zoom
  additives)`. The Player's serialized `baseFOV` is `75`, but `PlayerFollowCamera`'s own
  authored Lens FOV is `40` - so the instant gameplay `Update()` starts running, the FOV gets
  force-set to `75`, a hard value overwrite with no blend involved at all (which is exactly
  why the Cut fix above didn't touch it - Cinemachine's blend was never the mechanism for
  this part). **Diagnosed, fix recommended (set `baseFOV` to `40` to match, or change the
  Lens FOV to `75` to match `baseFOV` instead - whichever is the actually-intended resting
  FOV) but not yet confirmed applied by the user** - check `baseFOV` vs. the Lens FOV again
  if this resurfaces.

**Jump tuning** — "floaty" jump, and separately "the upward launch specifically feels
floaty," were addressed as two different levers. General floatiness: raise `Gravity`
magnitude (biggest lever, shortens the whole arc for the same `JumpHeight` since launch
velocity is `sqrt(2·Gravity·JumpHeight)`), lower `JumpHeight` itself (also serves "encourage
less jumping" as a design goal), raise `fallGravityMultiplier` (asymmetric "light up, heavy
down" - the classic non-floaty-jump trick). These were Inspector-only suggestions, not code
changes - editing the C# defaults wouldn't touch already-serialized Inspector values anyway.
The explosive-launch-specifically request *did* need a code change: added
`riseGravityMultiplier` (see `FirstPersonController.cs` above), since previously nothing
multiplied gravity at all while actively rising with jump held - only the fall side had an
asymmetric multiplier.

## Resolved issues (for history — all confirmed fixed by the user)

- **Ground layer bug** (found during a "why can't I jump" debugging session): the `Ground`
  plane itself was correctly configured (`MeshCollider`, non-trigger, layer 3/"Environment"),
  but the newer sprite-based level-building prefabs — `SpriteCube.prefab` and `Square.prefab`
  (used for the 16x16-sprite level geometry, walls in particular) — were on layer 0 (Default)
  at the prefab-asset level, not Environment. Since the floor the player stood on was built
  from these, `GroundedCheck()`'s layer mask never matched and `Grounded` stayed false
  forever — no jumping. Fixed by setting both prefabs' layer to Environment.
- **`weaponHolder` mis-wire**: `FirstPersonController.weaponHolder` was pointing at
  `PlayerCameraRoot` — the same object as `CinemachineCameraTarget` — a leftover mis-wire
  from the port (the weapon-switch slide animation was moving the camera target instead of
  the actual weapon holder). Fixed.
- **Weapon camera stack** — see the world-space migration section above.
- **Enemy corpse sinking through the floor** — three compounding causes, fixed in sequence:
  (1) `deathForceMultiplier` applied as `ForceMode.Impulse` with a raw weapon `impactForce`
  of 500 tunneled straight through the floor in one physics step; fixed by defaulting the
  multiplier much lower and setting `CollisionDetectionMode.Continuous` on the Rigidbody.
  (2) The corpse's collider was being disabled outright after the delay instead of
  layer-switched, so it lost collision with the ground too, not just the player; fixed by
  the `Corpse` layer approach described in "Enemy system" above. (3) `Billboard` was still
  fighting the ragdoll's rotation every frame (the `autoSyncTransforms` gotcha, see above).
  (Later superseded, not contradicted: once stage 2 became an explicitly-posed kinematic
  flatten instead of a still-physically-resting corpse, disabling the collider became safe
  again and the layer-switch machinery was removed - see "Enemy system" above. The lesson
  from *this* bug still holds, it just no longer applies to a corpse that isn't relying on
  collision to stay up in the first place.)
- **`EnemyPatrol` "not moving"** — turned out to be two separate things: first, the
  component genuinely wasn't attached yet (a scene read that looked authoritative was
  actually just stale — see the note below about unsaved changes). Once attached, it was
  moving but being invisibly undone every frame by `EnemySquashHop` (the same
  `autoSyncTransforms` conflict, on the position axis this time).
- **Enemy reacting to being shot before the tracer visually arrived** — the weapon's
  raycast hit-detection and its damage/knockback *application* were the same instant
  operation in `Weapon.Fire()`, while the tracer was purely cosmetic and took real time to
  fly to the target. Fixed by deferring the damage/force application into a callback the
  `Projectile` invokes on arrival instead of applying it at fire time (see `Weapon.cs`/
  `Projectile.cs` above). The raycast itself stays instant on purpose (fair, responsive aim).
- **Corpse rocking/tumbling forever instead of settling** — `EnemySquashHop` being disabled
  on death was working correctly; the actual motion was the ragdoll `Rigidbody` itself,
  which never stopped being fully dynamic. With `m_AngularDamping: 0.05` and a box collider
  that can rest unstably on an edge/corner, it could rock in place indefinitely. Fixed by
  explicitly zeroing velocity and setting `isKinematic = true` at the end of the tumble
  window, freezing the corpse in whatever pose it landed in.
- **Corpse layer switch not actually stopping player collision** — `DeathSequence()` set
  `gameObject.layer` on the root (where `Enemy.cs` lives), but the actual `BoxCollider` is
  on the visual child, and Unity resolves a collider's layer from its own GameObject, not
  its parent's — so the switch was a silent no-op for collision purposes the whole time
  since the parent/child split. Fixed with a small recursive `SetLayerRecursively` helper
  that sets the layer on the root and every child.
- **Billboard waddle continuing (frozen) after death** — `Enemy.Die()` disables
  `EnemyPatrol`, but `Billboard`'s waddle only checked `_patrol.IsMoving`, which simply
  freezes at its last value (often `true`, mid-stride) once `EnemyPatrol` stops updating,
  instead of going to zero. Fixed by also checking `_patrol.enabled`. Camera-facing itself
  is intentionally left running on corpses — only the waddle needed to stop.
- **Mouse look felt stepwise/"grid-like" at slow speeds, gamepad felt fine** — three-part
  investigation, in order: (1) `CameraRotation()` ran in `FixedUpdate`, so the camera's
  orientation only changed at the physics tick rate (~50Hz) no matter the render framerate —
  moved it to `Update()`. Confirmed real but didn't fully fix it. (2) The Input System's
  Update Mode defaulted to processing events off the render loop — user created an
  `InputSettings` asset and switched it to "Process Events in Dynamic Update." Also didn't
  fully fix it, tested via an actual dev build (not just the Editor) to rule out
  Editor-Play-Mode-only frame hitches as the cause. (3) Root cause: a mouse only reports a
  new *delta* whenever its hardware polls (often 125–1000Hz), which can be well below render
  framerate — snapping straight to the raw delta only on the frames a sample happens to
  arrive reads as a visible step. A held gamepad stick doesn't show this because it's a
  continuous value, already smoothed by per-frame `Time.deltaTime` integration, not a
  one-shot delta. Fixed by accumulating raw input into target yaw/pitch angles immediately
  (no added input latency) and chasing those targets with a short `Mathf.SmoothDampAngle`
  (`lookSmoothTime`, default 0.03s) instead of snapping straight to them each frame.
- **Flattened corpse's fall direction looked random/strange** — the flatten yaw was
  `Random.Range(0, 360)`, disconnected from which way the enemy was actually facing. Fixed by
  capturing `Billboard`'s facing yaw right before disabling it and using that instead - worked
  out that combining it with the flatten's fixed 90° tilt lands the head opposite of the
  direction the sprite's face was pointing, i.e. it topples straight backward from wherever
  it was looking, not a random spin. See "Enemy system" above for the full pose derivation.
- **Corpse floating slightly above the ground, jittery-looking** — turned out to be two
  separate things once investigated: the visible float was the old (pre-flatten) collider's
  rest height not corresponding to the new flat pose's needed height (fixed by the
  raycast-based ground-snap, see "Enemy system" above); the "jittery" part was a *different*
  bug entirely (z-fighting from an oversized far clip plane, see "Camera & rendering" above) -
  worth remembering these looked like one symptom but had two unrelated causes.
- **Weapon switch read as an instant "old weapon disappears, new one appears"** rather than a
  slide — the old design dipped one shared `weaponHolder` transform down/up and swapped the
  active `GameObject` at the bottom of the dip, all while (unrelated, but compounding) a
  `UIWeaponBob` still living on that same `weaponHolder` fought the dip for control of its
  position every frame. Redesigned so each weapon slides its own transform, independently -
  see "Weapon switching & per-weapon effects" above for the full redesign and the recurring
  bug shape it fixed.
- **A weapon could still fire mid-switch-slide** — `HandleShooting()` called `Weapon.Tick()`
  unconditionally every frame; nothing checked `_isSwitchingWeapon`. Fixed by skipping the
  `Tick()` call (but still updating `_lastAttackInput`) while a switch is in progress.
- **`PickupBob` reused on a weapon got stuck at the offscreen slide position after rapid
  switching** — see "Weapon switching & per-weapon effects" above (bug #3 in that list) for
  the full root cause and the `IWeaponBob` fix.

## Working style notes

- (The project has been in git since; this caution still holds.) Avoid hand-editing scene/prefab YAML directly when it's
  something the Editor can do safely (camera stacks, layer assignment, renaming scripts) —
  recommend Inspector steps instead and let the user perform them, rather than risking an
  unrecoverable scene corruption.
- When scope is ambiguous (e.g. "should this whole system go, or be simplified?"), ask
  before cutting — this has come up multiple times during dead-code removal passes
  (recoil system, ammo types) and the user has appreciated being asked rather than
  guessed for.
- **Unity doesn't write scene/prefab changes to disk until the user saves.** A component
  added or a field changed in the Editor is completely invisible to a file read until then
  — reading the `.unity`/`.prefab` file and finding something "isn't there" is not proof it
  isn't there in the live Editor session. Got this wrong once (told the user `EnemyPatrol`
  wasn't attached when it was, just unsaved) — ask the user to save before trusting a scene
  read that contradicts what they're telling you, rather than asserting the file is ground
  truth.
- This project has `Physics.autoSyncTransforms` disabled — see "Enemy system" above. Worth
  checking `ProjectSettings/DynamicsManager.asset` early when debugging *any* future
  "script A's changes seem to get undone" symptom involving a Rigidbody, not just enemies.
- For hard-to-pin-down input/timing feel bugs (e.g. the mouse-look stepping issue), the user
  is willing to test multiple candidate fixes in sequence and report back precisely which
  ones did and didn't help — trust that report over assuming the first plausible-sounding
  cause was *the* cause. It took three real, independent bugs (FixedUpdate placement, Input
  System Update Mode, then raw per-hardware-poll mouse deltas) before the symptom was fully
  gone; the first two were genuine improvements but not the whole story. Also worth
  remembering: the user tests in actual dev builds, not just the Editor, which ruled out an
  Editor-Play-Mode-only explanation quickly instead of chasing it further.
- When two fix options each solve one symptom but trade off against another (Smart Update vs
  Fixed Update for the camera jitter/dash-smoothness tradeoff), present both clearly and let
  the user pick rather than picking one "objectively correct" answer - they made a deliberate,
  informed tradeoff (jitter over dash-exit smoothness) and stated it explicitly. Respect that
  choice rather than re-litigating it if the traded-off symptom comes up again later; treat it
  as a known, accepted cost unless the user reopens it themselves.
- Before assuming a C# default (e.g. `maxHealth = 100f`) actually governs runtime behavior,
  check the *scene's serialized value* for that field too - the two can silently disagree
  (see the earlier `deathForceMultiplier` incident). Confirmed this session by grepping the
  scene for `PlayerStats`'s serialized `maxHealth`/`maxMana` before telling the user the cap
  was already in place, rather than trusting the code default alone.
- Before redesigning a script's public shape (enum removed from `Pickup.cs`, its fields
  changed), grep the scene for that script's `.meta` GUID first to check whether any
  instances/prefabs actually reference it - if none do (as with `Pickup.cs`, confirmed via
  GUID search), the redesign is risk-free and there's no need to preserve
  backward-compatibility with a field shape nothing uses yet.
- When a diagnosis turns out wrong mid-investigation (the "Solo should fix the edit/play
  camera mismatch" theory - see "Camera & rendering" above), say so plainly and re-derive
  from evidence (the user reporting Solo *didn't* help, and manual drags getting overridden)
  rather than trying to patch the original theory to fit. The correction led straight to the
  real, unrelated cause (`CinemachineBrain`'s Default Blend) instead of more guessing.
- For "why does X look different at runtime" architecture questions, grep the actual scene
  file for the relevant GameObjects' Transforms/`m_Father`/component fields and trace the
  real hierarchy/values (parenting, culling masks, layer indices) rather than reasoning from
  memory of how the system is "supposed to" be wired - this is what turned up the
  `MainCamera`/`WeaponCamera` layer-8 split and confirmed the Player/Cinemachine math lined
  up exactly, both load-bearing facts that would've been easy to get wrong by assumption.

## Goblin and orc sprites (2026-12-16)

`Sprites/enemies/goblins/`: seven PNGs, each three 48x48 frames in a row (Standing, Windup, Hit, the order `EnemyLook` expects), feet on the bottom row, Read/Write on. `EnemyLook` crops the standing frame to `size` squares, so use `size` 48, or teach it about frames with their own size, when building the prefabs. **Alex edits these PNGs directly in Aseprite: never regenerate or overwrite them.** No `.aseprite` project files: Alex doesn't want them for three-frame sprites.

### Knife goblin (2026-12-16)

`Prefabs/GoblinKnife.prefab`: a copy of `Zombie` with the `Lunge` attack. New, all off by default so other enemies are unchanged:
- `EnemyBrain.zigzag`: changes side every x to y bounces, exactly as it lands (counted from `WalkPhase`). `leapHeight`, `hopBackSpeed`, `hopBackTime`. `Air` is the height of the leap; only the sprite (with its collider) goes up, through `EnemySquashHop`. `lungeReach` must stay above `Closest` (1.2) or a leap can't hurt.
- `EnemySquashHop.keepFeetDown`: squashes towards the feet.
- `EnemyLook.pixelsPerUnit`: 32 for 48-pixel frames, so pixels match every other enemy. The pivot is then 16 pixels above the feet, the same as for a 32-pixel sprite.
- `BodyParts` finds the middle from what's drawn instead of the sprite's bounds, which include the empty room around a 48-pixel frame.
- Telegraph: `EnemyBrain.duck` is the share of the windup spent skidding and ducking (standing drawing, `EnemySquashHop.duckSquash`); `RearProgress` covers the rest. `SinceAimLocked` drives the flash on the knife (`EnemyLook.glint`, `glintAt`, `Sprites/enemies/glint.png`).
- `EnemyBrain.mostAtOnce`: how many can wind up or lunge at once. The rest `Circle` the player, staying within about 35 degrees of where the player is facing, so windups aren't wasted behind their back.
- `ArenaWaves.justThis`: put one prefab there and every wave is a growing pack of it (1, 3, 5, 7...).

**Club goblin** (2026-12-16): `Prefabs/GoblinClub.prefab`, a copy of the knife goblin. Also a `Lunge` (12.3 m/s for 0.3 s; much shorter and walking backwards always dodges it), with the "Heavy Swing" fields on `EnemyBrain`, all off by default:
- `shove` throws the player back this many meters through `FirstPersonController.Shove`, which adds a fading speed on top of walking. `Move` works out its walking speed from `_controller.velocity`, so the shove's share is taken out again there, or it would count as walking and carry on. A dash cancels it.
- `windupWalk` keeps it coming until its aim locks. `raisedUntil` is the part of the lunge spent in the air with the club still up; it can only hurt after that.
- `slamRing` is `Prefabs/SlamDust.prefab` (`SlamDust`), a white ring of dust from where the club lands; every puff gets the same speed and lifetime so that it stays a circle. `slamDust` is optional chips thrown up with it, not used now. `slamShake` fades out 9 m away.
- `unstoppable`: while it winds up or jumps, `Enemy` skips the knockback and only calls `EnemySquashHop.Jolt`, a quick shudder.
- `missTime` is a longer rest after a miss, all of it in the hitting pose. `slumpTime` holds that pose after a hit. `tip` tips the sprite over. (A dizzy stumble after a miss was tried and dropped.)
- **Feet:** set `feetAt` on `EnemyLook` for any drawing whose feet aren't in the middle (the club orc and others will need it). Each pose's pivot then goes over its feet, so it mirrors and squashes around them. `EnemyLook` also measures the bottom edge of each pose: `LimitLean` stops a lean before anything goes more than about a pixel into the floor, and `Dip` says how far to lift it for the rest. `Billboard.Lean` is the angle, and `EnemySquashHop.LateUpdate` moves the sprite so that it turns around its feet. The knife goblin doesn't use any of this yet.
- `maxKnockback` on `Enemy` limits being knocked back. Without it, shotgun pellets landing together add up and throw it across the room.
- `GoblinClub_parts.png` has the same seven parts in the same order as the knife goblin's. Cut it again if the standing frame is redrawn.
- `ArenaWaves.mixedWith`: with `justThis`, every fourth enemy, starting with the first, is this one instead.

**Goblin mage** (2026-12-16): `Prefabs/GoblinMage.prefab`, the `Shoot` attack plus, all off by default:
- `burst` and `burstGap`: after the windup, the `Volley` state stands still and fires the rest, each aimed afresh. Being hit ends it.
- `fleeWithin` and `fleeFor`: `Flee` runs from the player until it's well clear, has run long enough or is cornered, then it shoots anyway, so it can't be chased forever.
- `fireAside` puts `FirePoint` at the hand it throws from. `mostAtOnce` now counts shooters and melee enemies separately.
- `Hand Fire` is an `EnemyCharge` without an orb: only the glow and sparks, since the flame is in the drawing. `goesOut` leaves a puff there when it dies.
- `EnemyLook.dead` is the drawing used for its thrown body, without the flame.
- `Fireball.prefab` is a copy of `PhantomShot`; `FireballHit` is a copy of `PhantomParticles`. `fireball.png`, `GoblinMage_dead.png` and `GoblinMage_parts.png` are cut from `GoblinMage.png`; cut them again if it's redrawn.
- `ArenaWaves.andWith`: every fourth enemy, starting with the third.

**Thrown whole when killed** (2026-12-16). `Enemy` has `comesApartWithin` (0, the default: enemies with `BodyParts` always come apart). When it's set, a kill throws the whole enemy unless the hit is hard (launch over 20 m/s, so only the shotgun) and lands within that many meters of the camera. `wholeSpeed`, `bounces` and `slidesDownWalls` only matter then. It uses the older flying-body code (`DeathSequence`), with these differences:
- `EnemyLook.BecomeBody` crops the sprite to what's drawn and the root moves to its middle. The normal pivot is above a goblin's head, so it would swing around that instead of spinning.
- It flies as the same small ball as `Throw`, on the `Corpse` layer with its own box off, so it passes through other enemies and doesn't block shots.
- `comesApartAnyway` is the chance that any other shot breaks it up too. A push never does.
- Bouncing is done by hand from `_velocity`, because physics has already stopped the body by the time the contact is seen.
- `Splatter.Kill` gets 0.6 of its `mess`, or the goo hides the body.
- `floorMarks` (1 by default, 0.45 for goblins) thins out and shrinks marks on floors, not walls, for enemies that come in crowds. `WallSplat.Spawn` applies it, so it covers every source.

`GoblinKnife_parts.png` is cut from the standing frame (32x32 squares: chest, waist, head, knife arm, other arm, legs). Cut it again if the standing frame is redrawn. The goblin PNGs are sliced into Standing, Windup and Hit so prefabs show one frame; `EnemyLook` makes its own sprites from the texture.
