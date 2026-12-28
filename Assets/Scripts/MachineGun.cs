using UnityEngine;

// Fires automatically while held (set Is Automatic on the base Weapon to true), but caps how
// many rounds can fire in one continuous trigger hold - once Max Continuous Rounds is reached
// it overheats and forces a cooldown (Reload Duration) before it can fire again, regardless of
// whether the trigger is still held or released and re-pressed. Releasing the trigger early
// (before overheating) still resets the round counter for free, same as before - only actually
// hitting the cap costs the cooldown.
//
// Recharge (Alex, 2026-12-27, for the book): with Recharges ticked, the cap is instead a store of
// charge, Max Continuous Rounds shots, that each shot spends and that comes back over time once
// you stop firing. Letting go no longer refills it at once. Emptying it locks the weapon for
// Empty Lock seconds, then it recharges from nothing. It recharges while put away too: it counts
// the time since it last ran. BookRunes shows it as a ring of runes.
public class MachineGun : Weapon
{
    [Header("Continuous Fire Limit")]
    [Tooltip("Max rounds that can fire in one continuous trigger hold before it overheats.")]
    [SerializeField] private int maxContinuousRounds = 30;
    [Tooltip("How long the weapon must cool down after overheating before it can fire again.")]
    [SerializeField] private float reloadDuration = 1.5f;

    [Header("Recharge")]
    [Tooltip("Charge that comes back over time instead of resetting when you let go. See the note at the top.")]
    [SerializeField] private bool recharges = false;
    [Tooltip("Seconds after the last shot before charge starts coming back.")]
    [SerializeField] private float rechargeDelay = 0.2f;
    [Tooltip("Shots of charge back per second. Faster than it fires (10 a second), so it comes back quicker than it goes.")]
    [SerializeField] private float rechargePerSecond = 20f;
    [Tooltip("Seconds locked after emptying it, before it starts recharging.")]
    [SerializeField] private float emptyLock = 0.5f;

    private float _charge = -1f, _lastShot = -10f, _lastTick = -1f;

    /// <summary>Shots left, out of MaxCharge. Without Recharges, what's left of this hold.</summary>
    public float Charge => recharges ? (_charge < 0f ? maxContinuousRounds : _charge) : maxContinuousRounds - _roundsFiredThisHold;
    public int MaxCharge => maxContinuousRounds;
    /// <summary>Set by a special (RuneTorrent) that's firing the weapon itself: no ordinary shots meanwhile.</summary>
    public bool Held { get; set; }
    /// <summary>True while it's locked after emptying (or overheating).</summary>
    public bool Locked => _isReloading;

    private int _roundsFiredThisHold;
    private float _reloadTimer;
    private bool _isReloading;

    public override void Tick(bool isAttacking, bool wasAttackingLastFrame, Vector2 lookInput, bool isAiming)
    {
        if (recharges)
        {
            if (_charge < 0f) _charge = maxContinuousRounds;
            // Time since it last ran, not this frame's: while put away it isn't ticked, but still recharges.
            float dt = _lastTick < 0f ? 0f : Time.time - _lastTick;
            _lastTick = Time.time;
            if (_isReloading)
            {
                _reloadTimer -= dt;
                if (_reloadTimer <= 0f) { dt = -_reloadTimer; _isReloading = false; } else dt = 0f;
            }
            float since = Time.time - _lastShot - rechargeDelay;   // seconds of this gap that count
            if (!_isReloading && since > 0f)
                _charge = Mathf.Min(maxContinuousRounds, _charge + rechargePerSecond * Mathf.Min(dt, since));
            base.Tick(isAttacking, wasAttackingLastFrame, lookInput, isAiming);
            return;
        }
        if (_isReloading)
        {
            _reloadTimer -= Time.deltaTime;
            if (_reloadTimer <= 0f)
            {
                _isReloading = false;
                _roundsFiredThisHold = 0;
            }
        }
        else if (!isAttacking)
        {
            _roundsFiredThisHold = 0;
        }

        base.Tick(isAttacking, wasAttackingLastFrame, lookInput, isAiming);
    }

    protected override bool CanFire()
    {
        if (Held) return false;
        if (recharges && _charge >= 0f && _charge < 1f) return false;
        return !_isReloading && base.CanFire();
    }

    protected override void Fire()
    {
        base.Fire();

        if (recharges)
        {
            if (_charge < 0f) _charge = maxContinuousRounds;
            _charge -= 1f;
            _lastShot = Time.time;
            if (_charge < 1f) { _charge = 0f; _isReloading = true; _reloadTimer = emptyLock; }
            return;
        }

        _roundsFiredThisHold++;
        if (_roundsFiredThisHold >= maxContinuousRounds)
        {
            _isReloading = true;
            _reloadTimer = reloadDuration;
        }
    }

    // While reloading, report cooldown progress against the (much longer) reload timer instead
    // of the base fire-rate timer, so WeaponCooldownAura visibly shows the overheat recovering
    // instead of reading as instantly ready again.
    public override float CooldownProgress => _isReloading ? Mathf.Clamp01(1f - _reloadTimer / (recharges ? emptyLock : reloadDuration)) : base.CooldownProgress;
}
