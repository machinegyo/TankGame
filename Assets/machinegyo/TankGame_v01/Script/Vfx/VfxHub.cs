using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 演出の入口。ゲームロジックは「何が起きたか」だけを通知し、見た目はここで決める。
/// 例: VfxHub.Play(VfxKind.PrimaryFlash, muzzle.position, muzzle.rotation);
/// シーンに1つ置き、Inspectorで種類ごとのプレハブを登録する。
/// ※ MonoBehaviour なので、ファイル名は必ず VfxHub.cs にする。
/// </summary>
public class VfxHub : MonoBehaviour
{
    [System.Serializable]
    public class Entry
    {
        public VfxKind kind;
        public ParticleSystem prefab;
        [Min(1)] public int prewarm = 8;
        [Tooltip("最大同時数。超えたら一番古いものを再利用")]
        [Min(1)] public int maxCount = 32;
        [Tooltip("ループ設定などで終わらない場合の安全弁(秒)。超えたら発生を止める")]
        [Min(0.5f)] public float maxLifetime = 10f;
    }

    [SerializeField] private List<Entry> entries = new List<Entry>();

    private static VfxHub instance;
    private readonly Dictionary<VfxKind, Pool> pools = new Dictionary<VfxKind, Pool>();

    private class Pool
    {
        public readonly List<ParticleSystem> items = new List<ParticleSystem>();
        public int next;
        public Entry entry;
    }

    private void Awake()
    {
        if (instance != null && instance != this) { Destroy(gameObject); return; }
        instance = this;

        foreach (var e in entries)
        {
            if (e.prefab == null) continue;
            var pool = new Pool { entry = e };
            for (int i = 0; i < e.prewarm; i++) pool.items.Add(Create(e.prefab));
            pools[e.kind] = pool;
        }
    }

    private void OnDestroy()
    {
        if (instance == this) instance = null;
    }

    private ParticleSystem Create(ParticleSystem prefab)
    {
        var ps = Instantiate(prefab, transform);
        ps.gameObject.SetActive(false);
        return ps;
    }

    /// <summary>その場に1回再生する。親を渡すと追従する(排煙など)。</summary>
    public static ParticleSystem Play(VfxKind kind, Vector3 pos, Quaternion rot, Transform follow = null, float scale = 1f)
    {
        if (instance == null || !instance.pools.TryGetValue(kind, out var pool)) return null;

        ParticleSystem ps = null;
        // 空いているものを探す
        for (int i = 0; i < pool.items.Count; i++)
        {
            var c = pool.items[i];
            // 追従先の車両が破壊されると、親ごと消えてnullになる。作り直して穴を埋める
            if (c == null) { c = instance.Create(pool.entry.prefab); pool.items[i] = c; }
            if (!c.gameObject.activeSelf) { ps = c; break; }
        }
        // なければ増やす or 古いものを再利用
        if (ps == null)
        {
            if (pool.items.Count < pool.entry.maxCount)
            {
                ps = instance.Create(pool.entry.prefab);
                pool.items.Add(ps);
            }
            else
            {
                int idx = pool.next;
                pool.next = (pool.next + 1) % pool.items.Count;
                ps = pool.items[idx];
                if (ps == null) { ps = instance.Create(pool.entry.prefab); pool.items[idx] = ps; }
                else ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            }
        }

        var t = ps.transform;
        t.SetParent(follow != null ? follow : instance.transform, worldPositionStays: false);
        t.SetPositionAndRotation(pos, rot);
        t.localScale = Vector3.one * scale;
        ps.gameObject.SetActive(true);
        ps.Play(true);
        instance.StartCoroutine(instance.ReturnWhenDone(ps, pool.entry.maxLifetime));
        return ps;
    }

    private System.Collections.IEnumerator ReturnWhenDone(ParticleSystem ps, float maxLifetime)
    {
        // 子を含めて、再生が終わり、粒子が消えるまで待ってから非アクティブへ戻す
        float elapsed = 0f;
        bool stopped = false;
        while (ps != null && ps.IsAlive(true))
        {
            elapsed += Time.deltaTime;
            if (!stopped && elapsed >= maxLifetime)
            {
                stopped = true;    // ループ設定などで終わらないものは、新しい発生だけ止める
                ps.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            }
            yield return null;
        }
        if (ps == null) yield break;
        ps.gameObject.SetActive(false);
        ps.transform.SetParent(transform, false);
    }
}
