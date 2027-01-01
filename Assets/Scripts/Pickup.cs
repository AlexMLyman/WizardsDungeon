using System.Collections;
using UnityEngine;

// Requires a SpriteRenderer using the "Custom/PickupFlash" shader (see PickupFlash.shader) so
// FlashAndPopRoutine can drive its _FlashAmount property - any other sprite shader will just
// silently skip the white flash (lerp toward it has nothing to blend) but still scale/fade fine.
[RequireComponent(typeof(SpriteRenderer))]
[RequireComponent(typeof(Collider))]
public class Pickup : MonoBehaviour
{
    private enum State { Idle, Magnetized, Collected }

    [Header("Resources Granted")]
    [Tooltip("Health this pickup grants. 0 = doesn't affect health.")]
    [SerializeField] private float healthAmount = 0f;
    [Tooltip("Armor this pickup grants. 0 = doesn't affect armor.")]
    [SerializeField] private float armorAmount = 0f;
    [Tooltip("Mana this pickup grants. 0 = doesn't affect mana.")]
    [SerializeField] private float manaAmount = 0f;
    [Tooltip("Score this pickup grants. 0 = doesn't affect score.")]
    [SerializeField] private int scoreAmount = 0;
    [Tooltip("This is a key for a KeyDoor.")]
    [SerializeField] private bool isKey = false;
    [Tooltip("Which kind of key: gold for wooden key doors, metal for prison gates.")]
    [SerializeField] private KeyKind keyKind = KeyKind.Gold;
    [Tooltip("A special item (the scroll, for now): the player carries one, shown by this icon on the HUD. Empty for none.")]
    [SerializeField] private Sprite specialItem;
    [Tooltip("A potion grenade of this kind (a name in the player's PotionBag), or empty for none.")]
    [SerializeField] private string potion = "";

    [Tooltip("Stops poison. Left where it is if the player isn't poisoned and has nothing else to gain from it.")]
    [SerializeField] private bool curesPoison = false;
    [Tooltip("Seconds after picking it up in which the player can't be poisoned.")]
    [SerializeField] private float poisonImmunity = 0f;
    [Tooltip("Shown at the top of the screen when it's picked up (PixelHUD), or empty for nothing. For things that matter, like gear and keys.")]
    [SerializeField] private string hudMessage = "";

