using UnityEngine;

/// <summary>
/// The dash's visual: streaks that fly past the camera opposite to the dash. Drawn by
/// DashStreaks.shader around whatever camera is rendering, so this object's position doesn't matter.
/// Played by FirstPersonController when a dash starts.
///
/// The streaks follow the view. A dash that is mostly forward or back, diagonals included, streams from
/// the middle of the screen, shifted slightly towards the dash. A mostly sideways dash streams across
/// from a point beyond the screen's edge. With the true angle the streaks met at a point on screen but
/// off to one side, which looked wrong.
/// </summary>
[DisallowMultipleComponent]
public class DashStreakVisual : MonoBehaviour
{
    private static readonly int DirId = Shader.PropertyToID("_DashDir");

    private const float AheadLimit = 50f;      // degrees; below this a dash counts as forward or back
    private const float AheadShift = 0.18f;    // share of the true angle shown; stays inside the clear circle
    private const float LeastSideways = 68f;   // degrees; just outside the view at the widest dash FOV
    private static readonly int TravelId = Shader.PropertyToID("_DashTravel");
    private static readonly int LengthId = Shader.PropertyToID("_DashLength");
    private static readonly int AmountId = Shader.PropertyToID("_DashAmount");

    [Tooltip("Uses the Custom/DashStreaks shader. Color, width and the clear middle are set on it.")]
    [SerializeField] private Material material;
    [SerializeField, Range(8, 400)] private int count = 110;
    [Tooltip("How fast the streaks pass, in meters per second. The dash itself moves at about 35.")]
    [SerializeField] private float speed = 32f;
    [Tooltip("Longest streak, in meters.")]
    [SerializeField] private float length = 2.6f;
    [Tooltip("Streak length over the dash, from its start (0) to its end (1).")]
    [SerializeField] private AnimationCurve lengthCurve = new AnimationCurve(
        new Keyframe(0f, 0.35f), new Keyframe(0.2f, 1f), new Keyframe(0.6f, 0.9f), new Keyframe(1f, 0.15f));
    [Tooltip("Share of the streaks showing over the dash. They drop out one by one, they don't fade.")]
    [SerializeField] private AnimationCurve amountCurve = new AnimationCurve(
        new Keyframe(0f, 0.6f), new Keyframe(0.12f, 1f), new Keyframe(0.55f, 0.9f), new Keyframe(1f, 0f));

    private Mesh _mesh;
    private MaterialPropertyBlock _block;
    private float _elapsed, _duration, _travel, _strength;
    private bool _measured;

    private void Awake()
    {
        _block = new MaterialPropertyBlock();
        _mesh = BuildMesh(count);
        enabled = false; // only runs during a dash
    }

    private void OnDestroy() => Destroy(_mesh);

    /// <param name="direction">World-space dash direction, horizontal.</param>
    public void Play(Vector3 direction, float duration)
    {
        Camera cam = Camera.main;
        if (material == null || cam == null || duration <= 0f) return;

        Vector3 local = Quaternion.Euler(0f, -cam.transform.eulerAngles.y, 0f) * direction;
        float angle = Mathf.Atan2(Mathf.Abs(local.x), Mathf.Abs(local.z)) * Mathf.Rad2Deg; // 0 ahead or back, 90 sideways
        angle = angle < AheadLimit
            ? angle * AheadShift
            : Mathf.Lerp(LeastSideways, 90f, (angle - AheadLimit) / (90f - AheadLimit));
        angle *= Mathf.Deg2Rad;
        _block.SetVector(DirId, new Vector4(Mathf.Sin(angle) * Mathf.Sign(local.x), Mathf.Cos(angle) * Mathf.Sign(local.z)));

        _duration = duration;
        _elapsed = 0f;
        _travel = Random.value * 100f; // so two dashes don't look the same
        _strength = 1f;
        _measured = false;
        enabled = true;
    }

    /// <summary>
    /// How much of the intended movement is really happening: 1 in the open, 0 against a wall.
    /// Call every physics step of the dash.
    /// </summary>
    public void SetMovement(float share)
    {
        // Straight to the value the first time, so dashing into a wall you're touching never flashes.
        _strength = _measured ? Mathf.Min(_strength, Mathf.Lerp(_strength, share, 0.6f)) : share;
        _measured = true;
    }

    private void LateUpdate()
    {
        float t = _elapsed / _duration;
        if (t >= 1f) { enabled = false; return; }

        _block.SetFloat(TravelId, _travel);
        _block.SetFloat(LengthId, length * lengthCurve.Evaluate(t) * Mathf.Lerp(0.4f, 1f, _strength));
        _block.SetFloat(AmountId, amountCurve.Evaluate(t) * _strength);
        var rp = new RenderParams(material)
        {
            layer = gameObject.layer, // not Weapon, so the streaks stay behind the weapon
            matProps = _block,
            worldBounds = new Bounds(transform.position, Vector3.one * 100f)
        };
        Graphics.RenderMesh(rp, _mesh, 0, Matrix4x4.identity);
        _elapsed += Time.deltaTime;
        _travel += Time.deltaTime * speed * Mathf.Lerp(0.4f, 1f, _strength);
    }

    // One quad per streak. The shader places them, so the vertices only say which corner they are.
    private static Mesh BuildMesh(int count)
    {
        var verts = new Vector3[count * 4];
        var seeds = new Vector4[count * 4];
        var tris = new int[count * 6];
        var random = new System.Random(1);
        for (int i = 0; i < count; i++)
        {
            int v = i * 4, t = i * 6;
            verts[v] = new Vector3(0f, -1f);
            verts[v + 1] = new Vector3(0f, 1f);
            verts[v + 2] = new Vector3(1f, 1f);
            verts[v + 3] = new Vector3(1f, -1f);
            var seed = new Vector4((float)random.NextDouble(), (float)random.NextDouble(),
                (float)random.NextDouble(), (float)random.NextDouble());
            for (int k = 0; k < 4; k++) seeds[v + k] = seed;
            tris[t] = v; tris[t + 1] = v + 1; tris[t + 2] = v + 2;
            tris[t + 3] = v; tris[t + 4] = v + 2; tris[t + 5] = v + 3;
        }
        var mesh = new Mesh { name = "Dash Streaks", hideFlags = HideFlags.HideAndDontSave };
        mesh.vertices = verts;
        mesh.SetUVs(0, seeds);
        mesh.triangles = tris;
        mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 100f);
        mesh.UploadMeshData(true);
        return mesh;
    }
}
