using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Opens when the player walks up and throws out its contents, once. It can't be broken until it's
/// open and empty. Needs a trigger on this object, off the
/// Environment layer so it doesn't stop shots, and a solid collider on a child.
/// </summary>
[RequireComponent(typeof(Breakable))]
public class Chest : MonoBehaviour
{
    [SerializeField] private SpriteRenderer sprite;
    [SerializeField] private Sprite openSprite;
    [Tooltip("Everything in here comes out, one after another.")]
    [SerializeField] private List<GameObject> contents = new List<GameObject>();
    [Tooltip("The chance it also holds one good magic item, picked from Bonus (Alex, 2027-01-01: chests are mostly gold, " +
             "sometimes with a grenade or, later, a special item; the coins always come too).")]
    [SerializeField, Range(0f, 1f)] private float bonusChance = 0.3f;
    [Tooltip("One of these is picked at random. List one twice to make it twice as likely.")]
    [SerializeField] private List<GameObject> bonus = new List<GameObject>();
    [SerializeField] private float throwDistance = 1.7f;
    [Tooltip("Loot lands to the left and right of the player, between these angles from straight ahead. " +
             "Anything thrown straight at the camera fills the screen.")]
    [SerializeField, Range(0f, 180f)] private float nearestAngle = 45f;
    [SerializeField, Range(0f, 180f)] private float widestAngle = 110f;

    private bool _opened;
    private Vector3 _scale, _position;
    private Breakable _breakable;

    private void Awake()
    {
        _scale = sprite.transform.localScale;
        _position = sprite.transform.localPosition;
        _breakable = GetComponent<Breakable>();
        _breakable.enabled = false;
    }

    private void OnTriggerEnter(Collider other)
    {
        if (_opened || !other.TryGetComponent<PlayerStats>(out _)) return;
        _opened = true;
        StartCoroutine(Open(other.transform));
    }

    private IEnumerator Open(Transform player)
    {
        yield return Squash(0.12f, 1.15f, 0.75f); // crouch, then burst open
        sprite.sprite = openSprite;

        Vector3 towards = player.position - transform.position;
        towards.y = 0f;
        Vector3 from = sprite.bounds.center;
        StartCoroutine(Squash(0.22f, 0.85f, 1.3f));
        var loot = new List<GameObject>(contents);
        // The bonus comes out in the middle of the coins, so it lands near straight ahead.
        if (bonus.Count > 0 && Random.value < bonusChance) loot.Insert(0, bonus[Random.Range(0, bonus.Count)]);
        for (int i = 0; i < loot.Count; i++)
        {
            // Alternates between the two sides, working outwards.
            float along = loot.Count > 1 ? i / (loot.Count - 1f) : 0f;
            float angle = Mathf.Lerp(nearestAngle, widestAngle, along) * (i % 2 == 0 ? 1f : -1f);
            LootToss.Throw(loot[i], from, Quaternion.Euler(0f, angle, 0f) * towards.normalized,
                throwDistance * Random.Range(0.85f, 1.15f), transform.parent);
            yield return new WaitForSeconds(0.05f);
        }
        _breakable.enabled = true; // only now, or breaking it early would lose whatever was still inside
    }

    // Goes to the given width and height and back, with the bottom staying on the floor.
    private IEnumerator Squash(float time, float width, float height)
    {
        Transform t = sprite.transform;
        for (float age = 0f; age < time; age += Time.deltaTime)
        {
            float k = Mathf.Sin(age / time * Mathf.PI);
            float tall = Mathf.Lerp(1f, height, k);
            t.localScale = new Vector3(_scale.x * Mathf.Lerp(1f, width, k), _scale.y * tall, _scale.z);
            t.localPosition = new Vector3(_position.x, _position.y * tall, _position.z);
            yield return null;
        }
        t.localScale = _scale;
        t.localPosition = _position;
    }
}
