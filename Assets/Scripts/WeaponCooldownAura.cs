using UnityEngine;

// Lives on the weapon GameObject alongside Weapon/Shotgun/etc., driving a glowing aura sprite
// (e.g. a glow behind a spellbook) that grows from Aura Start Scale up to Aura End Scale - and
// fades in alpha alongside it - as Weapon.CooldownProgress goes from 0 (just fired) to 1
// (ready), so the player can read "is this ready yet" at a glance instead of watching a timer.
public class WeaponCooldownAura : MonoBehaviour
{
    [Header("References")]
    [Tooltip("The aura sprite to animate - typically a separate sprite behind the weapon's own, not the weapon's own SpriteRenderer. Defaults to a SpriteRenderer on this GameObject if left empty.")]
    [SerializeField] private SpriteRenderer auraSprite;
    [Tooltip("The weapon whose cooldown drives this aura. Defaults to a Weapon on this GameObject if left empty.")]
    [SerializeField] private Weapon weapon;

    [Header("Scale")]
    [Tooltip("Scale (relative to the aura sprite's own authored scale) right after firing.")]
    [SerializeField] private float auraStartScale = 0.6f;
    [Tooltip("Scale once the weapon is ready to fire again.")]
    [SerializeField] private float auraEndScale = 1f;

    [Header("Alpha")]
    [Tooltip("Alpha right after firing.")]
    [SerializeField] private float auraStartAlpha = 0f;
    [Tooltip("Alpha once the weapon is ready to fire again.")]
    [SerializeField] private float auraEndAlpha = 1f;

    [Header("Growth Curve")]
    [Tooltip("Maps cooldown progress (0 = just fired, 1 = ready) to how far along the start->end scale/alpha blend to show. Defaults to linear - bias it toward the end if you want the aura to stay subtle until just before it's ready.")]
    [SerializeField] private AnimationCurve growthCurve = AnimationCurve.Linear(0f, 0f, 1f, 1f);

    private Vector3 _auraBaseScale;

    private void Awake()
    {
        if (auraSprite == null) auraSprite = GetComponent<SpriteRenderer>();
        if (weapon == null) weapon = GetComponent<Weapon>();
        if (auraSprite != null) _auraBaseScale = auraSprite.transform.localScale;
    }

    private void Update()
    {
        if (auraSprite == null || weapon == null) return;

        float t = growthCurve.Evaluate(weapon.CooldownProgress);

        auraSprite.transform.localScale = _auraBaseScale * Mathf.Lerp(auraStartScale, auraEndScale, t);

        Color c = auraSprite.color;
        c.a = Mathf.Lerp(auraStartAlpha, auraEndAlpha, t);
        auraSprite.color = c;
    }
}
