using UnityEngine;

// 砲塔・砲の、駆動と拘束(N・m、度)。角度は常に駆動系で拘束され、上限を超える衝撃でだけ滑る
[System.Serializable]
public class MountDriveData
{
    // 次の5項目は、0(空欄)にすると、VehicleData の寸法・重さ・速度から自動で計算した値を使う。値を入れると、その値を優先する
    public float driveTorque;    // 動かしているときの、駆動のトルクの上限
    public float holdTorque;     // 保っているときのトルクの上限(安全弁)。これを超える衝撃で滑る
    public float backlash;       // 遊び(度)。この範囲の内側では、角度を戻す力を出さない
    public float slipAngle;      // 基準角からこれ(度)以上ずれたら、滑ったとみなして、止まった位置を新しい基準にする
    public float slipDamping;    // 外力で押されて回るときの、速さに比例して増える抵抗(N・m/(rad/s))。大きいほど、速く動かない

    public bool IsValid => driveTorque > 0f && holdTorque > 0f && backlash >= 0f && slipAngle > backlash && slipDamping >= 0f;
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

    [Header("旋回・俯仰の駆動と抵抗(0なら、下の寸法などから自動で計算する)")]
    public MountDriveData turretDrive = new MountDriveData();
    public MountDriveData gunDrive = new MountDriveData();

    [Header("駆動と抵抗の自動計算に使う(上の項目を0にするなら必須。右クリックメニュー「駆動の計算結果を確認」で値が見られる)")]
    public float turretRingRadius;           // 砲塔リングの半径(m)
    public float gunLength;                  // 砲身の長さ(m)
    public float spinUpTime;                 // 最高速度に達するまでの秒数
    public float shockAngularAccel;          // 車体の揺れで、砲塔・砲に掛かる角加速度の想定(rad/s^2)。保持トルクの目安に使う
    public float shockG;                     // 起伏で車体が受ける上下の加速度の想定(G)。砲の重心のずれによるトルクの目安に使う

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

    // ---- 駆動と抵抗の自動計算 ----
    // 手で入れた値(0より大きい)があれば、それを使う。0の項目だけ、次の式で計算する。式の中の係数は、実車の値ではなく、
    // 遊びの挙動を作るための仮の出発点。使ってみて合わなければ、その項目だけ、値を入れて上書きする。
    //   理想トルク  = 慣性モーメント × 角加速度(= 最高速度 ÷ spinUpTime)
    //   駆動トルク  = max(理想 × 10, (理想 + 重心のずれ分) × 2)
    //   保持トルク  = max(駆動, 慣性 × shockAngularAccel + 重心のずれ分)
    //   slipDamping = 保持 × 3 ÷ (30度/秒をrad/sにした値)    … 30度/秒で回されたら、保持トルクの3倍の抵抗が加わる
    //   backlash = 0.2度、slipAngle = 2度
    // 慣性モーメント: 砲塔は「円柱(砲塔) + 棒(砲身。重心は中央)」、砲は「重心が俯仰軸にある棒」
    // 重心のずれ分: 砲塔は20度の傾斜で、砲塔の重心の水平方向のずれを支えるトルク。
    //   砲は、上下に shockG(G)で揺れたときの、質量 × 軸から重心までの距離 × shockG × 重力加速度
    private const float AutoBacklash = 0.2f;
    private const float AutoSlipAngle = 2f;

    // turretPart が true なら砲塔、false なら砲の、駆動と抵抗を求める。足りない入力があれば false と、理由を返す
    public bool TryResolveDrive(bool turretPart, out MountDriveData resolved, out string error)
    {
        MountDriveData manual = turretPart ? turretDrive : gunDrive;
        resolved = new MountDriveData
        {
            driveTorque = manual.driveTorque,
            holdTorque = manual.holdTorque,
            backlash = manual.backlash,
            slipAngle = manual.slipAngle,
            slipDamping = manual.slipDamping
        };
        error = "";

        bool needAuto = manual.driveTorque <= 0f || manual.holdTorque <= 0f || manual.backlash <= 0f
                        || manual.slipAngle <= 0f || manual.slipDamping <= 0f;
        if (!needAuto) return resolved.IsValid;

        float speedDeg = turretPart ? turretTraverseSpeed : gunElevationSpeed;
        if (!TryGetMasses(true, true, out _, out float turret, out float gun, out string massError))
        {
            error = massError;
            return false;
        }
        if (turretRingRadius <= 0f || gunLength <= 0f || spinUpTime <= 0f || shockAngularAccel <= 0f
            || shockG <= 0f || speedDeg <= 0f)
        {
            error = "自動計算に必要な turretRingRadius、gunLength、spinUpTime、shockAngularAccel、shockG、旋回・俯仰速度のどれかが未設定です";
            return false;
        }

        float inertia, slope;
        if (turretPart)
        {
            inertia = 0.5f * turret * turretRingRadius * turretRingRadius + gun * (gunLength * 0.5f) * (gunLength * 0.5f);
            Vector2 offset = new Vector2(turretCenterOfMass.x, turretCenterOfMass.z);
            slope = (turret + gun) * Physics.gravity.magnitude * offset.magnitude * Mathf.Sin(20f * Mathf.Deg2Rad);
        }
        else
        {
            inertia = gun * gunLength * gunLength / 12f;
            float gunOffset = new Vector2(gunCenterOfMass.y, gunCenterOfMass.z).magnitude;
            slope = gun * gunOffset * shockG * Physics.gravity.magnitude;
        }

        float ideal = inertia * (speedDeg * Mathf.Deg2Rad) / spinUpTime;
        float drive = Mathf.Max(ideal * 10f, (ideal + slope) * 2f);
        float hold = Mathf.Max(drive, inertia * shockAngularAccel + slope);

        if (resolved.driveTorque <= 0f) resolved.driveTorque = drive;
        if (resolved.holdTorque <= 0f) resolved.holdTorque = Mathf.Max(hold, resolved.driveTorque);
        if (resolved.slipDamping <= 0f) resolved.slipDamping = resolved.holdTorque * 3f / (30f * Mathf.Deg2Rad);
        if (resolved.backlash <= 0f) resolved.backlash = AutoBacklash;
        if (resolved.slipAngle <= 0f) resolved.slipAngle = AutoSlipAngle;
        if (!resolved.IsValid) error = "駆動の値が不正です(slipAngle は backlash より大きくしてください)";
        return resolved.IsValid;
    }

    // 計算結果を Console に出す(手で入れた値があれば、それを反映した結果)
    [ContextMenu("駆動の計算結果を確認")]
    private void LogResolvedDrive()
    {
        foreach (bool turretPart in new[] { true, false })
        {
            string label = turretPart ? "砲塔" : "砲";
            if (TryResolveDrive(turretPart, out MountDriveData d, out string error))
            {
                Debug.Log($"{name} {label}: driveTorque={d.driveTorque:F0} holdTorque={d.holdTorque:F0} "
                          + $"slipDamping={d.slipDamping:F0} backlash={d.backlash} slipAngle={d.slipAngle}", this);
            }
            else
            {
                Debug.LogWarning($"{name} {label}: {error}", this);
            }
        }
    }

    // Inspectorで値を変えたときなどに、設定漏れを知らせる
    private void OnValidate()
    {
        string missing = MissingFields();
        if (missing.Length > 0) Debug.LogWarning($"{name}: 未設定の項目があります: {missing}", this);
    }
}
