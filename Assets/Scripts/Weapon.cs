using UnityEngine;
public class Weapon : MonoBehaviour
{
    [Header("Weapon Settings")]
    [SerializeField] protected float fireRate = 0.1f;
    [SerializeField] protected float weaponRange = 100f;
    [SerializeField] protected float weaponDamage = 15f;
    [SerializeField] protected float impactForce = 500f;
    [SerializeField] protected bool isAutomatic = true;
    [Tooltip("For a weapon fired one click at a time: the most shots a second, however fast the clicks (Alex, 2026-12-24: so an auto-clicker can't outdo the book). Hidden: a click a little too early is held and fires the moment it can, rather than being lost. 0 for no cap.")]
    [SerializeField, Min(0f)] protected float maxClicksPerSecond = 5f;

    [Header("Weapon Effects")]
    [SerializeField] protected AudioClip[] fireClips;
    [SerializeField] protected AudioSource fireAudioSource;
    [Tooltip("Plays this weapon's own recoil animation on fire. Leave empty to fall back to a UIWeaponFireAnim on this same GameObject, if any - so weapons that don't need per-shot recoil can just skip adding one.")]
    [SerializeField] protected UIWeaponFireAnim fireAnim;

    [Header("Projectile")]
    [Tooltip("The visual projectile/tracer to fire.")]
    [SerializeField] protected GameObject projectilePrefab;
    [Tooltip("The speed of the visual projectile.")]
    [SerializeField] protected float projectileSpeed = 200f;
    [Tooltip("The transform where the tracer should spawn, e.g. the tip of a world-space weapon sprite. Takes priority over Muzzle Offset when assigned.")]
    [SerializeField] protected Transform muzzlePoint;
    [Tooltip("Local offset from the camera (right, up, forward) used as a fallback spawn point when Muzzle Point isn't assigned.")]
    [SerializeField] protected Vector3 muzzleOffset = new Vector3(0.3f, -0.3f, 0.5f);

    [Header("Weapon Switching")]
    [Tooltip("Local-space offset this weapon slides to when being switched away from, and slides in from when being switched to - e.g. (0, -0.5, 0) pulls it down out of view. Per-weapon so a heavier weapon can slide further/slower than a light one.")]
    [SerializeField] protected Vector3 switchSlideOffset = new Vector3(0f, -0.5f, 0f);
    [Tooltip("How long the slide out/in takes.")]
    [SerializeField] protected float switchSlideDuration = 0.15f;
    [Tooltip("Eases the slide (0 = on-screen rest position, 1 = fully hidden offset).")]
    [SerializeField] protected AnimationCurve switchSlideCurve = AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);

#if UNITY_EDITOR
    [Header("Debug")]
    [Tooltip("Draws a marker in the Game view at the tracer's spawn point, so you can line it up against the staff sprite while playing.")]
    [SerializeField] private bool debugShowMuzzleOnScreen = true;
