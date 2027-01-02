using System.Collections;
using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(Rigidbody))]
public class Enemy : MonoBehaviour, IDamageable
{
    [Header("Health")]
    [SerializeField] private float maxHealth = 30f;

    [Header("Hit Reaction (non-lethal)")]
    [Tooltip("Scales incoming hit force for knockback on hits that don't kill. Same units caveat as Death Force Multiplier - keep small.")]
    [SerializeField] private float hitForceMultiplier = 0.015f;
    [Tooltip("Fastest a hit that doesn't kill can knock it back, in m/s. 0 for no limit.")]
    [SerializeField] private float maxKnockback = 0f;
    [Tooltip("How long the enemy stays a physics ragdoll after a non-lethal hit before snapping back to kinematic (AI-controlled) state.")]
    [SerializeField] private float knockbackRecoveryTime = 0.25f;
    [Tooltip("How long it needs to recover after being thrown by the push spell and landing.")]
    [SerializeField] private float landedTime = 0.45f;
    [Tooltip("Half its width while thrown, for hitting walls.")]
    [SerializeField] private float flyingRadius = 0.6f;

    [Header("Death - Knockback")]
    [Tooltip("Scales the incoming hit force (from TakeDamage) for the death launch, applied as an instant impulse. Weapon impact force defaults to 500, which was tuned for continuous ForceMode.Force elsewhere, not a one-shot impulse - keep this small.")]
    [SerializeField] private float deathForceMultiplier = 0.03f;
    [Tooltip("Random tumble applied on death, so the corpse doesn't fly back in a perfectly straight line.")]
    [SerializeField] private float deathTorque = 5f;

    [Header("Death - Flying and Landing")]
    [Tooltip("Fastest a hit can throw a body (m/s). Much faster than this is too quick to see.")]
    [SerializeField] private float maxLaunch = 45f;
    [Tooltip("Upward kick, as a share of the launch speed, so a body leaves the floor instead of scraping along it.")]
    [SerializeField] private float launchLift = 0.25f;
    [SerializeField] private float maxLift = 5f;
    [Tooltip("Gravity on a body, as a multiple of normal.")]
    [SerializeField] private float bodyGravity = 2.5f;
    [Tooltip("How far a hit turns the body, in degrees. Usually near the low end. Near the high end is an occasional cartwheel.")]
    [SerializeField] private Vector2 tumble = new Vector2(95f, 480f);
    [Tooltip("How suddenly it turns. Higher is a sharper jolt that stops sooner.")]
    [SerializeField] private float tumbleSnap = 18f;
    [Tooltip("How far it rocks back when hit head-on, in degrees.")]
    [SerializeField] private float rockBack = 45f;
    [Tooltip("On: a body that hits a wall splats there, if it fits. Off: it drops to the floor.")]
    [SerializeField] private bool splatOnWalls = true;
    [Tooltip("How fast it must be flying into a wall to splat on it (m/s).")]
    [SerializeField] private float splatSpeed = 3f;
    [Tooltip("Width of the body's collider while it flies, in meters.")]
    [SerializeField] private float bodySize = 0.9f;
    [Tooltip("How far it slides after landing, in seconds of its speed.")]
    [SerializeField] private float landingSlide = 0.12f;
    [Tooltip("How long it takes to fall flat after landing on a floor. Walls are instant.")]
    [SerializeField] private float toppleTime = 0.12f;
    [Tooltip("It falls flat after this long even if it hasn't hit anything.")]
    [SerializeField] private float longestFlight = 1.5f;

    [Header("Death - Thrown Whole")]
    [Tooltip("For enemies with BodyParts. 0: it always comes apart. Otherwise a kill throws it through the air in one piece, unless a hard hit (the shotgun) does it from within this many meters.")]
    [SerializeField] private float comesApartWithin = 0f;
    [Tooltip("How often any other shot knocks it to bits too. The push spell never does.")]
    [SerializeField, Range(0f, 1f)] private float comesApartAnyway = 0f;
    [Tooltip("How fast the weakest and hardest hits throw it when it stays whole, in m/s.")]
    [SerializeField] private Vector2 wholeSpeed = new Vector2(9f, 22f);
    [Tooltip("How many times it bounces before it lies still.")]
    [SerializeField] private int bounces = 0;
    [Tooltip("After splatting on a wall it slides down it, leaving a smear, instead of staying up there.")]
    [SerializeField] private bool slidesDownWalls = false;

    // Once settled, the ragdoll is frozen back to kinematic (so it holds its landed pose
    // instead of rocking on the ground forever), flattened, and its collider is turned off
    // entirely - once it's kinematic and explicitly posed flat, physics isn't holding it up
    // any more, so there's no longer a reason to keep colliding with anything (including the
    // player, which is what used to require a layer switch instead).
    [Header("Death - Cleanup")]
    [Tooltip("How closely a resting contact's surface normal must point straight up (1 = dot product with world up) to count as \"ground\" and use the ground raycast below. Below this, the corpse flattens against whatever surface it actually settled against instead (e.g. a wall it splatted into).")]
    [SerializeField] private float groundNormalThreshold = 0.7f;
    [Tooltip("Layer(s) considered ground, used to snap the flattened corpse exactly onto the floor and orient it flush with the surface normal - disabling the collider drops the physics resting contact that used to determine its position, so this replaces it with an explicit raycast down.")]
    [SerializeField] private LayerMask groundLayerMask;
    [Tooltip("Small offset added above the surface the corpse is flattening against (ground or wall), along its normal, so the flattened sprite doesn't z-fight with the geometry it's lying on.")]
    [SerializeField] private float groundClearance = 0.02f;
    [Tooltip("How long the body, or its pieces, stay before crumbling. Its splats follow 2 to 3 seconds later.")]
    [SerializeField] private float corpseLifetime = 3f;

