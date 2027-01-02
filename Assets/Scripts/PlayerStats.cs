// PlayerStats.cs
using UnityEngine;
using UnityEngine.Events;

public class PlayerStats : MonoBehaviour, IDamageable
{
    [Header("Health")]
    [SerializeField] private float maxHealth = 100f;
    private float _currentHealth;

    [Header("Armor")]
    [SerializeField] private float maxArmor = 100f;
    [Tooltip("How much damage is absorbed by armor (0.5 = 50%).")]
    [Range(0f, 1f)]
    [SerializeField] private float armorAbsorptionRatio = 0.5f;
    private float _currentArmor;

    [Header("Mana")]
    [SerializeField] private float maxMana = 100f;
    [Tooltip("Mana granted per enemy kill, via GameEventManager.onEnemyKilled.")]
    [SerializeField] private float manaPerKill = 10f;
    [Tooltip("Test switch: mana is always full, so specials can be cast again and again.")]
    [SerializeField] private bool alwaysFullMana = true;   // on by default while specials are being tested (Alex, 2026-12-27)
    [Tooltip("Test switch: every weapon's special costs no mana. One switch for all of them (Alex, 2026-12-26).")]
    [SerializeField] private bool freeSpecials;
    private float _currentMana;

    [Header("Score")]
    private int _score;

    // --- UI Events ---
    public UnityEvent<float, float> onHealthChanged;
    public UnityEvent<float, float> onArmorChanged;
    public UnityEvent<float, float> onManaChanged;
    public UnityEvent<int> onScoreChanged;
    public UnityEvent<int> onKeysChanged;

    private FirstPersonController _controller;

    private void Awake()
    {
        _currentHealth = maxHealth;
        _currentArmor = 0;
        // Mana and score both start empty - mana is charged up toward special attacks rather
        // than starting full like health, and score is a pure accumulator.
        _currentMana = alwaysFullMana ? maxMana : 0;
        _score = 0;

        _controller = GetComponent<FirstPersonController>();
    }

    private void OnEnable()
    {
        GameEventManager.onEnemyKilled += HandleEnemyKilled;
    }

    private void OnDisable()
    {
        GameEventManager.onEnemyKilled -= HandleEnemyKilled;
    }

    private void HandleEnemyKilled()
    {
        AddMana(manaPerKill);
    }

    private void Start()
    {
        ScreenFeedback.SetHealth(_currentHealth / maxHealth);
        PushWave.Load();
        UpdateAllUI();
    }

#if UNITY_EDITOR
    // For trying poison and ice out until something in the game does them. Only in the editor.
    private void Update()
    {
        var keyboard = UnityEngine.InputSystem.Keyboard.current;
        if (keyboard != null && keyboard.pKey.wasPressedThisFrame) Poison(3f, 5);
        if (keyboard != null && keyboard.oKey.wasPressedThisFrame) Freeze(2.5f);
    }
#endif

    #region Damage Handling
    private const float PoisonInterval = 1f;
    private Coroutine _poison;
    private int _poisonHitsLeft;
    private float _poisonImmuneUntil = -99f;

    public bool IsPoisoned => _poison != null;

    // For the HUD.
    public float Health => _currentHealth;
    public float MaxHealth => maxHealth;
    public float Armor => _currentArmor;
    public float MaxArmor => maxArmor;
    public float Mana => _currentMana;
    public float MaxMana => maxMana;
    public int Score => _score;
    public int Keys => _keys;

    /// <summary>
    /// Hurts right away, then again every second. Poisoning the player again while it lasts starts the time over
    /// but doesn't add to it. It leaves at least 1 health: poison alone never kills.
    /// </summary>
    /// <param name="damage">Each time it hurts.</param>
    /// <param name="seconds">How long it lasts.</param>
    public void Poison(float damage, int seconds)
    {
        if (_controller != null && _controller.IsDashInvulnerable) return;
        if (Time.time < _poisonImmuneUntil) return;
        _poisonHitsLeft = Mathf.Max(_poisonHitsLeft, seconds);
        if (_poison == null) _poison = StartCoroutine(BePoisoned(damage));
    }

