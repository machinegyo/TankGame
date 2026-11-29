using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

// 標的の決定と、最後に見た位置の記憶。
// - 標的は、ここで1つに決めて、車長・砲手のVisionSensorへ配る
// - 標的を手放しても、最後に見た位置(LastKnown〜)は残る。捜索や待機はそれを使う
[RequireComponent(typeof(VisionSensor))]
public class TargetMemory : MonoBehaviour
{
    [Header("予測")]
    public float maxPredictionTime = 3f;     // 見失ってから、この秒数までは進行方向へ位置を進めて予測する
    public float velocitySmoothing = 0.2f;   // 速度の平滑化（0〜1、大きいほど新しい値を優先）

    [Header("標的の選択")]
    public float selectInterval = 1.5f;      // 標的を選び直す間隔(秒)。車両ごとに少しずらす
    public float lostReleaseTime = 4f;       // 標的がこの秒数見えなければ、標的を手放す(記憶は残る)
    [Range(0.1f, 1f)]
    public float switchDistanceRatio = 0.6f; // 今の標的が見えていても、見えている別の敵が、今の標的までの距離のこの割合より近ければ、乗り換える
    public int maxCandidates = 6;            // 選び直しのとき、視界を確認する敵の数(近い順)。多いほど重い
    public bool debugLog = false;

    public bool HasMemory { get; private set; }
    public Vector3 LastKnownCenter { get; private set; }    // 最後に見た「狙う点」(名前は中心のままだが、一部だけ見えていたときは、見えていた部分の重心)
    public Vector3 LastKnownVelocity { get; private set; }    // 水平方向のみ
    public float LastSeenTime { get; private set; } = -999f;
    public float TimeSinceSeen => Time.time - LastSeenTime;

    // 今の標的。手放したあとは null(記憶は残る)
    public VehicleIdentity CurrentTarget => currentTarget;

    // 自分と子のVisionSensorのうち、どれか1つでも目標が見えているか
    public bool AnySeeing => TryGetSeeingSensor(out _);

    private VisionSensor[] sensors;
    private VehicleIdentity myIdentity;
    private VehicleIdentity currentTarget;
    private TankController currentTank;
    private bool targetAssigned;             // 標的を設定中か(標的がDestroyされて null になったことを見分けるため)
    private float targetLastSeen;           // 今の標的を、最後に見た時刻(被弾などの外部報告では更新しない)
    private float nextSelectTime;
    private Vector3 prevCenter;
    private bool hasPrev;
    private float heightAbovePivot = 1.5f;    // 車体の中心が、基準位置(底面)よりどれだけ上か

    // 選び直し用の作業領域
    private readonly List<VehicleIdentity> candidates = new List<VehicleIdentity>();
    private readonly List<float> candidateDist = new List<float>();

    void Awake()
    {
        // 自分自身と、子オブジェクト（車長・砲手の目など）のセンサーを全部集める
        sensors = GetComponentsInChildren<VisionSensor>();
        myIdentity = GetComponent<VehicleIdentity>();
        nextSelectTime = Time.time + Random.Range(0f, 0.5f);
    }

    // 目標が見えているセンサーを1つ返す（先に見つかったもの）
    private bool TryGetSeeingSensor(out VisionSensor seeing)
    {
        seeing = null;
        if (sensors == null) return false;
        foreach (VisionSensor s in sensors)
        {
            if (s != null && s.canSee)
            {
                seeing = s;
                return true;
            }
        }
        return false;
    }

    void Update()
    {
        if (TryGetSeeingSensor(out VisionSensor sensor) && sensor.TryGetTargetCenter(out Vector3 center))
        {
            if (hasPrev && Time.deltaTime > 0f)
            {
                Vector3 v = (center - prevCenter) / Time.deltaTime;
                v.y = 0f;
                LastKnownVelocity = Vector3.Lerp(LastKnownVelocity, v, velocitySmoothing);
            }
            prevCenter = center;
            hasPrev = true;

            // 記憶する位置は、狙う点(中心が見えていれば中心、一部だけなら見えている点の重心)。
            // 速度は、見える部位で跳ばない、箱の中心から出している
            Vector3 aim = sensor.TryGetAimPoint(out Vector3 ap) ? ap : center;
            LastKnownCenter = aim;
            LastSeenTime = Time.time;
            targetLastSeen = Time.time;
            HasMemory = true;
            if (sensor.Target != null) heightAbovePivot = aim.y - sensor.Target.position.y;
        }
        else
        {
            hasPrev = false;    // 見失っている間は、次に見えたときに速度を計算し直す
        }

        UpdateTargeting();
    }

    // ---- 標的の選択 ----

