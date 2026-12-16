using System.Collections;
using UnityEngine;
using TMPro;

// Deliberately just a thin text-formatting layer with no references of its own to PlayerStats -
// wire its methods to PlayerStats' onHealthChanged/onManaChanged/onScoreChanged UnityEvents in
// the Inspector instead. Since the HUD layout isn't finalized, this keeps swapping which Text
// objects are hooked up (or adding more later) a pure Inspector change, no code edits needed.
public class PlayerStatsHUD : MonoBehaviour
{
    [Header("Text Targets (optional - leave empty to ignore)")]
    [SerializeField] private TMP_Text healthText;
    [SerializeField] private TMP_Text manaText;
    [SerializeField] private TMP_Text scoreText;

    [Tooltip("Shown while the player has a key.")]
    [SerializeField] private GameObject keyIcon;

    [Header("Format")]
    [Tooltip("If true, shows \"current/max\" (e.g. 75/100). If false, shows just the current value.")]
    [SerializeField] private bool showMaxValue = true;

    [Header("Losing Health")]
    [SerializeField] private Color hurtColor = Color.white;
    [Tooltip("How far the number shakes, in its own units.")]
    [SerializeField] private float hurtShake = 10f;
    [SerializeField] private float hurtTime = 0.35f;

    private float _lastHealth = float.MinValue;
    private Coroutine _hurt;
    private Color _healthColor;
    private Vector2 _healthPosition;

    // Wire to PlayerStats.onHealthChanged
    public void UpdateHealth(float current, float max)
    {
        if (healthText == null) return;
        healthText.text = showMaxValue ? $"{current:0}/{max:0}" : $"{current:0}";
        if (current < _lastHealth && isActiveAndEnabled)
        {
            if (_hurt != null) StopCoroutine(_hurt);
            else
            {
                _healthColor = healthText.color;
                _healthPosition = healthText.rectTransform.anchoredPosition;
            }
            _hurt = StartCoroutine(Hurt());
        }
        _lastHealth = current;
    }

    private IEnumerator Hurt()
    {
        for (float t = 0f; t < hurtTime; t += Time.deltaTime)
        {
            float left = 1f - t / hurtTime;
            healthText.color = Color.Lerp(_healthColor, hurtColor, left * 2f);
            healthText.rectTransform.anchoredPosition = _healthPosition + Random.insideUnitCircle * (hurtShake * left);
            yield return null;
        }
        healthText.color = _healthColor;
        healthText.rectTransform.anchoredPosition = _healthPosition;
        _hurt = null;
    }

    // Wire to PlayerStats.onManaChanged
    public void UpdateMana(float current, float max)
    {
        if (manaText == null) return;
        manaText.text = showMaxValue ? $"{current:0}/{max:0}" : $"{current:0}";
    }

    // Wire to PlayerStats.onKeysChanged
    public void UpdateKeys(int keys)
    {
        if (keyIcon != null) keyIcon.SetActive(keys > 0);
    }

    // Wire to PlayerStats.onScoreChanged
    public void UpdateScore(int score)
    {
        if (scoreText == null) return;
        scoreText.text = $"{score}";
    }
}