    private System.Collections.IEnumerator BePoisoned(float damage)
    {
        ScreenFeedback.SetPoisoned(true);
        HurtFromPoison(damage);
        while (_poisonHitsLeft > 0)
        {
            yield return new WaitForSeconds(PoisonInterval);
            _poisonHitsLeft--;
            HurtFromPoison(damage);
        }
        ScreenFeedback.SetPoisoned(false);
        _poison = null;
    }

    /// <summary>Freezes the player, unless they are dashing or were frozen just before.</summary>
    public void Freeze(float seconds)
    {
        if (_controller != null && !_controller.IsDashInvulnerable) _controller.Freeze(seconds);
    }

    /// <param name="immunity">Seconds in which the player can't be poisoned again.</param>
    public void CurePoison(float immunity)
    {
        _poisonImmuneUntil = Time.time + immunity;
        if (_poison == null) return;
        StopCoroutine(_poison);
        _poison = null;
        _poisonHitsLeft = 0;
        ScreenFeedback.SetPoisoned(false);
    }

    // Can't be dodged, and doesn't knock the camera.
    private void HurtFromPoison(float damage)
    {
        ScreenFeedback.Show(ScreenFeedback.Kind.Poison, 1f, Vector3.zero);
        LoseHealth(damage, 1f);
    }

    public void TakeDamage(float damageAmount, Vector3 hitPoint, Vector3 hitDirection, float force)
        => TakeDamage(damageAmount, hitDirection, ScreenFeedback.Kind.Hit);

    /// <param name="kind">How to show the player what hurt them.</param>
    public void TakeDamage(float damageAmount, Vector3 hitDirection, ScreenFeedback.Kind kind)
    {
        // Grants a brief, global damage immunity during the early part of a dash - the primary
        // way to avoid an enemy projectile is still spatial (don't be where it is), this is a
        // small safety net on top for a near-frame-perfect dash timed right as a hit would land.
        if (_controller != null && _controller.IsDashInvulnerable) return;

        if (damageAmount <= 0f) return;

        // Even a small hit has to be noticed.
        float strength = Mathf.Lerp(0.7f, 1f, damageAmount / (maxHealth * 0.25f));
        ScreenFeedback.Show(kind, strength, hitDirection);
        if (_controller != null)
        {
            _controller.KnockCamera(hitDirection, strength);
            _controller.ShakeFromHit(strength);
        }

        LoseHealth(damageAmount, 0f);
    }

    /// <param name="leave">It can't take health below this.</param>
    private void LoseHealth(float damageAmount, float leave)
    {
        float damageToHealth = damageAmount;

        if (_currentArmor > 0)
        {
            float absorbedDamage = damageAmount * armorAbsorptionRatio;
            absorbedDamage = Mathf.Min(absorbedDamage, _currentArmor);

            _currentArmor -= absorbedDamage;
            damageToHealth -= absorbedDamage;
        }

        if (leave > 0f) damageToHealth = Mathf.Clamp(_currentHealth - leave, 0f, damageToHealth);
        _currentHealth -= damageToHealth;
        ScreenFeedback.SetHealth(_currentHealth / maxHealth);

        onHealthChanged.Invoke(_currentHealth, maxHealth);
        onArmorChanged.Invoke(_currentArmor, maxArmor);

        if (_currentHealth <= 0)
        {
            Die();
        }
    }

    private void Die()
    {
        Debug.Log("Player has died.");
    }
    #endregion

    // --- NEWLY ADDED CODE --- //
    #region Resource Pickups
    // Non-mutating capacity checks, so a pickup can tell up front whether it'd actually grant
    // anything before playing a collect animation for a resource that's already full.
    public bool HasRoomForHealth() => _currentHealth < maxHealth;
    public bool HasRoomForArmor() => _currentArmor < maxArmor;
    public bool HasRoomForMana() => _currentMana < maxMana;

    /// <summary>
    /// Adds health to the player from a pickup.
    /// </summary>
    /// <returns>True if health was added, false if player was already at max health.</returns>
    public bool AddHealth(float amount)
    {
        if (_currentHealth >= maxHealth)
        {
            return false; // Cannot pick up, already at max
        }
        
        _currentHealth = Mathf.Min(_currentHealth + amount, maxHealth);
        ScreenFeedback.SetHealth(_currentHealth / maxHealth);
        onHealthChanged.Invoke(_currentHealth, maxHealth); // Update UI
        Debug.Log($"Health is now: {_currentHealth}/{maxHealth}");
        return true;
    }

