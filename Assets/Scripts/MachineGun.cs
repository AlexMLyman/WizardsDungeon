using UnityEngine;

// Fires automatically while held (set Is Automatic on the base Weapon to true), but caps how
// many rounds can fire in one continuous trigger hold - once Max Continuous Rounds is reached
// it overheats and forces a cooldown (Reload Duration) before it can fire again, regardless of
// whether the trigger is still held or released and re-pressed. Releasing the trigger early
// (before overheating) still resets the round counter for free, same as before - only actually
// hitting the cap costs the cooldown.
public class MachineGun : Weapon
{
    [Header("Continuous Fire Limit")]
    [Tooltip("Max rounds that can fire in one continuous trigger hold before it overheats.")]
    [SerializeField] private int maxContinuousRounds = 30;
    [Tooltip("How long the weapon must cool down after overheating before it can fire again.")]
    [SerializeField] private float reloadDuration = 1.5f;

    private int _roundsFiredThisHold;
    private float _reloadTimer;
    private bool _isReloading;

    public override void Tick(bool isAttacking, bool wasAttackingLastFrame, Vector2 lookInput, bool isAiming)
    {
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
        return !_isReloading && base.CanFire();
    }

    protected override void Fire()
    {
        base.Fire();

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
    public override float CooldownProgress => _isReloading ? Mathf.Clamp01(1f - _reloadTimer / reloadDuration) : base.CooldownProgress;
}
