using UnityEngine;

// 上下に動く機構。誰が操作しているかは知らず、指示されたとおりに動く
// 砲身は砲塔とは別の Rigidbody にして、HingeJoint のモーターで動かす(Transform は直接書き換えない)
[RequireComponent(typeof(Rigidbody), typeof(HingeJoint))]
public class GunElevation : MonoBehaviour
{
    public float speed = 100.0f;         // 最高俯仰速度(度/秒)
    public float maxElevation = 25.0f;   // 仰角上限（度）
    public float maxDepression = 10.0f;  // 俯角下限（度）

    // 以前の照準点用の設定(今は未使用)
    public float sphereCastRadius = 0.1f;
    public float maxDistance = 3000.0f;

    [Header("物理駆動")]
    public float acceleration = 180f;       // 俯仰の加速・減速(度/秒^2)
    public float maxTorque = 0f;            // モーターの最大トルク(N・m)。0なら、慣性と重さから自動計算
    public float manualSensitivity = 0.02f; // 手動操作: マウス移動量1あたりの角度(度)
    public float manualMaxLead = 10f;       // 手動操作: 目標角が今の向きより先行できる上限(度)
    public bool invertMotor = false;        // 目標と逆に動く場合はオン

    private enum Mode { Hold, Aim, Manual }
    private Mode mode = Mode.Hold;
    private Vector3 aimPosition;
    private float targetPitch;     // 砲塔から見た目標角(度)。負=上向き、正=下向き
    private float commandSpeed;    // モーターに指示している速度(度/秒)

    private Rigidbody body;
    private Rigidbody mount;       // 砲塔(砲塔がない車両は車体)
    private HingeJoint hinge;

    void Awake()
    {
        body = GetComponent<Rigidbody>();
        hinge = GetComponent<HingeJoint>();
        if (hinge.connectedBody == null && transform.parent != null)
        {
            hinge.connectedBody = transform.parent.GetComponentInParent<Rigidbody>();
        }
        mount = hinge.connectedBody;
        if (mount == null)
        {
            Debug.LogError($"{name}: HingeJoint の接続先(砲塔の Rigidbody)がありません", this);
            enabled = false;
            return;
        }

        // 角度の制限は、組み立て時の砲身が水平(ローカル角0)であることが前提
        hinge.axis = Vector3.right;
        JointLimits limits = hinge.limits;
        limits.min = invertMotor ? -maxDepression : -maxElevation;
        limits.max = invertMotor ? maxElevation : maxDepression;
        limits.bounciness = 0f;
        hinge.limits = limits;
        hinge.useLimits = true;

        body.maxAngularVelocity = Mathf.Max(body.maxAngularVelocity, speed * Mathf.Deg2Rad * 2f);
        targetPitch = CurrentPitch();
        if (maxTorque <= 0f) maxTorque = EstimateTorque();
    }

    void Start()
    {
        IgnoreOwnVehicle();
        SetAimPosition(transform.position + transform.forward * 1000f);    // 初期目標の設定
    }

    void OnDisable()
    {
        commandSpeed = 0f;
        if (mount != null) ApplyMotor(0f);
    }

    void FixedUpdate()
    {
        if (mount == null) return;

        float current = CurrentPitch();
        float goal = mode == Mode.Aim ? PitchTo(aimPosition) : targetPitch;
        goal = Mathf.Clamp(goal, -maxElevation, maxDepression);
        float error = goal - current;

        // 目標の手前で止まれる速度にする
        float wanted = Mathf.Sign(error) * Mathf.Min(Mathf.Sqrt(2f * acceleration * Mathf.Abs(error)),
                                                    Mathf.Abs(error) / Time.fixedDeltaTime);

        // ワールドの点を狙うときは、砲塔(車体)が前後に傾く分を打ち消す
        if (mode == Mode.Aim)
        {
            wanted -= Vector3.Dot(mount.angularVelocity, mount.transform.right) * Mathf.Rad2Deg;
        }

        wanted = Mathf.Clamp(wanted, -speed, speed);
        commandSpeed = Mathf.MoveTowards(commandSpeed, wanted, acceleration * Time.fixedDeltaTime);

        if (Mathf.Abs(commandSpeed) > 0.01f) body.WakeUp();
        ApplyMotor(commandSpeed);
    }

    // 手動で動かす。input はマウスの移動量(正で上向き)
    public void RotateManually(float input)
    {
        if (mount == null) return;

        float current = CurrentPitch();
        if (mode != Mode.Manual)
        {
            targetPitch = current;
            mode = Mode.Manual;
        }
        if (input == 0f) return;

        float next = targetPitch - input * manualSensitivity;
        next = Mathf.Clamp(next, current - manualMaxLead, current + manualMaxLead);
        targetPitch = Mathf.Clamp(next, -maxElevation, maxDepression);
    }

    // この座標へ向け続ける
    public void SetAimPosition(Vector3 pos)
    {
        aimPosition = pos;
        mode = Mode.Aim;
    }

    // 現在の角度
    public Quaternion GetBarrelRotation()
    {
        return transform.rotation;
    }

    // 目標の方向が、仰角・俯角の範囲に入っているか（砲塔のローカルで判定）
    // localAngle: 負=上向き(仰角)、正=下向き(俯角)
    public bool IsDirectionWithinLimits(Vector3 worldDirection, float margin, out float localAngle)
    {
        Vector3 local = transform.parent.InverseTransformDirection(worldDirection.normalized);
        localAngle = Mathf.Atan2(-local.y, local.z) * Mathf.Rad2Deg;
        return localAngle >= -(maxElevation - margin) && localAngle <= (maxDepression - margin);
    }

    // 砲塔から見た、今の砲身の角度
    private float CurrentPitch()
    {
        Vector3 local = transform.parent.InverseTransformDirection(body.rotation * Vector3.forward);
        return Mathf.Atan2(-local.y, local.z) * Mathf.Rad2Deg;
    }

    private float PitchTo(Vector3 position)
    {
        Vector3 local = transform.parent.InverseTransformDirection(position - transform.position);
        return Mathf.Atan2(-local.y, local.z) * Mathf.Rad2Deg;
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

    // 砲身は車体と直接つながっていないので、自分の車両との衝突は、ここで無効にする
    private void IgnoreOwnVehicle()
    {
        ActorController vehicle = GetComponentInParent<ActorController>();
        if (vehicle == null) return;
        Collider[] mine = GetComponentsInChildren<Collider>();
        foreach (Collider other in vehicle.GetComponentsInChildren<Collider>())
        {
            if (System.Array.IndexOf(mine, other) >= 0) continue;
            foreach (Collider c in mine) Physics.IgnoreCollision(c, other, true);
        }
    }

    // 加速に必要なトルク + 砲身の重さを支えるトルク
    private float EstimateTorque()
    {
        Vector3 offset = Vector3.ProjectOnPlane(body.worldCenterOfMass - transform.position, transform.right);
        Vector3 axis = Quaternion.Inverse(body.inertiaTensorRotation) * Vector3.right;
        float inertia = Vector3.Dot(Vector3.Scale(axis, axis), body.inertiaTensor)
                        + body.mass * offset.sqrMagnitude;
        float accelTorque = inertia * acceleration * Mathf.Deg2Rad;
        float gravityTorque = body.mass * Physics.gravity.magnitude * offset.magnitude;
        return (accelTorque + gravityTorque) * 1.5f;    // 余裕
    }
}
