using System.Collections;
using UnityEngine;

/// <summary>
/// A door or gate filling one doorway: something solid that slides out of the way, or a wall of magic that
/// breaks up. LevelNav
/// treats the doorway as a wall while it's shut. What opens it is up to another script: KeyDoor, or the
/// LockedRoom it belongs to.
/// </summary>
public class Door : MonoBehaviour
{
    [Tooltip("The part that moves. Its collider should be on it, on the Environment layer.")]
    [SerializeField] private Transform leaf;
    [Tooltip("Where it goes when open, from where it starts.")]
    [SerializeField] private Vector3 openOffset;
    [SerializeField, Min(0.01f)] private float openTime = 0.5f;
    [SerializeField, Min(0.01f)] private float shutTime = 0.12f;
    [SerializeField] private bool startsOpen;

    [Header("Magic barrier (optional)")]
    [Tooltip("On: shows the barrier, which breaks up instead of moving. Off: shows the bars, which slide.")]
    [SerializeField] private bool magic;
    [SerializeField] private Renderer bars;
    [Tooltip("Uses the MagicBarrier shader.")]
    [SerializeField] private Renderer barrier;
    [Tooltip("Goes out with the barrier.")]
    [SerializeField] private GameObject barrierGlow;

    private static readonly int LeftId = Shader.PropertyToID("_Left");
    private MaterialPropertyBlock _block;
    private bool IsMagic => magic && barrier != null;

    public bool IsShut { get; private set; }

    private Vector3 _shutPosition;
    private Collider _collider;
    private float _open; // 0 shut, 1 open
    private Vector3 _doorway;

    private void Awake()
    {
        _shutPosition = leaf.localPosition;
        _collider = leaf.GetComponentInChildren<Collider>();
        _doorway = transform.position;
        _open = startsOpen ? 1f : 0f;
        Pose(_open);
    }

    private void OnValidate()
    {
        if (bars != null) bars.enabled = !IsMagic;
        if (barrier != null) barrier.enabled = IsMagic;
    }

    /// <summary>For gates placed by code, before play or straight after being created.</summary>
    public void SetStartsOpen(bool open)
    {
        startsOpen = open;
        if (_collider != null) Pose(open ? 1f : 0f);
    }

    private void Start() => SetShut(!startsOpen); // after LevelNav has read the level

    private void OnDestroy()
    {
        if (LevelNav.Current != null) LevelNav.Current.SetShut(_doorway, false);
    }

    public void Open() => Move(false);
    public void Shut() => Move(true);

    private void Move(bool shut)
    {
        if (shut == IsShut) return;
        SetShut(shut);
        StopAllCoroutines();
        StartCoroutine(MoveTo(shut ? 0f : 1f, shut ? shutTime : openTime));
    }

    private void SetShut(bool shut)
    {
        IsShut = shut;
        _collider.enabled = shut; // solid at once, so nobody slips through a closing gate
        if (LevelNav.Current != null) LevelNav.Current.SetShut(_doorway, shut);
    }

    private IEnumerator MoveTo(float target, float time)
    {
        float start = _open;
        for (float t = 0f; t < time; t += Time.deltaTime)
        {
            float k = t / time;
            // Drops shut faster and faster; opening starts quickly and eases off.
            float eased = target < 0.5f ? k * k : IsMagic ? k : 1f - (1f - k) * (1f - k);
            Pose(Mathf.Lerp(start, target, eased));
            yield return null;
        }
        Pose(target);
        if (target > 0.5f || IsMagic) yield break;

        // Lands with a bounce.
        for (float t = 0f; t < 0.2f; t += Time.deltaTime)
        {
            Pose(Mathf.Abs(Mathf.Sin(t / 0.2f * Mathf.PI * 2f)) * (1f - t / 0.2f) * 0.05f);
            yield return null;
        }
        Pose(0f);
    }

    /// <summary>Shakes it without opening it.</summary>
    public void Rattle()
    {
        StopAllCoroutines();
        StartCoroutine(RattleRoutine());
    }

    private IEnumerator RattleRoutine()
    {
        for (float t = 0f; t < 0.3f; t += Time.deltaTime)
        {
            Pose(0f);
            leaf.localPosition += Vector3.right * (Mathf.Sin(t * 70f) * 0.05f * (1f - t / 0.3f));
            yield return null;
        }
        Pose(0f);
    }

    private void Pose(float open)
    {
        _open = open;
        if (IsMagic)
        {
            barrier.enabled = open < 1f;
            if (barrierGlow != null) barrierGlow.SetActive(open < 0.6f);
            _block ??= new MaterialPropertyBlock();
            _block.SetFloat(LeftId, 1f - open);
            barrier.SetPropertyBlock(_block);
            return;
        }
        leaf.localPosition = _shutPosition + openOffset * open;
    }
}