    private void UpdateTargeting()
    {
        if (myIdentity == null) return;
        if (Time.time < nextSelectTime) return;
        nextSelectTime = Time.time + selectInterval * Random.Range(0.8f, 1.2f);

        // 標的が撃破された、または消えた(Destroyされた)なら、手放す
        if (targetAssigned && (currentTarget == null || (currentTank != null && currentTank.IsDead)))
        {
            SetTarget(null);
        }

        bool seen = currentTarget != null && AnySeeing;

        // 見えない状態が続いたら、標的を手放す。最後に見た位置の記憶は残るので、捜索や待機は続けられる
        if (currentTarget != null && !seen && Time.time - targetLastSeen > lostReleaseTime)
        {
            if (debugLog) Debug.Log($"{name}: 標的を手放した(見失い)", this);
            SetTarget(null);
        }

        // 乗り換えの上限距離。今の標的が見えていれば、それより十分近い敵だけを候補にする
        float maxDist = float.MaxValue;
        if (seen)
        {
            float curDist = (currentTarget.transform.position - transform.position).magnitude;
            maxDist = curDist * switchDistanceRatio;
        }

        VehicleIdentity chosen = FindNearestVisibleHostile(maxDist);
        if (chosen != null && chosen != currentTarget)
        {
            if (debugLog) Debug.Log($"{name}: 標的を {chosen.name} に変更", this);
            SetTarget(chosen);
        }
    }

    // 敵対車両のうち、近い順に maxCandidates 台まで視界を確認して、最初に見えたものを返す
    private VehicleIdentity FindNearestVisibleHostile(float maxDist)
    {
        candidates.Clear();
        candidateDist.Clear();

        float range = 0f;
        foreach (VisionSensor s in sensors) if (s != null) range = Mathf.Max(range, s.maxDistance);
        float limit = Mathf.Min(maxDist, range);

        Vector3 me = transform.position;
        foreach (VehicleIdentity v in VehicleIdentity.All)
        {
            if (v == null || v == myIdentity || v == currentTarget) continue;
            if (VehicleIdentity.GetRelation(myIdentity.teamId, v.teamId) != Relation.Hostile) continue;

            float d = (v.transform.position - me).magnitude;
            if (d > limit) continue;

            TankController t = v.GetComponent<TankController>();
            if (t != null && t.IsDead) continue;

            // 近い順に、maxCandidates 台まで残す(挿入ソート)
            int pos = candidates.Count;
            while (pos > 0 && candidateDist[pos - 1] > d) pos--;
            if (pos >= maxCandidates) continue;
            candidates.Insert(pos, v);
            candidateDist.Insert(pos, d);
            if (candidates.Count > maxCandidates)
            {
                candidates.RemoveAt(candidates.Count - 1);
                candidateDist.RemoveAt(candidateDist.Count - 1);
            }
        }

        foreach (VehicleIdentity v in candidates)
        {
            foreach (VisionSensor s in sensors)
            {
                if (s != null && s.TestVisible(v)) return v;
            }
        }
        return null;
    }

    private void SetTarget(VehicleIdentity v)
    {
        targetAssigned = v != null;
        currentTarget = v;
        currentTank = v != null ? v.GetComponent<TankController>() : null;
        targetLastSeen = Time.time;    // 乗り換え直後は、見失い扱いにしない

        foreach (VisionSensor s in sensors)
        {
            if (s != null) s.SetTarget(v);
        }

        // 標的が変わると、位置の差から速度を出すと、別の車両との差になるので、速度の推定をやり直す
        hasPrev = false;
        LastKnownVelocity = Vector3.zero;
        // LastKnownCenter などは消さない(新しい標的が見えるまで、前の位置を捜索の手がかりとして残す)
    }

    // 今、狙うべき座標。見えていれば現在位置、見えなければ予測位置。記憶がなければfalse
    public bool TryGetAimPosition(out Vector3 pos)
    {
        pos = Vector3.zero;
        if (!HasMemory) return false;

        if (TryGetSeeingSensor(out VisionSensor s))
        {
            if (s.TryGetAimPoint(out Vector3 aim)) { pos = aim; return true; }
            if (s.TryGetTargetCenter(out Vector3 center)) { pos = center; return true; }
        }

        float t = Mathf.Min(TimeSinceSeen, maxPredictionTime);
        Vector3 predicted = LastKnownCenter + LastKnownVelocity * t;

        // 予測が地形の中や通れない場所にならないよう、NavMesh上に補正する
        if (NavMesh.SamplePosition(predicted, out NavMeshHit hit, 15f, NavMesh.AllAreas))
        {
            predicted = hit.position + Vector3.up * heightAbovePivot;
        }

        pos = predicted;
        return true;
    }

    void OnDrawGizmos()
    {
        if (!Application.isPlaying) return;

        if (TryGetAimPosition(out Vector3 p))
        {
            Gizmos.color = AnySeeing ? Color.green : Color.yellow;
            Gizmos.DrawWireSphere(p, 1f);
        }
    }

    // 外部からの情報（被弾、音、味方の報告など）で、相手の位置を教える
    public void ReportPosition(Vector3 pos)
    {
        LastKnownCenter = pos;
        LastKnownVelocity = Vector3.zero;
        LastSeenTime = Time.time;
        HasMemory = true;
        hasPrev = false;
    }
}
