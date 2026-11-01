using System.Collections.Generic;
using UnityEngine;

public enum Relation { Friendly, Neutral, Hostile }

public class VehicleIdentity : MonoBehaviour
{
    public int teamId = 0;        // プレイヤー側=0、敵=1 など
    public string vehicleId;      // 護衛対象などに付ける名前。不要なら空

    public static readonly List<VehicleIdentity> All = new List<VehicleIdentity>();
    public static event System.Action<VehicleIdentity> Destroyed;

    public static void NotifyDestroyed(VehicleIdentity victim)
    {
        Destroyed?.Invoke(victim);
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { All.Clear(); }

    void OnEnable() { All.Add(this); }
    void OnDisable() { All.Remove(this); }

    public static Relation GetRelation(int a, int b)
    {
        return a == b ? Relation.Friendly : Relation.Hostile;
    }
}