    // This object's own Collider doubles as the magnet-detection range - size it slightly
    // larger than the sprite. On entry the pickup flies to the player's camera instead of
    // being collected on the spot.
    [Header("Magnetic Snap")]
    [Tooltip("How long the fly-to-camera snap takes.")]
    [SerializeField] private float magnetDuration = 0.15f;
    [Tooltip("Eases the snap over its duration (0 = still at start position, 1 = at the target). An accelerating curve reads as a rapid 'suck'.")]
    [SerializeField] private AnimationCurve magnetCurve = AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);
    [Tooltip("How far in front of the camera (along its forward vector) the pickup flies to, rather than the exact camera position - flying all the way to the camera puts it past the near clip plane, which clips it out of view right as it should be flashing.")]
    [SerializeField] private float magnetTargetDistance = 0.75f;
    [Tooltip("Vertical offset (world up/down) added to the suck target, e.g. to aim it toward a HUD element instead of dead center.")]
    [SerializeField] private float magnetTargetVerticalOffset = 0f;

    [Header("Flash & Pop (on collect)")]
    [Tooltip("How long the scale-up/fade-out takes once the pickup actually reaches the player.")]
    [SerializeField] private float popDuration = 0.15f;
    [Tooltip("Scale multiplier reached by the end of the pop.")]
    [SerializeField] private float popScaleMultiplier = 1.5f;
    [Tooltip("If enabled, the sprite also flashes to Flash Color on collect. Requires the PickupFlash shader - see class comment.")]
    [SerializeField] private bool flash = true;
    [Tooltip("Color the sprite flashes to on collect. Only used if Flash is enabled.")]
    [SerializeField] private Color flashColor = Color.white;
    [Tooltip("Eases the scale-up and fade-out (0 = start, 1 = end). Kept as one curve so they stay synced.")]
    [SerializeField] private AnimationCurve popCurve = AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);

    [Header("Feedback")]
    [Tooltip("Optional: A particle effect to spawn when picked up.")]
    [SerializeField] private GameObject pickupEffect;
    [Tooltip("Optional: A sound to play when picked up.")]
    [SerializeField] private AudioClip pickupSound;

    private static readonly int FlashColorId = Shader.PropertyToID("_FlashColor");
    private static readonly int FlashAmountId = Shader.PropertyToID("_FlashAmount");

    private State _state = State.Idle;
    private SpriteRenderer _spriteRenderer;
    private Collider _collider;
    private PickupBob _bob;
    private MaterialPropertyBlock _propertyBlock;
    private Vector3 _baseScale;

    private void Awake()
    {
        _spriteRenderer = GetComponent<SpriteRenderer>();
        _collider = GetComponent<Collider>();
        _bob = GetComponent<PickupBob>();
        _propertyBlock = new MaterialPropertyBlock();
        _baseScale = transform.localScale;
    }

    private void OnTriggerEnter(Collider other)
    {
        if (_state != State.Idle) return;
        if (!other.CompareTag("Player")) return;

        PlayerStats playerStats = other.GetComponent<PlayerStats>();
        if (playerStats == null)
        {
            Debug.LogError("Player is missing PlayerStats script!");
            return;
        }

        // Bail before playing any animation at all if nothing this pickup grants has room
        // (e.g. standing next to a health pickup at full health) - otherwise the trigger keeps
        // re-entering as the collider gets disabled/re-enabled each pass and the suck animation
        // plays on a loop for a pickup that can never actually be collected.
        if (!CanCollect(playerStats)) return;

        _state = State.Magnetized;
        _collider.enabled = false;
        if (_bob != null) _bob.enabled = false;
        StartCoroutine(MagnetRoutine(playerStats));
    }

    private IEnumerator MagnetRoutine(PlayerStats playerStats)
    {
        Vector3 startPosition = transform.position;
        float elapsed = 0f;

        while (elapsed < magnetDuration)
        {
            elapsed += Time.deltaTime;
            float t = magnetCurve.Evaluate(Mathf.Clamp01(elapsed / magnetDuration));
            // Re-read the camera every frame (not just the target) since the player - and
            // therefore the camera - is very likely still moving during the snap.
            Vector3 targetPosition = startPosition;
            if (Camera.main != null)
            {
                Transform cam = Camera.main.transform;
                targetPosition = cam.position + cam.forward * magnetTargetDistance + Vector3.up * magnetTargetVerticalOffset;
            }
            transform.position = Vector3.Lerp(startPosition, targetPosition, t);
            yield return null;
        }

        if (GrantResources(playerStats))
        {
            _state = State.Collected;
            PlayFeedback();
            StartCoroutine(FlashAndPopRoutine());
        }
        else
        {
            // Everything this pickup grants was already full (e.g. health topped off mid-flight)
            // - put it back rather than destroying a pickup the player never actually benefited
            // from. Its own trigger won't re-fire until the player leaves and re-enters it.
            transform.position = startPosition;
            _state = State.Idle;
            _collider.enabled = true;
            if (_bob != null) _bob.enabled = true;
        }
    }

    private bool CanCollect(PlayerStats playerStats)
    {
        if (healthAmount > 0f && playerStats.HasRoomForHealth()) return true;
        if (armorAmount > 0f && playerStats.HasRoomForArmor()) return true;
        if (manaAmount > 0f && playerStats.HasRoomForMana()) return true;
        if (scoreAmount > 0 || isKey) return true;
        if (specialItem != null && playerStats.SpecialItem == null) return true;
        if (!string.IsNullOrEmpty(potion) && playerStats.TryGetComponent(out PotionBag bag) && bag.HasRoom(potion)) return true;
        if (curesPoison && playerStats.IsPoisoned) return true;
        return false;
    }

    private bool GrantResources(PlayerStats playerStats)
    {
        // Any combination of resources can be configured at once - each only applies (and only
        // counts toward the pickup being "used") if its amount is nonzero and PlayerStats
        // actually had room for it. E.g. a pickup worth both health and score still gets
        // collected for the score even if health happened to already be full.
        bool grantedAnything = false;

        if (healthAmount > 0f && playerStats.AddHealth(healthAmount)) grantedAnything = true;
        if (armorAmount > 0f && playerStats.AddArmor(armorAmount)) grantedAnything = true;
        if (manaAmount > 0f && playerStats.AddMana(manaAmount)) grantedAnything = true;
        if (scoreAmount > 0 && playerStats.AddScore(scoreAmount)) grantedAnything = true;

        if (!string.IsNullOrEmpty(potion) && playerStats.TryGetComponent(out PotionBag potions) && potions.Add(potion)) grantedAnything = true;

        if (isKey)
        {
            playerStats.AddKey(keyKind);
            grantedAnything = true;
        }

        if (specialItem != null && playerStats.SpecialItem == null)
        {
            playerStats.GiveSpecialItem(specialItem);
            grantedAnything = true;
        }

        // Last, because drinking it only to heal still protects the player for a moment.
        if (curesPoison && (grantedAnything || playerStats.IsPoisoned))
        {
            playerStats.CurePoison(poisonImmunity);
            grantedAnything = true;
        }

        if (grantedAnything && !string.IsNullOrEmpty(hudMessage)) PixelHUD.Message(hudMessage);
        return grantedAnything;
    }

    private IEnumerator FlashAndPopRoutine()
    {
        // Snap to the un-bobbed base scale first - the bob was disabled the instant this pickup
        // was magnetized, so it could otherwise be frozen mid-squash instead of a clean 1x.
        transform.localScale = _baseScale;
        Vector3 endScale = _baseScale * popScaleMultiplier;
        Color startColor = _spriteRenderer.color;

        if (flash)
        {
            _propertyBlock.SetColor(FlashColorId, flashColor);
            _propertyBlock.SetFloat(FlashAmountId, 1f);
            _spriteRenderer.SetPropertyBlock(_propertyBlock);
        }

        float elapsed = 0f;
        while (elapsed < popDuration)
        {
            elapsed += Time.deltaTime;
            float t = popCurve.Evaluate(Mathf.Clamp01(elapsed / popDuration));

            transform.localScale = Vector3.Lerp(_baseScale, endScale, t);

            Color c = startColor;
            c.a = Mathf.Lerp(startColor.a, 0f, t);
            _spriteRenderer.color = c;

            yield return null;
        }

        Destroy(gameObject);
    }

    private void PlayFeedback()
    {
        // Spawn particle effect if one is assigned
        if (pickupEffect != null)
        {
            Instantiate(pickupEffect, transform.position, Quaternion.identity);
        }

        // Play sound effect if one is assigned
        if (pickupSound != null)
        {
            // PlayClipAtPoint creates a temporary AudioSource that cleans itself up
            AudioSource.PlayClipAtPoint(pickupSound, transform.position);
        }
    }
}