    [Header("Stuffing")]
    [Tooltip("What comes out of it.")]
    [SerializeField] private Color stuffing = new Color32(132, 112, 204, 255);
    [SerializeField] private Color darkStuffing = new Color32(69, 63, 148, 255);
    [Tooltip("Thrown out when it dies and when it hits a wall. StuffingBurst is heavy specks, WispBurst is light mist.")]
    [SerializeField] private GameObject stuffingBurst;
    [Tooltip("How many pieces, as a multiple of the usual number of specks. Big pieces need fewer.")]
    [SerializeField] private float stuffingAmount = 1f;
    [Tooltip("An animated splash, drawn in three grays that become its stuffing's colors. Needs Read/Write on. Set it on enemies that make a real mess when killed; leave it empty for mist.")]
    [SerializeField] private Texture2D gouts;
    [Tooltip("How much flies out and splatters when it's killed, for enemies with gouts. 0.45 is an ordinary enemy; 1 is for ones that should really pop.")]
    [SerializeField, Range(0f, 1.5f)] private float mess = 0.45f;
    [Tooltip("How many of its marks on the floor are really left, and how big they are. 1 is all of them; use less for enemies that come in crowds, or they cover the whole floor. Walls aren't affected.")]
    [SerializeField, Range(0f, 1f)] private float floorMarks = 1f;
    [Tooltip("For ghosts: if set, it bursts into mist when killed instead of becoming a body, and these scraps of its cloak flutter down. One square per scrap in a row, each the size of the whole sprite with only that scrap drawn. Needs Read/Write on.")]
    [SerializeField] private Texture2D scraps;
    [Tooltip("Its face screaming wider and wider, then breaking up. See MistBurst for how the sheet is laid out.")]
    [SerializeField] private Texture2D scream;
    [Tooltip("Plain material for the pixels it comes apart into. Only for ghosts.")]
    [SerializeField] private Material pixels;
    [Tooltip("Radius of the mark it leaves on a wall, in meters. The second is for the hardest hits.")]
    [SerializeField] private Vector2 wallSplatSize = new Vector2(0.55f, 1.1f);

    [Header("Variety")]
    [Tooltip("Each one is made this many times bigger or smaller, so that a group doesn't look like copies.")]
    [SerializeField] private Vector2 sizes = new Vector2(0.9f, 1.1f);
    [Tooltip("Half of them face the other way.")]
    [SerializeField] private bool mirrorSome = true;

    [Header("Being Hit")]
    [Tooltip("Seconds before another hit can stop it in its tracks. 0 lets every hit do it, so fast weapons hold it in place.")]
    [SerializeField] private float staggerGap = 0f;
    [Tooltip("Stuffing knocked out by each hit that doesn't kill it. 0 for most enemies; meant for wet ones like slimes.")]
    [SerializeField] private int hitStuffing = 0;

    private float _health;
    private float _staggeredAt = float.NegativeInfinity;
    private BodyParts _parts;
    private Remains _remains;
    private bool _isDead;
    private ParticleSystem _trail;
    private const float HardHit = 20f; // m/s; only the shotgun throws this hard
    public bool IsDead => _isDead;
    public float Health => _health;
    public float MaxHealth => maxHealth;
    /// <summary>How big it looks, 1 for a small knife goblin (its sprite, padding and all, is 3.8 m tall).</summary>
    public float Size => _sprite != null ? Mathf.Clamp(_sprite.bounds.size.y / 3.8f, 0.5f, 3f) : 1f;
    /// <summary>Frozen solid (Frozen): it doesn't move, act or stagger until it thaws.</summary>
    public bool IsFrozen { get; private set; }

    /// <summary>Freezes it where it stands. Not mid-throw or knockback (Frozen tries again next frame). True if it froze.</summary>
    public bool Freeze()
    {
        if (_isDead || _thrown || _knockbackCoroutine != null) return false;
        IsFrozen = true;
        if (_squashHop != null) _squashHop.enabled = false;
        if (_brain != null) _brain.enabled = false;
        return true;
    }

    /// <summary>A little flinch that doesn't stop it, to show something hurt it.</summary>
    public void Wince(float size = 1f)
    {
        if (!_isDead && _squashHop != null && _squashHop.enabled) _squashHop.Jolt(size);
    }

    /// <summary>Pops its sprite up and tips it sideways, in real seconds: a hit you can see even in slow motion (CrimsonBloom).</summary>
    public void HitPop(float height, float roll, float time)
    {
        if (_isDead) return;
        if (_squashHop != null && _squashHop.enabled) _squashHop.Pop(height, time);
        if (_billboard != null) _billboard.Tip(roll, time);
    }

    /// <summary>Slows it to this share of its speed for a while (EnemyBrain.Slow).</summary>
    public void Slow(float factor, float duration)
    {
        if (_brain != null && !_isDead) _brain.Slow(factor, duration);
    }

    public void Thaw()
    {
        if (!IsFrozen) return;
        IsFrozen = false;
        if (_isDead) return;
        if (_squashHop != null) _squashHop.enabled = true;
        if (_brain != null) _brain.enabled = true;
    }

    /// <summary>Panicking on fire: it burns up when the panic ends, and any hit finishes it.</summary>
    public bool Doomed { get; private set; }

    /// <summary>
    /// Runs about in a panic for a while, then burns up (Burning). Only kinds that panic (EnemyBrain's Panics On
    /// Fire: goblins, not zombies), and only if it's free to run: not mid-throw or knocked back. True if it panicked.
    /// </summary>
    public bool Panic(float time, Vector3 from)
    {
        if (_isDead || Doomed || _thrown || _brain == null || !_brain.enabled || !_brain.PanicsOnFire) return false;
        Doomed = true;
        _health = Mathf.Min(_health, 0.01f);
        _brain.Wake();
        _brain.Panic(time, Size);
        return true;
    }

    /// <summary>
    /// Damage over time, from burning or poison: no stagger or knockback, so it keeps coming. Drops where it
    /// stands if it dies.
    /// </summary>
    public void TakeDamageOverTime(float damage)
    {
        if (_isDead) return;
        if (_brain != null) _brain.Wake();
        _health -= damage;
        if (_health > 0f) return;
        // Dying of poison it melts instead (Die), without the usual burst.
        if (!(TryGetComponent(out Poisoned poisoned) && poisoned.Poisoning)) Burst(transform.position, Vector3.up, 14);
        Die(transform.position + Vector3.up * 0.2f, Vector3.down, 1f);
    }

