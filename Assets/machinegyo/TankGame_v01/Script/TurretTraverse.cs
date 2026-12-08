using UnityEngine;

// 左右に旋回する機構。誰が操作しているかは知らず、指示されたとおりに動く
// 砲塔は車体とは別の Rigidbody にして、HingeJoint のモーターで回す(Transform は直接書き換えない)
[RequireComponent(typeof(Rigidbody), typeof(HingeJoint))]
public class TurretTraverse : MonoBehaviour
{
    public float speed = 100.0f;    // 最高旋回速度(度/秒)

    // 照準点を調べるときの設定(操作側が読む。Inspectorの設定値を保つため、ここに置いている)
    public float sphereCastRadius = 0.1f;
    public float maxDistance = 3000.0f;

    [Header("物理駆動")]
    public float acceleration = 120f;       // 旋回の加速・減速(度/秒^2)
    public float maxTorque = 0f;            // モーターの最大トルク(N・m)。0なら、慣性と重心のずれから自動計算
    public float manualSensitivity = 0.02f; // 手動操作: マウス移動量1あたりの角度(度)
    public float manualMaxLead = 30f;       // 手動操作: 目標角が今の向きより先行できる上限(度)
    public bool invertMotor = false;        // 目標と逆に回る場合はオン

    private enum Mode { Hold, Aim, Manual }
    private Mode mode = Mode.Hold;
    private Vector3 aimPosition;
    private float targetYaw;       // 車体から見た目標角(度)。Hold と Manual で使う
    private float commandSpeed;    // モーターに指示している速度(度/秒)

    private Rigidbody body;
    private Rigidbody hull;
    private HingeJoint hinge;

    void Awake()
    {
        body = GetComponent<Rigidbody>();
        hinge = GetComponent<HingeJoint>();
        if (hinge.connectedBody == null && transform.parent != null)
        {
            hinge.connectedBody = transform.parent.GetComponentInParent<Rigidbody>();
        }
        hull = hinge.connectedBody;
        if (hull == null)
        {
            Debug.LogError($"{name}: HingeJoint の接続先(車体の Rigidbody)がありません", this);
            enabled = false;
            return;
        }

        hinge.axis = Vector3.up;
        hinge.useLimits = false;
        body.maxAngularVelocity = Mathf.Max(body.maxAngularVelocity, speed * Mathf.Deg2Rad * 2f);
        targetYaw = CurrentYaw();
        if (maxTorque <= 0f) maxTorque = EstimateTorque();
    }

    void OnDisable()
    {
        // 止めるときは、モーターをその場で保持させる
        commandSpeed = 0f;
        if (hull != null) ApplyMotor(0f);
    }

    void FixedUpdate()
    {
        float current = CurrentYaw();
        float goal = mode == Mode.Aim ? YawTo(aimPosition) : targetYaw;
        float error = Mathf.DeltaAngle(current, goal);

        // 目標の手前で止まれる速度にする
        float wanted = Mathf.Sign(error) * Mathf.Min(Mathf.Sqrt(2f * acceleration * Mathf.Abs(error)),
                                                    Mathf.Abs(error) / Time.fixedDeltaTime);

        // ワールドの点を狙うときは、車体が旋回する分を打ち消す
        if (mode == Mode.Aim)
        {
            wanted -= Vector3.Dot(hull.angularVelocity, hull.transform.up) * Mathf.Rad2Deg;
        }

        wanted = Mathf.Clamp(wanted, -speed, speed);
        commandSpeed = Mathf.MoveTowards(commandSpeed, wanted, acceleration * Time.fixedDeltaTime);

        if (Mathf.Abs(commandSpeed) > 0.01f) body.WakeUp();
        ApplyMotor(commandSpeed);
    }

    // この座標へ向け続ける
    public void SetAimPosition(Vector3 pos)
    {
        aimPosition = pos;
        mode = Mode.Aim;
    }

    public void ClearAim()
    {
        if (mode == Mode.Hold || hull == null) return;
        targetYaw = CurrentYaw();
        mode = Mode.Hold;
    }

    // 手動で回す。input はマウスの移動量。目標角を動かすだけで、回すのはモーター
    public void RotateManually(float input)
    {
        if (hull == null) return;

        float current = CurrentYaw();
        if (mode != Mode.Manual)
        {
            targetYaw = current;
            mode = Mode.Manual;
        }

        // 入力がなければ、目標角はそのまま
        if (input == 0f) return;

        float lead = Mathf.DeltaAngle(current, targetYaw + input * manualSensitivity);
        targetYaw = current + Mathf.Clamp(lead, -manualMaxLead, manualMaxLead);
    }

    // 車体から見た、今の砲塔の角度
    private float CurrentYaw()
    {
        Vector3 forward = hull.transform.InverseTransformDirection(body.rotation * Vector3.forward);
        return Mathf.Atan2(forward.x, forward.z) * Mathf.Rad2Deg;
    }

    // 車体から見た、座標の方向(左右角度)
    private float YawTo(Vector3 position)
    {
        Vector3 local = hull.transform.InverseTransformDirection(position - transform.position);
        return Mathf.Atan2(local.x, local.z) * Mathf.Rad2Deg;
    }

    private void ApplyMotor(float velocity)
    {
        JointMotor motor = hinge.motor;
        motor.targetVelocity = invertMotor ? -velocity : velocity;
        motor.force = maxTorque;
        motor.freeSpin = false;
        hinge.motor = motor;
        hinge.useMotor = true;
    }

    // 加速に必要なトルク + 30度の傾斜で、重心のずれを支えるトルク(砲身など、子の Rigidbody も含める)
    private float EstimateTorque()
    {
        float inertia = 0f;
        Vector3 moment = Vector3.zero;    // 質量 × 旋回軸からのずれ
        foreach (Rigidbody part in GetComponentsInChildren<Rigidbody>())
        {
            Vector3 offset = Vector3.ProjectOnPlane(part.worldCenterOfMass - transform.position, transform.up);
            Vector3 localUp = Quaternion.Inverse(part.rotation) * transform.up;
            Vector3 axis = Quaternion.Inverse(part.inertiaTensorRotation) * localUp;
            inertia += Vector3.Dot(Vector3.Scale(axis, axis), part.inertiaTensor)
                       + part.mass * offset.sqrMagnitude;
            moment += part.mass * offset;
        }
        float accelTorque = inertia * acceleration * Mathf.Deg2Rad;
        float slopeTorque = moment.magnitude * Physics.gravity.magnitude * 0.5f;
        return (accelTorque + slopeTorque) * 1.5f;    // 余裕
    }
}
