using System;
using UnityEngine;

/// <summary>当たった事実。見た目や音は、これを受け取った側が決める。</summary>
public struct HitInfo
{
    public Vector3 point;       // 当たった位置
    public Vector3 normal;      // 当たった面の法線
    public bool penetrated;     // 通ったか(falseなら弾いた)
    public float damage;
    public int attackerTeam;
}

/// <summary>
/// 車両で起きた「事実」の通知窓口。ゲームロジックは、ここで通知するだけ。
/// 演出(VehicleVfxEmitter)、音、カメラ揺れ、UI(被弾マーカー等)は、必要なものが購読する。
/// </summary>
[DisallowMultipleComponent]
public class VehicleEvents : MonoBehaviour
{
    public event Action Fired;          // 発砲した
    public event Action<HitInfo> Hit;   // 被弾した
    public event Action Died;           // 撃破された

    public void RaiseFired() => Fired?.Invoke();
    public void RaiseHit(HitInfo info) => Hit?.Invoke(info);
    public void RaiseDied() => Died?.Invoke();
}