    /// <summary>The end of a panic: drops where it stands.</summary>
    public void BurnUp()
    {
        if (_isDead) return;
        _health = 0f;
        Burst(transform.position, Vector3.up, 14);
        Die(transform.position + Vector3.up * 0.2f, Vector3.down, 1f);
    }
    private Rigidbody _rigidbody;
    private EnemySquashHop _squashHop;
    private EnemyBrain _brain;
    private Billboard _billboard;
    private Collider _corpseCollider;
    private SpriteRenderer _sprite;
    private Coroutine _knockbackCoroutine;
    private bool _thrown; // in the air, or sliding after it
    private SphereCollider _flyingBody;

    // Tracks whatever surface the ragdoll is actually resting against (floor, wall, whatever),
    // so DeathSequence can flatten it against that surface instead of always assuming the
    // floor. Only recorded once dead - see RecordContact.
    private Vector3 _restContactNormal = Vector3.up;
    private Vector3 _restContactPoint;
    private bool _hasRestContact;
    private float _contactTime;
    private bool _hitWall;
    private Vector3 _velocity; // just before the latest physics step, so not yet changed by an impact
    private float _roll; // how far it had turned when it hit
    private Lava _lava; // what it fell into

    private const float PileGap = 0.012f; // between bodies lying over each other, so they don't flicker
    private static readonly List<Enemy> Lying = new List<Enemy>();
    private Vector3 _lyingOn, _lyingNormal;
    private int _pile; // how many bodies are under this one

    private void Awake()
    {
        if (TryGetComponent(out EnemyLook look) && look.TryGetKind(out EnemyLook.Kind kind))
        {
            maxHealth = kind.health;
            stuffing = kind.stuffing;
            darkStuffing = kind.darkStuffing;
            if (TryGetComponent(out EnemyBrain brain)) brain.ScaleChase(kind.speed);
        }
        _health = maxHealth;
        _rigidbody = GetComponent<Rigidbody>();
        _squashHop = GetComponentInChildren<EnemySquashHop>();
        _brain = GetComponent<EnemyBrain>();
        _parts = GetComponent<BodyParts>();
        _billboard = GetComponentInChildren<Billboard>();
        _corpseCollider = GetComponentInChildren<Collider>();
        _sprite = GetComponentInChildren<SpriteRenderer>();

        // Grows from its feet, which are half its height below the pivot.
        float size = Random.Range(sizes.x, sizes.y);
        transform.position += Vector3.up * (transform.localScale.y * 0.5f * (size - 1f));
        transform.localScale *= size;
        _rigidbody.position = transform.position;
        if (_sprite != null && mirrorSome && Random.value < 0.5f) _sprite.flipX = !_sprite.flipX;

        // Kinematic while alive: a future AI/movement script gets full, uncontested control.
        // Only the death impulse below makes this a dynamic ragdoll.
        _rigidbody.isKinematic = true;

        // The death impulse can be fast enough to tunnel through thin floor/wall colliders
        // between physics steps under the default Discrete detection mode.
        _rigidbody.collisionDetectionMode = CollisionDetectionMode.Continuous;
    }

    public void TakeDamage(float damageAmount, Vector3 hitPoint, Vector3 hitDirection, float force)
    {
        if (_isDead) return;

        if (_brain != null) _brain.Wake();
        if (Doomed) damageAmount = Mathf.Max(damageAmount, _health);   // panicking on fire: any hit finishes it
        _health -= damageAmount;
        if (_health <= 0f)
        {
            Burst(hitPoint, hitDirection, 14);
            Die(hitPoint, hitDirection, force);
        }
        else if (hitStuffing > 0) Burst(hitPoint, -hitDirection, hitStuffing);
        if (_isDead) return;

        if (IsFrozen)
        {
            // Frozen solid: it takes the hit where it stands.
        }
        else if (_thrown)
        {
            // Knocked on through the air, rather than stopped in it.
            _rigidbody.AddForce(hitDirection.normalized * force * hitForceMultiplier, ForceMode.Impulse);
        }
        else if (_brain != null && _brain.IsCommitted)
        {
            if (_squashHop != null) _squashHop.Jolt(); // so that it's clear the shot landed
        }
        else if (Time.time - _staggeredAt >= staggerGap)
        {
            _staggeredAt = Time.time;
            ApplyKnockback(hitDirection, force);
        }
    }

    /// <summary>Throws it through the air. It picks itself up where it lands.</summary>
    public void Throw(Vector3 velocity, float damage)
    {
        if (_isDead) return;
        if (_brain != null) _brain.Wake();
        if (Doomed) damage = Mathf.Max(damage, _health);
        IsFrozen = false;   // knocked out of the ice
        _health -= damage;
        if (_health <= 0f)
        {
            Burst(transform.position, velocity, 14);
            Die(transform.position, velocity, velocity.magnitude * _rigidbody.mass / deathForceMultiplier, true);
            return;
        }
        if (_knockbackCoroutine != null) StopCoroutine(_knockbackCoroutine);
        _knockbackCoroutine = StartCoroutine(ThrownRoutine(IntoLava(velocity)));
    }

    // A throw that would carry it over some lava, or nearly reach it, comes down in the lava instead.
    private Vector3 IntoLava(Vector3 velocity)
    {
        LevelNav nav = LevelNav.Current;
        var flat = new Vector3(velocity.x, 0f, velocity.z);
        float speed = flat.magnitude;
        if (nav == null || speed < 1f) return velocity;

        const float step = 0.25f, longest = 1.3f; // how much farther than normal it can go
        Vector3 from = transform.position, way = flat / speed;
        float gravity = -Physics.gravity.y * bodyGravity, start = nav.GroundHeight(from), reach = speed * AirTime(0f) * longest;
        if (Physics.Raycast(from, way, out RaycastHit wall, reach, groundLayerMask, QueryTriggerInteraction.Ignore)) reach = wall.distance;

        float near = -1f, far = 0f;
        for (float d = step; d < reach + 3f; d += step)
        {
            bool lava = nav.IsOverLava(from + way * d);
            if (lava && near < 0f)
            {
                if (d > reach) break;
                near = d;
            }
            if (lava) far = d;
            else if (near >= 0f) break;
        }
        if (near < 0f) return velocity;

        float time = AirTime(start - nav.GroundHeight(from + way * near)), normal = speed * time;
        if (normal > near + 0.75f && normal < far - 0.75f) return velocity; // lands in it anyway
        flat = way * ((near + far) * 0.5f / time);
        return new Vector3(flat.x, velocity.y, flat.z);

        float AirTime(float drop) => (velocity.y + Mathf.Sqrt(Mathf.Max(0f, velocity.y * velocity.y + 2f * gravity * drop))) / gravity;
    }

