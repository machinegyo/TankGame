using UnityEngine;

// 砲塔・砲の、駆動と受動的な抵抗(N・m)
[System.Serializable]
public class MountDriveData
{
    public float driveTorque;        // 自力で回すときの上限(安全弁が逃げる値)
    public float staticFriction;     // 静止中、これを超える外力で回り始める
    public float kineticFriction;    // 回転中の一定の抵抗(静止摩擦以下)
    public float viscous;            // 回転速度に比例する抵抗(N・m/(rad/s))。0可

    public bool IsValid => driveTorque > 0f && staticFriction > 0f && kineticFriction > 0f
                           && kineticFriction <= staticFriction && viscous >= 0f;
}

// 車種で決まる必須の値は、初期値を持たせない(0=未設定)。設定漏れに気づけるようにするため
[CreateAssetMenu(fileName = "VehicleData", menuName = "TankGame/VehicleData")]
public class VehicleData : ScriptableObject
{
    [Header("移動性能")]
    public float maxSpeedKmh;                 // 最高速度(km/h)
    public float maxSpeed => maxSpeedKmh / 3.6f;      // コードから使う値(m/s)
    public float acceleration;                 // 加速度
    public float deceleration;                 // 減速度
    public float brakeDeceleration;           // ブレーキ時の減速度（通常の減速度より大きくする）
    public float maxClimbAngle;               // 登坂限界角度
    public float minSpeedMultiplier = 0.05f;          // 登坂限界時でも出せる速度（0.05fで5%）
    public float slopeSpeedBoost = 0.5f;              // 下り加速の強さ
    public float maxTurnSpeed;                // 最高旋回速度
    public float speedTurndecelerationRate = 0.5f;    // 前進速度が出ているときの旋回減速比率

    [Header("車体性能")]
    public float mass;                       // 車両全体の全備重量(kg)
    public float hitPoint;
    public float armorThicknessMm;           // 装甲厚(mm) 全周一律

    [Header("重量配分(kg)。車体の重さは、全備重量から下の2つを引いた値")]
    public float turretMass;                 // 砲塔(俯仰部分を除く)。0なら massReference から推定
    public float gunMass;                    // 俯仰する部分(砲身・砲尾・防盾)。0なら massReference から推定
    public VehicleData massReference;        // 内訳が分かる同系統の車両。全備重量に対する比率を使う

    [Header("慣性を計算する寸法(m: 幅, 高さ, 長さ)。0ならコライダーから自動")]
    public Vector3 hullInertiaSize;
    public Vector3 turretInertiaSize;
    public Vector3 gunInertiaSize;

    [Header("重心(各部品の原点からの位置)。0なら旋回軸・俯仰軸の上")]
    public Vector3 turretCenterOfMass;
    public Vector3 gunCenterOfMass;

    [Header("旋回・俯仰の性能(度/秒)。砲塔や砲がある車両では必須")]
    public float turretTraverseSpeed;        // 砲塔の最高旋回速度
    public float gunElevationSpeed;          // 砲の最高俯仰速度

    [Header("旋回・俯仰の駆動と抵抗")]
    public MountDriveData turretDrive = new MountDriveData();
    public MountDriveData gunDrive = new MountDriveData();

    [Header("参考値の計算にだけ使う(右上のメニュー「参考値を計算」)")]
    public float turretRingRadius;           // 砲塔リングの半径(m)
    public float gunLength;                  // 砲身の長さ(m)
    public float spinUpTime;                 // 最高速度に達するまでの秒数

    [Header("地形追従")]
    public float sphearCastRadius = 0.2f;        // 地形の法線取得時に使用（Sphearにしたのは細かい凹凸でもスムーズになりそう）
    public float huggingRotateSpeed = 0.1f;      // 地形追従時の回転速度
    public float hoverHeight = 0.1f;             // 地形から浮く距離
    public float groundCheckOffset = 2.0f;       // 地形判定用レイの上方向へのオフセット
    public float groundCheckDistance = 10.0f;    // 地形判定用レイの下方向へのレイの長さ

    [Header("武装")]
    public WeaponData[] weapons;   // 将来「1車両に複数砲塔」に対応

    // 未設定の必須項目の名前を返す。すべて設定されていれば、空文字
    public string MissingFields()
    {
        var missing = new System.Collections.Generic.List<string>();
        void Check(float value, string label) { if (value <= 0f) missing.Add(label); }

        Check(maxSpeedKmh, nameof(maxSpeedKmh));
        Check(acceleration, nameof(acceleration));
        Check(deceleration, nameof(deceleration));
        Check(brakeDeceleration, nameof(brakeDeceleration));
        Check(maxClimbAngle, nameof(maxClimbAngle));
        Check(maxTurnSpeed, nameof(maxTurnSpeed));
        Check(mass, nameof(mass));
        Check(hitPoint, nameof(hitPoint));
        Check(armorThicknessMm, nameof(armorThicknessMm));
        if (weapons == null || weapons.Length == 0 || weapons[0] == null) missing.Add(nameof(weapons));

        return string.Join(", ", missing);
    }

