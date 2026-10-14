using UnityEngine;

[CreateAssetMenu(fileName = "VehicleData", menuName = "TankGame/VehicleData")]
public class VehicleData : ScriptableObject
{
    [Header("移動性能")]
    public float tankSpeed = 15.0f;
    public float acceleration = 5.0f;
    public float deceleration = 8.0f;
    public float brakeDeceleration = 30.0f;    // ブレーキ時の減速度（通常の減速度より大きくする）
    public float maxClimbAngle = 35.0f;
    public float minSpeedMultiplier = 0.05f;
    public float slopeSpeedBoost = 0.5f;
    public float tankRotateSpeed = 80.0f;
    public float speedTurndecelerationRate = 0.5f;

    [Header("車体性能")]
    public float hitPoint = 100.0f;
    public float armorThicknessMm = 100.0f;

    [Header("地形追従")]
    public float sphearCastRadius = 0.2f;
    public float huggingRotateSpeed = 0.1f;
    public float hoverHeight = 0.1f;
    public float groundCheckOffset = 2.0f;
    public float groundCheckDistance = 10.0f;

    [Header("武装")]
    public WeaponData[] weapons;   // 将来「1車両に複数砲塔」に対応
}