    private IEnumerator ThrownRoutine(Vector3 velocity)
    {
        BeginThrow();
        if (_squashHop != null) _squashHop.enabled = false;
        if (_brain != null) _brain.enabled = false;
        if (_billboard != null) _billboard.Knock((Random.value < 0.5f ? -1f : 1f) * Random.Range(20f, 45f) - _billboard.Roll, 0f, 14f);

        _rigidbody.isKinematic = false;
        _rigidbody.interpolation = RigidbodyInterpolation.Interpolate;
        _rigidbody.linearVelocity = velocity;

        // How high it stands. The body it flies with is smaller than it looks, so the floor has to be found like this.
        float height = Physics.Raycast(transform.position, Vector3.down, out RaycastHit floor, 3f, groundLayerMask, QueryTriggerInteraction.Ignore)
            ? Mathf.Min(floor.distance, 1.5f) : 1.25f;
        var physicsStep = new WaitForFixedUpdate();
        bool upright = false;
        for (float flight = 0f, slide = 0f; flight < 3f && slide < landedTime; flight += Time.fixedDeltaTime)
        {
            _rigidbody.AddForce(Physics.gravity * (bodyGravity - 1f), ForceMode.Acceleration);
            yield return physicsStep;
            Vector3 v = _rigidbody.linearVelocity, at = _rigidbody.position;
            bool onFloor = v.y <= 0f && Physics.Raycast(at, Vector3.down, out floor, height - v.y * Time.fixedDeltaTime + 0.02f, groundLayerMask, QueryTriggerInteraction.Ignore);
            if (!onFloor) continue;
            if (FallInLava()) yield break;

            // Slides to a stop, then stands there for a moment.
            if (!upright && _billboard != null) _billboard.Knock(-_billboard.Roll, 0f, 14f);
            upright = true;
            slide += Time.fixedDeltaTime;
            float left = Mathf.Exp(-Time.fixedDeltaTime * 12f);
            _rigidbody.position = new Vector3(at.x, floor.point.y + height, at.z);
            _rigidbody.linearVelocity = new Vector3(v.x * left, 0f, v.z * left);
        }

        EndThrow();
        _rigidbody.linearVelocity = _rigidbody.angularVelocity = Vector3.zero;
        _rigidbody.isKinematic = true;
        _rigidbody.interpolation = RigidbodyInterpolation.None;
        if (_squashHop != null) _squashHop.enabled = true;
        if (_brain != null) _brain.enabled = true;
        _knockbackCoroutine = null;
    }

    private void ApplyKnockback(Vector3 hitDirection, float force)
    {
        if (_knockbackCoroutine != null) StopCoroutine(_knockbackCoroutine);
        _knockbackCoroutine = StartCoroutine(KnockbackRoutine(hitDirection, force));
    }

    private IEnumerator KnockbackRoutine(Vector3 hitDirection, float force)
    {
        if (_squashHop != null) _squashHop.enabled = false;
        if (_brain != null) _brain.enabled = false;

        _rigidbody.isKinematic = false;
        Vector3 knock = hitDirection.normalized * force * hitForceMultiplier;
        if (maxKnockback > 0f) _rigidbody.linearVelocity = Vector3.ClampMagnitude(knock / _rigidbody.mass, maxKnockback); // pellets that land together don't add up
        else
        {
            _rigidbody.linearVelocity = Vector3.zero;
            _rigidbody.AddForce(knock, ForceMode.Impulse);
        }

        yield return new WaitForSeconds(knockbackRecoveryTime);

        // A later hit during the wait may have already killed this enemy - let Die() own
        // the rigidbody/squash-hop state in that case instead of stomping it here.
        if (_isDead) yield break;

        _rigidbody.linearVelocity = Vector3.zero;
        _rigidbody.angularVelocity = Vector3.zero;
        _rigidbody.isKinematic = true;

        if (_squashHop != null) _squashHop.enabled = true;
        if (_brain != null) _brain.enabled = true;

        _knockbackCoroutine = null;
    }

    // Its own collider is deep and reaches well behind it, which is good for being shot at, but it would start out
    // inside any wall behind it and catch on other enemies. So it flies as a small ball that only meets the level.
    private void BeginThrow()
    {
        _thrown = true;
        if (_flyingBody == null)
        {
            _flyingBody = gameObject.AddComponent<SphereCollider>();
            _flyingBody.radius = flyingRadius / transform.lossyScale.x;
            _flyingBody.excludeLayers = ~groundLayerMask;
        }
        _flyingBody.enabled = true;
        _corpseCollider.excludeLayers = ~0;
    }

    private void EndThrow()
    {
        if (!_thrown) return;
        _thrown = false;
        _flyingBody.enabled = false;
        _corpseCollider.excludeLayers = 0;
    }

    private void StopActing()
    {
        _isDead = true;
        _remains = new Remains(corpseLifetime);
        EndThrow();

        if (_knockbackCoroutine != null)
        {
            StopCoroutine(_knockbackCoroutine);
            _knockbackCoroutine = null;
        }

        if (_squashHop != null) _squashHop.enabled = false;
        if (_brain != null) _brain.enabled = false;
    }

