using UnityEngine;

/// <summary>
/// The electric bomb launcher: lobs an ElectricBomb that splats on the first thing it touches and then
/// throws arcs around (see ElectricBomb). Held in both hands, pointing forward. A crackling ball sits in
/// the staff's head; it leaves as the bomb and forms again from nothing while the bomb crackles. The staff
/// can fire again only as the last bomb's fade finishes (Ready Early before it's gone); Fire Rate is just the
/// shortest time between shots.
/// Weapon Damage and Impact Force are the whoosh's: what every enemy it reaches takes, once. The small zaps after
/// it are set on the bomb prefab.
/// (Hold-to-charge, fire-on-release was tried on 2026-12-22 and dropped.)
/// </summary>
public class BombLauncher : Weapon
{
    [Header("Electric Bomb")]
    [SerializeField] private ElectricBomb bombPrefab;
    [Tooltip("Speed along the aim, m/s.")]
    [SerializeField] private float launchSpeed = 16f;
    [Tooltip("Extra upward speed, m/s, so it arcs like a grenade.")]
    [SerializeField] private float launchLift = 3f;
    [Tooltip("The crackling ball in the staff's head. Its scale in the scene is its size when ready.")]
    [SerializeField] private GameObject charge;
    [Tooltip("Seconds before the last bomb's fade finishes that the staff can fire again.")]
    [SerializeField] private float readyEarly = 0.15f;

    private Vector3 _chargeFull;
    private ElectricBolt _chargeBolt;
    private ElectricBomb _live;

    protected override bool CanFire() => _live == null || _live.TimeLeft <= readyEarly;

    public override float CooldownProgress => _live != null ? _live.Readiness(readyEarly) : base.CooldownProgress;

    private void Awake()
    {
        if (charge == null) return;
        _chargeFull = charge.transform.localScale;
        _chargeBolt = charge.GetComponent<ElectricBolt>();
    }

    protected override void Fire()
    {
        PlayFireEffects();
        float startSize = 0f;
        if (_chargeBolt != null && _chargeBolt.Renderer != null) startSize = _chargeBolt.Renderer.transform.lossyScale.x;
        if (bombPrefab == null) return;
        Vector3 velocity = cameraTransform.forward * launchSpeed + Vector3.up * launchLift;
        var bomb = Instantiate(bombPrefab, GetMuzzlePosition(), Quaternion.identity);
        _live = bomb;
        bomb.Launch(cameraTransform.position, velocity, _hittableMask, weaponDamage, impactForce, startSize);
    }

    private void Update()
    {
        if (charge == null) return;
        float t = CooldownProgress;
        float size = t * t * (3f - 2f * t);   // forms again from nothing while the bomb crackles
        bool show = size > 0.02f;
        if (charge.activeSelf != show) charge.SetActive(show);
        charge.transform.localScale = _chargeFull * size;
    }
}