#endif

    protected float fireCooldownTimer = 0f;
    protected Transform cameraTransform;
    private FirstPersonController _playerController;
    protected LayerMask _hittableMask;
    public PlayerStats _playerStats;

    private IWeaponBob _bob;
    private Vector3 _restPosition;

    public virtual void Initialize(FirstPersonController playerController, Transform cameraTransform, LayerMask hittableMask, PlayerStats playerStats){
        this._playerController = playerController;
        this.cameraTransform = cameraTransform;
        this._hittableMask = hittableMask;
        this._playerStats = playerStats;
        if (fireAudioSource == null)
        {
            fireAudioSource = GetComponent<AudioSource>();
        }
        if (fireAnim == null)
        {
            fireAnim = GetComponent<UIWeaponFireAnim>();
        }
        _bob = GetComponent<IWeaponBob>();
        _restPosition = transform.localPosition;
    }

    /// <summary>Once per shot, as it fires (StaffLife flashes the gem on it).</summary>
    public event System.Action Fired;

    /// <summary>For a weapon's special: the player's eye, what shots can hit, and the usual firing kick and sound.</summary>
    public Transform Eye => cameraTransform;
    public LayerMask HittableMask => _hittableMask;
    public GameObject ShotPrefab => projectilePrefab;
    public void PlayCastEffects() => PlayFireEffects();
    /// <summary>The same without the kick, for while a special is holding the weapon itself.</summary>
    public void PlayCastEffectsNoKick()
    {
        var anim = fireAnim;
        fireAnim = null;
        PlayFireEffects();
        fireAnim = anim;
    }

    /// <summary>
    /// For a special that fires the weapon's own shot, turned up (the book's Rune Torrent): one shot along
    /// direction, with its own damage and push, Scale times the size, flying in real time so slow motion doesn't
    /// hold it back. No kick, no cooldown, nothing spent.
    /// </summary>
    public void FireBonus(Vector3 direction, float damage, float force, float scale)
    {
        PlayCastEffectsNoKick();
        Vector3 origin = cameraTransform.position;
        (Vector3 endPoint, System.Action onArrive) = ResolveHitscan(origin, direction, weaponRange, damage, force);
        GameObject shot = SpawnTracer(GetMuzzlePosition(), endPoint, onArrive);
        if (shot == null) return;
        var proj = shot.GetComponent<Projectile>();
        if (proj != null) { proj.RealTime = true; proj.GrowTo = scale; }   // grows as it leaves, so it never covers the aim
        else shot.transform.localScale *= scale;
        // Its light as bright as the shot's used to be, before ordinary fire was dimmed (RuneHit.NormalLight).
        foreach (var glow in shot.GetComponentsInChildren<GlowSource>()) glow.Level = 1f / RuneHit.NormalLight;
    }

    private float _clickHeldUntil = -1f;
    private const float ClickHold = 0.12f;   // how long an early click waits to fire

    // 0 right after firing, 1 once fireCooldownTimer has fully counted back down to 0 (ready to
    // fire again). Read by WeaponCooldownAura to drive a "charging up" visual. Virtual so
    // subclasses with their own recovery state (e.g. MachineGun's reload) can report that
    // instead of the base fire-rate cooldown.
    /// <summary>Seconds between shots; PixelHUD leaves its readiness bar full for weapons quicker than about 0.2 s.</summary>
    public float FireInterval => fireRate;
    public virtual float CooldownProgress => fireRate > 0f ? Mathf.Clamp01(1f - fireCooldownTimer / fireRate) : 1f;

    public virtual void Tick(bool isAttacking, bool wasAttackingLastFrame, Vector2 lookInput, bool isAiming){
        // Cooldown timer always ticks down
        if (fireCooldownTimer > 0){
            fireCooldownTimer -= Time.deltaTime;
        }

        // Determine if a shot should be fired this frame
        bool pressed = !isAutomatic && isAttacking && !wasAttackingLastFrame;
        if (pressed) _clickHeldUntil = Time.time + ClickHold;
        bool shouldFire = isAutomatic ? isAttacking : Time.time <= _clickHeldUntil;

        if (shouldFire && fireCooldownTimer <= 0 && CanFire()){
            Fire();
            _clickHeldUntil = -1f;
            float gap = !isAutomatic && maxClicksPerSecond > 0f ? Mathf.Max(fireRate, 1f / maxClicksPerSecond) : fireRate;
            fireCooldownTimer = gap;
        }
    }

    // Extra gating checked right before actually firing, beyond cooldown/automatic-vs-semi
    // above - weapons have infinite ammo, so the base case is always true. Subclasses can
    // layer on more conditions (e.g. MachineGun's continuous-fire cap/reload) without
    // duplicating the cooldown/shouldFire logic in Tick().
    protected virtual bool CanFire()
    {
        return true;
    }


    protected virtual void Fire() {
        PlayFireEffects();

        // Perform an instant raycast to resolve the hit (guarantees you can't dodge after the
        // trigger is pulled), but don't apply it yet - that's deferred to onArrive so the
        // enemy's reaction lines up with the visible tracer instead of firing instantly.
        Ray ray = new Ray(cameraTransform.position, cameraTransform.forward);
        (Vector3 endPoint, System.Action onArrive) = ResolveHitscan(ray.origin, ray.direction, weaponRange, weaponDamage, impactForce);

        SpawnTracer(GetMuzzlePosition(), endPoint, onArrive);
    }

    // Plays the muzzle flash/light/particles and fire sound. Split out from Fire() so
    // subclasses that fire multiple pellets/rays per trigger pull (e.g. Shotgun) can still
    // trigger this exactly once per shot instead of once per pellet.
    protected void PlayFireEffects()
    {
        Fired?.Invoke();
        if (fireAnim != null) fireAnim.PlayFireAnimation();

        if (fireAudioSource != null && fireClips.Length > 0)
        {
            // Select a random clip from the array
            AudioClip clipToPlay = fireClips[Random.Range(0, fireClips.Length)];

            // Set a random pitch for variation (e.g., between 90% and 110% of normal)
            fireAudioSource.pitch = Random.Range(0.9f, 1.1f);

            // Play the sound. PlayOneShot is used to allow sounds to overlap.
            fireAudioSource.PlayOneShot(clipToPlay);
        }
    }

    // Casts one hitscan ray and packages its result into a tracer endpoint plus a deferred
    // "apply the hit" callback (see the onArrive comment on Fire() above). damageFalloff, if
    // given, is evaluated with the hit distance and multiplies damage - used by Shotgun so
    // pellets deal less damage the farther they travel before connecting.
    protected (Vector3 endPoint, System.Action onArrive) ResolveHitscan(Vector3 origin, Vector3 direction, float range, float damage, float force, System.Func<float, float> damageFalloff = null)
    {
        Vector3 endPoint;
        System.Action onArrive = null;

        // Torch hitboxes are triggers, so nothing bumps into them: a shot lights the torch and carries on through.
        Lightable lightable = null;
        bool found = Physics.Raycast(origin, direction, out RaycastHit hit, range, _hittableMask);
        for (int pass = 0; found && pass < 4 && hit.collider.isTrigger; pass++)
        {
            Lightable l = hit.collider.GetComponentInParent<Lightable>();
            if (l == null) break;
            if (lightable == null && !l.IsLit) lightable = l;
            float gone = hit.distance + 0.01f;
            found = Physics.Raycast(origin + direction * gone, direction, out hit, range - gone, _hittableMask);
            if (found) hit.distance += gone;
        }
        Lightable toLight = lightable;

        if (found)
        {
            endPoint = hit.point;

            IDamageable damageable = hit.collider.GetComponentInParent<IDamageable>();
            // Checked via the Object cast (not the interface reference) so a destroyed target
            // in the interim - e.g. killed by another shot while this tracer is still in flight -
            // correctly reads as null instead of throwing.
            UnityEngine.Object damageableObj = damageable as UnityEngine.Object;
            Rigidbody hitRigidbody = hit.rigidbody;
            Vector3 hitPoint = hit.point;
            Vector3 hitNormal = hit.normal;
            float finalDamage = damageFalloff != null ? damage * damageFalloff(hit.distance) : damage;

            onArrive = () =>
            {
                if (damageableObj != null)
                {
                    damageable.TakeDamage(finalDamage, hitPoint, direction, force);
                }
                if (toLight != null) toLight.Light();

                if (hitRigidbody != null && !hitRigidbody.isKinematic)
                {
                    hitRigidbody.AddForce(-hitNormal * force);
                }
            };
        }
        else
        {
            endPoint = origin + direction * range;
            if (toLight != null) onArrive = toLight.Light;
        }

        return (endPoint, onArrive);
    }

    // Spawns a tracer from spawnPos to endPoint that calls onArrive when it lands, or - if no
    // projectile prefab is configured - just invokes onArrive immediately as a fallback.
    protected GameObject SpawnTracer(Vector3 spawnPos, Vector3 endPoint, System.Action onArrive)
    {
        GameObject projObj = null;
        if (projectilePrefab != null)
        {
            projObj = Instantiate(projectilePrefab, spawnPos, Quaternion.LookRotation(endPoint - spawnPos));
            Projectile proj = projObj.GetComponent<Projectile>();
            if (proj != null)
            {
                proj.Initialize(spawnPos, endPoint, projectileSpeed, onArrive);
            }
            else
            {
                Debug.LogWarning($"{name}: projectilePrefab '{projectilePrefab.name}' has no Projectile component.", this);
                onArrive?.Invoke();
            }
        }
        else
        {
            onArrive?.Invoke();
        }
        return projObj;
    }


    public void Show() => gameObject.SetActive(true);
    public void Hide() => gameObject.SetActive(false);

    // Slides this weapon from its rest position out to switchSlideOffset, e.g. down out of
    // view, before FirstPersonController hides it. Disables whatever IWeaponBob is on this
    // weapon (UIWeaponBob, PickupBob, etc.) for the duration so its per-frame bob doesn't fight
    // this tween for control of the same localPosition.
    public System.Collections.IEnumerator SlideOutRoutine()
    {
        if (_bob != null) _bob.enabled = false;

        Vector3 start = transform.localPosition;
        Vector3 end = _restPosition + switchSlideOffset;
        float elapsed = 0f;

        while (elapsed < switchSlideDuration)
        {
            elapsed += Time.deltaTime;
            float t = switchSlideCurve.Evaluate(Mathf.Clamp01(elapsed / switchSlideDuration));
            transform.localPosition = Vector3.Lerp(start, end, t);
            yield return null;
        }

        transform.localPosition = end;
    }

    // Slides this weapon from switchSlideOffset back to its rest position, after
    // FirstPersonController has already shown it. Re-enables the IWeaponBob once settled so it
    // resumes bobbing from the correct rest position instead of fighting this tween.
    public System.Collections.IEnumerator SlideInRoutine()
    {
        if (_bob != null) _bob.enabled = false;

        transform.localPosition = _restPosition + switchSlideOffset;
        Vector3 start = transform.localPosition;
        float elapsed = 0f;

        while (elapsed < switchSlideDuration)
        {
            elapsed += Time.deltaTime;
            float t = switchSlideCurve.Evaluate(Mathf.Clamp01(elapsed / switchSlideDuration));
            transform.localPosition = Vector3.Lerp(start, _restPosition, t);
            yield return null;
        }

        transform.localPosition = _restPosition;
        if (_bob != null) _bob.enabled = true;
    }

    // Lifts this weapon by offset (casting a special), holds it, and lowers it again, with its bob paused the
    // way the switch slides pause it. Real seconds, so slow motion doesn't drag it out.
    // tilt turns it as well, in degrees (positive is anticlockwise on screen); don't kick it while it's held.
    public System.Collections.IEnumerator RaiseRoutine(Vector3 offset, float up, float hold, float down, float tilt = 0f)
    {
        if (_bob != null) _bob.enabled = false;
        Vector3 start = transform.localPosition, high = _restPosition + offset;
        Quaternion rest = transform.localRotation, turned = rest * Quaternion.Euler(0f, 0f, tilt);
        for (float t = 0f; t < up; t += Time.unscaledDeltaTime)
        {
            float k = Mathf.Clamp01(t / up);
            float e = 1f - (1f - k) * (1f - k);
            transform.localPosition = Vector3.Lerp(start, high, e);
            if (tilt != 0f) transform.localRotation = Quaternion.Slerp(rest, turned, e);
            yield return null;
        }
        transform.localPosition = high;
        if (tilt != 0f) transform.localRotation = turned;
        yield return new WaitForSecondsRealtime(hold);
        for (float t = 0f; t < down; t += Time.unscaledDeltaTime)
        {
            float k = Mathf.Clamp01(t / down);
            float e = k * k * (3f - 2f * k);
            transform.localPosition = Vector3.Lerp(high, _restPosition, e);
            if (tilt != 0f) transform.localRotation = Quaternion.Slerp(turned, rest, e);
            yield return null;
        }
        transform.localPosition = _restPosition;
        if (tilt != 0f) transform.localRotation = rest;
        if (_bob != null) _bob.enabled = true;
    }

    // Resolves the tracer's spawn point: the real muzzlePoint transform when assigned, otherwise a camera-relative fallback offset.
    protected Vector3 GetMuzzlePosition()
    {
        if (muzzlePoint != null) return muzzlePoint.position;

        Transform cam = cameraTransform != null ? cameraTransform : Camera.main != null ? Camera.main.transform : null;
        return cam != null ? cam.TransformPoint(muzzleOffset) : transform.position;
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.yellow;
        Vector3 spawnPos = GetMuzzlePosition();
        if (cameraTransform != null) Gizmos.DrawLine(cameraTransform.position, spawnPos);
        Gizmos.DrawSphere(spawnPos, 0.05f);
    }

#if UNITY_EDITOR
    private void OnGUI()
    {
        if (!debugShowMuzzleOnScreen || !Application.isPlaying || cameraTransform == null) return;

        Camera cam = cameraTransform.GetComponent<Camera>();
        if (cam == null) return;

        Vector3 spawnPos = GetMuzzlePosition();
        Vector3 screenPos = cam.WorldToScreenPoint(spawnPos);
        if (screenPos.z <= 0f) return; // behind the camera

        float size = 12f;
        Rect rect = new Rect(screenPos.x - size / 2f, Screen.height - screenPos.y - size / 2f, size, size);
        GUI.color = Color.red;
        GUI.DrawTexture(rect, Texture2D.whiteTexture);
    }
#endif
}