    private void Die(Vector3 hitPoint, Vector3 hitDirection, float force, bool pushed = false)
    {
        float air = _sprite != null ? _sprite.transform.position.y - transform.position.y : 0f; // partway through a leap
        StopActing();
        Vector3 launch = Vector3.ClampMagnitude(hitDirection.normalized * force * deathForceMultiplier / _rigidbody.mass, maxLaunch);
        if (TryGetComponent(out SlimeSplit split)) split.Split(launch); // however it dies, short of lava
        if (!IsFrozen && _sprite != null && TryGetComponent(out Poisoned poisoned) && poisoned.Poisoning)
        {
            // Died of poison: it melts into a puddle.
            poisoned.Melt(_sprite);
            GameEventManager.EnemyKilled();
            Destroy(gameObject);
            return;
        }
        if (IsFrozen && _sprite != null)
        {
            // Frozen solid: it shatters, ice and all (Frozen adds the ice shards).
            float floor = Physics.Raycast(transform.position, Vector3.down, out RaycastHit ground, 4f, groundLayerMask, QueryTriggerInteraction.Ignore)
                ? ground.point.y : transform.position.y - 1f;
            SpritePieces.Shatter(_sprite, floor, hitDirection.normalized * 0.5f, 0f);
            GameEventManager.EnemyKilled();
            Destroy(gameObject);
            return;
        }
        if (split != null && _sprite != null)
        {
            // A slime leaves no body: it bursts into goo, and a big one gushes out to both sides as it splits.
            if (gouts != null)
            {
                float gush = Mathf.Max(split.Gush, Mathf.InverseLerp(10f, 42f, launch.magnitude));
                if (_parts == null) Splatter.Kill(transform.position, launch, gush, Stuffing, _sprite.sharedMaterial, groundLayerMask); // Break throws its own
                Stuffing less = Stuffing;
                less.mess *= 0.35f;
                for (int i = 0; i < split.MoreGouts; i++)
                {
                    Vector3 side = split.Across * (i % 2 == 0 ? 1f : -1f);
                    Splatter.Kill(transform.position + side * 0.7f + Vector3.up * Random.Range(-0.2f, 0.3f), launch + side * 6f, gush, less, _sprite.sharedMaterial, groundLayerMask);
                }
            }
            if (_parts != null) _parts.Break(_sprite, hitPoint, launch, -Physics.gravity.y * bodyGravity, groundLayerMask, Stuffing); // a small one leaves blobs of itself behind
            GameEventManager.EnemyKilled();
            Destroy(gameObject);
            return;
        }
        bool whole = _parts != null && _sprite != null && !ComesApart(hitPoint, launch.magnitude, pushed);
        if (_parts != null && _sprite != null && !whole)
        {
            _parts.Break(_sprite, hitPoint, launch, -Physics.gravity.y * bodyGravity, groundLayerMask, Stuffing);
            GameEventManager.EnemyKilled();
            Destroy(gameObject);
            return;
        }
        if (scraps != null && _sprite != null)
        {
            MistBurst.Play(_sprite, launch, Mathf.InverseLerp(10f, 42f, launch.magnitude), Stuffing, scraps, scream, pixels, wallSplatSize, groundLayerMask);
            GameEventManager.EnemyKilled();
            Destroy(gameObject);
            return;
        }

        // Billboard is deliberately left enabled - it lives on the visual child, not this
        // Rigidbody, so it doesn't fight the ragdoll for control, and the corpse should keep
        // facing the camera while it tumbles. Disabling _brain above is what stops its waddle.

        if (whole)
        {
            float hardness = Mathf.InverseLerp(10f, 42f, launch.magnitude);
            launch = launch.normalized * Mathf.Lerp(wholeSpeed.x, wholeSpeed.y, hardness);
            BecomeBody(Mathf.Max(0f, air));
            Stuffing less = Stuffing;
            less.mess *= 0.6f; // or it hides the body
            if (gouts != null) Splatter.Kill(transform.position, launch, hardness, less, _sprite.sharedMaterial, groundLayerMask);
            _trail = Stuffing.Trail(transform.position);
        }

        _rigidbody.isKinematic = false;
        _rigidbody.interpolation = RigidbodyInterpolation.Interpolate; // physics runs slower than the screen, so it would stutter
        float speed = launch.magnitude;
        launch.y = Mathf.Max(launch.y, Mathf.Min(speed * launchLift, maxLift));
        _rigidbody.AddForce(launch, ForceMode.VelocityChange);
        _velocity = launch;
        // The living enemy's box is as tall as it is, so it would catch on everything as it tips over.
        if (!whole && _corpseCollider is BoxCollider box) box.size = Vector3.one * (bodySize / box.transform.lossyScale.x);
        _rigidbody.AddTorque(Random.insideUnitSphere * deathTorque, ForceMode.Impulse);

        // Knocking it over makes it clear at once that this one is dead. It turns the way it's thrown.
        if (_billboard != null && speed > 1f)
        {
            float sideways = Vector3.Dot(_billboard.transform.right, launch.normalized);
            float way = Mathf.Abs(sideways) > 0.2f ? -Mathf.Sign(sideways) : Random.value < 0.5f ? 1f : -1f;
            float strength = Mathf.Lerp(0.8f, 1.2f, speed / maxLaunch);
            float chance = Random.value;
            float turn = Mathf.Lerp(tumble.x, tumble.y, chance * chance * chance) * strength;
            float away = Vector3.Dot(_billboard.transform.forward, launch.normalized);
            _billboard.Knock(way * turn, Mathf.Max(0f, away) * rockBack, tumbleSnap);
        }

        GameEventManager.EnemyKilled();

        StartCoroutine(DeathSequence());
    }

    private bool ComesApart(Vector3 hitPoint, float speed, bool pushed) => comesApartWithin <= 0f
        || (!pushed && Random.value < comesApartAnyway)
        || (speed > HardHit && Camera.main != null && Vector3.Distance(Camera.main.transform.position, hitPoint) < comesApartWithin);