    // 部品ごとの重さを求める。足りない場合は false と、理由を返す
    public bool TryGetMasses(bool hasTurret, bool hasGun,
                             out float hull, out float turret, out float gun, out string error)
    {
        turret = hasTurret ? PartMass(turretMass, massReference != null ? massReference.turretMass : 0f) : 0f;
        gun = hasGun ? PartMass(gunMass, massReference != null ? massReference.gunMass : 0f) : 0f;
        hull = mass - turret - gun;

        error = "";
        if (hasTurret && turret <= 0f) error = "turretMass(または massReference)が未設定です";
        else if (hasGun && gun <= 0f) error = "gunMass(または massReference)が未設定です";
        else if (hull <= 0f) error = "砲塔と砲の重さの合計が、全備重量以上です";
        return error.Length == 0;
    }

    // 自分の値があれば使い、なければ参照車両の比率から推定する(推定は1段だけ)
    private float PartMass(float own, float referencePart)
    {
        if (own > 0f) return own;
        if (massReference == null || massReference.mass <= 0f) return 0f;
        return mass * referencePart / massReference.mass;
    }

    // 参考値を Console に出すだけで、値は書き換えない(仮の値が、気づかないまま使われないように)
    [ContextMenu("参考値を計算")]
    private void LogReferenceTorque()
    {
        if (!TryGetMasses(true, true, out _, out float turret, out float gun, out string error))
        {
            Debug.LogWarning($"{name}: {error}", this);
            return;
        }
        if (turretRingRadius <= 0f || gunLength <= 0f || spinUpTime <= 0f
            || turretTraverseSpeed <= 0f || gunElevationSpeed <= 0f)
        {
            Debug.LogWarning($"{name}: 半径、砲身の長さ、到達秒数、旋回・俯仰速度を入れてください", this);
            return;
        }

        // 旋回: 円柱(砲塔) + 砲身
        float turretInertia = 0.5f * turret * turretRingRadius * turretRingRadius
                              + gun * (gunLength * 0.5f) * (gunLength * 0.5f);
        // 20度の傾斜で、重心の前後左右のずれを支えるトルク
        Vector2 offset = new Vector2(turretCenterOfMass.x, turretCenterOfMass.z);
        float slope = (turret + gun) * Physics.gravity.magnitude * offset.magnitude * Mathf.Sin(20f * Mathf.Deg2Rad);
        LogOne("砲塔", turretInertia, turretTraverseSpeed, slope);

        // 俯仰: 重心が俯仰軸にある棒
        LogOne("砲", gun * gunLength * gunLength / 12f, gunElevationSpeed, 0f);
    }

    // 参考値を1部品ぶん計算して、Console に出す。値は書き換えない
    // label: 表示名(砲塔、砲) / inertia: 回転軸まわりの慣性モーメント(kg・m^2)
    // speedDeg: 最高速度(度/秒) / slope: 傾斜地で重心のずれを支えるトルク(N・m。砲塔のみ)
    private void LogOne(string label, float inertia, float speedDeg, float slope)
    {
        float speed = speedDeg * Mathf.Deg2Rad;    // 最高速度(rad/s)

        // 理想トルク: 平地で、spinUpTime 秒かけて最高速度まで加速するのに最低限必要な力(慣性 × 角加速度)
        float ideal = inertia * speed / spinUpTime;

        // 駆動トルク(安全弁が逃げる上限): 理想の10倍、または(理想 + 傾斜分)の2倍の大きいほう
        float drive = Mathf.Max(ideal * 10f, (ideal + slope) * 2f);

        // 静止摩擦(ギアの保持力): 駆動トルクと同じにする。これを超える外力で回り始める
        float stat = drive;

        // 動摩擦(回転中の一定の抵抗): 理想の2倍、または傾斜分の1.2倍の大きいほう。
        // 実車の値から出したものではなく、遊びの挙動を作るための仮の出発点。静止摩擦以下にする
        //float kinetic = Mathf.Min(Mathf.Max(ideal * 2f, slope * 1.2f), stat);

        // 動摩擦静止摩擦の9割に
        float kinetic = stat * 0.9f;

        // 粘性係数(回転速度に比例する抵抗): 最高速度で動摩擦の4分の1の抵抗が加わる値(N・m/(rad/s))
        float viscous = kinetic * 0.25f / speed;

        Debug.Log($"{name} {label}: 慣性={inertia:F0} 理想トルク={ideal:F0} 傾斜={slope:F0} → "
                  + $"driveTorque={drive:F0} staticFriction={stat:F0} "
                  + $"kineticFriction={kinetic:F0} viscous={viscous:F0}", this);
    }

    // Inspectorで値を変えたときなどに、設定漏れを知らせる
    private void OnValidate()
    {
        string missing = MissingFields();
        if (missing.Length > 0) Debug.LogWarning($"{name}: 未設定の項目があります: {missing}", this);
    }
}