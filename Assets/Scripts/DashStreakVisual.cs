using System.Collections;
using UnityEngine;

// The dash's visual: a ring of small sprite "pieces" parented to the camera (same idiom this
// game already uses for weapon sprites - camera-relative Transform writes, not a Rigidbody, not
// a real UI canvas), so the ring sits in a fixed spot in view regardless of the player's position
// or rotation - a screen-locked burst rather than a world-space effect like
// PushbackShockwaveVisual. Reuses that script's "duplicate one template piece into a ring, lerp
// radius + fade over a curve" setup almost exactly.
//
// A direction-aware version of this (burst outward on forward dashes, converge inward on
// backward, sideways drift on strafes) was tried and rolled back per user request - not worth the
// fuss right now. Plain outward burst regardless of dash direction, same as this always was for a
// forward dash.
//
// Only one sprite needs to be assigned in the Inspector (pieceTemplate) - Awake duplicates it
// pieceCount times. No Billboard component on the clones: because this object (and therefore its
// children) is a child of the camera, a piece at local rotation identity already faces the camera
// by construction, so there's nothing to rotate per-frame.
[DisallowMultipleComponent]
public class DashStreakVisual : MonoBehaviour
{
    [Tooltip("Template sprite duplicated for each piece of the ring. Hidden itself once its clones are made - only the clones are ever shown.")]
    [SerializeField] private SpriteRenderer pieceTemplate;
    [Tooltip("How many pieces form the ring.")]
    [SerializeField] private int pieceCount = 16;
    [Tooltip("Local distance in front of the camera the ring sits at.")]
    [SerializeField] private float viewDistance = 1.5f;
    [Tooltip("Local radius each piece starts at (near screen center) before flying outward.")]
    [SerializeField] private float startRadius = 0.15f;
    [Tooltip("Local radius each piece travels to (near screen edge).")]
    [SerializeField] private float endRadius = 0.9f;
    [Tooltip("Eases each piece's travel and fade together (0 = start, 1 = end).")]
    [SerializeField] private AnimationCurve curve = AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);

    private Transform[] _pieces;
    private SpriteRenderer[] _pieceRenderers;
    private Color[] _baseColors;
    private Coroutine _routine;

    private void Awake()
    {
        _pieces = new Transform[pieceCount];
        _pieceRenderers = new SpriteRenderer[pieceCount];
        _baseColors = new Color[pieceCount];

        for (int i = 0; i < pieceCount; i++)
        {
            SpriteRenderer piece = Instantiate(pieceTemplate, transform);
            _pieces[i] = piece.transform;
            _pieceRenderers[i] = piece;
            _baseColors[i] = piece.color;
            piece.gameObject.SetActive(false);
        }

        // pieceTemplate may be a scene child (hide it, it's not one of the clones) or a raw
        // prefab asset dragged straight from the Project window (SetActive on a prefab asset,
        // as opposed to a scene instance of one, throws - guard with scene.IsValid()).
        if (pieceTemplate.gameObject.scene.IsValid())
        {
            pieceTemplate.gameObject.SetActive(false);
        }
    }

    public void Play(float duration)
    {
        if (_routine != null) StopCoroutine(_routine);
        _routine = StartCoroutine(BurstRoutine(duration));
    }

    private IEnumerator BurstRoutine(float duration)
    {
        for (int i = 0; i < pieceCount; i++)
        {
            _pieces[i].gameObject.SetActive(true);
        }

        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float t = curve.Evaluate(Mathf.Clamp01(elapsed / duration));
            float radius = Mathf.Lerp(startRadius, endRadius, t);

            for (int i = 0; i < pieceCount; i++)
            {
                float angle = (i / (float)pieceCount) * Mathf.PI * 2f;
                Vector2 dir = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                Vector2 pos = dir * radius;
                _pieces[i].localPosition = new Vector3(pos.x, pos.y, viewDistance);

                Color c = _baseColors[i];
                c.a = Mathf.Lerp(_baseColors[i].a, 0f, t);
                _pieceRenderers[i].color = c;
            }

            yield return null;
        }

        for (int i = 0; i < pieceCount; i++)
        {
            _pieces[i].gameObject.SetActive(false);
        }
    }
}