    // Moves the root to the middle of what's drawn, so that it spins around that and lands on it. It flies as a small
    // ball that only meets the level and can't be shot, so bodies don't knock into a pack or shield it.
    private void BecomeBody(float air)
    {
        if (TryGetComponent(out EnemyLook look)) transform.position = look.BecomeBody() + Vector3.up * air;
        _rigidbody.position = transform.position;
        _sprite.transform.localPosition = Vector3.zero;
        _sprite.transform.localScale = Vector3.one;
        BeginThrow();
        _corpseCollider.enabled = false;
        gameObject.layer = LayerMask.NameToLayer("Corpse");
    }

    // Tracked continuously while dead (both Enter and Stay, since Stay only starts firing the
    // frame *after* contact begins) so DeathSequence always has the most recent surface the
    // ragdoll actually settled against, whatever that turns out to be.
    private void OnCollisionEnter(Collision collision) => RecordContact(collision);
    private void OnCollisionStay(Collision collision) => RecordContact(collision);

    /// <summary>Kills a living enemy that has been knocked into lava. False if there's no lava under it.</summary>
    public bool FallInLava()
    {
        if (_isDead || !Physics.Raycast(transform.position, Vector3.down, out RaycastHit ground, 10f, groundLayerMask)
            || !ground.collider.TryGetComponent(out Lava lava)) return false;
        StopActing();
        GameEventManager.EnemyKilled();
        StartCoroutine(Sink(lava));
        return true;
    }

    // Goes under still facing the camera, at whatever angle it was thrown.
    private IEnumerator Sink(Lava lava)
    {
        if (!_rigidbody.isKinematic) _rigidbody.linearVelocity = _rigidbody.angularVelocity = Vector3.zero;
        _rigidbody.isKinematic = true;
        _rigidbody.interpolation = RigidbodyInterpolation.None;
        if (_corpseCollider != null) _corpseCollider.enabled = false;
        if (_billboard != null) _billboard.enabled = true;

        Vector3 from = transform.position, to = from;
        Bounds sprite = _sprite.bounds;
        to.y += lava.SurfaceHeight - sprite.center.y - sprite.size.magnitude * 0.5f; // enough to hide it at any angle
        lava.Splash(from);
        for (float t = 0f; t < lava.settings.sinkTime; t += Time.deltaTime)
        {
            transform.position = Vector3.Lerp(from, to, t / lava.settings.sinkTime);
            yield return null;
        }
        Destroy(gameObject);
    }

    private void RecordContact(Collision collision)
    {
        if (collision.collider.TryGetComponent(out Lava lava))
        {
            if (_isDead) _lava = lava; // DeathSequence takes it from there
            else FallInLava();
            return;
        }
        var breakable = collision.collider.GetComponentInParent<Breakable>();
        if (_isDead && breakable != null && breakable.enabled)
        {
            breakable.Break(_velocity); // and flies on, rather than being left lying on nothing
            return;
        }
        if (!_isDead || (groundLayerMask & (1 << collision.gameObject.layer)) == 0) return;

        ContactPoint contact = collision.GetContact(0);
        if (contact.normal.y < -groundNormalThreshold) return; // a ceiling
        bool isWall = Mathf.Abs(contact.normal.y) < groundNormalThreshold;
        // Brushing along a wall doesn't count, only flying into one.
        // It would be left hanging when the door opens, or the chest is opened and broken.
        if (isWall && (breakable != null || collision.collider.GetComponentInParent<Door>() != null)) return;
        if (isWall && (!splatOnWalls || Vector3.Dot(_velocity, contact.normal) > -splatSpeed)) return;
        if (!isWall && _hitWall && _contactTime == Time.fixedTime) return; // hit both at once: the wall counts
        _hitWall = isWall;
        _restContactNormal = contact.normal;
        _restContactPoint = contact.point;
        _hasRestContact = true;
        _contactTime = Time.fixedTime;
    }

