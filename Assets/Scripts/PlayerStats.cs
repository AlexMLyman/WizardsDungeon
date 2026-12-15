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
        _currentMana = 0;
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
        UpdateAllUI();
    }

    #region Damage Handling
    public void TakeDamage(float damageAmount, Vector3 hitPoint, Vector3 hitDirection, float force)
    {
        // Grants a brief, global damage immunity during the early part of a dash - the primary
        // way to avoid an enemy projectile is still spatial (don't be where it is), this is a
        // small safety net on top for a near-frame-perfect dash timed right as a hit would land.
        if (_controller != null && _controller.IsDashInvulnerable) return;

        float damageToHealth = damageAmount;

        if (_currentArmor > 0)
        {
            float absorbedDamage = damageAmount * armorAbsorptionRatio;
            absorbedDamage = Mathf.Min(absorbedDamage, _currentArmor);

            _currentArmor -= absorbedDamage;
            damageToHealth -= absorbedDamage;
        }

        _currentHealth -= damageToHealth;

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

    public bool ConsumeMana(float amount)
    {
        if (!HasEnoughMana(amount)) return false;

        _currentMana -= amount;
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
    private int _keys;

    public void AddKey() => SetKeys(_keys + 1);

    /// <summary>False if the player has no key.</summary>
    public bool UseKey()
    {
        if (_keys == 0) return false;
        SetKeys(_keys - 1);
        return true;
    }

    /// <summary>Keys don't carry over to another level.</summary>
    public void DropKeys() => SetKeys(0);

    private void SetKeys(int keys)
    {
        _keys = keys;
        onKeysChanged.Invoke(_keys);
    }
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