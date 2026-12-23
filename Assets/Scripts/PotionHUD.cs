using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Shows the potion that will be thrown next (PotionBag throws them oldest first) and how many potions are
/// carried in all. Hidden when there are none. A stand-in until the HUD is designed.
/// </summary>
public class PotionHUD : MonoBehaviour
{
    [SerializeField] private Image icon;
    [SerializeField] private TMP_Text count;

    private PotionBag _bag;

    private void Start()
    {
        _bag = FindAnyObjectByType<PotionBag>();
        if (_bag != null) _bag.Changed += Refresh;
        Refresh();
    }

    private void OnDestroy()
    {
        if (_bag != null) _bag.Changed -= Refresh;
    }

    private void Refresh()
    {
        var next = _bag != null ? _bag.Next : null;
        bool show = next != null;
        if (icon != null)
        {
            icon.gameObject.SetActive(show);
            if (show) icon.sprite = next.icon;
        }
        if (count != null)
        {
            count.gameObject.SetActive(show);
            if (show) count.text = _bag.Infinite ? "INF" : $"x{_bag.Count}";
        }
    }
}