    private IEnumerator DeathSequence()
    {
        // Fly until it runs into something, then end there at once. It used to bounce around upright until
        // it was completely still, which left dead enemies looking alive for too long.
        var physicsStep = new WaitForFixedUpdate();
        int bouncesLeft = bounces, step = 0;
        for (float flight = 0f; flight < longestFlight; flight += Time.fixedDeltaTime)
        {
            if (_trail != null)
            {
                _trail.transform.position = transform.position;
                if (step++ % 3 == 0) _trail.Emit(1);
            }
            _velocity = _rigidbody.linearVelocity;
            _rigidbody.AddForce(Physics.gravity * (bodyGravity - 1f), ForceMode.Acceleration);
            yield return physicsStep;
            if (_lava != null)
            {
                yield return Sink(_lava);
                yield break;
            }
            bool touching = _hasRestContact && Time.fixedTime - _contactTime < 0.03f;
            if (!touching || (!_hitWall && flight <= 0.08f)) continue; // it starts out touching the floor
            if (_hitWall || bouncesLeft-- <= 0 || _velocity.y > -3f) break;
            Bounce();
        }
        if (_trail != null) Destroy(_trail.gameObject, 2f);
        bool onWall = _hasRestContact && _hitWall;
        if (onWall) HitWall();

        // Freeze the ragdoll in whatever pose it landed in. Left dynamic, it could still drift
        // or get bumped later (e.g. by another enemy's ragdoll) even after settling once.
        _rigidbody.linearVelocity = Vector3.zero;
        _rigidbody.angularVelocity = Vector3.zero;
        _rigidbody.isKinematic = true;
        _rigidbody.interpolation = RigidbodyInterpolation.None; // so it doesn't fight the pose below
        transform.position = _rigidbody.position;

        // From here the root holds the pose, and nothing else drives it: the Rigidbody is kinematic and the
        // Billboard, which was turning the sprite to face the camera, is off.
        Quaternion fromRotation = transform.rotation;
        if (_billboard != null)
        {
            fromRotation = _billboard.transform.rotation;
            _roll = _billboard.Roll;
            _billboard.enabled = false;
            _billboard.transform.localRotation = Quaternion.identity;
        }
        Vector3 facing = fromRotation * Vector3.forward;
        float facingYaw = Mathf.Atan2(facing.x, facing.z) * Mathf.Rad2Deg;

        // No collider at all from here on - stops blocking the player (and everything else),
        // and there's nothing left relying on collision to hold the corpse up: it's kinematic
        // and about to be posed explicitly. Disabled before the ground raycast below so it
        // can't hit its own collider.
        if (_corpseCollider != null) _corpseCollider.enabled = false;
        if (_flyingBody != null) _flyingBody.enabled = false;

        // Find where it ends up, then move there.
        Vector3 fromPosition = transform.position;
        float slide = 0f;
        if (!onWall)
        {
            Vector3 velocity = new Vector3(_velocity.x, 0f, _velocity.z);
            slide = Mathf.Min(velocity.magnitude * landingSlide, 3f);
            if (Physics.Raycast(fromPosition, velocity, out RaycastHit stop, slide + 0.5f, groundLayerMask)) slide = Mathf.Max(0f, stop.distance - 0.5f);
            transform.position += velocity.normalized * slide;
        }
        if (!LieDown(facingYaw))
        {
            // Nothing but lava below, so it slides out over it and goes in.
            Vector3 over = transform.position;
            float slideTime = slide * 0.07f;
            for (float t = 0f; t < slideTime; t += Time.deltaTime)
            {
                transform.position = Vector3.Lerp(fromPosition, over, t / slideTime);
                yield return null;
            }
            transform.position = over;
            yield return Sink(_lava);
            yield break;
        }
        Vector3 toPosition = transform.position;
        Quaternion toRotation = transform.rotation;

        float turnTime = Mathf.Max(0.01f, onWall ? toppleTime * 0.5f : toppleTime);
        float moveTime = turnTime + slide * 0.07f;
        for (float t = 0f; t < moveTime; t += Time.deltaTime)
        {
            float move = 1f - t / moveTime, turn = onWall ? 1f : Mathf.Clamp01(t / turnTime); // turning on a wall would swing through it
            Vector3 position = Vector3.Lerp(fromPosition, toPosition, 1f - move * move); // slows to a stop
            position.y = Mathf.Lerp(fromPosition.y, toPosition.y, turn * turn);
            transform.SetPositionAndRotation(position, Quaternion.Slerp(fromRotation, toRotation, turn * turn));
            yield return null;
        }
        transform.SetPositionAndRotation(toPosition, toRotation);
        if (_sprite != null)
        {
            // Lying flat, it needs its own place in the drawing order, or it flickers against others at the same height.
            _sprite.sharedMaterial = FlatOrder.Next(_sprite.sharedMaterial);
            _sprite.sortingOrder = FlatOrder.Bodies;
        }
        if (_lyingNormal.y < 0.5f && slidesDownWalls)
        {
            yield return SlideDownWall(facingYaw);
            if (_lava != null)
            {
                yield return Sink(_lava);
                yield break;
            }
        }
        else if (_trail != null) Mark(_lyingOn, _lyingNormal, wallSplatSize.x);

        for (float gone = 0f; gone < 1f; gone = (Time.time - _remains.BodyUntil) / Crumble.Time)
        {
            if (gone > 0f && _sprite != null) Crumble.Set(_sprite, gone);
            yield return null;
        }
        Destroy(gameObject);
    }

    private void Mark(Vector3 point, Vector3 normal, float size) => WallSplat.Spawn(point, normal, size, Stuffing, _sprite.sharedMaterial);

    private void Bounce()
    {
        Mark(_restContactPoint, _restContactNormal, wallSplatSize.x * 0.8f);
        Burst(_restContactPoint + Vector3.up * 0.1f, Vector3.up, 4);
        _rigidbody.linearVelocity = new Vector3(_velocity.x * 0.6f, -_velocity.y * 0.45f, _velocity.z * 0.6f);
        _hasRestContact = false;
    }

    // Sticks for a moment, slips down faster and faster, then drops onto the floor at the bottom.
    private IEnumerator SlideDownWall(float yaw)
    {
        yield return new WaitForSeconds(Random.Range(0.15f, 0.35f));
        Vector3 normal = _lyingNormal;
        float speed = 0f, smeared = 0f, size = wallSplatSize.x * 0.8f;
        float half = Mathf.Min(_sprite.bounds.extents.y, 0.6f);
        while (true)
        {
            speed = Mathf.Min(speed + 9f * Time.deltaTime, 5f);
            float step = speed * Time.deltaTime;
            Vector3 front = transform.position + normal * 0.3f;
            if (Physics.Raycast(front, Vector3.down, half + step, groundLayerMask, QueryTriggerInteraction.Ignore)) break;
            if (!Physics.Raycast(front, -normal, out RaycastHit wall, 0.6f, groundLayerMask, QueryTriggerInteraction.Ignore)) break; // the wall ends
            transform.position += Vector3.down * step;
            smeared += step;
            if (smeared > 0.25f)
            {
                smeared = 0f;
                Mark(wall.point, normal, size);
                size = Mathf.Max(size - 0.025f, 0.16f);
            }
            yield return null;
        }

        Lying.Remove(this);
        Vector3 from = transform.position;
        Quaternion fromRotation = transform.rotation;
        _hitWall = false;
        _velocity = Vector3.zero;
        transform.position += normal * 0.6f;
        if (!LieDown(yaw))
        {
            transform.position = from + normal * 0.6f;
            yield break;
        }
        Vector3 to = transform.position;
        Quaternion toRotation = transform.rotation;
        float time = Mathf.Max(toppleTime * 1.5f, Mathf.Sqrt(2f * Mathf.Max(0f, from.y - to.y) / (-Physics.gravity.y * bodyGravity)));
        for (float t = 0f; t < time; t += Time.deltaTime)
        {
            float part = t / time;
            Vector3 position = Vector3.Lerp(from, to, part);
            position.y = Mathf.Lerp(from.y, to.y, part * part);
            transform.SetPositionAndRotation(position, Quaternion.Slerp(fromRotation, toRotation, part));
            yield return null;
        }
        transform.SetPositionAndRotation(to, toRotation);
        Mark(_lyingOn, _lyingNormal, wallSplatSize.x);
    }

    private Stuffing Stuffing => new Stuffing { burst = stuffingBurst, amount = stuffingAmount, color = stuffing, dark = darkStuffing, gouts = gouts, mess = mess, floorMarks = floorMarks, remains = _remains };

