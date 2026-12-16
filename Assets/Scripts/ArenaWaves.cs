using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Sends enemies into one room in waves, for trying out fights. After the last wave it keeps repeating that one
/// with one more enemy each time. Goes on the Level object, beside LevelNav.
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

            while (_alive.Count > 0)
            {
                _alive.RemoveAll(e => e == null || e.IsDead);
                _text = $"Wave {_wave}: {_alive.Count} left";
                yield return null;
            }
            for (int i = 0; i < rewards.Count; i++)
            {
                if (_left[i] != null || !LevelNav.Current.TryFindSpot(room, _player.position, 13f, out Vector3 spot)) continue;
                Vector3 at = LootToss.FreeSpot(spot) + Vector3.up * rewards[i].transform.position.y;
                _left[i] = Instantiate(rewards[i], at, Quaternion.identity, transform);
                if (spawnEffect != null) Instantiate(spawnEffect, at, Quaternion.identity);
            }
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

    private void OnGUI() => GUI.Label(new Rect(10f, Screen.height - 26f, 300f, 24f), _text);
}
