using UnityEngine;
using UnityEngine.AI;

[RequireComponent(typeof(VisionSensor))]
public class TargetMemory : MonoBehaviour
{
    [Header("予測")]
    public float maxPredictionTime = 3f;     // 見失ってから、この秒数までは進行方向へ位置を進めて予測する
    public float velocitySmoothing = 0.2f;   // 速度の平滑化（0〜1、大きいほど新しい値を優先）

    public bool HasMemory { get; private set; }
    public Vector3 LastKnownCenter { get; private set; }
    public Vector3 LastKnownVelocity { get; private set; }    // 水平方向のみ
    public float LastSeenTime { get; private set; } = -999f;
    public float TimeSinceSeen => Time.time - LastSeenTime;

    // 自分と子のVisionSensorのうち、どれか1つでも目標が見えているか
    public bool AnySeeing => TryGetSeeingSensor(out _);

    private VisionSensor[] sensors;
    private Vector3 prevCenter;
    private bool hasPrev;
    private float heightAbovePivot = 1.5f;    // 車体の中心が、基準位置(底面)よりどれだけ上か

    void Awake()
    {
        // 自分自身と、子オブジェクト（車長・砲手の目など）のセンサーを全部集める
        sensors = GetComponentsInChildren<VisionSensor>();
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

            LastKnownCenter = center;
            LastSeenTime = Time.time;
            HasMemory = true;
            if (sensor.Target != null) heightAbovePivot = center.y - sensor.Target.position.y;
        }
        else
        {
            hasPrev = false;    // 見失っている間は、次に見えたときに速度を計算し直す
        }
    }

    // 今、狙うべき座標。見えていれば現在位置、見えなければ予測位置。記憶がなければfalse
    public bool TryGetAimPosition(out Vector3 pos)
    {
        pos = Vector3.zero;
        if (!HasMemory) return false;

        if (TryGetSeeingSensor(out VisionSensor s) && s.TryGetTargetCenter(out Vector3 center))
        {
            pos = center;
            return true;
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
