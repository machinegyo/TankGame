using UnityEngine;
using UnityEngine.Serialization;

[CreateAssetMenu(fileName = "VehicleData", menuName = "TankGame/VehicleData")]
public class VehicleData : ScriptableObject
{
    [Header("移動性能")]
    [FormerlySerializedAs("vehicleSpeed")]
    [FormerlySerializedAs("vehicleSpeedKmh")]
    public float maxSpeedKmh = 15.0f;                 // 最高速度(km/h)
    public float maxSpeed => maxSpeedKmh / 3.6f;      // コードから使う値(m/s)
    public float acceleration = 5.0f;                 // 加速度
    public float deceleration = 8.0f;                 // 減速度
    public float brakeDeceleration = 30.0f;           // ブレーキ時の減速度（通常の減速度より大きくする）
    public float maxClimbAngle = 35.0f;               // 登坂限界角度
    public float minSpeedMultiplier = 0.05f;          // 登坂限界時でも出せる速度（0.05fで5%）
    public float slopeSpeedBoost = 0.5f;              // 下り加速の強さ
    [FormerlySerializedAs("vehicleRotateSpeed")]
    public float maxTurnSpeed = 80.0f;                // 最高旋回速度
    public float speedTurndecelerationRate = 0.5f;    // 前進速度が出ているときの旋回減速比率

    [Header("車体性能")]
    public float mass = 57000f;                       // 質量(kg)。ティーガー57000、シャーマン約30000
    public float hitPoint = 100.0f;
    public float armorThicknessMm = 100.0f;           // 装甲厚(mm) 全周一律

    [Header("地形追従")]
    public float sphearCastRadius = 0.2f;        // 地形の法線取得時に使用（Sphearにしたのは細かい凹凸でもスムーズになりそう）
    public float huggingRotateSpeed = 0.1f;      // 地形追従時の回転速度
    public float hoverHeight = 0.1f;             // 地形から浮く距離
    public float groundCheckOffset = 2.0f;       // 地形判定用レイの上方向へのオフセット
    public float groundCheckDistance = 10.0f;    // 地形判定用レイの下方向へのレイの長さ

    [Header("武装")]
    public WeaponData[] weapons;   // 将来「1車両に複数砲塔」に対応
}
