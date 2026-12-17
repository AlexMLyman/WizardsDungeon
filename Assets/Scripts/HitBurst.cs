using UnityEngine;

/// <summary>
/// Where a shot lands: a few Kenney tiles shown one after another, starting near white, then in the
/// weapon's color, then dim. Removes itself when the last one has been shown and any specks are gone.
/// </summary>
public class HitBurst : MonoBehaviour
{
    [SerializeField] private SpriteRenderer sprite;
    [SerializeField] private Sprite[] stages;
    [SerializeField] private Color color = Color.white;
    [Tooltip("How long all the stages take together, in seconds.")]
    [SerializeField] private float time = 0.25f;
    [Tooltip("How wide it is, in meters.")]
    [SerializeField] private float size = 1.25f;
    [Tooltip("Each one is up to this much bigger or smaller, so that several at once don't look stamped.")]
    [SerializeField, Range(0f, 0.5f)] private float sizeVariation = 0.1f;
    [Tooltip("Moves it this far towards the camera, so it doesn't sink into the wall or enemy it hit.")]
    [SerializeField] private float pullForward = 0.35f;

    [Tooltip("Stays this much longer after the last stage, for particles on the same prefab.")]
    [SerializeField] private float lingerTime;

    private float _age;

    private void Start()
    {
        transform.localScale = Vector3.one * (size * Random.Range(1f - sizeVariation, 1f + sizeVariation));
        // Quarter turns keep the pixels square to the screen.
        sprite.transform.localRotation = Quaternion.Euler(0f, 0f, 90f * Random.Range(0, 4));

        Camera cam = Camera.main;
        if (cam != null)
        {
            Vector3 toCamera = cam.transform.position - transform.position;
            transform.position += toCamera.normalized * Mathf.Min(pullForward, toCamera.magnitude * 0.5f);
        }
        Show(0);
    }

    private void Update()
    {
        _age += Time.deltaTime;
        int stage = (int)(_age / time * stages.Length);
        if (stage < stages.Length)
        {
            Show(stage);
            return;
        }
        sprite.enabled = false;
        enabled = false;
        Destroy(gameObject, lingerTime);
    }

    private void Show(int stage)
    {
        sprite.sprite = stages[stage];
        float through = stages.Length > 1 ? stage / (stages.Length - 1f) : 0f;
        Color c = through < 0.5f
            ? Color.Lerp(Color.Lerp(color, Color.white, 0.6f), color, through * 2f)
            : Color.Lerp(color, color * 0.6f, through * 2f - 1f);
        c.a = 1f;
        sprite.color = c;
    }
}
