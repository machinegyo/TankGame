using System.Collections.Generic;
using UnityEngine;

public enum Relation { Friendly, Neutral, Hostile }

public class VehicleIdentity : MonoBehaviour
{
    public int teamId = 0;        // プレイヤー側=0、敵=1 など
    public string vehicleId;      // 護衛対象などに付ける名前。不要なら空

    public static readonly List<VehicleIdentity> All = new List<VehicleIdentity>();
    public static event System.Action<VehicleIdentity> Destroyed;

    [Header("大きさ(回避に使う。車体の半分の幅と半分の長さ)")]
    public float halfWidth = 1.9f;      // ティーガー1.9、シャーマン1.4が目安
    public float halfLength = 3.2f;     // ティーガー3.2、シャーマン3.0が目安
    public Vector3 Velocity { get; private set; }    // 実際の移動速度(位置の差から求める)
    private Vector3 lastPos;
    private bool hasLast;

    public static void NotifyDestroyed(VehicleIdentity victim)
    {
        Destroyed?.Invoke(victim);
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { All.Clear(); }

    void FixedUpdate()
    {
        Vector3 p = transform.position;
        if (hasLast && Time.fixedDeltaTime > 0f) Velocity = (p - lastPos) / Time.fixedDeltaTime;
        lastPos = p;
        hasLast = true;
    }

    void OnEnable()
    {
        All.Add(this);

        hasLast = false;
        Velocity = Vector3.zero;
    }
    void OnDisable() { All.Remove(this); }

    public static Relation GetRelation(int a, int b)
    {
        return a == b ? Relation.Friendly : Relation.Hostile;
    }
}
