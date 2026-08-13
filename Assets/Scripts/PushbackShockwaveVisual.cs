using System.Collections;
using UnityEngine;

// The pushback's visual: a ring of small sprite "pieces" that start close to the player and fly
// straight outward together, fading out as they go - a shockwave made of discrete motes rather
// than a single scaling decal (the decal approach - PushbackRingVisual, now deleted - didn't
// render visibly and wasn't the right shape for this anyway, per explicit user direction).
//
// Only one sprite needs to be assigned in the Inspector (pieceTemplate) - Awake duplicates it
// pieceCount times and arranges the clones evenly around a circle, so there's no need to hand-
// place a dozen child objects. Each clone gets a Billboard component so it faces the camera the
// same way every other sprite in the game does (pickups, enemies, weapons) - deliberately not a
// flat ground decal.
[DisallowMultipleComponent]
public class PushbackShockwaveVisual : MonoBehaviour
{
    [Tooltip("Template sprite duplicated for each piece of the shockwave ring. Hidden itself once its clones are made - only the clones are ever shown.")]
    [SerializeField] private SpriteRenderer pieceTemplate;
    [Tooltip("How many pieces form the ring.")]
    [SerializeField] private int pieceCount = 12;
    [Tooltip("Radius each piece starts at (small, near the player's center) before flying outward.")]
    [SerializeField] private float startRadius = 0.3f;
    [Tooltip("Height above the player's feet the ring flies out at.")]
    [SerializeField] private float ringHeight = 1f;
    [Tooltip("Eases each piece's outward travel and fade together (0 = start, 1 = end).")]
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
            if (piece.GetComponent<Billboard>() == null)
            {
                piece.gameObject.AddComponent<Billboard>();
            }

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

    // radius: how far out the ring travels this burst (the same radius used for the actual
    // pushback hit-detection, so the visual always matches the real AoE).
    // duration: how long the burst takes.
    public void Play(float radius, float duration)
    {
        if (_routine != null) StopCoroutine(_routine);
        _routine = StartCoroutine(BurstRoutine(radius, duration));
    }

    private IEnumerator BurstRoutine(float radius, float duration)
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
            float currentRadius = Mathf.Lerp(startRadius, radius, t);

            for (int i = 0; i < pieceCount; i++)
            {
                float angle = (i / (float)pieceCount) * Mathf.PI * 2f;
                Vector3 direction = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                _pieces[i].localPosition = direction * currentRadius + Vector3.up * ringHeight;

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
