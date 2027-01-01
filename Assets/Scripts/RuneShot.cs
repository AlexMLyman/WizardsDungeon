using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The book's shot (Alex, 2026-12-27, look B): one of the 24 Elder Futhark runes, gold for now, with a one-pixel
/// dark outline so it can't get lost on busy backgrounds. Its strokes crackle (a couple of pixels flash white)
/// and it sheds embers behind it (a ShotTrail on the same object). It faces the camera and never spins, so the
/// rune stays readable.
///
/// Which rune (Alex, 2026-12-18): at random, no repeat within about 12 shots, and the runes that look like
/// English letters kept apart, so a burst never spells something by accident.
/// </summary>
public class RuneShot : MonoBehaviour
{
    [Tooltip("The sprite that shows the rune.")]
    [SerializeField] private SpriteRenderer sprite;
    [Tooltip("book_runes.png sliced: 3 crackle frames for each rune in turn (rune 0 frames 0-2, rune 1 frames 0-2, ...), in the order of the runes mockup (Fehu first).")]
    [SerializeField] private Sprite[] frames;
    [Tooltip("Crackle frames a second.")]
    [SerializeField] private float framesPerSecond = 12f;

    [Header("Hit (being tried, 2026-12-27)")]
    [Tooltip("What happens where it lands. In the editor, H cycles every rune's hit through them in Play mode.")]
    [SerializeField] private HitLook hitLook = HitLook.Spark;
    [Tooltip("book_rune_strokes.png sliced: each rune's pieces (stroke_RR_K) and its white flash (flash_RR).")]
    [SerializeField] private Sprite[] pieces;
    [Tooltip("The old hit: bouncing specks (BookHit).")]
    [SerializeField] private GameObject specksHit;
    [Tooltip("Stamp: the layers it stamps onto (still walls and floors). On anything else it pops instead.")]
    [SerializeField] private LayerMask stampOn = 1 << 3;   // Environment

    public enum HitLook { Specks, Shatter, Pop, Stamp, PopStamp, Spark }
    private static int _tryHit = -1;
    private static float _labelUntil;
    private static string _label = "";
    private static HitLook _defaultLook = HitLook.Spark;   // the prefab's, so H starts from it
    private HitLook Hit => _tryHit >= 0 ? (HitLook)_tryHit : hitLook;

    private const int FramesPerRune = 3;
    private const int NoRepeat = 12;         // no rune again within this many shots
    private const int LetterGap = 3;         // letter-like runes at least this many shots apart
    // Fehu, Uruz, Ansuz, Raido, Gebo, Wunjo, Hagalaz, Isa, Berkano, Ehwaz, Mannaz: read as F, n, F, R, X, P, N, I, B, M, M.
    private static readonly HashSet<int> LetterLike = new HashSet<int> { 0, 1, 3, 4, 6, 7, 8, 10, 17, 18, 19 };

    private static readonly List<int> Recent = new List<int>();
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetRecent() { Recent.Clear(); _tryHit = -1; _labelUntil = 0f; }

    private int _rune;
    private float _age;
    private int _phase;

    private float _startScale = 1f;

    private void Awake()
    {
        _startScale = Mathf.Max(0.0001f, transform.localScale.x);
        if (sprite == null) sprite = GetComponentInChildren<SpriteRenderer>();
        _defaultLook = hitLook;
        _rune = Pick();
        _phase = Random.Range(0, FramesPerRune);
        Show();
        var projectile = GetComponent<Projectile>();
        if (projectile != null) projectile.Arrived += OnArrived;
    }