    private void Burst(Vector3 point, Vector3 direction, int count) => Stuffing.Throw(point, direction, count);

    private void HitWall()
    {
        float hardness = Mathf.InverseLerp(splatSpeed, maxLaunch, -Vector3.Dot(_velocity, _restContactNormal));
        Burst(_restContactPoint + _restContactNormal * 0.1f, _restContactNormal, Mathf.RoundToInt(Mathf.Lerp(16f, 36f, hardness)));
        if (_sprite == null) return;
        WallSplat.Spawn(_restContactPoint, _restContactNormal, Mathf.Lerp(wallSplatSize.x, wallSplatSize.y, hardness), Stuffing, _sprite.sharedMaterial);
        StartCoroutine(Flatten(Mathf.Lerp(1.2f, 1.6f, hardness)));
    }

    // Spreads out as it hits, then shrinks back.
    private IEnumerator Flatten(float spread)
    {
        Transform t = _sprite.transform;
        Vector3 scale = t.localScale;
        const float time = 0.16f;
        for (float age = 0f; age < time; age += Time.deltaTime)
        {
            float left = 1f - age / time;
            t.localScale = scale * Mathf.Lerp(1f, spread, left * left);
            yield return null;
        }
        t.localScale = scale;
    }

    // Puts the flattened corpse against the wall it hit, if the whole sprite fits there, or else on the
    // floor below. Ledges, corners and doorways would otherwise leave half of it hanging in the air.
    // False if it's above lava instead.
    private bool LieDown(float yaw)
    {
        Vector3 above = transform.position + Vector3.up * 0.5f;
        if (_hasRestContact && _hitWall && Mathf.Abs(_restContactNormal.y) < groundNormalThreshold
            && Physics.Raycast(_restContactPoint + _restContactNormal * 0.3f, -_restContactNormal, out RaycastHit wall, 0.6f, groundLayerMask)
            && Mathf.Abs(wall.normal.y) < 0.1f)
        {
            if (TryLieOn(wall.point, wall.normal, yaw)) return true;
            above += wall.normal * 0.3f;
        }

        // A hard hit can leave it slightly inside a wall, where there's no floor to find, so back out the way it came.
        RaycastHit ground = default;
        Vector3 back = -new Vector3(_velocity.x, 0f, _velocity.z).normalized * 0.4f;
        bool found = false;
        for (int i = 0; i < 5 && !found; i++)
            found = Physics.Raycast(above + back * i, Vector3.down, out ground, 30f, groundLayerMask);
        if (!found) return true;
        if (ground.collider.TryGetComponent(out _lava)) return false;
        if (!TryLieOn(ground.point, ground.normal, yaw)) Place(ground.point, ground.normal, yaw); // nowhere better
        return true;
    }

    // Looks for a spot on this surface, as near as possible, where all of the sprite lies against it.
    private bool TryLieOn(Vector3 point, Vector3 normal, float yaw)
    {
        Quaternion flat = FlatAgainst(normal, yaw);
        for (float distance = 0f; distance < 1.7f; distance += 0.3f)
            for (int i = 0; i < (distance > 0f ? 12 : 1); i++)
            {
                Vector3 spot = point + flat * Quaternion.Euler(0f, 0f, i * 30f) * Vector3.right * distance;
                if (Physics.Linecast(point + normal * 0.2f, spot + normal * 0.2f, groundLayerMask)) continue; // through a wall
                if (!FitsAt(spot, normal, flat)) continue;
                Place(spot, normal, yaw);
                return true;
            }
        return false;
    }

    private bool FitsAt(Vector3 spot, Vector3 normal, Quaternion flat)
    {
        if (_sprite == null) return true;
        Bounds sprite = _sprite.sprite.bounds;
        Vector3 scale = _sprite.transform.lossyScale;
        for (int x = -1; x <= 1; x++)
            for (int y = -1; y <= 1; y++)
            {
                // Not quite to the edge, because the sprite's own corners are empty.
                Vector3 offset = sprite.center + new Vector3(sprite.extents.x * x, sprite.extents.y * y, 0f) * 0.85f;
                Vector3 from = spot + flat * Vector3.Scale(offset, scale) + normal * 0.3f;
                if (!Physics.Raycast(from, -normal, out RaycastHit hit, 0.4f, groundLayerMask)
                    || Vector3.Dot(hit.normal, normal) < 0.95f) return false;
            }
        return true;
    }

    // Overriding the root directly is safe: the Rigidbody is kinematic by now and nothing else drives it.
    private void Place(Vector3 point, Vector3 normal, float yaw)
    {
        // On top of any body already lying here on the same surface.
        _pile = 0;
        foreach (var other in Lying)
        {
            Vector3 apart = other._lyingOn - point;
            if (apart.sqrMagnitude < 9f && Mathf.Abs(Vector3.Dot(apart, normal)) < 0.5f && Vector3.Dot(other._lyingNormal, normal) > 0.9f)
                _pile = Mathf.Max(_pile, other._pile + 1);
        }
        _lyingOn = point;
        _lyingNormal = normal;
        Lying.Add(this);
        transform.SetPositionAndRotation(point + normal * (groundClearance + _pile * PileGap), FlatAgainst(normal, yaw));
    }

    private void OnDestroy() => Lying.Remove(this);

    private Quaternion FlatAgainst(Vector3 normal, float yaw)
    {
        if (normal.y < 0.5f)
        {
            // On a wall: at whatever angle it hit, except upright, which looks like it's still standing.
            float roll = Mathf.DeltaAngle(0f, _roll);
            if (Mathf.Abs(roll) < 75f) roll = roll < 0f ? -80f : 80f;
            return Quaternion.LookRotation(-normal, Vector3.up) * Quaternion.Euler(0f, 0f, roll);
        }
        // On a floor: on its back, head away from the way it was facing, tipped to match any slope.
        return Quaternion.FromToRotation(Vector3.up, normal) * Quaternion.Euler(90f, yaw, 0f);
    }
}