    /// <summary>
    /// Adds armor to the player from a pickup.
    /// </summary>
    /// <returns>True if armor was added, false if player was already at max armor.</returns>
    public bool AddArmor(float amount)
    {
        if (_currentArmor >= maxArmor)
        {
            return false; // Cannot pick up, already at max
        }

        _currentArmor = Mathf.Min(_currentArmor + amount, maxArmor);
        onArmorChanged.Invoke(_currentArmor, maxArmor); // Update UI
        Debug.Log($"Armor is now: {_currentArmor}/{maxArmor}");
        return true;
    }

    #endregion

    #region Mana Management
    /// <summary>
    /// Adds mana to the player, from a kill or a pickup.
    /// </summary>
    /// <returns>True if mana was added, false if the player was already at max mana.</returns>
    public bool AddMana(float amount)
    {
        if (_currentMana >= maxMana)
        {
            return false; // Cannot pick up, already at max
        }

        _currentMana = Mathf.Min(_currentMana + amount, maxMana);
        onManaChanged.Invoke(_currentMana, maxMana); // Update UI
        return true;
    }

    public bool HasEnoughMana(float amount)
    {
        return _currentMana >= amount;
    }

    /// <summary>Pays for a special: free with the Free Specials test switch, otherwise its cost in mana. When it can't,
    /// notes the time, so the HUD can blink the mana bar's empty part (Alex, 2027-01-01).</summary>
    public bool SpendOnSpecial(float cost)
    {
        if (freeSpecials || ConsumeMana(cost)) return true;
        SpecialRefusedAt = Time.unscaledTime;
        return false;
    }

    /// <summary>When a special was last refused for want of mana (unscaled time).</summary>
    public float SpecialRefusedAt { get; private set; } = -10f;

    public bool ConsumeMana(float amount)
    {
        if (!HasEnoughMana(amount)) return false;

        if (!alwaysFullMana) _currentMana -= amount;
        onManaChanged.Invoke(_currentMana, maxMana); // Update UI
        return true;
    }
    #endregion

    #region Score
    /// <summary>
    /// Adds score from a pickup (gems, etc). No max - always succeeds.
    /// </summary>
    public bool AddScore(int amount)
    {
        _score += amount;
        onScoreChanged.Invoke(_score); // Update UI
        return true;
    }
    #endregion

    #region Keys
    // One count per kind of key (Alex, 2026-12-31): gold keys open wooden key doors, metal keys open prison gates.
    private int _keys;
    private readonly int[] _keysByKind = new int[System.Enum.GetValues(typeof(KeyKind)).Length];

    public int KeyCount(KeyKind kind) => _keysByKind[(int)kind];

    public void AddKey(KeyKind kind = KeyKind.Gold) { _keysByKind[(int)kind]++; SetKeys(_keys + 1); }

    /// <summary>False if the player has no key of this kind.</summary>
    public bool UseKey(KeyKind kind = KeyKind.Gold)
    {
        if (_keysByKind[(int)kind] == 0) return false;
        _keysByKind[(int)kind]--;
        SetKeys(_keys - 1);
        return true;
    }

    /// <summary>Keys don't carry over to another level.</summary>
    public void DropKeys() { System.Array.Clear(_keysByKind, 0, _keysByKind.Length); SetKeys(0); }

    private void SetKeys(int keys)
    {
        _keys = keys;
        onKeysChanged.Invoke(_keys);
    }
    #endregion

    #region Special item
    /// <summary>The one special item carried (a scroll, for now), shown on the HUD by its icon; null for none.
    /// What it does isn't decided yet (Alex, 2026-12-31).</summary>
    public Sprite SpecialItem { get; private set; }
    public void GiveSpecialItem(Sprite icon) => SpecialItem = icon;
    public void UseSpecialItem() => SpecialItem = null;
    #endregion

    public void UpdateAllUI()
    {
        onKeysChanged.Invoke(_keys);
        onHealthChanged.Invoke(_currentHealth, maxHealth);
        onArmorChanged.Invoke(_currentArmor, maxArmor);
        onManaChanged.Invoke(_currentMana, maxMana);
        onScoreChanged.Invoke(_score);
    }
}

/// <summary>Kinds of key: each kind of key door takes its own.</summary>
public enum KeyKind { Gold, Metal }
