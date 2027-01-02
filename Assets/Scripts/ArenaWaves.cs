using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Sends enemies into one room in waves, for trying out fights. After the last wave it keeps repeating that one
/// with one more enemy each time. Goes on the Level object, beside LevelNav.
/// Steady mode is for trying out weapons instead: every wave is 1 to 3 enemies taken in turn from a shuffled
/// pool of the roster, so each kind comes round and it never gets harder.
/// </summary>
[RequireComponent(typeof(LevelNav))]
public class ArenaWaves : MonoBehaviour
{
    [System.Serializable]
    public struct Group
    {
        public GameObject enemy;
        [Min(1)] public int count;
    }

    [System.Serializable]
    public class Wave
    {
        public List<Group> groups = new List<Group>();
    }

    [SerializeField] private Room room;
    [Tooltip("For trying out weapons: small waves from the roster below that never escalate. Overrides the waves and Just This.")]
    [SerializeField] private bool steady = true;
    [Tooltip("Steady mode takes its enemies from these, each kind in turn in a shuffled order.")]
    [SerializeField] private List<GameObject> roster = new List<GameObject>();
    [SerializeField, Min(1)] private int steadyFewest = 1;
    [SerializeField, Min(1)] private int steadyMost = 3;
    [SerializeField] private List<Wave> waves = new List<Wave>();
    [Tooltip("For trying out one enemy: put it here and every wave is only that, in growing packs (1, 3, 5, 7...). Empty uses the waves above.")]
    [SerializeField] private GameObject justThis;
    [Tooltip("Only with Just This: every fourth enemy, starting with the first, is this one instead.")]
    [SerializeField] private GameObject mixedWith;
    [Tooltip("And every fourth, starting with the third, is this one.")]
    [SerializeField] private GameObject andWith;
    [Tooltip("Which wave to begin with, counted from 1.")]
    [SerializeField, Min(1)] private int startAt = 1;
    [SerializeField] private float pauseBetween = 3f;
    [Tooltip("Seconds between enemies of the same wave.")]
    [SerializeField] private float spawnGap = 0.35f;
    [Tooltip("How far from the player they appear.")]
    [SerializeField] private float spawnDistance = 14f;
    [SerializeField] private GameObject spawnEffect;
    [Tooltip("Appear after each wave, well away from the player so they don't seem to come out of the last enemy. Each one only comes back once it has been taken.")]
    [SerializeField] private List<GameObject> rewards = new List<GameObject>();

    private readonly List<Enemy> _alive = new List<Enemy>();
    private readonly List<GameObject> _pool = new List<GameObject>();
    private GameObject[] _left;
    private Transform _player;
    private int _wave;
    private string _text = "";

    private IEnumerator Start()
    {
        _player = GameObject.FindGameObjectWithTag("Player").transform;
        _left = new GameObject[rewards.Count];
        for (_wave = startAt; ; _wave++)
        {
            _text = $"Wave {_wave}";
            yield return new WaitForSeconds(pauseBetween);

            if (steady && roster.Count > 0)
            {
                int count = Random.Range(steadyFewest, Mathf.Max(steadyFewest, steadyMost) + 1);
                for (int i = 0; i < count; i++)
                {
                    Spawn(NextFromRoster());
                    yield return new WaitForSeconds(spawnGap);
                }
                yield return WaitForClear();
                Reward();
                continue;
            }

            Wave wave = justThis != null ? new Wave { groups = { new Group { enemy = justThis, count = _wave * 2 - 1 } } } : waves[Mathf.Min(_wave, waves.Count) - 1];
            for (int g = 0; g < wave.groups.Count; g++)
            {
                int extra = g == 0 && justThis == null ? Mathf.Max(0, _wave - waves.Count) : 0;
                for (int i = 0; i < wave.groups[g].count + extra; i++)
                {
                    Spawn(justThis != null && mixedWith != null && i % 4 == 0 ? mixedWith : justThis != null && andWith != null && i % 4 == 2 ? andWith : wave.groups[g].enemy);
                    yield return new WaitForSeconds(spawnGap);
                }
            }

            yield return WaitForClear();
            Reward();
        }
    }

    // A slime that splits leaves its wave with more to kill, not fewer.
    private void OnEnable() => SlimeSplit.Born += CountIn;
    private void OnDisable() => SlimeSplit.Born -= CountIn;
    private void CountIn(Enemy parent, Enemy child)
    {
        if (_alive.Contains(parent)) _alive.Add(child);
    }

    private IEnumerator WaitForClear()
    {
        while (_alive.Count > 0)
        {
            _alive.RemoveAll(e => e == null || e.IsDead);
            _text = $"Wave {_wave}: {_alive.Count} left";
            yield return null;
        }
    }

    // Each kind once, in a shuffled order, then again in a new order.
    private GameObject NextFromRoster()
    {
        if (_pool.Count == 0)
        {
            foreach (var e in roster) if (e != null) _pool.Add(e);
            for (int i = _pool.Count - 1; i > 0; i--)
            {
                int j = Random.Range(0, i + 1);
                (_pool[i], _pool[j]) = (_pool[j], _pool[i]);
            }
            if (_pool.Count == 0) return null;
        }
        var next = _pool[_pool.Count - 1];
        _pool.RemoveAt(_pool.Count - 1);
        return next;
    }

    private void Reward()
    {
        for (int i = 0; i < rewards.Count; i++)
        {
            if (_left[i] != null || !LevelNav.Current.TryFindSpot(room, _player.position, 13f, out Vector3 spot)) continue;
            Vector3 at = LootToss.FreeSpot(spot) + Vector3.up * rewards[i].transform.position.y;
            _left[i] = Instantiate(rewards[i], at, Quaternion.identity, transform);
            if (spawnEffect != null) Instantiate(spawnEffect, at, Quaternion.identity);
        }
    }

    private void Spawn(GameObject prefab)
    {
        if (prefab == null || !LevelNav.Current.TryFindSpot(room, _player.position, spawnDistance, out Vector3 spot)) return;
        GameObject go = Instantiate(prefab, spot + Vector3.up * prefab.transform.position.y, Quaternion.identity, transform);
        Physics.SyncTransforms(); // so the next one doesn't pick the same spot
        if (spawnEffect != null) Instantiate(spawnEffect, go.transform.position, Quaternion.identity);
        go.GetComponent<EnemyBrain>().Wake();
        _alive.Add(go.GetComponent<Enemy>());
    }

    // Top right, out of the HUD's way.
    private void OnGUI() => GUI.Label(new Rect(Screen.width - 210f, 8f, 200f, 24f), _text, new GUIStyle(GUI.skin.label) { alignment = TextAnchor.UpperRight });
}