    private void OnArrived(Vector3 start, Vector3 end)
    {
        Vector3 dir = end - start;
        if (Hit == HitLook.Specks)
        {
            if (specksHit != null) Instantiate(specksHit, end, Quaternion.LookRotation(dir.sqrMagnitude > 0f ? dir : Vector3.forward));
            return;
        }
        string id = _rune.ToString("00");
        var strokes = new List<Sprite>();
        Sprite flash = null;
        if (pieces != null)
            foreach (var p in pieces)
            {
                if (p == null) continue;
                if (p.name.StartsWith("stroke_" + id + "_")) strokes.Add(p);
                else if (p.name == "flash_" + id) flash = p;
            }
        float pixel = sprite != null ? sprite.transform.lossyScale.x / 16f : 0.03125f;
        // Pulled back off the surface a little, so nothing is drawn inside the wall.
        Vector3 at = end - (dir.sqrMagnitude > 0f ? dir.normalized : Vector3.zero) * 0.15f;
        // Stamp needs a still wall to press onto: find it, and its normal.
        Vector3 wall = Vector3.zero;
        // (Spark leaves a mark there too.)
        bool stamp = Hit == HitLook.Stamp || Hit == HitLook.PopStamp;
        if ((stamp || Hit == HitLook.Spark) && dir.sqrMagnitude > 0f
            && Physics.Raycast(end - dir.normalized * 0.5f, dir.normalized, out RaycastHit hit, 1f, ~0, QueryTriggerInteraction.Ignore)
            && (stampOn.value & (1 << hit.collider.gameObject.layer)) != 0 && hit.rigidbody == null && SurfaceMarks.Allowed(hit.collider))
        {
            wall = hit.normal;
            at = hit.point;
        }
        var look = Hit == HitLook.Pop ? RuneHit.Look.Pop : Hit == HitLook.Stamp ? RuneHit.Look.Stamp : Hit == HitLook.PopStamp ? RuneHit.Look.PopStamp : Hit == HitLook.Spark ? RuneHit.Look.Spark : RuneHit.Look.Shatter;
        RuneHit.Spawn(look, at, dir,
            frames != null && frames.Length > _rune * FramesPerRune ? frames[_rune * FramesPerRune] : null, flash ?? (sprite != null ? sprite.sprite : null),
            strokes.ToArray(), pixel, sprite != null ? sprite.sharedMaterial : null, gameObject.layer, wall, stampOn.value,
            // A special's bigger shots light up as they used to; ordinary ones are dimmer.
            Mathf.Min(1f, RuneHit.NormalLight * transform.localScale.x / _startScale));
    }

#if UNITY_EDITOR
    // H cycles the hit looks in Play mode (editor only), from a small helper that's always there,
    // so it works whether or not a rune is in the air.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void AddKey()
    {
        var go = new GameObject("RuneHitKey") { hideFlags = HideFlags.HideAndDontSave };
        DontDestroyOnLoad(go);
        go.AddComponent<RuneHitKey>();
    }

    private class RuneHitKey : MonoBehaviour
    {
        private void Update()
        {
            var keyboard = UnityEngine.InputSystem.Keyboard.current;
            if (keyboard == null) return;
            if (keyboard.jKey.wasPressedThisFrame)
            {
                RuneHit.FadeLook = (RuneHit.Fade)(((int)RuneHit.FadeLook + 1) % 3);
                _label = "Rune fade: " + RuneHit.FadeLook + "   (J for the next)";
                _labelUntil = Time.unscaledTime + 2f;
            }
            if (!keyboard.hKey.wasPressedThisFrame) return;
            int current = _tryHit < 0 ? (int)_defaultLook : _tryHit;
            _tryHit = (current + 1) % 6;
            _label = "Rune hit: " + (HitLook)_tryHit + "   (H for the next)";
            _labelUntil = Time.unscaledTime + 2f;
        }

        private void OnGUI()
        {
            if (Time.unscaledTime > _labelUntil) return;
            GUI.Label(new Rect(20, 44, 400, 30), _label);
        }
    }
#endif

    private void Update()
    {
        _age += Time.deltaTime;
        Show();
    }

    private void Show()
    {
        if (sprite == null || frames == null || frames.Length < FramesPerRune) return;
        int f = ((int)(_age * framesPerSecond) + _phase) % FramesPerRune;
        int i = _rune * FramesPerRune + f;
        if (i < frames.Length) sprite.sprite = frames[i];
    }

    private int Pick()
    {
        int count = frames != null ? frames.Length / FramesPerRune : 0;
        if (count <= 0) return 0;
        var options = new List<int>();
        for (int r = 0; r < count; r++)
        {
            if (Recent.Contains(r)) continue;
            if (LetterLike.Contains(r) && RecentLetter()) continue;
            options.Add(r);
        }
        if (options.Count == 0) for (int r = 0; r < count; r++) if (!Recent.Contains(r)) options.Add(r);
        if (options.Count == 0) options.Add(Random.Range(0, count));
        int pick = options[Random.Range(0, options.Count)];
        Recent.Add(pick);
        while (Recent.Count > Mathf.Min(NoRepeat, count - 1)) Recent.RemoveAt(0);
        return pick;
    }

    private static bool RecentLetter()
    {
        for (int k = Mathf.Max(0, Recent.Count - (LetterGap - 1)); k < Recent.Count; k++)
            if (LetterLike.Contains(Recent[k])) return true;
        return false;
    }
}
